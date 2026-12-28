// Assets/_Project/Scripts/Level1Director.cs
// Niveau 1 : ajouté automatiquement, inutile de le placer à la main.
// Orchestre la progression du niveau "Easy Start" : nourriture, ennemis, HUD, fin de niveau.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

public class Level1Director : MonoBehaviour
{
    // ------------------------------------------------------------------
    //  Auto-injection dans la scène "Game"
    // ------------------------------------------------------------------
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInject()
    {
        TryBootstrap(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        SceneManager.sceneLoaded -= TryBootstrap;
        SceneManager.sceneLoaded += TryBootstrap;
    }

    private static void TryBootstrap(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "Game") return;
        if (FindAnyObjectByType<Level1Director>() != null) return;
        GameObject go = new GameObject("Level1Director");
        go.AddComponent<Level1Director>();
    }

    // ------------------------------------------------------------------
    //  Champs publics (Inspector)
    // ------------------------------------------------------------------
    [Header("Food")]
    public int   targetFood           = 30;
    public int   startingRing         = 8;
    public float ringRadius           = 2.5f;
    public int   foodOnScreen         = 6;
    public int   pointsPerFood        = 20;
    public float growPerFood          = 0.08f;
    public float maxPlayerScale       = 3.2f;

    [Header("Enemies")]
    public float firstEnemyDelay      = 4f;
    public int   foodPerNewEnemy      = 10;
    public int   maxEnemies           = 3;
    public float enemySpeed           = 3f;
    public float enemySpeedIncrease   = 0.3f;

    [Header("Spawn Warning")]
    public float spawnWarningTime     = 1.2f;

    [Header("Layout")]
    public float edgeMargin           = 1.5f;
    public float minDistanceFromPlayer = 2.5f;

    // ------------------------------------------------------------------
    //  Palette néon
    // ------------------------------------------------------------------
    private static readonly Color ColCyan    = new Color(0f,    0.898f, 1f,    1f); // #00E5FF
    private static readonly Color ColGreen   = new Color(182f/255f, 1f, 59f/255f, 1f); // #B6FF3B
    private static readonly Color ColRed     = new Color(1f,    0.169f, 0.290f, 1f); // #FF2B4A
    private static readonly Color ColPanel   = new Color(0.071f,0.071f, 0.165f, 1f); // #12122A
    private static readonly Color ColDark    = new Color(0f,    0f,     0f,     0.75f);

    // ------------------------------------------------------------------
    //  Refs runtime
    // ------------------------------------------------------------------
    private Transform      _playerTransform;
    private PlayerHealth   _playerHealth;
    private GameObject     _enemyTemplate;
    private Camera         _cam;

    // Limites visibles
    private float _camH, _camW;

    // Food
    private GameObject        _foodContainer;
    private List<GameObject>  _foodList    = new List<GameObject>();
    private Sprite            _foodSprite;
    private Sprite            _haloSprite;
    private int               _foodEaten   = 0;
    private bool              _levelDone   = false;
    private bool              _playerDead  = false;
    private Coroutine         _spawnRoutine;

    // Enemies
    private List<GameObject>  _spawnedEnemies = new List<GameObject>();
    private int               _enemiesSpawned = 0;
    private bool              _enemyPhaseStarted = false;
    private Coroutine         _enemyPhaseRoutine;

    // HUD
    private Canvas            _hudCanvas;
    private Image             _progressFill;
    private TextMeshProUGUI   _progressLabel;
    private TextMeshProUGUI   _newEnemyLabel;
    private Coroutine         _newEnemyLabelRoutine;
    private float             _displayedProgress = 0f;

    // Intro
    private bool _introFinished = false;

