// Assets/_Project/Scripts/GameOverScreen.cs
// Écran Game Over pixel-art néon pour "Dodge and Grow" (Unity 6 / 6000.x).
// Construit entièrement par code : Canvas, overlay sombre, titre néon, score et boutons.
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using TMPro;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

public class GameOverScreen : MonoBehaviour
{
    [Header("Configuration")]
    [Tooltip("Nom de la scène du menu principal")]
    public string menuSceneName = "MainMenu";

    [Tooltip("Délai en secondes réelles avant l'affichage de l'écran après la mort")]
    public float showDelay = 1f;

    // Palette de couleurs néon
    private static readonly Color ColorDarkOverlay  = new Color(0f, 0f, 0f, 0.75f);           // 75% noir
    private static readonly Color ColorCardBg       = new Color(0.071f, 0.071f, 0.165f, 1f);  // #12122A sombre
    private static readonly Color ColorMagentaNeon  = new Color(1f, 0.169f, 0.839f, 1f);     // #FF2BD6 rose néon
    private static readonly Color ColorCyanNeon     = new Color(0f, 0.898f, 1f, 1f);          // #00E5FF cyan néon
    private static readonly Color ColorRedNeon      = new Color(1f, 0.169f, 0.290f, 1f);     // #FF2B4A rouge néon

    private PlayerHealth _playerHealth;
    private bool _isGameOver = false;

    private void Start()
    {
        _playerHealth = FindAnyObjectByType<PlayerHealth>();
        if (_playerHealth == null)
        {
            Debug.LogWarning("[GameOverScreen] PlayerHealth est introuvable dans la scène !");
            return;
        }

        _playerHealth.OnDied += OnPlayerDied;

        // Sécurité : si le joueur était déjà mort au démarrage
        if (_playerHealth.IsDead)
        {
            OnPlayerDied();
        }
    }

    private void OnDestroy()
    {
        // Toujours se désabonner pour éviter les fuites de mémoire
        if (_playerHealth != null)
        {
            _playerHealth.OnDied -= OnPlayerDied;
        }

        // RÈGLE IMPORTANTE : Toujours rétablir le timeScale pour ne jamais figer une autre scène
        Time.timeScale = 1f;
    }

    // ------------------------------------------------------------------
    //  Événement de mort
    // ------------------------------------------------------------------
    private void OnPlayerDied()
    {
        // Protection contre un double déclenchement
        if (_isGameOver) return;
        _isGameOver = true;

        StartCoroutine(ShowGameOverRoutine());
    }

    private IEnumerator ShowGameOverRoutine()
    {
        // Attente en temps réel (ne dépend pas du timeScale)
        yield return new WaitForSecondsRealtime(showDelay);

        BuildUI();

        AudioManager.Play(AudioManager.SoundId.GameOver);
        AudioManager.DuckMusic();

        // Fige le jeu (mouvements du joueur, des ennemis, spawns)
        Time.timeScale = 0f;
    }

