// Assets/_Project/Scripts/OptionsMenu.cs
// Panneau Options construit entièrement par code (pas de DontDestroyOnLoad).
// Appeler OptionsMenu.Open() depuis n'importe quel script.
// Le branchement automatique sur le bouton "option" est assuré par
// AutoWireOptionsButton() si le clic éditeur ne fonctionnait pas.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using TMPro;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

public class OptionsMenu : MonoBehaviour
{
    // ------------------------------------------------------------------
    //  Singleton (pas DontDestroyOnLoad — reste dans la scène active)
    // ------------------------------------------------------------------
    private static OptionsMenu _instance;

    // Pour éviter le double-listener du branchement automatique
    private static readonly HashSet<Button> _wiredButtons = new HashSet<Button>();

    // ------------------------------------------------------------------
    //  UI References
    // ------------------------------------------------------------------
    private GameObject      _canvasGo;
    private Slider          _musicSlider;
    private Slider          _sfxSlider;
    private Toggle          _fullscreenToggle;
    private TextMeshProUGUI _musicPct;
    private TextMeshProUGUI _sfxPct;
    private bool            _builtUI = false;

    // ------------------------------------------------------------------
    //  Palette
    // ------------------------------------------------------------------
    private static readonly Color32 ColBg      = new Color32(10,  10,  30,  204);
    private static readonly Color32 ColPanel   = new Color32(18,  18,  42,  255);
    private static readonly Color32 ColCyan    = new Color32(0,   229, 255, 255);
    private static readonly Color32 ColMagenta = new Color32(255, 43,  214, 255);
    private static readonly Color32 ColWhite   = new Color32(255, 255, 255, 255);
    private static readonly Color32 ColSliderBg= new Color32(30,  30,  60,  255);