    // ------------------------------------------------------------------
    //  Start
    // ------------------------------------------------------------------
    private void Start()
    {
        // --- Trouver les composants de scène ---
        PlayerController pc = FindAnyObjectByType<PlayerController>();
        if (pc == null)
        {
            Debug.LogWarning("[Level1Director] PlayerController introuvable — désactivation.");
            enabled = false;
            return;
        }
        _playerTransform = pc.transform;
        _playerHealth    = pc.GetComponent<PlayerHealth>();
        if (_playerHealth == null)
            Debug.LogWarning("[Level1Director] PlayerHealth introuvable sur le Player.");

        if (GameManager.Instance == null)
            Debug.LogWarning("[Level1Director] GameManager.Instance est null.");

        _cam = Camera.main;
        if (_cam == null)
        {
            Debug.LogWarning("[Level1Director] Camera.main introuvable.");
            enabled = false;
            return;
        }

        // Trouver le modèle d'ennemi (objet "Enemy" existant dans la scène)
        GameObject enemyGo = GameObject.Find("Enemy");
        if (enemyGo != null)
        {
            _enemyTemplate = enemyGo;
            _enemyTemplate.SetActive(false);
        }
        else
        {
            Debug.LogWarning("[Level1Director] GameObject 'Enemy' introuvable — les ennemis ne s'afficheront pas.");
        }

        // Empêcher GameManager de spawner sa propre nourriture
        if (GameManager.Instance != null)
            GameManager.Instance.maxFoodOnScreen = 0;

        // Recalcule les limites caméra
        RefreshCamBounds();

        // Générer les sprites par code
        _foodSprite = CreateCircleSprite(16, Color.white);
        _haloSprite = CreateHaloSprite(32);

        // Conteneur nourriture
        _foodContainer = new GameObject("Level1Food");

        // FoodPickup.points et growAmount seront configurés à la création de chaque food.
        // On remplace les paramètres de GameManager.
        if (GameManager.Instance != null)
        {
            GameManager.Instance.maxFoodOnScreen = 0;
        }

        // Abonnement mort du joueur
        if (_playerHealth != null)
            _playerHealth.OnDied += OnPlayerDied;

        // Construire le HUD
        BuildHUD();

        // Lancer l'intro (bloque le firstEnemyDelay)
        StartCoroutine(IntroSequence());
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= TryBootstrap;

        if (_playerHealth != null)
            _playerHealth.OnDied -= OnPlayerDied;

        // Nettoyage coroutines
        if (_spawnRoutine     != null) StopCoroutine(_spawnRoutine);
        if (_enemyPhaseRoutine!= null) StopCoroutine(_enemyPhaseRoutine);

        // Rétablir timeScale
        Time.timeScale = 1f;
    }

    // ------------------------------------------------------------------
    //  Update — pulsation nourriture + progression barre (pas d'alloc)
    // ------------------------------------------------------------------
    private void Update()
    {
        // Mise à jour fluidifiée de la barre de progression
        if (_progressFill != null)
        {
            float targetFill = _levelDone ? 1f : Mathf.Clamp01((float)_foodEaten / targetFood);
            _displayedProgress = Mathf.Lerp(_displayedProgress, targetFill, Time.unscaledDeltaTime * 4f);
            _progressFill.fillAmount = _displayedProgress;
        }
        if (_progressLabel != null)
            _progressLabel.text = $"FOOD {_foodEaten} / {targetFood}";
    }

    // ------------------------------------------------------------------
    //  Mort du joueur
    // ------------------------------------------------------------------
    private void OnPlayerDied()
    {
        _playerDead = true;
        if (_spawnRoutine      != null) { StopCoroutine(_spawnRoutine);      _spawnRoutine = null; }
        if (_enemyPhaseRoutine != null) { StopCoroutine(_enemyPhaseRoutine); _enemyPhaseRoutine = null; }
    }

