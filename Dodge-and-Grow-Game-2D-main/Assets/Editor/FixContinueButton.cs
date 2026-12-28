using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Outil d'editeur pour diagnostiquer et corriger le bouton CONTINUE du menu principal,
/// gerer les sauvegardes de test et configurer les Build Settings.
/// </summary>
public static class FixContinueButton
{
    private static string GetScenePath(string sceneName)
    {
        string[] candidates = new string[]
        {
            $"Assets/_Project/Scenes/{sceneName}.unity",
            $"Assets/_Projet/Scenes/{sceneName}.unity",
            $"Assets/Scenes/{sceneName}.unity"
        };

        foreach (string path in candidates)
        {
            if (File.Exists(path)) return path;
        }

        return candidates[0];
    }

    private static void EnsureBuildSettingsScenes()
    {
        string mainMenuPath = GetScenePath("MainMenu");
        string gamePath = GetScenePath("Game");

        List<EditorBuildSettingsScene> list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        list.RemoveAll(s => s.path.EndsWith("MainMenu.unity", StringComparison.OrdinalIgnoreCase) ||
                            s.path.EndsWith("Game.unity", StringComparison.OrdinalIgnoreCase));

        list.Insert(0, new EditorBuildSettingsScene(mainMenuPath, true));
        list.Insert(1, new EditorBuildSettingsScene(gamePath, true));

        EditorBuildSettings.scenes = list.ToArray();
        Debug.Log($"[FixContinueButton] Build Settings verifies : [0]={mainMenuPath}, [1]={gamePath}");
    }

