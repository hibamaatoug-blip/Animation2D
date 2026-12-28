// Assets/_Project/Scripts/LevelCompleteScreen.cs
// Écran "LEVEL COMPLETE" construit par code — style néon.
// S'abonne à MazeLevel.OnAllFoodEaten, débloque le niveau suivant, propose NEXT LEVEL / MENU.
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using TMPro;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

public class LevelCompleteScreen : MonoBehaviour
{
    [Header("Configuration")]
    public string[] levelScenes = { "Game", "Level2", "Level3" };
    public string levelSelectSceneName = "LevelSelect";
    public float showDelay = 0.8f;

    // Palette
    private static readonly Color ColOverlay  = new Color(0f, 0f, 0f, 0.75f);
    private static readonly Color ColPanel    = new Color(0.071f, 0.071f, 0.165f, 1f);  // #12122A
    private static readonly Color ColCyan     = new Color(0f, 0.898f, 1f, 1f);          // #00E5FF
    private static readonly Color ColGreen    = new Color(182f / 255f, 1f, 59f / 255f, 1f); // #B6FF3B
    private static readonly Color ColMagenta  = new Color(1f, 0.169f, 0.839f, 1f);      // #FF2BD6

    private MazeLevel _maze;
    private bool _shown = false;

    // ------------------------------------------------------------------
    //  Déclenchement externe (appelé par Level1Director)
    // ------------------------------------------------------------------
    public void ShowLevelComplete()
    {
        if (_shown) return;
        _shown = true;
        StartCoroutine(ShowAfterDelay());
    }

    // ------------------------------------------------------------------
    //  Lifecycle
    // ------------------------------------------------------------------
    private void Start()
    {
        _maze = FindAnyObjectByType<MazeLevel>();
        if (_maze == null)
        {
            Debug.LogWarning("[LevelCompleteScreen] MazeLevel introuvable dans la scène !");
            return;
        }
        _maze.OnAllFoodEaten += OnAllFoodEaten;
    }

    private void OnDestroy()
    {
        if (_maze != null)
            _maze.OnAllFoodEaten -= OnAllFoodEaten;

        // Toujours rétablir le timeScale
        Time.timeScale = 1f;
    }

    // ------------------------------------------------------------------
    //  Réception de l'événement
    // ------------------------------------------------------------------
    private void OnAllFoodEaten()
    {
        if (_shown) return;

        // Ignorer si le joueur est mort
        PlayerHealth ph = FindAnyObjectByType<PlayerHealth>();
        if (ph != null && ph.CurrentLives <= 0) return;

        // Dans Level 3 (Gauntlet), la complétion est déclenchée uniquement en atteignant la sortie centrale avec les clés
        if (SceneManager.GetActiveScene().name == "Level3") return;

        _shown = true;
        StartCoroutine(ShowAfterDelay());
    }

    private IEnumerator ShowAfterDelay()
    {
        yield return new WaitForSecondsRealtime(showDelay);

        AudioManager.Play(AudioManager.SoundId.LevelComplete);

        // Identifier le niveau actuel
        string currentScene = SceneManager.GetActiveScene().name;
        int currentIndex = -1;
        for (int i = 0; i < levelScenes.Length; i++)
        {
            if (levelScenes[i] == currentScene) { currentIndex = i; break; }
        }

        // Débloquer le niveau suivant
        bool hasNext = (currentIndex >= 0 && currentIndex < levelScenes.Length - 1);
        if (hasNext)
        {
            LevelSelectMenu.UnlockLevel(currentIndex + 2); // index 0 = level 1, débloque level index+2
        }

        Time.timeScale = 0f;
        BuildUI(currentIndex, hasNext);
    }