    // ------------------------------------------------------------------
    //  Branchement automatique après chaque chargement de scène
    // ------------------------------------------------------------------
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoWireOptionsButton()
    {
        // Fonctionne dans toutes les scènes par sécurité
        // Cherche tous les Button dont le nom ou le texte contient "option"
        Button[] allButtons = FindObjectsByType<Button>(FindObjectsInactive.Include);
        foreach (Button btn in allButtons)
        {
            if (btn == null || _wiredButtons.Contains(btn)) continue;

            bool isOptionButton = false;

            // Test nom du GameObject
            if (btn.gameObject.name.IndexOf("option", System.StringComparison.OrdinalIgnoreCase) >= 0)
                isOptionButton = true;

            // Test texte TMP enfant
            if (!isOptionButton)
            {
                TextMeshProUGUI tmp = btn.GetComponentInChildren<TextMeshProUGUI>(true);
                if (tmp != null &&
                    tmp.text.IndexOf("option", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    isOptionButton = true;
            }

            // Test texte UI legacy enfant
            if (!isOptionButton)
            {
                Text legacyText = btn.GetComponentInChildren<Text>(true);
                if (legacyText != null &&
                    legacyText.text.IndexOf("option", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    isOptionButton = true;
            }

            if (!isOptionButton) continue;

            // Évite le double déclenchement : si OnOptionsClicked est déjà
            // câblé via l'éditeur (persistent call), on n'ajoute pas de listener
            // en double. On ajoute quand même un filet de sécurité si les
            // persistent calls ont un target null (désérialisation manquée).
            bool hasEditorWiring = false;
            for (int i = 0; i < btn.onClick.GetPersistentEventCount(); i++)
            {
                UnityEngine.Object target = btn.onClick.GetPersistentTarget(i);
                string method = btn.onClick.GetPersistentMethodName(i);
                if (target != null &&
                    method.IndexOf("option", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    hasEditorWiring = true;
                    break;
                }
            }

            if (!hasEditorWiring)
            {
                btn.onClick.RemoveListener(Open);
                btn.onClick.AddListener(Open);
                _wiredButtons.Add(btn);
                Debug.Log($"[OptionsMenu] Auto-wired button '{btn.gameObject.name}' → OptionsMenu.Open()");
            }
            else
            {
                // Câblage éditeur présent — on marque comme traité sans dupliquer
                _wiredButtons.Add(btn);
            }
        }
    }

    // ------------------------------------------------------------------
    //  Point d'entrée principal
    // ------------------------------------------------------------------
    public static void Open()
    {
        // Recrée le singleton si la scène a été rechargée
        if (_instance == null)
        {
            GameObject go = new GameObject("OptionsMenu");
            _instance = go.AddComponent<OptionsMenu>();
        }

        if (!_instance._builtUI)
            _instance.BuildUI();

        if (_instance._canvasGo != null)
            _instance._canvasGo.SetActive(true);

        _instance.RefreshValues();
    }

    // ------------------------------------------------------------------
    //  Nettoyage quand l'objet est détruit (changement de scène)
    // ------------------------------------------------------------------
    private void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
    }

    // ------------------------------------------------------------------
    //  Update — fermeture par Échap
    // ------------------------------------------------------------------
    private void Update()
    {
        if (_canvasGo == null || !_canvasGo.activeSelf) return;

#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            Close();
#else
        if (Input.GetKeyDown(KeyCode.Escape)) Close();
#endif
    }

    private void Close()
    {
        if (_canvasGo != null) _canvasGo.SetActive(false);
    }

    // ------------------------------------------------------------------
    //  Construction de l'UI (une seule fois)
    // ------------------------------------------------------------------
    private void BuildUI()
    {
        _builtUI = true;
        EnsureEventSystem();

        // ── Canvas ──────────────────────────────────────────────────────
        _canvasGo = new GameObject("OptionsCanvas");
        _canvasGo.transform.SetParent(transform, false);

        Canvas canvas = _canvasGo.AddComponent<Canvas>();
        canvas.renderMode   = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;

        CanvasScaler scaler = _canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode         = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode     = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight  = 0.5f;

        _canvasGo.AddComponent<GraphicRaycaster>();

        // ── Voile plein écran ────────────────────────────────────────────
        GameObject overlay = MakeImage("Overlay", _canvasGo.transform, ColBg);
        Stretch(overlay.GetComponent<RectTransform>());
        overlay.GetComponent<Image>().raycastTarget = true;

        // ── Bordure cyan ─────────────────────────────────────────────────
        GameObject border = MakeImage("Border", _canvasGo.transform, ColCyan);
        PlaceCenter(border.GetComponent<RectTransform>(), Vector2.zero, new Vector2(912f, 612f));

        // ── Panneau ──────────────────────────────────────────────────────
        GameObject panel = MakeImage("Panel", _canvasGo.transform, ColPanel);
        PlaceCenter(panel.GetComponent<RectTransform>(), Vector2.zero, new Vector2(900f, 600f));
        panel.GetComponent<Image>().raycastTarget = false;

        float W    = 840f;
        float topY = 240f;
        float rowH = 90f;

        // ── Titre "OPTIONS" ───────────────────────────────────────────────
        GameObject titleGo = MakeTMP("Title", panel.transform, "OPTIONS",
                                      64, FontStyles.Bold, ColMagenta);
        RectTransform titleRT = titleGo.GetComponent<RectTransform>();
        titleRT.anchorMin = new Vector2(0.5f, 1f);
        titleRT.anchorMax = new Vector2(0.5f, 1f);
        titleRT.pivot     = new Vector2(0.5f, 1f);
        titleRT.sizeDelta = new Vector2(W, 80f);
        titleRT.anchoredPosition = new Vector2(0f, -28f);

        // ── MUSIC ─────────────────────────────────────────────────────────
        float r1 = topY - 120f;
        MakeLabel("LblMusic", panel.transform, "MUSIC", 36, ColWhite,
                  new Vector2(-300f, r1), new Vector2(200f, 50f));

        _musicSlider = MakeSlider("SliderMusic", panel.transform,
                                   new Vector2(30f, r1), new Vector2(460f, 50f));
        _musicSlider.onValueChanged.AddListener(OnMusicChanged);

        _musicPct = MakeTMP("MusicPct", panel.transform, "50%", 32,
                             FontStyles.Normal, ColWhite).GetComponent<TextMeshProUGUI>();
        PlaceCenter(_musicPct.GetComponent<RectTransform>(),
                    new Vector2(340f, r1), new Vector2(90f, 50f));

        // ── SOUND EFFECTS ─────────────────────────────────────────────────
        float r2 = r1 - rowH;
        MakeLabel("LblSfx", panel.transform, "SFX", 36, ColWhite,
                  new Vector2(-300f, r2), new Vector2(200f, 50f));

        _sfxSlider = MakeSlider("SliderSfx", panel.transform,
                                 new Vector2(30f, r2), new Vector2(460f, 50f));
        _sfxSlider.onValueChanged.AddListener(OnSfxChanged);

        // Son de preview au relâchement du slider SFX
        EventTrigger et = _sfxSlider.gameObject.AddComponent<EventTrigger>();
        var endDrag = new EventTrigger.Entry { eventID = EventTriggerType.EndDrag };
        endDrag.callback.AddListener(_ => OnSfxReleased());
        et.triggers.Add(endDrag);

        _sfxPct = MakeTMP("SfxPct", panel.transform, "80%", 32,
                           FontStyles.Normal, ColWhite).GetComponent<TextMeshProUGUI>();
        PlaceCenter(_sfxPct.GetComponent<RectTransform>(),
                    new Vector2(340f, r2), new Vector2(90f, 50f));

        // ── FULLSCREEN ────────────────────────────────────────────────────
        float r3 = r2 - rowH;
        MakeLabel("LblFS", panel.transform, "FULLSCREEN", 36, ColWhite,
                  new Vector2(-200f, r3), new Vector2(320f, 50f));

        _fullscreenToggle = MakeToggle("ToggleFS", panel.transform,
                                        new Vector2(230f, r3), new Vector2(60f, 60f));
        _fullscreenToggle.onValueChanged.AddListener(OnFullscreenChanged);

        // ── Boutons ───────────────────────────────────────────────────────
        float btnY = r3 - 105f;

        Button resetBtn = MakeNeonButton("BtnReset", panel.transform,
                                          "RESET", ColMagenta,
                                          new Vector2(-200f, btnY), new Vector2(350f, 75f));
        resetBtn.onClick.AddListener(OnReset);

        Button backBtn = MakeNeonButton("BtnBack", panel.transform,
                                         "BACK", ColCyan,
                                         new Vector2(200f, btnY), new Vector2(350f, 75f));
        backBtn.onClick.AddListener(() =>
        {
            AudioManager.Play(AudioManager.SoundId.Click);
            Close();
        });
    }

    // ------------------------------------------------------------------
    //  Refresh des valeurs
    // ------------------------------------------------------------------
    private void RefreshValues()
    {
        float music = PlayerPrefs.GetFloat("MusicVolume", 0.5f);
        float sfx   = PlayerPrefs.GetFloat("SfxVolume",   0.8f);

        if (_musicSlider      != null) _musicSlider.value      = music;
        if (_sfxSlider        != null) _sfxSlider.value        = sfx;
        if (_fullscreenToggle != null) _fullscreenToggle.isOn  = Screen.fullScreen;

        Pct(_musicPct, music);
        Pct(_sfxPct,   sfx);
    }

    // ------------------------------------------------------------------
    //  Callbacks
    // ------------------------------------------------------------------
    private void OnMusicChanged(float v)
    {
        PlayerPrefs.SetFloat("MusicVolume", v); PlayerPrefs.Save();
        if (AudioManager.Instance != null) AudioManager.Instance.SetMusicVolume(v);
        Pct(_musicPct, v);
    }

    private void OnSfxChanged(float v)
    {
        PlayerPrefs.SetFloat("SfxVolume", v); PlayerPrefs.Save();
        if (AudioManager.Instance != null) AudioManager.Instance.SetSfxVolume(v);
        Pct(_sfxPct, v);
    }

    private void OnSfxReleased() => AudioManager.Play(AudioManager.SoundId.Click);

    private void OnFullscreenChanged(bool v) => Screen.fullScreen = v;

    private void OnReset()
    {
        AudioManager.Play(AudioManager.SoundId.Click);
        if (_musicSlider      != null) _musicSlider.value = 0.5f;
        if (_sfxSlider        != null) _sfxSlider.value   = 0.8f;
        if (_fullscreenToggle != null) _fullscreenToggle.isOn = Screen.fullScreen;
    }

    private static void Pct(TextMeshProUGUI t, float v)
    {
        if (t != null) t.text = Mathf.RoundToInt(v * 100f) + "%";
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
    //  Helpers de construction UI
    // ------------------------------------------------------------------
    private static GameObject MakeImage(string name, Transform parent, Color32 col)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = col;
        return go;
    }

    private static GameObject MakeTMP(string name, Transform parent, string text,
                                       int size, FontStyles style, Color32 col)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.text = text; t.fontSize = size; t.fontStyle = style;
        t.color = col; t.alignment = TextAlignmentOptions.Center;
        return go;
    }

    private static void MakeLabel(string name, Transform parent, string text,
                                   int size, Color32 col, Vector2 pos, Vector2 sz)
    {
        GameObject go = MakeTMP(name, parent, text, size, FontStyles.Bold, col);
        go.GetComponent<TextMeshProUGUI>().alignment = TextAlignmentOptions.MidlineLeft;
        PlaceCenter(go.GetComponent<RectTransform>(), pos, sz);
    }

    private static Slider MakeSlider(string name, Transform parent,
                                      Vector2 pos, Vector2 sz)
    {
        // Racine
        GameObject root = new GameObject(name, typeof(RectTransform));
        root.transform.SetParent(parent, false);
        PlaceCenter(root.GetComponent<RectTransform>(), pos, sz);

        // Fond
        GameObject bg = MakeImage("BG", root.transform, ColSliderBg);
        Stretch(bg.GetComponent<RectTransform>());
        bg.GetComponent<Image>().raycastTarget = false;

        // Fill Area
        GameObject fa = new GameObject("FillArea", typeof(RectTransform));
        fa.transform.SetParent(root.transform, false);
        RectTransform faRT = fa.GetComponent<RectTransform>();
        faRT.anchorMin = Vector2.zero; faRT.anchorMax = Vector2.one;
        faRT.offsetMin = new Vector2(5f, 5f);
        faRT.offsetMax = new Vector2(-25f, -5f);

        // Fill
        GameObject fill = MakeImage("Fill", fa.transform, ColCyan);
        RectTransform fillRT = fill.GetComponent<RectTransform>();
        fillRT.anchorMin = Vector2.zero; fillRT.anchorMax = Vector2.one;
        fillRT.sizeDelta = new Vector2(10f, 0f);
        fill.GetComponent<Image>().raycastTarget = false;

        // Handle Area
        GameObject ha = new GameObject("HandleArea", typeof(RectTransform));
        ha.transform.SetParent(root.transform, false);
        RectTransform haRT = ha.GetComponent<RectTransform>();
        haRT.anchorMin = Vector2.zero; haRT.anchorMax = Vector2.one;
        haRT.offsetMin = new Vector2(10f, 0f);
        haRT.offsetMax = new Vector2(-10f, 0f);

        // Handle
        GameObject handle = MakeImage("Handle", ha.transform, ColWhite);
        RectTransform handleRT = handle.GetComponent<RectTransform>();
        handleRT.anchorMin = handleRT.anchorMax = new Vector2(0f, 0.5f);
        handleRT.pivot     = new Vector2(0.5f, 0.5f);
        handleRT.sizeDelta = new Vector2(28f, 28f);
        handle.GetComponent<Image>().sprite = CircleSprite(32, Color.white);

        // Slider component
        Slider s = root.AddComponent<Slider>();
        s.fillRect = fillRT; s.handleRect = handleRT;
        s.targetGraphic = handle.GetComponent<Image>();
        s.minValue = 0f; s.maxValue = 1f; s.value = 0.5f;
        s.direction = Slider.Direction.LeftToRight;

        ColorBlock cb = s.colors;
        cb.normalColor      = Color.white;
        cb.highlightedColor = (Color)ColCyan;
        cb.pressedColor     = new Color(1f, 0.17f, 0.84f, 0.8f);
        s.colors = cb;

        return s;
    }

    private static Toggle MakeToggle(string name, Transform parent,
                                      Vector2 pos, Vector2 sz)
    {
        GameObject root = new GameObject(name, typeof(RectTransform));
        root.transform.SetParent(parent, false);
        PlaceCenter(root.GetComponent<RectTransform>(), pos, sz);

        Image rootImg = root.AddComponent<Image>();
        rootImg.color = ColCyan;

        GameObject inner = MakeImage("Inner", root.transform, ColPanel);
        PlaceCenter(inner.GetComponent<RectTransform>(), Vector2.zero,
                    new Vector2(sz.x - 6f, sz.y - 6f));

        GameObject check = MakeImage("Check", root.transform, ColCyan);
        PlaceCenter(check.GetComponent<RectTransform>(), Vector2.zero,
                    new Vector2(sz.x - 16f, sz.y - 16f));
        check.GetComponent<Image>().sprite = CircleSprite(32, ColCyan);

        Toggle t = root.AddComponent<Toggle>();
        t.targetGraphic = rootImg;
        t.graphic       = check.GetComponent<Image>();
        t.isOn          = Screen.fullScreen;
        return t;
    }

    private static Button MakeNeonButton(string name, Transform parent,
                                          string label, Color32 borderCol,
                                          Vector2 pos, Vector2 sz)
    {
        // Bordure
        GameObject bdr = MakeImage(name + "_Border", parent, borderCol);
        PlaceCenter(bdr.GetComponent<RectTransform>(), pos, new Vector2(sz.x + 6f, sz.y + 6f));

        // Fond sombre (reçoit le Button)
        GameObject bg = MakeImage(name + "_BG", bdr.transform, ColPanel);
        Stretch(bg.GetComponent<RectTransform>(), 3f);

        // Texte
        GameObject txt = MakeTMP(name + "_Text", bg.transform, label,
                                  40, FontStyles.Bold, borderCol);
        Stretch(txt.GetComponent<RectTransform>());

        Button btn = bg.AddComponent<Button>();
        btn.targetGraphic = bg.GetComponent<Image>();

        Color bc     = borderCol;
        ColorBlock cb = btn.colors;
        cb.normalColor      = ColPanel;
        cb.highlightedColor = new Color(bc.r * 0.25f, bc.g * 0.25f, bc.b * 0.25f, 1f);
        cb.pressedColor     = new Color(bc.r * 0.12f, bc.g * 0.12f, bc.b * 0.12f, 1f);
        btn.colors = cb;

        return btn;
    }

    // ------------------------------------------------------------------
    //  RectTransform helpers
    // ------------------------------------------------------------------
    private static void PlaceCenter(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot     = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
    }

    private static void Stretch(RectTransform rt, float margin = 0f)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(margin, margin);
        rt.offsetMax = new Vector2(-margin, -margin);
    }

    private static Sprite CircleSprite(int size, Color32 col)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        float h = size * 0.5f, r2 = (h - 1f) * (h - 1f);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - h + 0.5f, dy = y - h + 0.5f;
                tex.SetPixel(x, y, dx * dx + dy * dy <= r2 ? (Color)col : Color.clear);
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }
}
