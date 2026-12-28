// Assets/_Project/Scripts/Level3Director.cs
// Niveau 3 "Gauntlet" : labyrinthe étendu avec collecte de 4 clés, pièges au sol,
// ennemis spécialisés (Chaser, Patrol, Ambusher) et sortie centrale verrouillée.
// Ajouté automatiquement au chargement de la scène "Level3".
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

#pragma warning disable CS0618

/// <summary>
/// Orchestre la scène "Level3" : labyrinthe Gauntlet, clés, pièges, ennemis et sortie centrale.
/// Ajouté automatiquement au chargement de Level3.
/// </summary>
public class Level3Director : MonoBehaviour
{
    // =========================================================================
    //  1. Ajout automatique au chargement de la scène "Level3"
    // =========================================================================

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void OnRuntimeInit()
    {
        CheckAndBootstrap(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        SceneManager.sceneLoaded -= CheckAndBootstrap;
        SceneManager.sceneLoaded += CheckAndBootstrap;
    }

    private static void CheckAndBootstrap(Scene scene, LoadSceneMode mode)
    {
        if (string.IsNullOrEmpty(scene.name)) return;
        if (!scene.name.Equals("Level3", StringComparison.OrdinalIgnoreCase)) return;

        if (FindFirstObjectByType<Level3Director>() != null) return;

        GameObject directorGo = new GameObject("Level3Director");
        directorGo.AddComponent<Level3Director>();
    }

    // =========================================================================
    //  2. Carte du Niveau 3 "Gauntlet" (25 colonnes x 19 lignes)
    // =========================================================================

    public static readonly string[] Level3Map = new string[]
    {
        "#########################", // 0
        "#K...#...........#.....K#", // 1  (Clé NO à 1,1 - Clé NE à 23,1)
        "#.##.#.###.#.###.#.##.#.#", // 2
        "#....#...#.....#...#....#", // 3
        "#.##.###.#.###.#.###.##.#", // 4
        "#.T......#..E..#......T.#", // 5  (Pièges à 2,5 et 22,5 - Ennemi Chaser à 12,5)
        "#.######.##...##.######.#", // 6
        "#.#......#.....#......#.#", // 7
        "#.#.####.##   ##.####.#.#", // 8
        "#...####.#  X  #.####...#", // 9  (Sortie centrale à 12,9)
        "#.#.####.##   ##.####.#.#", // 10
        "#.#......#.....#......#.#", // 11
        "#.######.##...##.######.#", // 12
        "#.T......#..E..#......T.#", // 13 (Pièges à 2,13 et 22,13 - Ennemi Ambusher à 12,13)
        "#.##.###.#.###.#.###.##.#", // 14
        "#....#...#.....#...#....#", // 15
        "#.##.#.###.#.###.#.##.#.#", // 16
        "#K...#......P......#...K#", // 17 (Clé SO à 1,17 - Clé SE à 23,17 - Joueur à 12,17)
        "#########################"  // 18
    };

    // =========================================================================
    //  3. État du niveau
    // =========================================================================

    private MazeLevel _maze;
    private LevelCompleteScreen _levelCompleteScreen;
    private PlayerController _player;
    private PlayerHealth _playerHealth;

    private int _totalKeys = 4;
    private int _keysCollected = 0;
    private bool _exitUnlocked = false;
    private bool _levelFinished = false;
    private float _trapCooldown = 0f;

    // Objets interactifs
    private readonly List<GameObject> _keyObjects = new List<GameObject>();
    private readonly List<GameObject> _trapObjects = new List<GameObject>();
    private GameObject _exitPortalGo;
    private GameObject _exitBarrierGo;
    private Vector2 _exitCenterWorldPos;

    // Interface
    private GameObject _hudGo;
    private TextMeshProUGUI _keysStatusText;
    private TextMeshProUGUI _bannerText;
    private float _bannerTimer = 0f;

    // Sprites procéduraux
    private static Sprite _keySprite;
    private static Sprite _trapSprite;
    private static Sprite _exitPortalSprite;
    private static Sprite _exitLockSprite;
    private static Sprite _sparkleSprite;

    // Sons de secours synthétisés
    private AudioClip _keyChimeClip;
    private AudioClip _unlockChimeClip;

    // Palette néon
    private static readonly Color ColCyan    = new Color(0f, 0.898f, 1f, 1f);     // #00E5FF
    private static readonly Color ColMagenta = new Color(1f, 0.169f, 0.839f, 1f); // #FF2BD6
    private static readonly Color ColYellow  = new Color(1f, 0.902f, 0f, 1f);     // #FFE600
    private static readonly Color ColRed     = new Color(1f, 0.169f, 0.290f, 1f); // #FF2B4A
    private static readonly Color ColLime    = new Color(182f/255f, 1f, 59f/255f, 1f); // #B6FF3B

    // =========================================================================
    //  Lifecycle
    // =========================================================================

    private void Awake()
    {
        GenerateSprites();
        GenerateAudioClips();

        // 1. Initialiser le MazeLevel avec la carte Level 3 Gauntlet
        EnsureMazeLevel();

        // 2. S'assurer de la présence du LevelCompleteScreen
        EnsureLevelCompleteScreen();
    }

    private void Start()
    {
        _player = FindFirstObjectByType<PlayerController>();
        if (_player != null)
        {
            _playerHealth = _player.GetComponent<PlayerHealth>();
        }

        // 3. Spawner les mécaniques Gauntlet (clés, pièges, sortie centrale, ennemis avancés)
        BuildGauntletMechanics();

        // 4. Interface HUD pour les clés et objectifs
        BuildHUD();
    }

    private void Update()
    {
        if (_trapCooldown > 0f)
        {
            _trapCooldown -= Time.deltaTime;
        }

        // Animation de la bannière
        if (_bannerTimer > 0f)
        {
            _bannerTimer -= Time.deltaTime;
            if (_bannerTimer <= 0f && _bannerText != null)
            {
                _bannerText.gameObject.SetActive(false);
            }
        }

        if (_levelFinished || _player == null) return;

        Vector2 playerPos = _player.transform.position;

        // A. Vérification de la proximité des clés
        CheckKeyPickups(playerPos);

        // B. Vérification des pièges au sol
        CheckTraps(playerPos);

        // C. Vérification de la sortie centrale
        CheckExit(playerPos);
    }

    private void OnDestroy()
    {
        if (_hudGo != null)
        {
            Destroy(_hudGo);
        }
    }

    // =========================================================================
    //  Initialisation du MazeLevel et LevelCompleteScreen
    // =========================================================================

    private void EnsureMazeLevel()
    {
        _maze = FindFirstObjectByType<MazeLevel>();
        if (_maze == null)
        {
            GameObject mazeGo = new GameObject("MazeLevel");
            mazeGo.SetActive(false); // Inactif pour configurer avant Awake()
            _maze = mazeGo.AddComponent<MazeLevel>();
            _maze.mazeMap = Level3Map;
            mazeGo.SetActive(true); // Exécute Awake() et Initialize() avec Level3Map
        }
        else if (_maze.mazeMap == null || _maze.mazeMap.Length == 0 || _maze.mazeMap[0].Length != 25)
        {
            // Réinitialisation si le MazeLevel existait déjà avec une autre carte
            _maze.mazeMap = Level3Map;
            _maze.Initialize();
        }
    }

    private void EnsureLevelCompleteScreen()
    {
        _levelCompleteScreen = FindFirstObjectByType<LevelCompleteScreen>();
        if (_levelCompleteScreen == null)
        {
            GameObject lcsGo = new GameObject("LevelCompleteScreen");
            _levelCompleteScreen = lcsGo.AddComponent<LevelCompleteScreen>();
        }
    }

    // =========================================================================
    //  Construction des éléments spécifiques à "Gauntlet"
    // =========================================================================

    private void BuildGauntletMechanics()
    {
        if (_maze == null) return;

        Transform container = new GameObject("GauntletMechanics").transform;
        container.SetParent(transform, false);

        _totalKeys = 0;
        _keysCollected = 0;
        _keyObjects.Clear();
        _trapObjects.Clear();

        for (int y = 0; y < _maze.Height; y++)
        {
            string row = Level3Map[y];
            for (int x = 0; x < _maze.Width && x < row.Length; x++)
            {
                char c = row[x];
                Vector2 worldPos = _maze.CellToWorld(x, y);

                if (c == 'K')
                {
                    SpawnKey(container, worldPos, x, y);
                }
                else if (c == 'T')
                {
                    SpawnTrap(container, worldPos, x, y);
                }
                else if (c == 'X')
                {
                    _exitCenterWorldPos = worldPos;
                    SpawnExitChamber(container, worldPos);
                }
            }
        }

        // Configuration des comportements ennemis spécialisés
        ConfigureEnemies();
    }

    private void ConfigureEnemies()
    {
        EnemyMazeChase[] mazeEnemies = FindObjectsByType<EnemyMazeChase>(FindObjectsInactive.Include);
        if (mazeEnemies == null || mazeEnemies.Length == 0) return;

        // Premier ennemi (haut) : Chaser direct
        if (mazeEnemies.Length > 0 && mazeEnemies[0] != null)
        {
            mazeEnemies[0].behavior = EnemyMazeChase.BehaviorType.Chaser;
            mazeEnemies[0].speedMultiplier = 1.0f;
        }

        // Deuxième ennemi (bas) : Ambusher (plus rapide, anticipe le mouvement du joueur)
        if (mazeEnemies.Length > 1 && mazeEnemies[1] != null)
        {
            mazeEnemies[1].behavior = EnemyMazeChase.BehaviorType.Ambusher;
            mazeEnemies[1].speedMultiplier = 1.25f;
            SpriteRenderer sr = mazeEnemies[1].GetComponent<SpriteRenderer>();
            if (sr != null) sr.color = new Color(1f, 0.45f, 0.1f, 1f); // Teinte orange néon
        }

        // Spawner 2 patrouilleurs supplémentaires le long des ailes gauche et droite
        if (mazeEnemies.Length > 0 && mazeEnemies[0] != null)
        {
            GameObject baseEnemy = mazeEnemies[0].gameObject;

            // Patrouilleur Aile Gauche (entre 3,3 et 3,15)
            SpawnPatrolEnemy(baseEnemy, new Vector2Int(3, 3), new Vector2Int(3, 15), "EnemyPatrol_Left");

            // Patrouilleur Aile Droite (entre 21,3 et 21,15)
            SpawnPatrolEnemy(baseEnemy, new Vector2Int(21, 3), new Vector2Int(21, 15), "EnemyPatrol_Right");
        }
    }

    private void SpawnPatrolEnemy(GameObject template, Vector2Int cellA, Vector2Int cellB, string name)
    {
        if (template == null || _maze == null) return;

        GameObject clone = Instantiate(template);
        clone.name = name;
        clone.transform.position = _maze.CellToWorld(cellA.x, cellA.y);
        clone.transform.localScale = Vector3.one * _maze.enemyScale;

        // S'assurer que EnemyChase reste présent mais désactivé (règle stricte)
        EnemyChase chase = clone.GetComponent<EnemyChase>();
        if (chase != null) chase.enabled = false;

        EnemyMazeChase mazeChase = clone.GetComponent<EnemyMazeChase>();
        if (mazeChase == null) mazeChase = clone.AddComponent<EnemyMazeChase>();

        mazeChase.behavior = EnemyMazeChase.BehaviorType.Patrol;
        mazeChase.patrolPointA = cellA;
        mazeChase.patrolPointB = cellB;
        mazeChase.speedMultiplier = 1.05f;

        // Teinte magenta néon distinctive pour les patrouilleurs
        SpriteRenderer sr = clone.GetComponent<SpriteRenderer>();
        if (sr != null) sr.color = ColMagenta;
    }

    // =========================================================================
    //  Instanciation des Clés
    // =========================================================================

    private void SpawnKey(Transform parent, Vector2 pos, int gridX, int gridY)
    {
        _totalKeys++;

        GameObject keyGo = new GameObject($"Key_{gridX}_{gridY}");
        keyGo.transform.SetParent(parent, false);
        keyGo.transform.position = pos;

        // Sprite de la clé
        GameObject visualGo = new GameObject("Visual");
        visualGo.transform.SetParent(keyGo.transform, false);
        visualGo.transform.localScale = Vector3.one * 0.48f;

        SpriteRenderer sr = visualGo.AddComponent<SpriteRenderer>();
        sr.sprite = _keySprite;
        sr.color = ColYellow;
        sr.sortingOrder = 2;

        // Halo lumineux doux sous la clé
        GameObject haloGo = new GameObject("Halo");
        haloGo.transform.SetParent(visualGo.transform, false);
        haloGo.transform.localScale = Vector3.one * 1.8f;

        SpriteRenderer haloSr = haloGo.AddComponent<SpriteRenderer>();
        haloSr.sprite = _sparkleSprite;
        haloSr.color = new Color(ColYellow.r, ColYellow.g, ColYellow.b, 0.40f);
        haloSr.sortingOrder = 1;

        // Animation de flottement
        keyGo.AddComponent<BobbingAnimation>();

        _keyObjects.Add(keyGo);
    }

    // =========================================================================
    //  Instanciation des Pièges
    // =========================================================================

    private void SpawnTrap(Transform parent, Vector2 pos, int gridX, int gridY)
    {
        GameObject trapGo = new GameObject($"Trap_{gridX}_{gridY}");
        trapGo.transform.SetParent(parent, false);
        trapGo.transform.position = pos;
        trapGo.transform.localScale = Vector3.one * 0.82f;

        SpriteRenderer sr = trapGo.AddComponent<SpriteRenderer>();
        sr.sprite = _trapSprite;
        sr.color = ColRed;
        sr.sortingOrder = -3;

        // Halo d'avertissement rouge pulsant
        GameObject glowGo = new GameObject("WarningGlow");
        glowGo.transform.SetParent(trapGo.transform, false);
        glowGo.transform.localScale = Vector3.one * 1.5f;

        SpriteRenderer glowSr = glowGo.AddComponent<SpriteRenderer>();
        glowSr.sprite = _sparkleSprite;
        glowSr.color = new Color(ColRed.r, ColRed.g, ColRed.b, 0.25f);
        glowSr.sortingOrder = -4;

        _trapObjects.Add(trapGo);
    }

    // =========================================================================
    //  Chambre de la Sortie Centrale
    // =========================================================================

    private void SpawnExitChamber(Transform parent, Vector2 centerPos)
    {
        // 1. Portail de sortie (initialement inactif, s'active quand toutes les clés sont collectées)
        _exitPortalGo = new GameObject("CenterExitPortal");
        _exitPortalGo.transform.SetParent(parent, false);
        _exitPortalGo.transform.position = centerPos;
        _exitPortalGo.transform.localScale = Vector3.one * 0.95f;

        SpriteRenderer portalSr = _exitPortalGo.AddComponent<SpriteRenderer>();
        portalSr.sprite = _exitPortalSprite;
        portalSr.color = ColCyan;
        portalSr.sortingOrder = 0;

        _exitPortalGo.AddComponent<RotatingPulseAnimation>();
        _exitPortalGo.SetActive(false);

        // 2. Barrière de verrouillage (visible tant que les 4 clés ne sont pas réunies)
        _exitBarrierGo = new GameObject("CenterExitBarrier");
        _exitBarrierGo.transform.SetParent(parent, false);
        _exitBarrierGo.transform.position = centerPos;
        _exitBarrierGo.transform.localScale = Vector3.one * 0.95f;

        SpriteRenderer barrierSr = _exitBarrierGo.AddComponent<SpriteRenderer>();
        barrierSr.sprite = _exitLockSprite;
        barrierSr.color = ColMagenta;
        barrierSr.sortingOrder = 1;

        _exitBarrierGo.SetActive(true);
    }

    // =========================================================================
    //  Interactions : Clés, Pièges et Sortie
    // =========================================================================

    private void CheckKeyPickups(Vector2 playerPos)
    {
        float pickupDistSq = 0.55f * 0.55f;

        for (int i = _keyObjects.Count - 1; i >= 0; i--)
        {
            GameObject kGo = _keyObjects[i];
            if (kGo == null)
            {
                _keyObjects.RemoveAt(i);
                continue;
            }

            Vector2 kPos = kGo.transform.position;
            if ((kPos - playerPos).sqrMagnitude <= pickupDistSq)
            {
                CollectKey(kGo, i);
            }
        }
    }

    private void CollectKey(GameObject keyGo, int index)
    {
        _keyObjects.RemoveAt(index);
        _keysCollected++;

        // Son de collecte
        PlayEatSound();

        // Points
        if (GameManager.Instance != null)
        {
            GameManager.Instance.AddScore(100);
        }

        // Effet de particules d'étoiles
        SpawnPickupSparkles(keyGo.transform.position, ColYellow);

        Destroy(keyGo);

        UpdateHUD();

        // Vérification du déverrouillage de la sortie
        if (_keysCollected >= _totalKeys && !_exitUnlocked)
        {
            UnlockCenterExit();
        }
        else
        {
            ShowBanner($"KEY COLLECTED! ({_keysCollected}/{_totalKeys})", 2.0f);
        }
    }

    private void CheckTraps(Vector2 playerPos)
    {
        if (_trapCooldown > 0f) return;
        if (_playerHealth == null || _playerHealth.IsDead) return;

        float trapRadiusSq = 0.48f * 0.48f;

        for (int i = 0; i < _trapObjects.Count; i++)
        {
            GameObject tGo = _trapObjects[i];
            if (tGo == null) continue;

            Vector2 tPos = tGo.transform.position;
            if ((tPos - playerPos).sqrMagnitude <= trapRadiusSq)
            {
                TriggerTrapDamage();
                break;
            }
        }
    }

    private void TriggerTrapDamage()
    {
        _trapCooldown = 1.0f; // 1 seconde d'invulnérabilité contre les pièges pour éviter les dégâts instantanés par frame

        if (_playerHealth != null)
        {
            _playerHealth.TakeDamage(1);
        }

        PlayHitSound();

        if (_player != null)
        {
            SpawnPickupSparkles(_player.transform.position, ColRed);
        }
    }

    private void CheckExit(Vector2 playerPos)
    {
        float exitRadiusSq = 0.65f * 0.65f;
        float distSq = (_exitCenterWorldPos - playerPos).sqrMagnitude;

        if (distSq <= exitRadiusSq)
        {
            if (_exitUnlocked)
            {
                CompleteGauntletLevel();
            }
            else if (_bannerTimer <= 0.1f)
            {
                ShowBanner($"CENTER EXIT LOCKED! NEED ALL {_totalKeys} KEYS ({_keysCollected}/{_totalKeys})", 2.0f);
            }
        }
    }

    private void UnlockCenterExit()
    {
        _exitUnlocked = true;

        if (_exitBarrierGo != null) _exitBarrierGo.SetActive(false);
        if (_exitPortalGo != null) _exitPortalGo.SetActive(true);

        PlayUnlockSound();

        // Éclats lumineux autour du portail
        SpawnPickupSparkles(_exitCenterWorldPos, ColCyan);

        ShowBanner("ALL KEYS COLLECTED! REACH THE CENTER PORTAL!", 4.0f);
    }

    private void CompleteGauntletLevel()
    {
        if (_levelFinished) return;
        _levelFinished = true;

        // Désactivation des contrôles
        if (_player != null)
        {
            _player.enabled = false;
            Rigidbody2D prb = _player.GetComponent<Rigidbody2D>();
            if (prb != null) prb.linearVelocity = Vector2.zero;
        }

        PlayLevelCompleteSound();

        // Déclenchement de l'écran LevelComplete
        if (_levelCompleteScreen != null)
        {
            _levelCompleteScreen.ShowLevelComplete();
        }
    }

    // =========================================================================
    //  Effets et Particules procédurales
    // =========================================================================

    private void SpawnPickupSparkles(Vector2 center, Color col)
    {
        int count = 6;
        for (int i = 0; i < count; i++)
        {
            float angle = i * (360f / count) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

            GameObject pGo = new GameObject("Sparkle");
            pGo.transform.position = center;
            pGo.transform.localScale = Vector3.one * 0.22f;

            SpriteRenderer sr = pGo.AddComponent<SpriteRenderer>();
            sr.sprite = _sparkleSprite;
            sr.color = col;
            sr.sortingOrder = 10;

            StartCoroutine(AnimateSparkle(pGo, sr, dir, 2.8f, 0.35f));
        }
    }

    private IEnumerator AnimateSparkle(GameObject go, SpriteRenderer sr, Vector2 dir, float speed, float duration)
    {
        float elapsed = 0f;
        Vector3 start = go.transform.position;
        Color c = sr.color;

        while (elapsed < duration)
        {
            if (go == null) yield break;
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            go.transform.position = start + (Vector3)(dir * (speed * t));
            sr.color = new Color(c.r, c.g, c.b, (1f - t) * c.a);
            yield return null;
        }

        if (go != null) Destroy(go);
    }

    // =========================================================================
    //  Sons (compatibles AudioManager et synthèse de secours)
    // =========================================================================

    private void PlayEatSound()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Play(AudioManager.SoundId.Eat);
        }
        else if (_keyChimeClip != null)
        {
            AudioSource.PlayClipAtPoint(_keyChimeClip, Camera.main != null ? Camera.main.transform.position : Vector3.zero, 0.7f);
        }
    }

    private void PlayHitSound()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Play(AudioManager.SoundId.Hit);
        }
    }

    private void PlayUnlockSound()
    {
        if (_unlockChimeClip != null)
        {
            AudioSource.PlayClipAtPoint(_unlockChimeClip, Camera.main != null ? Camera.main.transform.position : Vector3.zero, 0.8f);
        }
    }

    private void PlayLevelCompleteSound()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Play(AudioManager.SoundId.LevelComplete);
        }
    }

    // =========================================================================
    //  Interface Visuelle (HUD)
    // =========================================================================

    private void BuildHUD()
    {
        _hudGo = new GameObject("Level3HUD");
        Canvas canvas = _hudGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 92;

        CanvasScaler scaler = _hudGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        // Panneau en haut à droite pour le statut des clés
        GameObject badgeGo = new GameObject("KeysBadge");
        badgeGo.transform.SetParent(_hudGo.transform, false);

        RectTransform badgeRect = badgeGo.AddComponent<RectTransform>();
        badgeRect.anchorMin = new Vector2(1f, 1f);
        badgeRect.anchorMax = new Vector2(1f, 1f);
        badgeRect.pivot = new Vector2(1f, 1f);
        badgeRect.anchoredPosition = new Vector2(-40f, -40f);
        badgeRect.sizeDelta = new Vector2(280f, 70f);

        Image badgeBg = badgeGo.AddComponent<Image>();
        badgeBg.sprite = _exitLockSprite;
        badgeBg.color = new Color(0.04f, 0.04f, 0.12f, 0.85f);
        badgeBg.raycastTarget = false;

        // Texte des clés
        GameObject textGo = new GameObject("KeysText");
        textGo.transform.SetParent(badgeGo.transform, false);

        RectTransform textRect = textGo.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(15f, 5f);
        textRect.offsetMax = new Vector2(-15f, -5f);

        _keysStatusText = textGo.AddComponent<TextMeshProUGUI>();
        _keysStatusText.fontSize = 24f;
        _keysStatusText.fontStyle = FontStyles.Bold;
        _keysStatusText.alignment = TextAlignmentOptions.Center;
        _keysStatusText.raycastTarget = false;

        // Bannière centrale pour les alertes ("KEY COLLECTED", "EXIT UNLOCKED")
        GameObject bannerGo = new GameObject("CentralBanner");
        bannerGo.transform.SetParent(_hudGo.transform, false);

        RectTransform bannerRect = bannerGo.AddComponent<RectTransform>();
        bannerRect.anchorMin = new Vector2(0.5f, 0.5f);
        bannerRect.anchorMax = new Vector2(0.5f, 0.5f);
        bannerRect.pivot = new Vector2(0.5f, 0.5f);
        bannerRect.anchoredPosition = new Vector2(0f, 180f);
        bannerRect.sizeDelta = new Vector2(800f, 60f);

        _bannerText = bannerGo.AddComponent<TextMeshProUGUI>();
        _bannerText.fontSize = 28f;
        _bannerText.fontStyle = FontStyles.Bold;
        _bannerText.color = ColCyan;
        _bannerText.alignment = TextAlignmentOptions.Center;
        _bannerText.raycastTarget = false;
        bannerGo.SetActive(false);

        UpdateHUD();
    }

    private void UpdateHUD()
    {
        if (_keysStatusText == null) return;

        if (_exitUnlocked)
        {
            _keysStatusText.text = "<color=#00E5FF>EXIT OPEN!</color>\n<size=18><color=#B6FF3B>REACH CENTER</color></size>";
        }
        else
        {
            _keysStatusText.text = $"<color=#FFE600>KEYS : {_keysCollected} / {_totalKeys}</color>\n<size=16><color=#7A9BB8>COLLECT ALL TO UNLOCK</color></size>";
        }
    }

    private void ShowBanner(string message, float duration)
    {
        if (_bannerText == null) return;
        _bannerText.text = message;
        _bannerText.gameObject.SetActive(true);
        _bannerTimer = duration;
    }

    // =========================================================================
    //  Génération des Sprites par Code (Texture2D)
    // =========================================================================

    private static void GenerateSprites()
    {
        if (_keySprite == null) _keySprite = CreateKeySprite();
        if (_trapSprite == null) _trapSprite = CreateTrapSprite();
        if (_exitPortalSprite == null) _exitPortalSprite = CreateExitPortalSprite();
        if (_exitLockSprite == null) _exitLockSprite = CreateExitLockSprite();
        if (_sparkleSprite == null) _sparkleSprite = CreateSparkleSprite();
    }

    private static Sprite CreateKeySprite()
    {
        int size = 16;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color c = Color.white;
        Color clear = Color.clear;
        Color[] pixels = new Color[size * size];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = clear;

        // Anneau en haut (y: 10 à 14, x: 5 à 10)
        for (int y = 10; y <= 14; y++)
        {
            for (int x = 5; x <= 10; x++)
            {
                bool isBorder = (y == 10 || y == 14 || x == 5 || x == 10);
                if (isBorder) pixels[y * size + x] = c;
            }
        }

        // Tige vers le bas (x: 7-8, y: 3 à 9)
        for (int y = 3; y <= 9; y++)
        {
            pixels[y * size + 7] = c;
            pixels[y * size + 8] = c;
        }

        // Dents de la clé (x: 9 à 11, y: 3 et 6)
        pixels[3 * size + 9] = c;
        pixels[3 * size + 10] = c;
        pixels[6 * size + 9] = c;

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
    }

    private static Sprite CreateTrapSprite()
    {
        int size = 16;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] pixels = new Color[size * size];
        Color borderCol = new Color(1f, 0.169f, 0.290f, 1f); // Rouge néon
        Color innerCol = new Color(0.12f, 0.04f, 0.08f, 0.85f);
        Color spikeCol = new Color(1f, 0.35f, 0.45f, 1f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                if (x == 0 || x == size - 1 || y == 0 || y == size - 1)
                {
                    pixels[y * size + x] = borderCol;
                }
                else
                {
                    // Motifs de piques / croix au centre
                    bool isSpike = (x == y || x == (size - 1 - y) || (x >= 6 && x <= 9 && y >= 6 && y <= 9));
                    pixels[y * size + x] = isSpike ? spikeCol : innerCol;
                }
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
    }

    private static Sprite CreateExitPortalSprite()
    {
        int size = 32;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] pixels = new Color[size * size];
        Vector2 center = new Vector2(15.5f, 15.5f);
        float rMax = 14.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), center);
                if (d <= rMax)
                {
                    float ring = Mathf.Sin(d * 1.8f);
                    float alpha = Mathf.Clamp01(1f - (d / rMax));
                    pixels[y * size + x] = new Color(0f, 0.898f, 1f, alpha * (0.6f + ring * 0.4f));
                }
                else
                {
                    pixels[y * size + x] = Color.clear;
                }
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
    }

    private static Sprite CreateExitLockSprite()
    {
        int size = 32;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] pixels = new Color[size * size];
        Vector2 center = new Vector2(15.5f, 15.5f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), center);
                if (d >= 12f && d <= 15f)
                {
                    pixels[y * size + x] = new Color(1f, 0.169f, 0.839f, 0.95f); // Cercle barrière magenta
                }
                else if (d < 12f)
                {
                    pixels[y * size + x] = new Color(0.08f, 0.04f, 0.15f, 0.70f);
                }
                else
                {
                    pixels[y * size + x] = Color.clear;
                }
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
    }

    private static Sprite CreateSparkleSprite()
    {
        int size = 16;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] pixels = new Color[size * size];
        Vector2 center = new Vector2(7.5f, 7.5f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), center);
                float a = Mathf.Clamp01(1f - (d / 7.5f));
                pixels[y * size + x] = new Color(1f, 1f, 1f, a * a);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
    }

    // =========================================================================
    //  Synthèse Sonore Procédurale de Secours
    // =========================================================================

    private void GenerateAudioClips()
    {
        _keyChimeClip = CreateToneClip(1050f, 1400f, 0.15f);
        _unlockChimeClip = CreateToneClip(520f, 1040f, 0.35f);
    }

    private static AudioClip CreateToneClip(float startFreq, float endFreq, float duration)
    {
        int sampleRate = 44100;
        int count = (int)(sampleRate * duration);
        float[] samples = new float[count];
        float phase = 0f;

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / count;
            float freq = Mathf.Lerp(startFreq, endFreq, t);
            phase += 2f * Mathf.PI * freq / sampleRate;
            float env = Mathf.Sin(t * Mathf.PI);
            samples[i] = Mathf.Sin(phase) * env;
        }

        AudioClip clip = AudioClip.Create("Chime", count, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    // =========================================================================
    //  Petits composants d'animation visuelle
    // =========================================================================

    private class BobbingAnimation : MonoBehaviour
    {
        private Vector3 _basePos;
        private float _seed;

        private void Start()
        {
            _basePos = transform.position;
            _seed = UnityEngine.Random.value * 10f;
        }

        private void Update()
        {
            float offset = Mathf.Sin((Time.time + _seed) * 3.5f) * 0.08f;
            transform.position = _basePos + new Vector3(0f, offset, 0f);
        }
    }

    private class RotatingPulseAnimation : MonoBehaviour
    {
        private void Update()
        {
            transform.Rotate(0f, 0f, 45f * Time.deltaTime);
            float scale = 0.95f + Mathf.PingPong(Time.time * 0.8f, 0.12f);
            transform.localScale = Vector3.one * scale;
        }
    }
}
