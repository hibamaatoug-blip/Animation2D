using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// Displays a neon "SKIP LEVEL" button in Level 1 (Game) and Level 2 (Level2) only.
/// Excluded from Level 3, MainMenu, and LevelSelect.
/// </summary>
public class SkipLevelUI : MonoBehaviour
{
    private static readonly Color ColorPanel = new Color(0.071f, 0.071f, 0.165f, 0.95f); // #12122A
    private static readonly Color ColorCyan  = new Color(0f, 0.898f, 1f, 1f);            // #00E5FF

    private GameObject _canvasGo;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInject()
    {
        TryCreateForScene(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        SceneManager.sceneLoaded -= TryCreateForScene;
        SceneManager.sceneLoaded += TryCreateForScene;
    }

    private static void TryCreateForScene(Scene scene, LoadSceneMode mode)
    {
        if (!ShouldShowInScene(scene.name))
            return;

        if (FindAnyObjectByType<SkipLevelUI>() != null)
            return;

        GameObject go = new GameObject("SkipLevelUI");
        go.AddComponent<SkipLevelUI>();
    }

    private static bool ShouldShowInScene(string sceneName)
    {
        // Only Levels 1 and 2 ("Game" and "Level2"). Never show in "Level3".
        return sceneName == "Game" || sceneName == "Level2";
    }

    private void Start()
    {
        if (!ShouldShowInScene(SceneManager.GetActiveScene().name))
        {
            Destroy(gameObject);
            return;
        }

        EnsureEventSystem();
        BuildButtonUI();
    }

    private void OnDestroy()
    {
        if (_canvasGo != null)
        {
            Destroy(_canvasGo);
        }
    }

    private void BuildButtonUI()
    {
        _canvasGo = new GameObject("SkipLevelCanvas");
        Canvas canvas = _canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 95;

        CanvasScaler scaler = _canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        _canvasGo.AddComponent<GraphicRaycaster>();

        // Neon border
        GameObject borderGo = new GameObject("SkipLevel_Border", typeof(RectTransform), typeof(Image));
        borderGo.transform.SetParent(_canvasGo.transform, false);
        Image borderImg = borderGo.GetComponent<Image>();
        borderImg.color = ColorCyan;
        borderImg.raycastTarget = false;

        RectTransform borderRt = borderGo.GetComponent<RectTransform>();
        borderRt.anchorMin = new Vector2(0.5f, 1f);
        borderRt.anchorMax = new Vector2(0.5f, 1f);
        borderRt.pivot = new Vector2(0.5f, 1f);
        borderRt.anchoredPosition = new Vector2(0f, -38f);
        borderRt.sizeDelta = new Vector2(246f, 54f);

        // Button background
        GameObject btnGo = new GameObject("SkipLevel_Button", typeof(RectTransform), typeof(Image), typeof(Button));
        btnGo.transform.SetParent(borderGo.transform, false);
        Image btnImg = btnGo.GetComponent<Image>();
        btnImg.color = ColorPanel;
        btnImg.raycastTarget = true;

        RectTransform btnRt = btnGo.GetComponent<RectTransform>();
        btnRt.anchorMin = Vector2.zero;
        btnRt.anchorMax = Vector2.one;
        btnRt.offsetMin = new Vector2(3f, 3f);
        btnRt.offsetMax = new Vector2(-3f, -3f);

        Button btn = btnGo.GetComponent<Button>();
        btn.targetGraphic = btnImg;

        ColorBlock cb = btn.colors;
        cb.normalColor = ColorPanel;
        cb.highlightedColor = Color.Lerp(ColorPanel, ColorCyan, 0.30f);
        cb.pressedColor = Color.Lerp(ColorPanel, ColorCyan, 0.60f);
        cb.selectedColor = cb.highlightedColor;
        cb.colorMultiplier = 1f;
        btn.colors = cb;

        // Label
        GameObject textGo = new GameObject("Label", typeof(RectTransform));
        textGo.transform.SetParent(btnGo.transform, false);
        TextMeshProUGUI tmp = textGo.AddComponent<TextMeshProUGUI>();
        tmp.text = "SKIP LEVEL >>";
        tmp.fontSize = 22f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = ColorCyan;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;

        RectTransform textRt = textGo.GetComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = Vector2.zero;
        textRt.offsetMax = Vector2.zero;

        btn.onClick.AddListener(OnSkipClicked);
    }

    private void OnSkipClicked()
    {
        AudioManager.Play(AudioManager.SoundId.Click);
        PlayerDataManager.EnsureInstance().SkipToNextLevel();
    }

    private static void EnsureEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() != null)
            return;

        GameObject esGo = new GameObject("EventSystem");
        esGo.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
        esGo.AddComponent<InputSystemUIInputModule>();
#else
        esGo.AddComponent<StandaloneInputModule>();
#endif
    }
}
