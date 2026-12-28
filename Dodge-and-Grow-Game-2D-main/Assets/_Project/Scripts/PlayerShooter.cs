// Assets/_Project/Scripts/PlayerShooter.cs
// Système de tir de bulles bleues pour le joueur avec visée souris/déplacement,
// interface dynamique, élimination temporaire et réapparition des ennemis.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

#pragma warning disable CS0618 // Obsolescence de FindFirstObjectByType / FindObjectsSortMode en Unity 6.x

/// <summary>
/// Permet au joueur de tirer des bulles bleues pour neutraliser temporairement les ennemis.
/// Ajouté automatiquement au joueur, inutile de le placer à la main.
/// </summary>
public class PlayerShooter : MonoBehaviour
{
    // =========================================================================
    //  1. Ajout automatique au chargement de chaque scène de jeu
    // =========================================================================

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void OnRuntimeInit()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;

        // Vérification de la scène active initiale
        CheckAndAttach(SceneManager.GetActiveScene());
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        CheckAndAttach(scene);
    }

    private static void CheckAndAttach(Scene scene)
    {
        if (string.IsNullOrEmpty(scene.name)) return;

        // Exclure les scènes de menu et de sélection
        if (scene.name.Equals("MainMenu", StringComparison.OrdinalIgnoreCase) ||
            scene.name.Equals("LevelSelect", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        // Ajouté automatiquement au joueur, inutile de le placer à la main.
        PlayerController pc = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
        if (pc != null && pc.GetComponent<PlayerShooter>() == null)
        {
            pc.gameObject.AddComponent<PlayerShooter>();
        }
    }

    // =========================================================================
    //  2. Champs publics réglables
    // =========================================================================

    [Header("Paramètres de Tir")]
    public int maxCharges = 3;
    public float chargeRegenTime = 3f;
    public float shootCooldown = 0.25f;
    public float bulletSpeed = 11f;
    public float bulletLifetime = 1.6f;
    public float bulletScale = 0.45f;
    public int pointsPerKill = 50;
    public float enemyRespawnDelay = 6f;
    public float respawnMinDistance = 5f;

    // =========================================================================
    //  État interne
    // =========================================================================

    private int _currentCharges;
    private float _regenTimer = 0f;
    private float _nextShootTime = 0f;
    private Vector2 _lastMoveDir = Vector2.right;
    private bool _isPlayerDead = false;

    // Composants en cache
    private Rigidbody2D _playerRb;
    private PlayerHealth _playerHealth;
    private MazeLevel _mazeLevel;
    private AudioSource _audioSource;

    // Sons générés par code
    private AudioClip _shootClip;
    private AudioClip _killClip;

    // Sprites partagés générés par code
    private static Sprite _bubbleSprite;
    private static Sprite _bubbleUiSprite;
    private static Sprite _redParticleSprite;
    private static Sprite _blueParticleSprite;
    private static Sprite _whitePixelSprite;

    // Pool de bulles
    private readonly List<Bullet> _bulletPool = new List<Bullet>();
    private const int MaxPoolSize = 5;

    // Suivi des positions de départ des ennemis
    private readonly Dictionary<GameObject, Vector2> _enemyStartPositions = new Dictionary<GameObject, Vector2>();

    // Éléments UI
    private GameObject _hudCanvasGo;
    private Image[] _chargeBubbleImages;
    private RectTransform _barFillRect;
    private TextMeshProUGUI _hintText;
    private float _sceneTimer = 0f;

    // =========================================================================
    //  Cycle de vie Unity
    // =========================================================================

    private void Awake()
    {
        _currentCharges = maxCharges;
        _lastMoveDir = Vector2.right;

        _playerRb = GetComponent<Rigidbody2D>();
        _playerHealth = GetComponent<PlayerHealth>();
        if (_playerHealth == null) _playerHealth = GetComponentInParent<PlayerHealth>();
        if (_playerHealth == null) _playerHealth = GetComponentInChildren<PlayerHealth>();

        // Création d'un AudioSource local sur le joueur
        _audioSource = gameObject.AddComponent<AudioSource>();
        _audioSource.playOnAwake = false;
        _audioSource.volume = 0.5f;
        _audioSource.spatialBlend = 0f;

        // Génération des sons procéduraux
        _shootClip = CreatePopClip();
        _killClip = CreateBurstClip();

        // Génération des textures et sprites
        EnsureSprites();

        // Initialisation du pool d'objets bulles
        InitBulletPool();
    }

    private void Start()
    {
        _mazeLevel = UnityEngine.Object.FindFirstObjectByType<MazeLevel>();

        if (_playerHealth != null)
        {
            _playerHealth.OnDied += HandlePlayerDied;
        }

        // Mémorisation des positions d'origine des ennemis présents dans la scène
        CacheEnemyPositions();

        // Création de l'interface visuelle
        CreateHUD();
    }

    private void Update()
    {
        // 3. Mémorisation de la direction de déplacement
        if (_playerRb != null && _playerRb.linearVelocity.magnitude > 0.1f)
        {
            _lastMoveDir = _playerRb.linearVelocity.normalized;
        }

        // 4. Régénération progressive des charges
        if (_currentCharges < maxCharges)
        {
            _regenTimer += Time.deltaTime;
            if (_regenTimer >= chargeRegenTime)
            {
                _currentCharges++;
                _regenTimer = 0f;
            }
        }
        else
        {
            _regenTimer = 0f;
        }

        // 3 & 4. Détection des entrées utilisateur
        bool shootSpace = false;
        bool shootClick = false;
        Vector2 mouseScreenPos = Vector2.zero;

#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            shootSpace = true;
        }
        if (Mouse.current != null)
        {
            if (Mouse.current.leftButton.wasPressedThisFrame)
            {
                shootClick = true;
            }
            mouseScreenPos = Mouse.current.position.ReadValue();
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Space))
        {
            shootSpace = true;
        }
        if (Input.GetMouseButtonDown(0))
        {
            shootClick = true;
        }
        if (mouseScreenPos == Vector2.zero)
        {
            mouseScreenPos = Input.mousePosition;
        }
#endif

        if (shootSpace)
        {
            TryShoot(_lastMoveDir);
        }
        else if (shootClick)
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 mouseWorld = cam.ScreenToWorldPoint(new Vector3(mouseScreenPos.x, mouseScreenPos.y, -cam.transform.position.z));
                Vector2 aimDir = ((Vector2)mouseWorld - (Vector2)transform.position).normalized;
                if (aimDir.sqrMagnitude > 0.001f)
                {
                    TryShoot(aimDir);
                }
            }
        }

        // Mise à jour de l'affichage
        UpdateHUD();
    }

    private void OnDestroy()
    {
        if (_playerHealth != null)
        {
            _playerHealth.OnDied -= HandlePlayerDied;
        }

        if (_hudCanvasGo != null)
        {
            Destroy(_hudCanvasGo);
        }

        for (int i = 0; i < _bulletPool.Count; i++)
        {
            if (_bulletPool[i] != null)
            {
                Destroy(_bulletPool[i].gameObject);
            }
        }
        _bulletPool.Clear();
    }

    // =========================================================================
    //  4. Logique de tir
    // =========================================================================

    private void TryShoot(Vector2 direction)
    {
        if (Time.timeScale <= 0.0001f) return;
        if (_playerHealth != null && (_playerHealth.CurrentLives <= 0 || _playerHealth.IsDead)) return;
        if (_currentCharges <= 0) return;
        if (Time.time < _nextShootTime) return;

        // Consommation d'une charge
        _currentCharges--;
        _nextShootTime = Time.time + shootCooldown;

        // Position de départ légèrement décalée dans la direction du tir
        Vector2 spawnPos = (Vector2)transform.position + direction.normalized * 0.5f;

        // Récupération d'une bulle dans le pool
        Bullet bullet = GetBulletFromPool();
        if (bullet != null)
        {
            bullet.Init(this, spawnPos, direction.normalized, bulletSpeed, bulletLifetime, bulletScale);
        }

        // 8. Son de pop
        if (_audioSource != null && _shootClip != null)
        {
            _audioSource.PlayOneShot(_shootClip, 0.5f);
        }
    }

    // =========================================================================
    //  5. Gestion du pool de bulles
    // =========================================================================

    private void InitBulletPool()
    {
        for (int i = 0; i < MaxPoolSize; i++)
        {
            Bullet b = CreateBulletInstance();
            b.gameObject.SetActive(false);
            _bulletPool.Add(b);
        }
    }

    private Bullet GetBulletFromPool()
    {
        for (int i = 0; i < _bulletPool.Count; i++)
        {
            if (_bulletPool[i] != null && !_bulletPool[i].gameObject.activeSelf)
            {
                return _bulletPool[i];
            }
        }

        if (_bulletPool.Count < MaxPoolSize + 2)
        {
            Bullet b = CreateBulletInstance();
            _bulletPool.Add(b);
            return b;
        }

        // Recycler la plus ancienne si nécessaire
        if (_bulletPool.Count > 0 && _bulletPool[0] != null)
        {
            _bulletPool[0].Deactivate();
            return _bulletPool[0];
        }

        return null;
    }

    private Bullet CreateBulletInstance()
    {
        GameObject go = new GameObject("Bullet");
        go.transform.localScale = Vector3.one * bulletScale;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = _bubbleSprite;
        sr.color = Color.white;
        sr.sortingOrder = 5;

        Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;

        CircleCollider2D col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.25f;

        Bullet bullet = go.AddComponent<Bullet>();
        return bullet;
    }

    // =========================================================================
    //  6. Élimination et réapparition des ennemis
    // =========================================================================

    public void OnEnemyHitByBullet(GameObject enemyGo, Vector2 hitPos)
    {
        if (enemyGo == null || !enemyGo.activeSelf) return;

        // Effet d'éclatement rouge (8 petits cercles rouges en étoile)
        SpawnEnemyBurstEffect(enemyGo.transform.position);

        // Son d'éclatement
        if (_audioSource != null && _killClip != null)
        {
            _audioSource.PlayOneShot(_killClip, 0.6f);
        }

        // Ajout des points au GameManager
        if (GameManager.Instance != null)
        {
            GameManager.Instance.AddScore(pointsPerKill);
        }

        // Mémorisation de la position d'origine
        if (!_enemyStartPositions.ContainsKey(enemyGo))
        {
            _enemyStartPositions[enemyGo] = enemyGo.transform.position;
        }
        Vector2 startPos = _enemyStartPositions[enemyGo];

        // Désactivation de l'ennemi (ne jamais détruire)
        enemyGo.SetActive(false);

        // Lancement de la coroutine de réapparition
        StartCoroutine(RespawnEnemyRoutine(enemyGo, startPos));
    }

    public void OnBulletHitWall(Vector2 hitPos)
    {
        SpawnWallHitEffect(hitPos);
    }

    private IEnumerator RespawnEnemyRoutine(GameObject enemy, Vector2 startPos)
    {
        yield return new WaitForSeconds(enemyRespawnDelay);

        while (true)
        {
            // Arrêter si joueur mort ou composant détruit
            if (_isPlayerDead || this == null) yield break;

            // Abandonner sans erreur si l'ennemi a été détruit par un autre script
            if (enemy == null) yield break;

            Vector2 playerPos = (Vector2)transform.position;
            float dist = Vector2.Distance(startPos, playerPos);

            bool distOk = dist >= respawnMinDistance;
            bool wallOk = true;

            if (_mazeLevel != null)
            {
                Vector2Int cell = _mazeLevel.WorldToCell(startPos);
                if (_mazeLevel.IsWall(cell))
                {
                    wallOk = false;
                }
            }

            if (distOk && wallOk)
            {
                enemy.transform.position = startPos;

                Rigidbody2D erb = enemy.GetComponent<Rigidbody2D>();
                if (erb != null)
                {
                    erb.linearVelocity = Vector2.zero;
                }

                EnemyChase chase = enemy.GetComponent<EnemyChase>();
                if (chase != null)
                {
                    chase.hasExploded = false;
                }

                enemy.SetActive(true);
                yield break;
            }

            yield return new WaitForSeconds(0.5f);
        }
    }

    private void HandlePlayerDied()
    {
        _isPlayerDead = true;
        StopAllCoroutines();
    }

    private void CacheEnemyPositions()
    {
        EnemyChase[] arenaEnemies = UnityEngine.Object.FindObjectsByType<EnemyChase>(FindObjectsSortMode.None);
        for (int i = 0; i < arenaEnemies.Length; i++)
        {
            if (arenaEnemies[i] != null && !_enemyStartPositions.ContainsKey(arenaEnemies[i].gameObject))
            {
                _enemyStartPositions[arenaEnemies[i].gameObject] = arenaEnemies[i].transform.position;
            }
        }

        EnemyMazeChase[] mazeEnemies = UnityEngine.Object.FindObjectsByType<EnemyMazeChase>(FindObjectsSortMode.None);
        for (int i = 0; i < mazeEnemies.Length; i++)
        {
            if (mazeEnemies[i] != null && !_enemyStartPositions.ContainsKey(mazeEnemies[i].gameObject))
            {
                _enemyStartPositions[mazeEnemies[i].gameObject] = mazeEnemies[i].transform.position;
            }
        }
    }

    // =========================================================================
    //  Effets visuels d'éclatement (sprites et particules temporaires)
    // =========================================================================

    private void SpawnEnemyBurstEffect(Vector3 center)
    {
        if (_redParticleSprite == null)
        {
            _redParticleSprite = CreateRedCircleSprite();
        }

        int count = 8;
        for (int i = 0; i < count; i++)
        {
            float angle = i * (360f / count) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

            GameObject pGo = new GameObject("BurstParticle");
            pGo.transform.position = center;
            pGo.transform.localScale = Vector3.one * 0.28f;

            SpriteRenderer sr = pGo.AddComponent<SpriteRenderer>();
            sr.sprite = _redParticleSprite;
            sr.color = new Color(1f, 0.169f, 0.29f, 1f); // Rouge néon #FF2B4A
            sr.sortingOrder = 10;

            StartCoroutine(AnimateParticle(pGo, sr, dir, 4.2f, 0.4f));
        }
    }

    private void SpawnWallHitEffect(Vector3 center)
    {
        if (_blueParticleSprite == null)
        {
            _blueParticleSprite = CreateBlueParticleSprite();
        }

        int count = 4;
        for (int i = 0; i < count; i++)
        {
            float angle = (i * 90f + 45f) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

            GameObject pGo = new GameObject("WallHitParticle");
            pGo.transform.position = center;
            pGo.transform.localScale = Vector3.one * 0.18f;

            SpriteRenderer sr = pGo.AddComponent<SpriteRenderer>();
            sr.sprite = _blueParticleSprite;
            sr.color = new Color(0.31f, 0.765f, 1f, 0.85f); // #4FC3FF
            sr.sortingOrder = 10;

            StartCoroutine(AnimateParticle(pGo, sr, dir, 2.5f, 0.2f));
        }
    }

    private IEnumerator AnimateParticle(GameObject pGo, SpriteRenderer sr, Vector2 dir, float speed, float duration)
    {
        float elapsed = 0f;
        Vector3 startPos = pGo.transform.position;
        Color startColor = sr.color;

        while (elapsed < duration)
        {
            if (pGo == null) yield break;

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            pGo.transform.position = startPos + (Vector3)(dir * (speed * t));
            sr.color = new Color(startColor.r, startColor.g, startColor.b, (1f - t) * startColor.a);

            yield return null;
        }

        if (pGo != null)
        {
            Destroy(pGo);
        }
    }

    // =========================================================================
    //  7. Interface HUD (Canvas Screen Space - Overlay, raycastTarget = false)
    // =========================================================================

    private void CreateHUD()
    {
        _hudCanvasGo = new GameObject("PlayerShooter_HUD");
        Canvas canvas = _hudCanvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 91;

        CanvasScaler scaler = _hudCanvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        GameObject panelGo = new GameObject("HUD_Panel");
        panelGo.transform.SetParent(_hudCanvasGo.transform, false);

        RectTransform panelRect = panelGo.AddComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0f, 0f);
        panelRect.anchorMax = new Vector2(0f, 0f);
        panelRect.pivot = new Vector2(0f, 0f);
        panelRect.anchoredPosition = new Vector2(60f, 40f);
        panelRect.sizeDelta = new Vector2(250f, 100f);

        // Rangée de bulles bleues
        _chargeBubbleImages = new Image[maxCharges];
        float bubbleSpacing = 38f;

        for (int i = 0; i < maxCharges; i++)
        {
            GameObject bGo = new GameObject($"Bubble_{i}");
            bGo.transform.SetParent(panelGo.transform, false);

            RectTransform brt = bGo.AddComponent<RectTransform>();
            brt.anchorMin = new Vector2(0f, 0f);
            brt.anchorMax = new Vector2(0f, 0f);
            brt.pivot = new Vector2(0f, 0f);
            brt.sizeDelta = new Vector2(30f, 30f);
            brt.anchoredPosition = new Vector2(i * bubbleSpacing, 42f);

            Image img = bGo.AddComponent<Image>();
            img.sprite = _bubbleUiSprite;
            img.color = new Color(0.31f, 0.765f, 1f, 1f);
            img.raycastTarget = false;

            _chargeBubbleImages[i] = img;
        }

        // Fine barre sous la rangée montrant la recharge en cours
        float totalBarWidth = (maxCharges * bubbleSpacing) - 8f;

        GameObject barContainerGo = new GameObject("RechargeBar_BG");
        barContainerGo.transform.SetParent(panelGo.transform, false);

        RectTransform barBgRect = barContainerGo.AddComponent<RectTransform>();
        barBgRect.anchorMin = new Vector2(0f, 0f);
        barBgRect.anchorMax = new Vector2(0f, 0f);
        barBgRect.pivot = new Vector2(0f, 0f);
        barBgRect.sizeDelta = new Vector2(totalBarWidth, 4f);
        barBgRect.anchoredPosition = new Vector2(0f, 32f);

        Image barBgImg = barContainerGo.AddComponent<Image>();
        barBgImg.sprite = _whitePixelSprite;
        barBgImg.color = new Color(0.027f, 0.027f, 0.094f, 0.65f); // #070718
        barBgImg.raycastTarget = false;

        GameObject barFillGo = new GameObject("RechargeBar_Fill");
        barFillGo.transform.SetParent(barContainerGo.transform, false);

        _barFillRect = barFillGo.AddComponent<RectTransform>();
        _barFillRect.anchorMin = new Vector2(0f, 0f);
        _barFillRect.anchorMax = new Vector2(0f, 0f);
        _barFillRect.pivot = new Vector2(0f, 0f);
        _barFillRect.sizeDelta = new Vector2(0f, 4f);
        _barFillRect.anchoredPosition = Vector2.zero;

        Image barFillImg = barFillGo.AddComponent<Image>();
        barFillImg.sprite = _whitePixelSprite;
        barFillImg.color = new Color(0f, 0.898f, 1f, 1f); // #00E5FF
        barFillImg.raycastTarget = false;

        // Texte "SPACE / CLICK"
        GameObject textGo = new GameObject("HintText");
        textGo.transform.SetParent(panelGo.transform, false);

        RectTransform textRect = textGo.AddComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0f, 0f);
        textRect.anchorMax = new Vector2(0f, 0f);
        textRect.pivot = new Vector2(0f, 0f);
        textRect.sizeDelta = new Vector2(250f, 30f);
        textRect.anchoredPosition = new Vector2(0f, 0f);

        _hintText = textGo.AddComponent<TextMeshProUGUI>();
        _hintText.text = "SPACE / CLICK";
        _hintText.fontSize = 24f;
        _hintText.color = new Color(0.48f, 0.62f, 0.73f, 1f); // Gris-bleu
        _hintText.alignment = TextAlignmentOptions.Left;
        _hintText.raycastTarget = false;
    }

    private void UpdateHUD()
    {
        if (_chargeBubbleImages == null) return;

        // Mise à jour de l'opacité et de la teinte des bulles
        for (int i = 0; i < _chargeBubbleImages.Length; i++)
        {
            if (_chargeBubbleImages[i] != null)
            {
                if (i < _currentCharges)
                {
                    // Bulle pleine
                    _chargeBubbleImages[i].color = new Color(0.31f, 0.765f, 1f, 1f);
                }
                else
                {
                    // Bulle grisée et à moitié transparente
                    _chargeBubbleImages[i].color = new Color(0.2f, 0.35f, 0.45f, 0.35f);
                }
            }
        }

        // Mise à jour de la barre de recharge
        if (_barFillRect != null)
        {
            float totalBarWidth = (maxCharges * 38f) - 8f;
            if (_currentCharges < maxCharges)
            {
                float progress = Mathf.Clamp01(_regenTimer / chargeRegenTime);
                _barFillRect.sizeDelta = new Vector2(totalBarWidth * progress, 4f);
            }
            else
            {
                _barFillRect.sizeDelta = new Vector2(0f, 4f);
            }
        }

        // Effacement progressif du texte après 8 secondes
        _sceneTimer += Time.deltaTime;
        if (_hintText != null)
        {
            if (_sceneTimer < 8f)
            {
                _hintText.color = new Color(0.48f, 0.62f, 0.73f, 1f);
            }
            else if (_sceneTimer < 10f)
            {
                float alpha = Mathf.Clamp01(1f - ((_sceneTimer - 8f) / 2f));
                _hintText.color = new Color(0.48f, 0.62f, 0.73f, alpha);
            }
            else
            {
                _hintText.gameObject.SetActive(false);
            }
        }
    }

    // =========================================================================
    //  8. Génération procédurale du son (AudioClip.Create)
    // =========================================================================

    private static AudioClip CreatePopClip()
    {
        int sampleRate = 44100;
        float duration = 0.12f;
        int sampleCount = (int)(sampleRate * duration);
        float[] samples = new float[sampleCount];

        float phase = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleCount;
            // Onde sinus qui descend de 900 Hz à 300 Hz
            float freq = Mathf.Lerp(900f, 300f, t);
            phase += 2f * Mathf.PI * freq / sampleRate;

            float val = Mathf.Sin(phase);

            // Enveloppe d'amplitude pour éviter les clics (attaque 5 ms, décroissance douce)
            float env = (t < 0.05f) ? (t / 0.05f) : Mathf.Pow(1f - t, 1.5f);
            samples[i] = val * env;
        }

        AudioClip clip = AudioClip.Create("BubblePop", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip CreateBurstClip()
    {
        int sampleRate = 44100;
        float duration = 0.20f;
        int sampleCount = (int)(sampleRate * duration);
        float[] samples = new float[sampleCount];

        float phase = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleCount;
            // Onde plus grave descendant de 450 Hz à 120 Hz
            float freq = Mathf.Lerp(450f, 120f, t);
            phase += 2f * Mathf.PI * freq / sampleRate;

            float val = Mathf.Sin(phase) * 0.7f + Mathf.Sin(phase * 0.5f) * 0.3f;
            float noise = (UnityEngine.Random.value * 2f - 1f) * 0.25f * (1f - t);
            val += noise;

            float env = (t < 0.04f) ? (t / 0.04f) : Mathf.Pow(1f - t, 2f);
            samples[i] = Mathf.Clamp(val * env, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("EnemyBurst", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    // =========================================================================
    //  Génération procédurale des textures et sprites (Texture2D)
    // =========================================================================

    private static void EnsureSprites()
    {
        if (_bubbleSprite == null) _bubbleSprite = CreateBubbleTextureSprite();
        if (_bubbleUiSprite == null) _bubbleUiSprite = CreateBubbleTextureSprite();
        if (_redParticleSprite == null) _redParticleSprite = CreateRedCircleSprite();
        if (_blueParticleSprite == null) _blueParticleSprite = CreateBlueParticleSprite();
        if (_whitePixelSprite == null) _whitePixelSprite = CreateWhitePixelSprite();
    }

    private static Sprite CreateBubbleTextureSprite()
    {
        int size = 32;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] pixels = new Color[size * size];
        Vector2 center = new Vector2(15.5f, 15.5f);
        float radius = 13.5f;
        Vector2 highlightCenter = new Vector2(11.5f, 19.5f);
        float highlightRadius = 3.5f;

        Color baseColor = new Color(0.31f, 0.765f, 1f, 0.92f); // #4FC3FF
        Color rimColor = new Color(0f, 0.898f, 1f, 0.45f);      // #00E5FF
        Color whiteReflect = new Color(1f, 1f, 1f, 0.95f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 pos = new Vector2(x, y);
                float dist = Vector2.Distance(pos, center);

                if (dist <= radius)
                {
                    float distHighlight = Vector2.Distance(pos, highlightCenter);
                    if (distHighlight <= highlightRadius)
                    {
                        float factor = 1f - (distHighlight / highlightRadius);
                        pixels[y * size + x] = Color.Lerp(baseColor, whiteReflect, factor * 0.85f);
                    }
                    else
                    {
                        float rim = dist / radius;
                        if (rim > 0.8f)
                        {
                            pixels[y * size + x] = Color.Lerp(baseColor, rimColor, (rim - 0.8f) * 5f);
                        }
                        else
                        {
                            pixels[y * size + x] = baseColor;
                        }
                    }
                }
                else if (dist <= radius + 1.2f)
                {
                    float alpha = (radius + 1.2f - dist) / 1.2f;
                    pixels[y * size + x] = new Color(rimColor.r, rimColor.g, rimColor.b, rimColor.a * alpha);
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

    private static Sprite CreateRedCircleSprite()
    {
        int size = 16;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] pixels = new Color[size * size];
        Vector2 center = new Vector2(7.5f, 7.5f);
        float radius = 6.5f;
        Color red = new Color(1f, 0.169f, 0.29f, 1f); // #FF2B4A

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), center);
                pixels[y * size + x] = (dist <= radius) ? red : Color.clear;
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
    }

    private static Sprite CreateBlueParticleSprite()
    {
        int size = 12;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] pixels = new Color[size * size];
        Vector2 center = new Vector2(5.5f, 5.5f);
        float radius = 4.5f;
        Color blue = new Color(0.31f, 0.765f, 1f, 1f); // #4FC3FF

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), center);
                pixels[y * size + x] = (dist <= radius) ? blue : Color.clear;
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
    }

    private static Sprite CreateWhitePixelSprite()
    {
        Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
    }
}