    // ------------------------------------------------------------------
    //  Construction de l'interface par code
    // ------------------------------------------------------------------
    private void BuildUI()
    {
        EnsureEventSystem();

        // 1. Canvas (Screen Space - Overlay, Sorting Order 100 au-dessus du HUD)
        GameObject canvasGo = new GameObject("GameOverCanvas");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        // 2. Voile plein écran noir à 75% d'opacité
        GameObject overlayGo = new GameObject("DarkOverlay");
        overlayGo.transform.SetParent(canvasGo.transform, false);
        Image overlayImg = overlayGo.AddComponent<Image>();
        overlayImg.color = ColorDarkOverlay;
        overlayImg.raycastTarget = true; // Bloque les clics vers le jeu

        RectTransform overlayRect = overlayGo.GetComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.sizeDelta = Vector2.zero;

        // 3. Titre "GAME OVER" (rose néon #FF2BD6, grand, centré en haut avec effet d'ombre/lueur)
        CreateTitle(canvasGo.transform);

        // 4. Ligne SCORE : X (si GameManager.Instance existe)
        if (GameManager.Instance != null)
        {
            CreateScoreText(canvasGo.transform, GameManager.Instance.Score);
        }

        // 5. Boutons centrés "PLAY AGAIN" (cyan) et "EXIT" (rouge)
        Button playAgainBtn = CreateNeonButton(canvasGo.transform, "PLAY AGAIN", ColorCyanNeon, new Vector2(0f, -50f), OnPlayAgainClicked);
        Button exitBtn      = CreateNeonButton(canvasGo.transform, "EXIT", ColorRedNeon, new Vector2(0f, -170f), OnExitClicked);

        // 6. Navigation au clavier (Flèches Haut/Bas, Tab, Entrée)
        SetupNavigation(playAgainBtn, exitBtn);

        // Sélection par défaut de "PLAY AGAIN"
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(playAgainBtn.gameObject);
        }
    }

    // ------------------------------------------------------------------
    //  Création du titre avec effet de lueur
    // ------------------------------------------------------------------
    private void CreateTitle(Transform parent)
    {
        // Ombre / halo de lueur légèrement décalé et transparent
        GameObject glowGo = new GameObject("GameOver_Glow");
        glowGo.transform.SetParent(parent, false);
        TextMeshProUGUI glowText = glowGo.AddComponent<TextMeshProUGUI>();
        glowText.text = "GAME OVER";
        glowText.fontSize = 108f;
        glowText.fontStyle = FontStyles.Bold;
        glowText.alignment = TextAlignmentOptions.Center;
        glowText.color = new Color(ColorMagentaNeon.r, ColorMagentaNeon.g, ColorMagentaNeon.b, 0.4f);
        glowText.raycastTarget = false;

        RectTransform glowRect = glowGo.GetComponent<RectTransform>();
        glowRect.anchorMin = new Vector2(0.5f, 0.5f);
        glowRect.anchorMax = new Vector2(0.5f, 0.5f);
        glowRect.pivot = new Vector2(0.5f, 0.5f);
        glowRect.anchoredPosition = new Vector2(3f, 227f);
        glowRect.sizeDelta = new Vector2(1200f, 150f);

        // Texte principal "GAME OVER"
        GameObject titleGo = new GameObject("GameOver_Title");
        titleGo.transform.SetParent(parent, false);
        TextMeshProUGUI titleText = titleGo.AddComponent<TextMeshProUGUI>();
        titleText.text = "GAME OVER";
        titleText.fontSize = 108f;
        titleText.fontStyle = FontStyles.Bold;
        titleText.alignment = TextAlignmentOptions.Center;
        titleText.color = ColorMagentaNeon;
        titleText.raycastTarget = false;

        RectTransform titleRect = titleGo.GetComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0.5f, 0.5f);
        titleRect.anchorMax = new Vector2(0.5f, 0.5f);
        titleRect.pivot = new Vector2(0.5f, 0.5f);
        titleRect.anchoredPosition = new Vector2(0f, 230f);
        titleRect.sizeDelta = new Vector2(1200f, 150f);
    }

    // ------------------------------------------------------------------
    //  Affichage du score
    // ------------------------------------------------------------------
    private void CreateScoreText(Transform parent, int score)
    {
        GameObject scoreGo = new GameObject("ScoreText");
        scoreGo.transform.SetParent(parent, false);
        TextMeshProUGUI scoreText = scoreGo.AddComponent<TextMeshProUGUI>();
        scoreText.text = $"SCORE : {score}";
        scoreText.fontSize = 44f;
        scoreText.fontStyle = FontStyles.Bold;
        scoreText.alignment = TextAlignmentOptions.Center;
        scoreText.color = Color.white;
        scoreText.raycastTarget = false;

        RectTransform scoreRect = scoreGo.GetComponent<RectTransform>();
        scoreRect.anchorMin = new Vector2(0.5f, 0.5f);
        scoreRect.anchorMax = new Vector2(0.5f, 0.5f);
        scoreRect.pivot = new Vector2(0.5f, 0.5f);
        scoreRect.anchoredPosition = new Vector2(0f, 110f);
        scoreRect.sizeDelta = new Vector2(800f, 70f);
    }

    // ------------------------------------------------------------------
    //  Bouton néon avec bordure et gestion du survol
    // ------------------------------------------------------------------
    private Button CreateNeonButton(Transform parent, string label, Color neonColor, Vector2 position, UnityEngine.Events.UnityAction onClick)
    {
        const float width = 420f;
        const float height = 90f;
        const float borderWidth = 4f;

        // Bordure néon extérieure
        GameObject borderGo = new GameObject($"{label}_Border");
        borderGo.transform.SetParent(parent, false);
        Image borderImg = borderGo.AddComponent<Image>();
        borderImg.color = neonColor;

        RectTransform borderRect = borderGo.GetComponent<RectTransform>();
        borderRect.anchorMin = new Vector2(0.5f, 0.5f);
        borderRect.anchorMax = new Vector2(0.5f, 0.5f);
        borderRect.pivot = new Vector2(0.5f, 0.5f);
        borderRect.anchoredPosition = position;
        borderRect.sizeDelta = new Vector2(width, height);

        // Fond sombre intérieur (#12122A)
        GameObject btnGo = new GameObject($"{label}_Button");
        btnGo.transform.SetParent(borderGo.transform, false);
        Image btnImg = btnGo.AddComponent<Image>();
        btnImg.color = ColorCardBg;

        RectTransform btnRect = btnGo.GetComponent<RectTransform>();
        btnRect.anchorMin = Vector2.zero;
        btnRect.anchorMax = Vector2.one;
        btnRect.offsetMin = new Vector2(borderWidth, borderWidth);
        btnRect.offsetMax = new Vector2(-borderWidth, -borderWidth);

        Button btn = btnGo.AddComponent<Button>();

        // Palette d'états du bouton (survol, clic, sélection clavier)
        ColorBlock colors = btn.colors;
        colors.normalColor = ColorCardBg;
        colors.highlightedColor = Color.Lerp(ColorCardBg, neonColor, 0.35f);
        colors.pressedColor = Color.Lerp(ColorCardBg, neonColor, 0.65f);
        colors.selectedColor = Color.Lerp(ColorCardBg, neonColor, 0.35f);
        colors.disabledColor = new Color(0.1f, 0.1f, 0.15f, 0.8f);
        colors.colorMultiplier = 1f;
        btn.colors = colors;

        // Texte du bouton
        GameObject textGo = new GameObject("Text");
        textGo.transform.SetParent(btnGo.transform, false);
        TextMeshProUGUI btnText = textGo.AddComponent<TextMeshProUGUI>();
        btnText.text = label;
        btnText.fontSize = 38f;
        btnText.fontStyle = FontStyles.Bold;
        btnText.alignment = TextAlignmentOptions.Center;
        btnText.color = neonColor;
        btnText.raycastTarget = false;

        RectTransform textRect = textGo.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        btn.onClick.AddListener(onClick);
        return btn;
    }

    // ------------------------------------------------------------------
    //  Configuration de la navigation clavier (Flèches, Tab, Entrée)
    // ------------------------------------------------------------------
    private void SetupNavigation(Button btn1, Button btn2)
    {
        Navigation nav1 = new Navigation { mode = Navigation.Mode.Explicit };
        Navigation nav2 = new Navigation { mode = Navigation.Mode.Explicit };

        nav1.selectOnDown = btn2;
        nav1.selectOnUp = btn2;

        nav2.selectOnUp = btn1;
        nav2.selectOnDown = btn1;

        btn1.navigation = nav1;
        btn2.navigation = nav2;
    }

    // ------------------------------------------------------------------
    //  Actions des boutons
    // ------------------------------------------------------------------
    private void OnPlayAgainClicked()
    {
        AudioManager.Play(AudioManager.SoundId.Click);

        // Rétablir le timeScale avant de recharger la scène
        Time.timeScale = 1f;
        string currentScene = SceneManager.GetActiveScene().name;
        SceneManager.LoadScene(currentScene);
    }

    private void OnExitClicked()
    {
        AudioManager.Play(AudioManager.SoundId.Click);

        // Rétablir le timeScale avant de changer de scène
        Time.timeScale = 1f;

        // Vérification de sécurité dans les Build Settings / Build Profiles
        if (Application.CanStreamedLevelBeLoaded(menuSceneName))
        {
            SceneManager.LoadScene(menuSceneName);
        }
        else
        {
            Debug.LogError($"[GameOverScreen] Impossible de charger '{menuSceneName}' : la scène n'est pas présente dans les Build Profiles / Build Settings !");
        }
    }

    // ------------------------------------------------------------------
    //  EventSystem automatique (compatible Ancien et Nouveau système d'input)
    // ------------------------------------------------------------------
    private void EnsureEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() != null) return;

        GameObject esGo = new GameObject("EventSystem");
        esGo.AddComponent<EventSystem>();

#if ENABLE_INPUT_SYSTEM
        esGo.AddComponent<InputSystemUIInputModule>();
#elif ENABLE_LEGACY_INPUT_MANAGER
        esGo.AddComponent<StandaloneInputModule>();
#else
        esGo.AddComponent<StandaloneInputModule>();
#endif
    }
}
