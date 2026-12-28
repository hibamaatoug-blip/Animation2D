using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using System.IO;

public static class SetupPlayerIdle
{
    private const string IdlePngPath = "Assets/_Project/Art/Player_Idle.png";
    private const string IdleAnimPath = "Assets/_Project/Art/Player_IdleAnim.anim";
    private const string WalkAnimPath = "Assets/_Project/Art/Player_Walk.anim";
    private const string ControllerPath = "Assets/_Project/Art/Player.controller";
    private const string ParameterName = "IsMoving";

    [MenuItem("Tools/Setup Player Idle")]
    public static void Setup()
    {
        // -------------------------------------------------------------
        // 1. Création de Player_IdleAnim.anim (si non existant)
        // -------------------------------------------------------------
        AnimationClip idleClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(IdleAnimPath);
        if (idleClip == null)
        {
            Sprite idleSprite = AssetDatabase.LoadAssetAtPath<Sprite>(IdlePngPath);
            if (idleSprite == null)
            {
                Debug.LogError($"SetupPlayerIdle : Impossible de charger le Sprite à l'emplacement '{IdlePngPath}'.");
                return;
            }

            idleClip = new AnimationClip();
            idleClip.name = "Player_IdleAnim";
            idleClip.frameRate = 12f;

            // Configuration de la boucle (Loop Time)
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(idleClip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(idleClip, settings);

            // Liaison de SpriteRenderer.sprite avec le sprite Player_Idle
            EditorCurveBinding spriteBinding = new EditorCurveBinding
            {
                type = typeof(SpriteRenderer),
                path = "",
                propertyName = "m_Sprite"
            };

            ObjectReferenceKeyframe[] keyframes = new ObjectReferenceKeyframe[1];
            keyframes[0] = new ObjectReferenceKeyframe
            {
                time = 0f,
                value = idleSprite
            };

            AnimationUtility.SetObjectReferenceCurve(idleClip, spriteBinding, keyframes);

            AssetDatabase.CreateAsset(idleClip, IdleAnimPath);
            Debug.Log($"SetupPlayerIdle : Clip d'animation créé avec succès à '{IdleAnimPath}'.");
        }
        else
        {
            Debug.Log($"SetupPlayerIdle : Le clip '{IdleAnimPath}' existe déjà, réutilisation.");
        }

        // -------------------------------------------------------------
        // 2. Configuration de Player.controller
        // -------------------------------------------------------------
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            Debug.LogError($"SetupPlayerIdle : Animator Controller introuvable à '{ControllerPath}'.");
            return;
        }

        // Ajout du paramètre "IsMoving" s'il n'existe pas
        bool parameterExists = false;
        foreach (var param in controller.parameters)
        {
            if (param.name == ParameterName)
            {
                parameterExists = true;
                break;
            }
        }

        if (!parameterExists)
        {
            controller.AddParameter(ParameterName, AnimatorControllerParameterType.Bool);
            Debug.Log($"SetupPlayerIdle : Paramètre '{ParameterName}' (Bool, défaut: false) ajouté au Controller.");
        }

        // Récupération de la StateMachine de la couche Base Layer
        AnimatorStateMachine rootStateMachine = controller.layers[0].stateMachine;

        // Recherche ou création des états "Idle" et "Player_Walk"
        AnimatorState idleState = null;
        AnimatorState walkState = null;

        foreach (var childState in rootStateMachine.states)
        {
            if (childState.state.name == "Idle")
            {
                idleState = childState.state;
            }
            else if (childState.state.name == "Player_Walk")
            {
                walkState = childState.state;
            }
        }

        // Configuration de l'état Idle
        if (idleState == null)
        {
            idleState = rootStateMachine.AddState("Idle", new Vector3(200, -80, 0));
        }
        idleState.motion = idleClip;

        // Configuration du mouvement pour Player_Walk si non assigné
        if (walkState != null && walkState.motion == null)
        {
            AnimationClip walkClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(WalkAnimPath);
            if (walkClip != null)
            {
                walkState.motion = walkClip;
            }
        }

        // Définir "Idle" comme état par défaut
        rootStateMachine.defaultState = idleState;

        // -------------------------------------------------------------
        // Configuration des transitions Idle <-> Player_Walk
        // -------------------------------------------------------------
        if (walkState != null)
        {
            // Transition Idle -> Player_Walk (IsMoving = true)
            AnimatorStateTransition idleToWalk = null;
            foreach (var trans in idleState.transitions)
            {
                if (trans.destinationState == walkState)
                {
                    idleToWalk = trans;
                    break;
                }
            }

            if (idleToWalk == null)
            {
                idleToWalk = idleState.AddTransition(walkState);
            }

            idleToWalk.hasExitTime = false;
            idleToWalk.exitTime = 0f;
            idleToWalk.duration = 0f;
            idleToWalk.hasFixedDuration = true;
            idleToWalk.offset = 0f;

            // Nettoyage et application de la condition IsMoving = true
            while (idleToWalk.conditions.Length > 0)
            {
                idleToWalk.RemoveCondition(idleToWalk.conditions[0]);
            }
            idleToWalk.AddCondition(AnimatorConditionMode.If, 0, ParameterName);

            // Transition Player_Walk -> Idle (IsMoving = false)
            AnimatorStateTransition walkToIdle = null;
            foreach (var trans in walkState.transitions)
            {
                if (trans.destinationState == idleState)
                {
                    walkToIdle = trans;
                    break;
                }
            }

            if (walkToIdle == null)
            {
                walkToIdle = walkState.AddTransition(idleState);
            }

            walkToIdle.hasExitTime = false;
            walkToIdle.exitTime = 0f;
            walkToIdle.duration = 0f;
            walkToIdle.hasFixedDuration = true;
            walkToIdle.offset = 0f;

            // Nettoyage et application de la condition IsMoving = false
            while (walkToIdle.conditions.Length > 0)
            {
                walkToIdle.RemoveCondition(walkToIdle.conditions[0]);
            }
            walkToIdle.AddCondition(AnimatorConditionMode.IfNot, 0, ParameterName);
        }
        else
        {
            Debug.LogWarning("SetupPlayerIdle : État 'Player_Walk' introuvable dans la StateMachine.");
        }

        // Sauvegarde de l'Animator Controller
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();

        Debug.Log("SetupPlayerIdle : Configuration de Player.controller terminée avec succès.");
    }
}
