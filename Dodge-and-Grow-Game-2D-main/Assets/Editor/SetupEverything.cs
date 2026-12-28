using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Outil d'editeur pour configurer automatiquement les scenes Game et MainMenu
/// avec le systeme de sauvegarde, le bouton Continue, le score UI et le spawner de nourriture.
/// </summary>
public static class SetupEverything
{
    private const string MenuPathGame = "Assets/_Project/Scenes/Game.unity";
    private const string MenuPathMainMenu = "Assets/_Project/Scenes/MainMenu.unity";

    /// <summary>
    /// Recherche le chemin reel d'une scene en testant les dossiers usuels.
    /// </summary>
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

    /// <summary>
    /// Recherche ou cree le dossier Prefabs du projet.
    /// </summary>
    private static string GetPrefabsFolder()
    {
        string[] candidates = new string[]
        {
            "Assets/_Project/Prefabs",
            "Assets/_Projet/Prefabs",
            "Assets/Prefabs"
        };

        foreach (string dir in candidates)
        {
            if (Directory.Exists(dir)) return dir;
        }

        Directory.CreateDirectory(candidates[0]);
        AssetDatabase.Refresh();
        return candidates[0];
    }

    [MenuItem("Tools/Setup Everything")]
    public static void RunSetupEverything()
    {
        try
        {
            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            Debug.Log("[SetupEverything] ========================================");
            Debug.Log("[SetupEverything] Debut de la configuration globale...");

            // A. Configuration de la scene Game
            SetupGameScene();

            // B. Configuration de la scene MainMenu
            SetupMainMenuScene();

            // C. Configuration des Build Settings
            SetupBuildSettings();

            // D. Rouvrir la scene MainMenu a la fin
            string mainMenuPath = GetScenePath("MainMenu");
            EditorSceneManager.OpenScene(mainMenuPath, OpenSceneMode.Single);
            Debug.Log($"[SetupEverything] Scene MainMenu rouverte : {mainMenuPath}");

            Debug.Log("[SetupEverything] Configuration terminee avec succes !");
            Debug.Log("[SetupEverything] ========================================");

            EditorUtility.DisplayDialog(
                "Setup Everything",
                "Configuration terminee avec succes !\n\n" +
                "- Scene Game : Player tague, PlayerGrowth, Food.prefab, GameManager, Canvas UI (ScoreText), FoodSpawner et GameSaver configures.\n" +
                "- Scene MainMenu : Bouton CONTINUE verifie/cree avec listener, positions et dimensions ajustees.\n" +
                "- Build Settings : MainMenu (index 0) et Game (index 1) ajoutes.",
                "Super !"
            );
        }
        catch (Exception ex)
        {
            Debug.LogError($"[SetupEverything] Erreur bloquante : {ex.Message}\n{ex.StackTrace}");
            EditorUtility.DisplayDialog("Erreur Setup Everything", "Une erreur est survenue :\n" + ex.Message, "OK");
        }
    }

