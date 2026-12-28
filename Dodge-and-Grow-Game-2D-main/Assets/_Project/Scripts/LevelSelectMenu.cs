using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using TMPro;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

public class LevelSelectMenu : MonoBehaviour
{
    public string[] sceneNames = { "Game", "Level2", "Level3" };
    public string[] levelTitles = { "LEVEL 1", "LEVEL 2", "LEVEL 3" };
    public string[] levelSubtitles = { "Easy Start", "Maze Runner", "Boss Encounter" };
    public string menuSceneName = "MainMenu";
    public bool unlockAllLevels = true;

    private static readonly Color ColorBg = new Color(0.039f, 0.039f, 0.118f, 1f); // #0A0A1E
    private static readonly Color ColorCardBg = new Color(0.071f, 0.071f, 0.165f, 1f); // #12122A
    private static readonly Color ColorCyanNeon = new Color(0f, 0.898f, 1f, 1f); // #00E5FF
    private static readonly Color ColorMagentaNeon = new Color(1f, 0.169f, 0.839f, 1f); // #FF2BD6
    private static readonly Color ColorRedNeon = new Color(1f, 0.169f, 0.290f, 1f); // #FF2B4A
    private static readonly Color ColorLocked = new Color(0.35f, 0.35f, 0.45f, 1f);

    private void Start()
    {
        EnsureEventSystem();
        BuildUI();
    }

    public static void UnlockLevel(int level)
    {
        int currentUnlocked = PlayerPrefs.GetInt("UnlockedLevel", 1);
        if (level > currentUnlocked)
        {
            PlayerPrefs.SetInt("UnlockedLevel", level);
            PlayerPrefs.Save();
        }
    }