    [MenuItem("Tools/Fix Continue Button")]
    public static void RunFixContinueButton()
    {
        try
        {
            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            EnsureBuildSettingsScenes();

            string menuScenePath = GetScenePath("MainMenu");
            if (!File.Exists(menuScenePath))
            {
                EditorUtility.DisplayDialog("Erreur", $"Scene MainMenu introuvable a l'emplacement :\n{menuScenePath}", "OK");
                return;
            }

            Debug.Log($"[FixContinueButton] Ouverture de la scene : {menuScenePath}");
            var scene = EditorSceneManager.OpenScene(menuScenePath, OpenSceneMode.Single);

            List<string> corrections = new List<string>();

            // 1. Trouver ContinueButton (ou dupliquer StartButton)
            GameObject startButtonGo = GameObject.Find("StartButton");
            GameObject continueButtonGo = GameObject.Find("ContinueButton");

            if (continueButtonGo == null)
            {
                if (startButtonGo == null)
                {
                    EditorUtility.DisplayDialog("Erreur Critique", "StartButton et ContinueButton sont tous les deux introuvables dans la scene MainMenu !", "OK");
                    return;
                }

                continueButtonGo = UnityEngine.Object.Instantiate(startButtonGo, startButtonGo.transform.parent);
                continueButtonGo.name = "ContinueButton";
                Undo.RegisterCreatedObjectUndo(continueButtonGo, "Duplicate StartButton to ContinueButton");
                corrections.Add("ContinueButton cree par duplication de StartButton.");
            }

            // Texte TMP enfant = "CONTINUE"
            TextMeshProUGUI tmpText = continueButtonGo.GetComponentInChildren<TextMeshProUGUI>();
            if (tmpText != null && tmpText.text != "CONTINUE")
            {
                tmpText.text = "CONTINUE";
                EditorUtility.SetDirty(tmpText);
                corrections.Add("Texte du bouton mis a jour : 'CONTINUE'.");
            }

            // Couleur Image = #0B2E4A
            Image btnImage = continueButtonGo.GetComponent<Image>();
            if (btnImage != null)
            {
                if (ColorUtility.TryParseHtmlString("#0B2E4A", out Color colorBg))
                {
                    btnImage.color = colorBg;
                    EditorUtility.SetDirty(btnImage);
                }
            }

            // 2. Configuration sur ContinueButton (active, Button, Image, raycast, targetGraphic, listener)
            continueButtonGo.SetActive(true);

            Button continueBtn = continueButtonGo.GetComponent<Button>();
            if (continueBtn == null)
            {
                continueBtn = continueButtonGo.AddComponent<Button>();
                corrections.Add("Composant Button ajoute sur ContinueButton.");
            }
            continueBtn.enabled = true;

            if (btnImage != null)
            {
                btnImage.raycastTarget = true;
                continueBtn.targetGraphic = btnImage;
                EditorUtility.SetDirty(btnImage);
            }

            // Supprimer tous les listeners existants et ajouter OnContinueClicked
            MainMenu menu = UnityEngine.Object.FindFirstObjectByType<MainMenu>();
            if (menu == null)
            {
                EditorUtility.DisplayDialog("Erreur", "Le composant MainMenu est introuvable dans la scene !", "OK");
                return;
            }

            int count = continueBtn.onClick.GetPersistentEventCount();
            for (int i = count - 1; i >= 0; i--)
            {
                UnityEventTools.RemovePersistentListener(continueBtn.onClick, i);
            }
            UnityEventTools.AddPersistentListener(continueBtn.onClick, menu.OnContinueClicked);
            EditorUtility.SetDirty(continueBtn);
            corrections.Add("Listeners onClick reinitialises et lies a MainMenu.OnContinueClicked.");

            // 3. CanvasGroup check sur les parents
            CanvasGroup[] groups = continueButtonGo.GetComponentsInParent<CanvasGroup>(true);
            foreach (CanvasGroup cg in groups)
            {
                if (!cg.interactable || !cg.blocksRaycasts)
                {
                    cg.interactable = true;
                    cg.blocksRaycasts = true;
                    EditorUtility.SetDirty(cg);
                    corrections.Add($"CanvasGroup sur '{cg.gameObject.name}' debloque (interactable=true, blocksRaycasts=true).");
                }
            }

            // 4. Assigner le champ continueButton de MainMenu via SerializedObject
            SerializedObject soMenu = new SerializedObject(menu);
            SerializedProperty propContinue = soMenu.FindProperty("continueButton");
            if (propContinue != null)
            {
                if (propContinue.objectReferenceValue != continueBtn)
                {
                    propContinue.objectReferenceValue = continueBtn;
                    soMenu.ApplyModifiedProperties();
                    corrections.Add("Champ continueButton de MainMenu assigne.");
                }
            }

            // 5. Verifier GraphicRaycaster sur Canvas
            Canvas canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            if (canvas != null)
            {
                GraphicRaycaster gr = canvas.GetComponent<GraphicRaycaster>();
                if (gr == null)
                {
                    gr = canvas.gameObject.AddComponent<GraphicRaycaster>();
                    EditorUtility.SetDirty(canvas.gameObject);
                    corrections.Add("GraphicRaycaster ajoute au Canvas.");
                }
                else if (!gr.enabled)
                {
                    gr.enabled = true;
                    EditorUtility.SetDirty(gr);
                    corrections.Add("GraphicRaycaster reactive sur le Canvas.");
                }
            }

            // 6. Verifier EventSystem et Input Module
            EventSystem es = UnityEngine.Object.FindFirstObjectByType<EventSystem>();
            if (es == null)
            {
                GameObject esGo = new GameObject("EventSystem");
                es = esGo.AddComponent<EventSystem>();
                corrections.Add("EventSystem cree.");
            }

            StandaloneInputModule standalone = es.GetComponent<StandaloneInputModule>();
            Type inputSystemModuleType = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (standalone != null && inputSystemModuleType != null)
            {
                UnityEngine.Object.DestroyImmediate(standalone);
                es.gameObject.AddComponent(inputSystemModuleType);
                EditorUtility.SetDirty(es.gameObject);
                corrections.Add("StandaloneInputModule remplace par InputSystemUIInputModule sur EventSystem.");
            }
            else if (inputSystemModuleType != null && es.GetComponent(inputSystemModuleType) == null && standalone == null)
            {
                es.gameObject.AddComponent(inputSystemModuleType);
                EditorUtility.SetDirty(es.gameObject);
                corrections.Add("InputSystemUIInputModule ajoute sur EventSystem.");
            }

            // 7. Anti-blocage : desactiver raycastTarget sur tous les objets UI non-boutons
            Graphic[] allGraphics = UnityEngine.Object.FindObjectsByType<Graphic>(FindObjectsSortMode.None);
            foreach (Graphic g in allGraphics)
            {
                Button b = g.GetComponent<Button>();
                if (b == null)
                {
                    if (g.raycastTarget)
                    {
                        g.raycastTarget = false;
                        EditorUtility.SetDirty(g);
                        corrections.Add($"raycastTarget desactive sur '{g.gameObject.name}' ({g.GetType().Name}).");
                    }
                }
                else
                {
                    if (!g.raycastTarget)
                    {
                        g.raycastTarget = true;
                        EditorUtility.SetDirty(g);
                        corrections.Add($"raycastTarget active sur le bouton '{g.gameObject.name}'.");
                    }
                }
            }

            // 8. Ordre d'affichage et hierarchie
            GameObject panelGo = GameObject.Find("Panel");
            if (panelGo != null)
            {
                if (continueButtonGo.transform.parent != panelGo.transform)
                {
                    continueButtonGo.transform.SetParent(panelGo.transform, false);
                    corrections.Add("ContinueButton deplace dans Panel.");
                }

                GameObject titleGo = GameObject.Find("Title");
                if (titleGo != null && panelGo.transform.GetSiblingIndex() < titleGo.transform.GetSiblingIndex())
                {
                    panelGo.transform.SetSiblingIndex(titleGo.transform.GetSiblingIndex() + 1);
                    corrections.Add("Panel reordonne apres Title dans la hierarchie du Canvas.");
                }

                // Reordonner les enfants de Panel : ContinueButton en premier
                continueButtonGo.transform.SetSiblingIndex(0);
                if (startButtonGo != null) startButtonGo.transform.SetSiblingIndex(1);
            }

            // 9. Positions anchoredPosition.y (x = 0)
            SetButtonY("ContinueButton", 165f, corrections);
            SetButtonY("StartButton", 55f, corrections);
            SetButtonY("OptionsButton", -55f, corrections);
            SetButtonY("ExitButton", -165f, corrections);

            if (panelGo != null)
            {
                RectTransform panelRt = panelGo.GetComponent<RectTransform>();
                if (panelRt != null && panelRt.sizeDelta.y < 560f)
                {
                    panelRt.sizeDelta = new Vector2(panelRt.sizeDelta.x, 560f);
                    EditorUtility.SetDirty(panelRt);
                    corrections.Add("Hauteur du Panel ajustee a 560.");
                }
            }

            // 10. Rafraichir l'etat visuel (interactable = SaveSystem.HasSave)
            bool hasSave = SaveSystem.HasSave;
            continueBtn.interactable = hasSave;
            EditorUtility.SetDirty(continueBtn);

            // 11. Sauvegarder la scene
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveOpenScenes();

            // Construction du message de fin
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== BILAN DE LA VERIFICATION DU BOUTON CONTINUE ===");
            sb.AppendLine($"Etat de la sauvegarde : SaveSystem.HasSave = {hasSave}");
            sb.AppendLine($"Bouton Continue interactable : {continueBtn.interactable}");
            sb.AppendLine();
            sb.AppendLine($"Nombre de corrections effectuees : {corrections.Count}");

            foreach (string c in corrections)
            {
                sb.AppendLine($"- {c}");
                Debug.Log($"[FixContinueButton] {c}");
            }

            if (!hasSave)
            {
                sb.AppendLine();
                sb.AppendLine("NOTE IMPORTANTE :");
                sb.AppendLine("Aucune sauvegarde n'existe actuellement dans PlayerPrefs.");
                sb.AppendLine("Le bouton est donc grise (non-interactable) par design au demarrage.");
                sb.AppendLine("-> Utilisez 'Tools > Create Test Save' pour tester le bouton CONTINUE immediatement !");
            }

            EditorUtility.DisplayDialog("Fix Continue Button", sb.ToString(), "Compris !");
        }
        catch (Exception ex)
        {
            Debug.LogError($"[FixContinueButton] Erreur : {ex.Message}\n{ex.StackTrace}");
            EditorUtility.DisplayDialog("Erreur Fix Continue Button", ex.Message, "OK");
        }
    }