    // ------------------------------------------------------------------
    //  Intro
    // ------------------------------------------------------------------
    private IEnumerator IntroSequence()
    {
        // --- Construire les textes d'intro via Canvas HUD existant ---
        GameObject introGo = new GameObject("IntroTexts");
        introGo.transform.SetParent(_hudCanvas.transform, false);

        // "LEVEL 1"
        TextMeshProUGUI lvlText = MakeTMP("IntroTitle", introGo.transform, "LEVEL 1",
                                           96, FontStyles.Bold, ColCyan);
        var lvlRT = lvlText.GetComponent<RectTransform>();
        lvlRT.anchorMin = lvlRT.anchorMax = new Vector2(0.5f, 0.5f);
        lvlRT.pivot     = new Vector2(0.5f, 0.5f);
        lvlRT.sizeDelta = new Vector2(700f, 120f);
        lvlRT.anchoredPosition = new Vector2(0f, 60f);

        // "EASY START"
        TextMeshProUGUI subText = MakeTMP("IntroSub", introGo.transform, "EASY START",
                                           48, FontStyles.Normal, Color.white);
        var subRT = subText.GetComponent<RectTransform>();
        subRT.anchorMin = subRT.anchorMax = new Vector2(0.5f, 0.5f);
        subRT.pivot     = new Vector2(0.5f, 0.5f);
        subRT.sizeDelta = new Vector2(500f, 70f);
        subRT.anchoredPosition = new Vector2(0f, -30f);

        // Fondu entrant sur 2 s
        float t = 0f;
        while (t < 2f)
        {
            t += Time.unscaledDeltaTime;
            float a = Mathf.Clamp01(t / 2f);
            SetAlpha(lvlText,  a);
            SetAlpha(subText,  a);
            yield return null;
        }

        // Masque et affiche "GO!"
        lvlText.gameObject.SetActive(false);
        subText.gameObject.SetActive(false);

        TextMeshProUGUI goText = MakeTMP("IntroGo", introGo.transform, "GO!",
                                          120, FontStyles.Bold, ColGreen);
        var goRT = goText.GetComponent<RectTransform>();
        goRT.anchorMin = goRT.anchorMax = new Vector2(0.5f, 0.5f);
        goRT.pivot     = new Vector2(0.5f, 0.5f);
        goRT.sizeDelta = new Vector2(400f, 150f);
        goRT.anchoredPosition = Vector2.zero;

        yield return new WaitForSecondsRealtime(0.7f);

        // Destruction intro et démarrage du jeu
        Destroy(introGo);
        _introFinished = true;

        // Placer la nourriture initiale
        SpawnRingFood();
        SpawnRandomFoodUpTo(foodOnScreen);

        // Lancer le suivi de nourriture mangée
        _spawnRoutine = StartCoroutine(FoodWatchRoutine());

        // Lancer la phase ennemis
        _enemyPhaseRoutine = StartCoroutine(EnemyPhaseRoutine());
    }

    // ------------------------------------------------------------------
    //  Food
    // ------------------------------------------------------------------
    private void SpawnRingFood()
    {
        if (_playerTransform == null) return;
        int count = Mathf.Min(startingRing, targetFood);
        for (int i = 0; i < count; i++)
        {
            float angle = (360f / count) * i * Mathf.Deg2Rad;
            Vector2 pos = (Vector2)_playerTransform.position
                        + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * ringRadius;
            SpawnFoodAt(pos);
        }
    }

    private void SpawnRandomFoodUpTo(int max)
    {
        int current = CountActiveFoods();
        int toSpawn = Mathf.Max(0, max - current);
        for (int i = 0; i < toSpawn; i++)
        {
            Vector2? pos = FindFoodPosition();
            if (pos.HasValue) SpawnFoodAt(pos.Value);
        }
    }

    private void SpawnFoodAt(Vector2 pos)
    {
        GameObject go = new GameObject("Food");
        go.transform.SetParent(_foodContainer.transform, false);
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * 0.5f;

        // Sprite principal
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite       = _foodSprite;
        sr.color        = ColGreen;
        sr.sortingOrder = -1;

        // Halo
        GameObject halo = new GameObject("Halo");
        halo.transform.SetParent(go.transform, false);
        halo.transform.localScale = Vector3.one * 2.5f;
        SpriteRenderer hsr = halo.AddComponent<SpriteRenderer>();
        hsr.sprite       = _haloSprite;
        hsr.color        = new Color(ColGreen.r, ColGreen.g, ColGreen.b, 0.30f);
        hsr.sortingOrder = -2;

        // Collider
        CircleCollider2D col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius    = 0.5f;

        // FoodPickup
        FoodPickup fp     = go.AddComponent<FoodPickup>();
        fp.points         = pointsPerFood;
        fp.growAmount     = growPerFood;

        // Pulsation
        go.AddComponent<FoodPulse>();

        _foodList.Add(go);
    }

    private IEnumerator FoodWatchRoutine()
    {
        while (!_levelDone && !_playerDead)
        {
            // Compter les aliments mangés (devenus null = détruits)
            int eaten = 0;
            for (int i = 0; i < _foodList.Count; i++)
                if (_foodList[i] == null) eaten++;

            if (eaten > _foodEaten)
            {
                int delta = eaten - _foodEaten;
                _foodEaten = eaten;

                // Fin du niveau ?
                if (_foodEaten >= targetFood)
                {
                    OnLevelComplete();
                    yield break;
                }

                // Respawn avec délai
                for (int d = 0; d < delta; d++)
                {
                    StartCoroutine(RespawnFoodDelayed(0.5f));
                }
            }

            yield return new WaitForSeconds(0.1f);
        }
    }