    private void EnsureEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() == null)
        {
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();

#if ENABLE_INPUT_SYSTEM
            esGo.AddComponent<InputSystemUIInputModule>();
#elif ENABLE_LEGACY_INPUT_MANAGER
            esGo.AddComponent<StandaloneInputModule>();
#else
            // Fallback générique si aucun symbole spécifique n'est défini
            esGo.AddComponent<StandaloneInputModule>();
#endif
        }
    }

    private void BuildUI()
    {
        // 1. Canvas & CanvasScaler & GraphicRaycaster
        GameObject canvasGo = new GameObject("LevelSelectCanvas");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        // 2. Fond sombre uni #0A0A1E
        GameObject bgGo = new GameObject("Background");
        bgGo.transform.SetParent(canvasGo.transform, false);
        Image bgImg = bgGo.AddComponent<Image>();
        bgImg.color = ColorBg;
        RectTransform bgRect = bgGo.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.sizeDelta = Vector2.zero;

        // 3. Titre "SELECT LEVEL" en TextMeshPro
        GameObject titleGo = new GameObject("TitleText");
        titleGo.transform.SetParent(canvasGo.transform, false);
        TextMeshProUGUI titleText = titleGo.AddComponent<TextMeshProUGUI>();
        titleText.text = "SELECT LEVEL";
        titleText.fontSize = 72f;
        titleText.alignment = TextAlignmentOptions.Center;
        titleText.color = ColorCyanNeon;
        titleText.fontStyle = FontStyles.Bold;

        RectTransform titleRect = titleGo.GetComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0.5f, 1f);
        titleRect.anchorMax = new Vector2(0.5f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.anchoredPosition = new Vector2(0f, -100f);
        titleRect.sizeDelta = new Vector2(1000f, 120f);

        // 4. Conteneur des 3 cartes de niveaux
        GameObject cardsContainer = new GameObject("CardsContainer");
        cardsContainer.transform.SetParent(canvasGo.transform, false);
        RectTransform containerRect = cardsContainer.AddComponent<RectTransform>();
        containerRect.anchorMin = new Vector2(0.5f, 0.5f);
        containerRect.anchorMax = new Vector2(0.5f, 0.5f);
        containerRect.pivot = new Vector2(0.5f, 0.5f);
        containerRect.anchoredPosition = new Vector2(0f, 20f);
        containerRect.sizeDelta = new Vector2(1400f, 450f);

        int unlockedLevel = PlayerPrefs.GetInt("UnlockedLevel", 1);
        Color[] neonColors = { ColorCyanNeon, ColorMagentaNeon, ColorRedNeon };

        float cardWidth = 380f;
        float cardHeight = 420f;
        float spacing = 60f;
        float totalWidth = (3 * cardWidth) + (2 * spacing);
        float startX = -totalWidth / 2f + cardWidth / 2f;

        for (int i = 0; i < 3; i++)
        {
            int levelIndex = i;
            int levelNumber = i + 1;
            bool isUnlocked = unlockAllLevels || (levelNumber <= unlockedLevel);

            string title = (levelTitles != null && i < levelTitles.Length) ? levelTitles[i] : $"LEVEL {levelNumber}";
            string subtitle = (levelSubtitles != null && i < levelSubtitles.Length) ? levelSubtitles[i] : "";
            string sceneToLoad = (sceneNames != null && i < sceneNames.Length) ? sceneNames[i] : "";
            Color neonColor = neonColors[i % neonColors.Length];

            CreateLevelCard(cardsContainer.transform, startX + i * (cardWidth + spacing), cardWidth, cardHeight,
                title, subtitle, sceneToLoad, neonColor, isUnlocked);
        }

        // 5. Bouton "BACK" en bas
        CreateBackButton(canvasGo.transform);
    }

    private void CreateLevelCard(Transform parent, float posX, float width, float height,
        string title, string subtitle, string sceneName, Color neonColor, bool isUnlocked)
    {
        // Bordure néon (cadre parent externe)
        GameObject borderGo = new GameObject($"Card_{title}_Border");
        borderGo.transform.SetParent(parent, false);
        Image borderImg = borderGo.AddComponent<Image>();
        borderImg.color = isUnlocked ? neonColor : ColorLocked;

        RectTransform borderRect = borderGo.GetComponent<RectTransform>();
        borderRect.anchorMin = new Vector2(0.5f, 0.5f);
        borderRect.anchorMax = new Vector2(0.5f, 0.5f);
        borderRect.pivot = new Vector2(0.5f, 0.5f);
        borderRect.anchoredPosition = new Vector2(posX, 0f);
        borderRect.sizeDelta = new Vector2(width, height);

        // Intérieur du bouton (un peu plus petit pour laisser paraître la bordure néon de 4px)
        GameObject btnGo = new GameObject("Button");
        btnGo.transform.SetParent(borderGo.transform, false);
        Image btnImg = btnGo.AddComponent<Image>();
        btnImg.color = isUnlocked ? ColorCardBg : new Color(0.08f, 0.08f, 0.12f, 1f);

        RectTransform btnRect = btnGo.GetComponent<RectTransform>();
        btnRect.anchorMin = Vector2.zero;
        btnRect.anchorMax = Vector2.one;
        btnRect.offsetMin = new Vector2(4f, 4f);
        btnRect.offsetMax = new Vector2(-4f, -4f);

        Button btn = btnGo.AddComponent<Button>();
        btn.interactable = isUnlocked;

        ColorBlock colors = btn.colors;
        colors.normalColor = isUnlocked ? ColorCardBg : new Color(0.08f, 0.08f, 0.12f, 1f);
        colors.highlightedColor = Color.Lerp(ColorCardBg, neonColor, 0.28f);
        colors.pressedColor = Color.Lerp(ColorCardBg, neonColor, 0.5f);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color(0.06f, 0.06f, 0.09f, 0.8f);
        colors.colorMultiplier = 1f;
        btn.colors = colors;

        // Texte Titre
        GameObject titleGo = new GameObject("Title");
        titleGo.transform.SetParent(btnGo.transform, false);
        TextMeshProUGUI titleText = titleGo.AddComponent<TextMeshProUGUI>();
        titleText.text = title;
        titleText.fontSize = 38f;
        titleText.fontStyle = FontStyles.Bold;
        titleText.alignment = TextAlignmentOptions.Center;
        titleText.color = isUnlocked ? neonColor : ColorLocked;

        RectTransform titleRect = titleGo.GetComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0f, 0.5f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.offsetMin = new Vector2(10f, 0f);
        titleRect.offsetMax = new Vector2(-10f, -40f);

        // Texte Sous-titre
        GameObject subGo = new GameObject("Subtitle");
        subGo.transform.SetParent(btnGo.transform, false);
        TextMeshProUGUI subText = subGo.AddComponent<TextMeshProUGUI>();
        subText.text = isUnlocked ? subtitle : "LOCKED";
        subText.fontSize = 24f;
        subText.alignment = TextAlignmentOptions.Center;
        subText.color = isUnlocked ? new Color(0.85f, 0.85f, 0.95f, 1f) : ColorLocked;

        RectTransform subRect = subGo.GetComponent<RectTransform>();
        subRect.anchorMin = new Vector2(0f, 0f);
        subRect.anchorMax = new Vector2(1f, 0.5f);
        subRect.offsetMin = new Vector2(10f, 40f);
        subRect.offsetMax = new Vector2(-10f, 0f);

        if (isUnlocked)
        {
            btn.onClick.AddListener(() => OnLevelSelected(sceneName));
        }
    }

    private void CreateBackButton(Transform parent)
    {
        // Bordure néon du bouton Back
        GameObject borderGo = new GameObject("BackButton_Border");
        borderGo.transform.SetParent(parent, false);
        Image borderImg = borderGo.AddComponent<Image>();
        borderImg.color = ColorCyanNeon;

        RectTransform borderRect = borderGo.GetComponent<RectTransform>();
        borderRect.anchorMin = new Vector2(0.5f, 0f);
        borderRect.anchorMax = new Vector2(0.5f, 0f);
        borderRect.pivot = new Vector2(0.5f, 0f);
        borderRect.anchoredPosition = new Vector2(0f, 70f);
        borderRect.sizeDelta = new Vector2(260f, 70f);

        // Bouton Back intérieur
        GameObject btnGo = new GameObject("BackButton");
        btnGo.transform.SetParent(borderGo.transform, false);
        Image btnImg = btnGo.AddComponent<Image>();
        btnImg.color = ColorCardBg;

        RectTransform btnRect = btnGo.GetComponent<RectTransform>();
        btnRect.anchorMin = Vector2.zero;
        btnRect.anchorMax = Vector2.one;
        btnRect.offsetMin = new Vector2(3f, 3f);
        btnRect.offsetMax = new Vector2(-3f, -3f);

        Button btn = btnGo.AddComponent<Button>();
        ColorBlock colors = btn.colors;
        colors.normalColor = ColorCardBg;
        colors.highlightedColor = Color.Lerp(ColorCardBg, ColorCyanNeon, 0.3f);
        colors.pressedColor = Color.Lerp(ColorCardBg, ColorCyanNeon, 0.6f);
        colors.selectedColor = colors.highlightedColor;
        btn.colors = colors;

        GameObject textGo = new GameObject("Text");
        textGo.transform.SetParent(btnGo.transform, false);
        TextMeshProUGUI txt = textGo.AddComponent<TextMeshProUGUI>();
        txt.text = "BACK";
        txt.fontSize = 32f;
        txt.fontStyle = FontStyles.Bold;
        txt.alignment = TextAlignmentOptions.Center;
        txt.color = ColorCyanNeon;

        RectTransform textRect = textGo.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        btn.onClick.AddListener(OnBackClicked);
    }

    private void OnLevelSelected(string sceneName)
    {
        AudioManager.Play(AudioManager.SoundId.Click);

        if (string.IsNullOrEmpty(sceneName))
        {
            Debug.LogError("[LevelSelectMenu] Nom de scène invalide ou vide.");
            return;
        }

        if (Application.CanStreamedLevelBeLoaded(sceneName))
        {
            SceneManager.LoadScene(sceneName);
        }
        else
        {
            Debug.LogError($"[LevelSelectMenu] La scène '{sceneName}' ne peut pas être chargée car elle n'est pas ajoutée aux Build Settings / Build Profiles.");
        }
    }

    private void OnBackClicked()
    {
        AudioManager.Play(AudioManager.SoundId.Click);

        if (string.IsNullOrEmpty(menuSceneName))
        {
            Debug.LogError("[LevelSelectMenu] menuSceneName n'est pas défini.");
            return;
        }

        if (Application.CanStreamedLevelBeLoaded(menuSceneName))
        {
            SceneManager.LoadScene(menuSceneName);
        }
        else
        {
            Debug.LogError($"[LevelSelectMenu] La scène de menu '{menuSceneName}' ne peut pas être chargée car elle n'est pas ajoutée aux Build Settings / Build Profiles.");
        }
    }
}