    private static void SetButtonY(string name, float y, List<string> corrections)
    {
        GameObject go = GameObject.Find(name);
        if (go != null)
        {
            RectTransform rt = go.GetComponent<RectTransform>();
            if (rt != null)
            {
                if (Mathf.Abs(rt.anchoredPosition.y - y) > 0.01f || Mathf.Abs(rt.anchoredPosition.x) > 0.01f)
                {
                    rt.anchoredPosition = new Vector2(0f, y);
                    EditorUtility.SetDirty(rt);
                    corrections.Add($"Position de {name} ajustee a (0, {y}).");
                }
            }
        }
    }

    /// <summary>
    /// Diagnostique l'etat de la sauvegarde et des Build Settings.
    /// </summary>
    [MenuItem("Tools/Diagnose Save")]
    public static void DiagnoseSave()
    {
        bool hasSave = SaveSystem.HasSave;
        string rawJson = PlayerPrefs.GetString("SaveData", "<AUCUNE CLE 'SaveData' DANS PLAYERPREFS>");

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("=== DIAGNOSTIC SAUVEGARDE & BUILD SETTINGS ===");
        sb.AppendLine($"SaveSystem.HasSave : {hasSave}");
        sb.AppendLine($"PlayerPrefs.HasKey('SaveData') : {PlayerPrefs.HasKey("SaveData")}");
        sb.AppendLine();
        sb.AppendLine("Contenu brut du JSON dans PlayerPrefs :");
        sb.AppendLine(rawJson);
        sb.AppendLine();
        sb.AppendLine("Scenes dans EditorBuildSettings :");

        for (int i = 0; i < EditorBuildSettings.scenes.Length; i++)
        {
            var s = EditorBuildSettings.scenes[i];
            sb.AppendLine($"[{i}] {s.path} (enabled={s.enabled})");
        }

        string result = sb.ToString();
        Debug.Log(result);
        EditorUtility.DisplayDialog("Diagnose Save", result, "OK");
    }