    private IEnumerator RespawnFoodDelayed(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (_levelDone || _playerDead) yield break;
        Vector2? pos = FindFoodPosition();
        if (pos.HasValue) SpawnFoodAt(pos.Value);
    }

    private int CountActiveFoods()
    {
        int count = 0;
        for (int i = 0; i < _foodList.Count; i++)
            if (_foodList[i] != null) count++;
        return count;
    }

    private Vector2? FindFoodPosition()
    {
        RefreshCamBounds();
        for (int attempt = 0; attempt < 20; attempt++)
        {
            float x = Random.Range(-_camW + edgeMargin, _camW - edgeMargin);
            float y = Random.Range(-_camH + edgeMargin, _camH - edgeMargin);
            Vector2 candidate = new Vector2(x, y);
            float distPlayer = _playerTransform != null
                ? Vector2.Distance(candidate, _playerTransform.position)
                : float.MaxValue;
            if (distPlayer >= minDistanceFromPlayer)
                return candidate;
        }
        return null; // abandon silencieux
    }

    // ------------------------------------------------------------------
    //  Ennemis progressifs
    // ------------------------------------------------------------------
    private IEnumerator EnemyPhaseRoutine()
    {
        // Attendre la fin de l'intro
        while (!_introFinished) yield return null;

        // Délai avant le premier ennemi
        yield return new WaitForSeconds(firstEnemyDelay);

        // Premier ennemi
        if (!_levelDone && !_playerDead)
            yield return StartCoroutine(SpawnEnemy());

        // Ennemis suivants : un tous les foodPerNewEnemy mangés
        int lastThreshold = _foodEaten;
        while (_enemiesSpawned < maxEnemies && !_levelDone && !_playerDead)
        {
            yield return null;
            if (_foodEaten >= lastThreshold + foodPerNewEnemy)
            {
                lastThreshold = _foodEaten;
                if (!_levelDone && !_playerDead)
                    yield return StartCoroutine(SpawnEnemy());
            }
        }
    }

    private IEnumerator SpawnEnemy()
    {
        if (_enemyTemplate == null) yield break;

        // Choisir un point sur le bord, à ≥ 5u du joueur
        Vector2 spawnPos = FindEdgeSpawnPosition(5f);

        // Avertissement clignotant
        GameObject warning = CreateWarningMarker(spawnPos);
        float timer = 0f;
        while (timer < spawnWarningTime)
        {
            timer += Time.deltaTime;
            float blink = Mathf.Sin(timer * 18f) > 0f ? 1f : 0f;
            float scale = Mathf.Lerp(0.5f, 1.5f, timer / spawnWarningTime);
            if (warning != null)
            {
                SpriteRenderer wsr = warning.GetComponent<SpriteRenderer>();
                if (wsr != null) wsr.color = new Color(ColRed.r, ColRed.g, ColRed.b, blink * 0.8f);
                warning.transform.localScale = Vector3.one * scale;
            }
            yield return null;
        }
        if (warning != null) Destroy(warning);

        if (_levelDone || _playerDead) yield break;

        // Cloner et configurer l'ennemi
        GameObject clone = Instantiate(_enemyTemplate);
        clone.name = $"Enemy_{_enemiesSpawned + 1}";
        clone.transform.position = spawnPos;
        clone.SetActive(true);

        EnemyChase ec = clone.GetComponent<EnemyChase>();
        if (ec != null)
            ec.speed = enemySpeed + enemySpeedIncrease * _enemiesSpawned;

        _spawnedEnemies.Add(clone);
        _enemiesSpawned++;

        // Message HUD
        ShowNewEnemyMessage();
    }

    private Vector2 FindEdgeSpawnPosition(float minDistPlayer)
    {
        RefreshCamBounds();
        for (int attempt = 0; attempt < 30; attempt++)
        {
            // Bord aléatoire (0=haut, 1=bas, 2=gauche, 3=droite)
            int edge = Random.Range(0, 4);
            Vector2 pos;
            switch (edge)
            {
                case 0: pos = new Vector2(Random.Range(-_camW, _camW),  _camH); break;
                case 1: pos = new Vector2(Random.Range(-_camW, _camW), -_camH); break;
                case 2: pos = new Vector2(-_camW, Random.Range(-_camH, _camH)); break;
                default:pos = new Vector2( _camW, Random.Range(-_camH, _camH)); break;
            }
            float d = _playerTransform != null
                ? Vector2.Distance(pos, _playerTransform.position) : float.MaxValue;
            if (d >= minDistPlayer) return pos;
        }
        // Fallback
        return new Vector2(_camW, _camH);
    }