    /// <summary>
    /// A. Configure tous les elements requis dans la scene Game.
    /// </summary>
    private static void SetupGameScene()
    {
        string gamePath = GetScenePath("Game");
        if (!File.Exists(gamePath))
        {
            throw new FileNotFoundException($"Scene Game introuvable a l'emplacement : {gamePath}");
        }

        Debug.Log($"[SetupEverything] 1. Chargement de la scene Game : {gamePath}");
        var scene = EditorSceneManager.OpenScene(gamePath, OpenSceneMode.Single);

        // A.1. Trouver le GameObject "Player"
        GameObject playerGo = GameObject.Find("Player");
        if (playerGo == null)
        {
            throw new Exception("L'objet 'Player' est introuvable dans la scene Game. Impossible de continuer.");
        }

        playerGo.tag = "Player";
        EditorUtility.SetDirty(playerGo);
        Debug.Log("[SetupEverything] - Tag 'Player' assigne au GameObject Player.");

        PlayerGrowth growthComp = playerGo.GetComponent<PlayerGrowth>();
        if (growthComp == null)
        {
            growthComp = Undo.AddComponent<PlayerGrowth>(playerGo);
            Debug.Log("[SetupEverything] - Composant PlayerGrowth ajoute au Player.");
        }

        // A.2. Prefab de nourriture : Assets/_Project/Prefabs/Food.prefab
        string prefabsDir = GetPrefabsFolder();
        string foodPrefabPath = $"{prefabsDir}/Food.prefab";
        GameObject foodPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(foodPrefabPath);

        if (foodPrefab == null)
        {
            GameObject foodTemp = new GameObject("Food");

            // SpriteRenderer avec sprite du Player et couleur #7CFF4F
            SpriteRenderer foodSr = foodTemp.AddComponent<SpriteRenderer>();
            SpriteRenderer playerSr = playerGo.GetComponent<SpriteRenderer>();
            if (playerSr != null)
            {
                foodSr.sprite = playerSr.sprite;
            }

            if (ColorUtility.TryParseHtmlString("#7CFF4F", out Color colFood))
            {
                foodSr.color = colFood;
            }
            else
            {
                foodSr.color = new Color(0.486f, 1f, 0.31f, 1f);
            }

            foodTemp.transform.localScale = new Vector3(0.3f, 0.3f, 1f);

            CircleCollider2D circleCol = foodTemp.AddComponent<CircleCollider2D>();
            circleCol.isTrigger = true;

            foodTemp.AddComponent<Food>();

            foodPrefab = PrefabUtility.SaveAsPrefabAsset(foodTemp, foodPrefabPath);
            UnityEngine.Object.DestroyImmediate(foodTemp);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[SetupEverything] - Prefab Food cree a : {foodPrefabPath}");
        }
        else
        {
            Debug.Log($"[SetupEverything] - Prefab Food existant trouve a : {foodPrefabPath}");
        }

        // A.3. GameManager
        GameObject gmGo = GameObject.Find("GameManager");
        GameManager gmComp;
        if (gmGo == null)
        {
            gmGo = new GameObject("GameManager");
            gmComp = gmGo.AddComponent<GameManager>();
            Undo.RegisterCreatedObjectUndo(gmGo, "Create GameManager");
            Debug.Log("[SetupEverything] - GameObject GameManager cree.");
        }
        else
        {
            gmComp = gmGo.GetComponent<GameManager>();
            if (gmComp == null) gmComp = gmGo.AddComponent<GameManager>();
        }

        // A.4. Canvas UI et ScoreText
        GameObject canvasGo = GameObject.Find("Canvas");
        if (canvasGo == null)
        {
            canvasGo = new GameObject("Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            canvasGo.AddComponent<GraphicRaycaster>();
            Undo.RegisterCreatedObjectUndo(canvasGo, "Create Canvas");
            Debug.Log("[SetupEverything] - Canvas UI cree.");
        }

        Transform scoreTextTrans = canvasGo.transform.Find("ScoreText");
        TextMeshProUGUI scoreTmp;
        if (scoreTextTrans == null)
        {
            GameObject scoreGo = new GameObject("ScoreText");
            scoreGo.transform.SetParent(canvasGo.transform, false);

            RectTransform rect = scoreGo.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(250f, -60f);
            rect.sizeDelta = new Vector2(400f, 80f);

            scoreTmp = scoreGo.AddComponent<TextMeshProUGUI>();
            scoreTmp.fontSize = 48f;
            scoreTmp.text = "SCORE  0";
            scoreTmp.alignment = TextAlignmentOptions.Left;

            TMP_FontAsset[] availableFonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
            if (availableFonts != null && availableFonts.Length > 0)
            {
                scoreTmp.font = availableFonts[0];
            }

            Undo.RegisterCreatedObjectUndo(scoreGo, "Create ScoreText");
            Debug.Log("[SetupEverything] - ScoreText TMP cree.");
        }
        else
        {
            scoreTmp = scoreTextTrans.GetComponent<TextMeshProUGUI>();
        }

        // EventSystem si manquant
        EventSystem es = UnityEngine.Object.FindFirstObjectByType<EventSystem>();
        if (es == null)
        {
            GameObject esGo = new GameObject("EventSystem");
            es = esGo.AddComponent<EventSystem>();

            Type inputModuleType = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (inputModuleType != null)
            {
                esGo.AddComponent(inputModuleType);
            }
            else
            {
                esGo.AddComponent<StandaloneInputModule>();
            }

            Undo.RegisterCreatedObjectUndo(esGo, "Create EventSystem");
            Debug.Log("[SetupEverything] - EventSystem cree.");
        }

        // Assigner ScoreText au GameManager via SerializedObject
        if (gmComp != null && scoreTmp != null)
        {
            SerializedObject soGm = new SerializedObject(gmComp);
            SerializedProperty propScoreText = soGm.FindProperty("scoreText");
            if (propScoreText != null)
            {
                propScoreText.objectReferenceValue = scoreTmp;
                soGm.ApplyModifiedProperties();
                Debug.Log("[SetupEverything] - ScoreText relie au champ scoreText de GameManager.");
            }
        }

        // A.5. FoodSpawner
        GameObject spawnerGo = GameObject.Find("FoodSpawner");
        FoodSpawner spawnerComp;
        if (spawnerGo == null)
        {
            spawnerGo = new GameObject("FoodSpawner");
            spawnerComp = spawnerGo.AddComponent<FoodSpawner>();
            Undo.RegisterCreatedObjectUndo(spawnerGo, "Create FoodSpawner");
            Debug.Log("[SetupEverything] - GameObject FoodSpawner cree.");
        }
        else
        {
            spawnerComp = spawnerGo.GetComponent<FoodSpawner>();
            if (spawnerComp == null) spawnerComp = spawnerGo.AddComponent<FoodSpawner>();
        }

        if (spawnerComp != null && foodPrefab != null)
        {
            SerializedObject soSpawner = new SerializedObject(spawnerComp);
            SerializedProperty propPrefab = soSpawner.FindProperty("foodPrefab");
            if (propPrefab != null)
            {
                propPrefab.objectReferenceValue = foodPrefab;
                soSpawner.ApplyModifiedProperties();
                Debug.Log("[SetupEverything] - foodPrefab assigne a FoodSpawner.");
            }
        }

        // A.6. GameSaver
        GameObject saverGo = GameObject.Find("GameSaver");
        GameSaver saverComp;
        if (saverGo == null)
        {
            saverGo = new GameObject("GameSaver");
            saverComp = saverGo.AddComponent<GameSaver>();
            Undo.RegisterCreatedObjectUndo(saverGo, "Create GameSaver");
            Debug.Log("[SetupEverything] - GameObject GameSaver cree.");
        }
        else
        {
            saverComp = saverGo.GetComponent<GameSaver>();
            if (saverComp == null) saverComp = saverGo.AddComponent<GameSaver>();
        }

        if (saverComp != null)
        {
            SerializedObject soSaver = new SerializedObject(saverComp);
            SerializedProperty propPlayer = soSaver.FindProperty("player");
            if (propPlayer != null) propPlayer.objectReferenceValue = playerGo.transform;

            SerializedProperty propSpawner = soSaver.FindProperty("foodSpawner");
            if (propSpawner != null) propSpawner.objectReferenceValue = spawnerComp;

            soSaver.ApplyModifiedProperties();
            Debug.Log("[SetupEverything] - player et foodSpawner assignes a GameSaver.");
        }

        // A.7. Sauvegarder la scene Game
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[SetupEverything] Scene Game sauvegardee avec succes.");
    }

    /// <summary>
    /// B. Configure les boutons et scripts du menu principal.
    /// </summary>
    private static void SetupMainMenuScene()
    {
        string menuPath = GetScenePath("MainMenu");
        if (!File.Exists(menuPath))
        {
            throw new FileNotFoundException($"Scene MainMenu introuvable a l'emplacement : {menuPath}");
        }

        Debug.Log($"[SetupEverything] 2. Chargement de la scene MainMenu : {menuPath}");
        var scene = EditorSceneManager.OpenScene(menuPath, OpenSceneMode.Single);

        // B.1. Trouver StartButton
        GameObject startButtonGo = GameObject.Find("StartButton");
        if (startButtonGo == null)
        {
            throw new Exception("L'objet 'StartButton' est introuvable dans la scene MainMenu. Impossible de continuer.");
        }

        MainMenu menu = UnityEngine.Object.FindFirstObjectByType<MainMenu>();
        if (menu == null)
        {
            throw new Exception("Le script MainMenu est introuvable dans la scene MainMenu.");
        }

        // B.2. Creer ContinueButton si absent
        GameObject continueButtonGo = GameObject.Find("ContinueButton");
        if (continueButtonGo == null)
        {
            continueButtonGo = UnityEngine.Object.Instantiate(startButtonGo, startButtonGo.transform.parent);
            continueButtonGo.name = "ContinueButton";
            Undo.RegisterCreatedObjectUndo(continueButtonGo, "Create ContinueButton");
            Debug.Log("[SetupEverything] - ContinueButton instancie depuis StartButton.");
        }

        // Texte TMP enfant = "CONTINUE"
        TextMeshProUGUI textTmp = continueButtonGo.GetComponentInChildren<TextMeshProUGUI>();
        if (textTmp != null)
        {
            textTmp.text = "CONTINUE";
            EditorUtility.SetDirty(textTmp);
        }

        // Couleur Image = #0B2E4A opaque
        Image img = continueButtonGo.GetComponent<Image>();
        if (img != null)
        {
            if (ColorUtility.TryParseHtmlString("#0B2E4A", out Color colorContinue))
            {
                img.color = colorContinue;
            }
            else
            {
                img.color = new Color(0.043137f, 0.180392f, 0.290196f, 1f);
            }
            EditorUtility.SetDirty(img);
        }

        // B.3. Listeners persistants sur onClick
        Button continueBtn = continueButtonGo.GetComponent<Button>();
        if (continueBtn != null)
        {
            int count = continueBtn.onClick.GetPersistentEventCount();
            for (int i = count - 1; i >= 0; i--)
            {
                UnityEventTools.RemovePersistentListener(continueBtn.onClick, i);
            }
            UnityEventTools.AddPersistentListener(continueBtn.onClick, menu.OnContinueClicked);
            EditorUtility.SetDirty(continueBtn);
            Debug.Log("[SetupEverything] - Listener OnContinueClicked assigne a ContinueButton.");
        }

        // B.4. Positions verticales anchoredPosition.y (x = 0)
        SetButtonYPosition("ContinueButton", 165f);
        SetButtonYPosition("StartButton", 55f);
        SetButtonYPosition("OptionsButton", -55f);
        SetButtonYPosition("ExitButton", -165f);

        // Ajustement hauteur du Panel a au moins 560
        GameObject panelGo = GameObject.Find("Panel");
        if (panelGo != null)
        {
            RectTransform panelRect = panelGo.GetComponent<RectTransform>();
            if (panelRect != null && panelRect.sizeDelta.y < 560f)
            {
                panelRect.sizeDelta = new Vector2(panelRect.sizeDelta.x, 560f);
                EditorUtility.SetDirty(panelRect);
                Debug.Log("[SetupEverything] - Hauteur du Panel augmentee a 560.");
            }
        }

        // B.5. Assigner champ continueButton de MainMenu
        if (continueBtn != null)
        {
            SerializedObject soMenu = new SerializedObject(menu);
            SerializedProperty propContinue = soMenu.FindProperty("continueButton");
            if (propContinue != null)
            {
                propContinue.objectReferenceValue = continueBtn;
                soMenu.ApplyModifiedProperties();
                Debug.Log("[SetupEverything] - continueButton assigne au composant MainMenu.");
            }
        }

        // B.6. Sauvegarder la scene MainMenu
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[SetupEverything] Scene MainMenu sauvegardee avec succes.");
    }

    private static void SetButtonYPosition(string buttonName, float posY)
    {
        GameObject btnGo = GameObject.Find(buttonName);
        if (btnGo != null)
        {
            RectTransform rt = btnGo.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchoredPosition = new Vector2(0f, posY);
                EditorUtility.SetDirty(rt);
            }
        }
    }