    // ------------------------------------------------------------------
    //  Construction de l'UI
    // ------------------------------------------------------------------
    private void BuildUI(int currentIndex, bool hasNext)
    {
        EnsureEventSystem();

        // Canvas
        GameObject canvasGo = new GameObject("LevelCompleteCanvas");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        // Overlay sombre
        GameObject overlay = MakeImage("Overlay", canvasGo.transform, ColOverlay);
        Stretch(overlay.GetComponent<RectTransform>());

        // Titre "LEVEL COMPLETE"
        GameObject titleGo = MakeTMP("Title", canvasGo.transform, "LEVEL COMPLETE",
                                      72, FontStyles.Bold, ColCyan);
        RectTransform titleRT = titleGo.GetComponent<RectTransform>();
        titleRT.anchorMin = titleRT.anchorMax = new Vector2(0.5f, 0.5f);
        titleRT.pivot = new Vector2(0.5f, 0.5f);
        titleRT.sizeDelta = new Vector2(1200f, 100f);
        titleRT.anchoredPosition = new Vector2(0f, 200f);

        // Désactive le retour à la ligne automatique (API Unity 6 TMP)
        TextMeshProUGUI titleTMP = titleGo.GetComponent<TextMeshProUGUI>();
        titleTMP.textWrappingMode = TextWrappingModes.NoWrap;
        titleTMP.fontStyle = FontStyles.Bold;

        // Score
        if (GameManager.Instance != null)
        {
            GameObject scoreGo = MakeTMP("Score", canvasGo.transform,
                                          "SCORE : " + GameManager.Instance.Score,
                                          48, FontStyles.Normal, Color.white);
            RectTransform scoreRT = scoreGo.GetComponent<RectTransform>();
            scoreRT.anchorMin = scoreRT.anchorMax = new Vector2(0.5f, 0.5f);
            scoreRT.pivot = new Vector2(0.5f, 0.5f);
            scoreRT.sizeDelta = new Vector2(800f, 60f);
            scoreRT.anchoredPosition = new Vector2(0f, 100f);
        }

        // Boutons
        GameObject firstButton = null;

        if (hasNext)
        {
            string nextScene = levelScenes[currentIndex + 1];
            Button nextBtn = MakeNeonButton("BtnNext", canvasGo.transform,
                                             "NEXT LEVEL", ColGreen,
                                             new Vector2(0f, -30f), new Vector2(420f, 90f));
            nextBtn.onClick.AddListener(() =>
            {
                AudioManager.Play(AudioManager.SoundId.Click);
                Time.timeScale = 1f;
                if (Application.CanStreamedLevelBeLoaded(nextScene))
                    SceneManager.LoadScene(nextScene);
                else
                    Debug.LogError($"[LevelCompleteScreen] Scène '{nextScene}' introuvable dans les Build Profiles !");
            });
            firstButton = nextBtn.gameObject;

            Button menuBtn = MakeNeonButton("BtnMenu", canvasGo.transform,
                                             "MENU", ColCyan,
                                             new Vector2(0f, -140f), new Vector2(420f, 90f));
            menuBtn.onClick.AddListener(() =>
            {
                AudioManager.Play(AudioManager.SoundId.Click);
                Time.timeScale = 1f;
                if (Application.CanStreamedLevelBeLoaded(levelSelectSceneName))
                    SceneManager.LoadScene(levelSelectSceneName);
                else
                    Debug.LogError($"[LevelCompleteScreen] Scène '{levelSelectSceneName}' introuvable dans les Build Profiles !");
            });
        }
        else
        {
            // Dernier niveau : seulement MENU
            Button menuBtn = MakeNeonButton("BtnMenu", canvasGo.transform,
                                             "MENU", ColCyan,
                                             new Vector2(0f, -30f), new Vector2(420f, 90f));
            menuBtn.onClick.AddListener(() =>
            {
                AudioManager.Play(AudioManager.SoundId.Click);
                Time.timeScale = 1f;
                if (Application.CanStreamedLevelBeLoaded(levelSelectSceneName))
                    SceneManager.LoadScene(levelSelectSceneName);
                else
                    Debug.LogError($"[LevelCompleteScreen] Scène '{levelSelectSceneName}' introuvable dans les Build Profiles !");
            });
            firstButton = menuBtn.gameObject;
        }

        // Sélection clavier du premier bouton
        if (firstButton != null)
        {
            EventSystem es = FindAnyObjectByType<EventSystem>();
            if (es != null) es.SetSelectedGameObject(firstButton);
        }
    }

    // ------------------------------------------------------------------
    //  EventSystem
    // ------------------------------------------------------------------
    private static void EnsureEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() != null) return;
        GameObject esGo = new GameObject("EventSystem");
        esGo.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
        esGo.AddComponent<InputSystemUIInputModule>();
#else
        esGo.AddComponent<StandaloneInputModule>();
#endif
    }

    // ------------------------------------------------------------------
    //  Helpers UI
    // ------------------------------------------------------------------
    private static GameObject MakeImage(string name, Transform parent, Color col)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = col;
        return go;
    }

    private static GameObject MakeTMP(string name, Transform parent, string text,
                                       int size, FontStyles style, Color col)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.text = text; t.fontSize = size; t.fontStyle = style;
        t.color = col; t.alignment = TextAlignmentOptions.Center;
        return go;
    }

    private static Button MakeNeonButton(string name, Transform parent,
                                          string label, Color borderCol,
                                          Vector2 pos, Vector2 sz)
    {
        // Bordure
        GameObject border = MakeImage(name + "_Border", parent, borderCol);
        RectTransform brt = border.GetComponent<RectTransform>();
        brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
        brt.pivot = new Vector2(0.5f, 0.5f);
        brt.sizeDelta = new Vector2(sz.x + 6f, sz.y + 6f);
        brt.anchoredPosition = pos;

        // Fond sombre
        GameObject bg = MakeImage(name + "_BG", border.transform, ColPanel);
        Stretch(bg.GetComponent<RectTransform>(), 3f);

        // Texte
        GameObject txt = MakeTMP(name + "_Text", bg.transform, label,
                                  42, FontStyles.Bold, borderCol);
        Stretch(txt.GetComponent<RectTransform>());

        Button btn = bg.AddComponent<Button>();
        btn.targetGraphic = bg.GetComponent<Image>();

        ColorBlock cb = btn.colors;
        cb.normalColor = ColPanel;
        cb.highlightedColor = new Color(borderCol.r * 0.25f, borderCol.g * 0.25f, borderCol.b * 0.25f, 1f);
        cb.pressedColor = new Color(borderCol.r * 0.12f, borderCol.g * 0.12f, borderCol.b * 0.12f, 1f);
        btn.colors = cb;

        return btn;
    }

    private static void Stretch(RectTransform rt, float m = 0f)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(m, m);  rt.offsetMax = new Vector2(-m, -m);
    }
}
