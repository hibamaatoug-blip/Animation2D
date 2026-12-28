using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Outil d'éditeur pour configurer le bouton CONTINUE dans la scène MainMenu
/// et réinitialiser la sauvegarde PlayerPrefs.
/// </summary>
public static class SetupContinueButton
{
    private const string MainMenuScenePath = "Assets/_Project/Scenes/MainMenu.unity";

    [MenuItem("Tools/Setup Continue Button")]
    public static void SetupButton()
    {
        // 1. Sauvegarde des scènes ouvertes si l'utilisateur le souhaite, puis ouverture de MainMenu
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        var scene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
        {
            EditorUtility.DisplayDialog("Erreur", $"Impossible d'ouvrir la scène : {MainMenuScenePath}", "OK");
            return;
        }

        // 2. Recherche du composant MainMenu
        MainMenu menu = Object.FindFirstObjectByType<MainMenu>();
        if (menu == null)
        {
            EditorUtility.DisplayDialog("Erreur", "Aucun composant MainMenu trouvé dans la scène.", "OK");
            return;
        }

        // 3. Recherche de StartButton
        GameObject startButton = GameObject.Find("StartButton");
        if (startButton == null)
        {
            EditorUtility.DisplayDialog("Erreur", "Le GameObject 'StartButton' est introuvable dans la scène.", "OK");
            return;
        }

        // 4. Vérification si ContinueButton existe déjà
        GameObject existingContinue = GameObject.Find("ContinueButton");
        if (existingContinue != null)
        {
            EditorUtility.DisplayDialog("Information", "Le bouton 'ContinueButton' existe déjà dans la scène (déjà fait).", "OK");
            return;
        }

        // 5. Duplication de StartButton
        GameObject continueButtonObj = Object.Instantiate(startButton, startButton.transform.parent);
        continueButtonObj.name = "ContinueButton";
        Undo.RegisterCreatedObjectUndo(continueButtonObj, "Setup Continue Button");

        // 6. Nettoyage des listeners persistants existants et ajout de OnContinueClicked
        Button buttonComponent = continueButtonObj.GetComponent<Button>();
        if (buttonComponent != null)
        {
            int listenerCount = buttonComponent.onClick.GetPersistentEventCount();
            for (int i = listenerCount - 1; i >= 0; i--)
            {
                UnityEventTools.RemovePersistentListener(buttonComponent.onClick, i);
            }

            UnityEventTools.AddPersistentListener(buttonComponent.onClick, menu.OnContinueClicked);
            EditorUtility.SetDirty(buttonComponent);
        }

        // 7. Modification du texte en "CONTINUE"
        TMP_Text tmpText = continueButtonObj.GetComponentInChildren<TMP_Text>(true);
        if (tmpText != null)
        {
            Undo.RecordObject(tmpText, "Rename Continue Text");
            tmpText.text = "CONTINUE";
            EditorUtility.SetDirty(tmpText);
        }

        // 8. Modification de la couleur du composant Image en #0B2E4A opaque
        Image imageComponent = continueButtonObj.GetComponent<Image>();
        if (imageComponent != null)
        {
            Undo.RecordObject(imageComponent, "Change Continue Image Color");
            if (ColorUtility.TryParseHtmlString("#0B2E4A", out Color newColor))
            {
                newColor.a = 1f;
                imageComponent.color = newColor;
            }
            EditorUtility.SetDirty(imageComponent);
        }

        // 9. Repositionnement vertical des boutons dans le menu
        // ContinueButton 165, StartButton 55, OptionsButton -55, ExitButton -165
        SetButtonPosY("ContinueButton", 165f);
        SetButtonPosY("StartButton", 55f);
        SetButtonPosY("OptionsButton", -55f);
        SetButtonPosY("ExitButton", -165f);

        // 10. Assignation du champ privé continueButton sur MainMenu via SerializedObject
        SerializedObject serializedMenu = new SerializedObject(menu);
        SerializedProperty continueProp = serializedMenu.FindProperty("continueButton");
        if (continueProp != null)
        {
            continueProp.objectReferenceValue = buttonComponent;
            serializedMenu.ApplyModifiedProperties();
            EditorUtility.SetDirty(menu);
        }

        // 11. Sauvegarde de la scène
        EditorUtility.SetDirty(continueButtonObj);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveOpenScenes();

        // 12. Message de succès
        EditorUtility.DisplayDialog("Succès", "Bouton CONTINUE ajouté et configuré avec succès !", "OK");
    }

    [MenuItem("Tools/Clear Save (PlayerPrefs)")]
    public static void ClearSave()
    {
        SaveSystem.Delete();
        Debug.Log("SaveSystem : Sauvegarde PlayerPrefs effacée avec succès.");
        EditorUtility.DisplayDialog("Sauvegarde", "La sauvegarde PlayerPrefs a été réinitialisée.", "OK");
    }

    private static void SetButtonPosY(string objectName, float targetY)
    {
        GameObject go = GameObject.Find(objectName);
        if (go == null) return;

        RectTransform rt = go.GetComponent<RectTransform>();
        if (rt == null) return;

        Undo.RecordObject(rt, "Move " + objectName);
        Vector2 pos = rt.anchoredPosition;
        pos.x = 0f;
        pos.y = targetY;
        rt.anchoredPosition = pos;
        EditorUtility.SetDirty(rt);
    }
}