// =============================================================================
//  5. Classe Bullet (dans le même fichier)
// =============================================================================

/// <summary>
/// Composant attaché au GameObject de chaque bulle de tir.
/// </summary>
public class Bullet : MonoBehaviour
{
    private PlayerShooter _shooter;
    private Rigidbody2D _rb;
    private float _spawnTime;
    private float _lifetime;
    private bool _active = false;

    public void Init(PlayerShooter shooter, Vector2 pos, Vector2 dir, float speed, float lifetime, float scale)
    {
        _shooter = shooter;
        _lifetime = lifetime;
        _spawnTime = Time.time;
        _active = true;

        transform.position = pos;
        transform.localScale = Vector3.one * scale;
        gameObject.SetActive(true);

        if (_rb == null) _rb = GetComponent<Rigidbody2D>();
        if (_rb != null)
        {
            _rb.linearVelocity = dir * speed;
        }
    }

    private void Update()
    {
        if (!_active) return;
        if (Time.time >= _spawnTime + _lifetime)
        {
            Deactivate();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!_active || other == null) return;

        // Ignore le joueur
        if (other.CompareTag("Player") || other.GetComponentInParent<PlayerController>() != null)
        {
            return;
        }

        // Ignore la nourriture
        if (other.isTrigger)
        {
            string colName = other.gameObject.name;
            if (colName.Contains("Food") || other.GetComponent<Food>() != null || other.GetComponent<FoodPickup>() != null)
            {
                return;
            }
        }

        // a. Ennemi (EnemyChase ou EnemyMazeChase)
        EnemyChase chase = other.GetComponentInParent<EnemyChase>();
        EnemyMazeChase mazeChase = other.GetComponentInParent<EnemyMazeChase>();

        GameObject enemyGo = null;
        if (chase != null && chase.gameObject.activeInHierarchy)
        {
            enemyGo = chase.gameObject;
        }
        else if (mazeChase != null && mazeChase.gameObject.activeInHierarchy)
        {
            enemyGo = mazeChase.gameObject;
        }

        if (enemyGo != null)
        {
            if (_shooter != null)
            {
                _shooter.OnEnemyHitByBullet(enemyGo, transform.position);
            }
            Deactivate();
            return;
        }

        // b. Obstacle solide / mur (non-trigger et pas le joueur)
        if (!other.isTrigger)
        {
            if (_shooter != null)
            {
                _shooter.OnBulletHitWall(transform.position);
            }
            Deactivate();
            return;
        }
    }

    public void Deactivate()
    {
        _active = false;
        if (_rb != null)
        {
            _rb.linearVelocity = Vector2.zero;
        }
        gameObject.SetActive(false);
    }
}