    /// <summary>
    /// C. Ajoute MainMenu (0) et Game (1) aux Build Settings si absents.
    /// </summary>
    private static void SetupBuildSettings()
    {
        string mainMenuPath = GetScenePath("MainMenu");
        string gamePath = GetScenePath("Game");

        List<EditorBuildSettingsScene> list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);

        // Nettoyer les doublons de MainMenu et Game existants pour garantir l'ordre
        list.RemoveAll(s => s.path.EndsWith("MainMenu.unity", StringComparison.OrdinalIgnoreCase) ||
                            s.path.EndsWith("Game.unity", StringComparison.OrdinalIgnoreCase));

        list.Insert(0, new EditorBuildSettingsScene(mainMenuPath, true));
        list.Insert(1, new EditorBuildSettingsScene(gamePath, true));

        EditorBuildSettings.scenes = list.ToArray();
        Debug.Log($"[SetupEverything] 3. Build Settings mis a jour : [0] = {mainMenuPath}, [1] = {gamePath}");
    }

    /// <summary>
    /// Outil pour effacer la sauvegarde PlayerPrefs lors des tests.
    /// </summary>
    [MenuItem("Tools/Clear Save")]
    public static void ClearSaveMenuItem()
    {
        SaveSystem.Delete();
        Debug.Log("[SaveSystem] Sauvegarde PlayerPrefs effacee avec succes.");
        EditorUtility.DisplayDialog("Clear Save", "La sauvegarde PlayerPrefs a ete supprimee avec succes.", "OK");
    }
}