    /// <summary>
    /// Cree une sauvegarde de test complete dans PlayerPrefs pour tester le bouton CONTINUE.
    /// </summary>
    [MenuItem("Tools/Create Test Save")]
    public static void CreateTestSave()
    {
        EnsureBuildSettingsScenes();

        SaveData testData = new SaveData
        {
            sceneName = "Game",
            score = 100,
            playerX = 2f,
            playerY = 1f,
            playerScale = 1.3f,
            lives = 3,
            foodPositions = new List<Vector2>
            {
                new Vector2(-2f, 1f),
                new Vector2(0f, -1f),
                new Vector2(3f, 2f)
            }
        };

        SaveSystem.Save(testData);

        string json = PlayerPrefs.GetString("SaveData", string.Empty);
        Debug.Log($"[CreateTestSave] Sauvegarde de test ecrite avec succes !\n{json}");

        EditorUtility.DisplayDialog(
            "Create Test Save",
            "Sauvegarde de test creee avec succes dans PlayerPrefs !\n\n" +
            "- Scene : Game\n" +
            "- Score : 100\n" +
            "- Position joueur : (2.0, 1.0)\n" +
            "- Taille joueur : 1.3\n" +
            "- 3 nourritures placees en (-2,1), (0,-1), (3,2)\n\n" +
            "Lancez le Play Mode sur MainMenu : le bouton CONTINUE sera desormais cliquable !",
            "Super !"
        );
    }

    /// <summary>
    /// Efface la sauvegarde PlayerPrefs.
    /// </summary>
    [MenuItem("Tools/Clear Save")]
    public static void ClearSave()
    {
        SaveSystem.Delete();
        Debug.Log("[ClearSave] Sauvegarde PlayerPrefs effacee avec succes.");
        EditorUtility.DisplayDialog("Clear Save", "La sauvegarde PlayerPrefs a ete supprimee avec succes.", "OK");
    }
}