    private GameObject CreateWarningMarker(Vector2 pos)
    {
        GameObject go = new GameObject("SpawnWarning");
        go.transform.position = pos;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite       = _foodSprite;
        sr.color        = ColRed;
        sr.sortingOrder = 5;
        return go;
    }

    // ------------------------------------------------------------------
    //  Fin du niveau
    // ------------------------------------------------------------------
    private void OnLevelComplete()
    {
        if (_levelDone) return;
        _levelDone = true;

        // Arrêt coroutines
        if (_spawnRoutine      != null) { StopCoroutine(_spawnRoutine);      _spawnRoutine = null; }
        if (_enemyPhaseRoutine != null) { StopCoroutine(_enemyPhaseRoutine); _enemyPhaseRoutine = null; }

        // Détruire ennemis restants
        foreach (var e in _spawnedEnemies)
            if (e != null) e.SetActive(false);

        // Détruire nourriture restante
        if (_foodContainer != null) _foodContainer.SetActive(false);

        // Débloquer niveau 2
        LevelSelectMenu.UnlockLevel(2);

        // Son
        AudioManager.Play(AudioManager.SoundId.LevelComplete);

        // Affichage écran LEVEL COMPLETE
        LevelCompleteScreen lcs = FindAnyObjectByType<LevelCompleteScreen>();
        if (lcs != null)
        {
            lcs.ShowLevelComplete();
        }
        else
        {
            // Écran de secours si LevelCompleteScreen absent
            StartCoroutine(ShowFallbackCompleteScreen());
        }
    }

    private IEnumerator ShowFallbackCompleteScreen()
    {
        yield return new WaitForSecondsRealtime(0.8f);

        Time.timeScale = 0f;

        EnsureEventSystem();

        GameObject canvasGo = new GameObject("FallbackCompleteCanvas");
        Canvas cv = canvasGo.AddComponent<Canvas>();
        cv.renderMode   = RenderMode.ScreenSpaceOverlay;
        cv.sortingOrder = 100;
        CanvasScaler cs = canvasGo.AddComponent<CanvasScaler>();
        cs.uiScaleMode         = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920f, 1080f);
        cs.matchWidthOrHeight  = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        // Overlay
        GameObject ov = MakeUIImage("Overlay", canvasGo.transform, ColDark);
        StretchRT(ov.GetComponent<RectTransform>());

        // Titre
        TextMeshProUGUI title = MakeTMP("Title", canvasGo.transform, "LEVEL COMPLETE",
                                         72, FontStyles.Bold, ColCyan);
        PlaceRT(title.GetComponent<RectTransform>(), new Vector2(0f, 200f), new Vector2(1200f, 100f));

        // Score
        if (GameManager.Instance != null)
        {
            TextMeshProUGUI sc = MakeTMP("Score", canvasGo.transform,
                                          "SCORE : " + GameManager.Instance.Score,
                                          48, FontStyles.Normal, Color.white);
            PlaceRT(sc.GetComponent<RectTransform>(), new Vector2(0f, 100f), new Vector2(800f, 70f));
        }

        // Bouton NEXT LEVEL
        Button nextBtn = MakeNeonButton("BtnNext", canvasGo.transform, "NEXT LEVEL",
                                         ColGreen, new Vector2(0f, -30f), new Vector2(420f, 90f));
        nextBtn.onClick.AddListener(() =>
        {
            AudioManager.Play(AudioManager.SoundId.Click);
            Time.timeScale = 1f;
            if (Application.CanStreamedLevelBeLoaded("Level2"))
                SceneManager.LoadScene("Level2");
            else
                Debug.LogError("[Level1Director] Scène 'Level2' introuvable dans les Build Profiles !");
        });

        // Bouton MENU
        Button menuBtn = MakeNeonButton("BtnMenu", canvasGo.transform, "MENU",
                                         ColCyan, new Vector2(0f, -140f), new Vector2(420f, 90f));
        menuBtn.onClick.AddListener(() =>
        {
            AudioManager.Play(AudioManager.SoundId.Click);
            Time.timeScale = 1f;
            if (Application.CanStreamedLevelBeLoaded("LevelSelect"))
                SceneManager.LoadScene("LevelSelect");
            else
                Debug.LogError("[Level1Director] Scène 'LevelSelect' introuvable dans les Build Profiles !");
        });

        EventSystem es = FindAnyObjectByType<EventSystem>();
        if (es != null) es.SetSelectedGameObject(nextBtn.gameObject);
    }

    // ------------------------------------------------------------------
    //  HUD : barre de progression + label "NEW ENEMY!"
    // ------------------------------------------------------------------
    private void BuildHUD()
    {
        GameObject canvasGo = new GameObject("Level1HUD");
        _hudCanvas = canvasGo.AddComponent<Canvas>();
        _hudCanvas.renderMode   = RenderMode.ScreenSpaceOverlay;
        _hudCanvas.sortingOrder = 90;

        CanvasScaler cs = canvasGo.AddComponent<CanvasScaler>();
        cs.uiScaleMode         = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920f, 1080f);
        cs.screenMatchMode     = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        cs.matchWidthOrHeight  = 0.5f;

        GraphicRaycaster gr = canvasGo.AddComponent<GraphicRaycaster>();
        gr.blockingMask = 0; // ne bloque pas les clics

        // --- Barre de progression ---
        float barH = 22f;
        float barW = 900f;

        // Fond sombre de la barre
        GameObject barBg = MakeUIImage("ProgressBg", canvasGo.transform,
                                        new Color(0.05f, 0.05f, 0.12f, 0.9f));
        RectTransform bgRT = barBg.GetComponent<RectTransform>();
        bgRT.anchorMin = new Vector2(0.5f, 0f);
        bgRT.anchorMax = new Vector2(0.5f, 0f);
        bgRT.pivot     = new Vector2(0.5f, 0f);
        bgRT.sizeDelta = new Vector2(barW + 4f, barH + 4f);
        bgRT.anchoredPosition = new Vector2(0f, 20f);
        barBg.GetComponent<Image>().raycastTarget = false;

        // Remplissage vert-jaune
        GameObject fillGo = MakeUIImage("ProgressFill", barBg.transform, ColGreen);
        RectTransform fillRT = fillGo.GetComponent<RectTransform>();
        fillRT.anchorMin = new Vector2(0f, 0f);
        fillRT.anchorMax = new Vector2(0f, 1f);
        fillRT.pivot     = new Vector2(0f, 0.5f);
        fillRT.sizeDelta = new Vector2(barW, 0f);
        fillRT.offsetMin = new Vector2(2f, 2f);
        fillRT.offsetMax = new Vector2(2f + barW, -2f);

        // Utiliser Image.type = Filled pour un Lerp propre
        Image fillImg = fillGo.GetComponent<Image>();
        fillImg.type    = Image.Type.Filled;
        fillImg.fillMethod    = Image.FillMethod.Horizontal;
        fillImg.fillOrigin    = 0;
        fillImg.fillAmount    = 0f;
        fillImg.raycastTarget = false;
        _progressFill = fillImg;

        // Texte centré sur la barre
        TextMeshProUGUI label = MakeTMP("ProgressLabel", barBg.transform, "FOOD 0 / 30",
                                         18, FontStyles.Bold, Color.white);
        RectTransform labelRT = label.GetComponent<RectTransform>();
        labelRT.anchorMin = Vector2.zero;
        labelRT.anchorMax = Vector2.one;
        labelRT.offsetMin = labelRT.offsetMax = Vector2.zero;
        label.raycastTarget = false;
        _progressLabel = label;

        // --- Label "NEW ENEMY!" ---
        TextMeshProUGUI enemyLabel = MakeTMP("NewEnemyLabel", canvasGo.transform,
                                              "NEW ENEMY!", 56, FontStyles.Bold, ColRed);
        RectTransform elRT = enemyLabel.GetComponent<RectTransform>();
        elRT.anchorMin = elRT.anchorMax = new Vector2(0.5f, 0.5f);
        elRT.pivot     = new Vector2(0.5f, 0.5f);
        elRT.sizeDelta = new Vector2(600f, 80f);
        elRT.anchoredPosition = new Vector2(0f, 80f);
        enemyLabel.alpha = 0f;
        enemyLabel.raycastTarget = false;
        _newEnemyLabel = enemyLabel;
    }

    private void ShowNewEnemyMessage()
    {
        if (_newEnemyLabelRoutine != null) StopCoroutine(_newEnemyLabelRoutine);
        _newEnemyLabelRoutine = StartCoroutine(FlashNewEnemyLabel());
    }

    private IEnumerator FlashNewEnemyLabel()
    {
        if (_newEnemyLabel == null) yield break;
        float duration = 1.2f, t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float a = t < 0.15f
                ? t / 0.15f
                : (t > duration - 0.3f ? (duration - t) / 0.3f : 1f);
            _newEnemyLabel.alpha = Mathf.Clamp01(a);
            yield return null;
        }
        _newEnemyLabel.alpha = 0f;
    }

    // ------------------------------------------------------------------
    //  Sprites générés par code
    // ------------------------------------------------------------------
    private static Sprite CreateCircleSprite(int size, Color col)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        float c = (size - 1) * 0.5f, r2 = c * c;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - c, dy = y - c;
                tex.SetPixel(x, y, dx*dx + dy*dy <= r2 ? col : Color.clear);
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0,0,size,size), new Vector2(0.5f,0.5f), size);
    }

    private static Sprite CreateHaloSprite(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        float c = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float t = Mathf.Clamp01(Mathf.Sqrt((x-c)*(x-c)+(y-c)*(y-c)) / c);
                float a = t < 1f ? Mathf.Cos(t * Mathf.PI * 0.5f) : 0f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0,0,size,size), new Vector2(0.5f,0.5f), size);
    }

    // ------------------------------------------------------------------
    //  Helpers caméra
    // ------------------------------------------------------------------
    private void RefreshCamBounds()
    {
        if (_cam == null) return;
        _camH = _cam.orthographicSize;
        _camW = _camH * (_cam.aspect > 0.001f ? _cam.aspect : 1.7778f);
    }

    // ------------------------------------------------------------------
    //  Helpers UI
    // ------------------------------------------------------------------
    private static void SetAlpha(TextMeshProUGUI t, float a)
    {
        if (t == null) return;
        t.alpha = a;
    }

    private static GameObject MakeUIImage(string name, Transform parent, Color col)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = col;
        return go;
    }

    private static TextMeshProUGUI MakeTMP(string name, Transform parent, string text,
                                            int size, FontStyles style, Color col)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.text = text; t.fontSize = size; t.fontStyle = style;
        t.color = col; t.alignment = TextAlignmentOptions.Center;
        return t;
    }

    private static Button MakeNeonButton(string name, Transform parent, string label,
                                          Color borderCol, Vector2 pos, Vector2 sz)
    {
        GameObject border = MakeUIImage(name + "_Border", parent, borderCol);
        RectTransform brt = border.GetComponent<RectTransform>();
        brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
        brt.pivot     = new Vector2(0.5f, 0.5f);
        brt.sizeDelta = new Vector2(sz.x + 6f, sz.y + 6f);
        brt.anchoredPosition = pos;

        GameObject bg = MakeUIImage(name + "_BG", border.transform, ColPanel);
        StretchRT(bg.GetComponent<RectTransform>(), 3f);

        TextMeshProUGUI txt = MakeTMP(name + "_Text", bg.transform, label,
                                       42, FontStyles.Bold, borderCol);
        StretchRT(txt.GetComponent<RectTransform>());
        txt.raycastTarget = false;

        Button btn = bg.AddComponent<Button>();
        btn.targetGraphic = bg.GetComponent<Image>();

        ColorBlock cb = btn.colors;
        cb.normalColor      = ColPanel;
        cb.highlightedColor = new Color(borderCol.r*0.25f, borderCol.g*0.25f, borderCol.b*0.25f, 1f);
        cb.pressedColor     = new Color(borderCol.r*0.12f, borderCol.g*0.12f, borderCol.b*0.12f, 1f);
        btn.colors = cb;

        return btn;
    }

    private static void PlaceRT(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot     = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
    }

    private static void StretchRT(RectTransform rt, float m = 0f)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(m, m); rt.offsetMax = new Vector2(-m, -m);
    }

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
}

// ------------------------------------------------------------------
//  Composant de pulsation de la nourriture (pas d'alloc par frame)
// ------------------------------------------------------------------
public class FoodPulse : MonoBehaviour
{
    private Vector3 _baseScale;
    private float   _phase;

    private void Start()
    {
        _baseScale = transform.localScale;
        _phase     = Random.Range(0f, Mathf.PI * 2f);
    }

    private void Update()
    {
        float s = 1f + 0.1f * Mathf.Sin(Time.time * 3f + _phase);
        transform.localScale = _baseScale * s;
    }
}
