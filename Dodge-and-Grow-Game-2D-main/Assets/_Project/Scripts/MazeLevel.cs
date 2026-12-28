// Assets/_Project/Scripts/MazeLevel.cs
// Construction et rendu visuel du labyrinthe pixel-art néon pour "Dodge and Grow" (Unity 6).
// Murs sombres avec traits et halos cyan, points vert-jaune avec halos doux, et collisions ajustées.
// Les méthodes publiques (IsWall, WorldToCell, CellToWorld, Width, Height) sont utilisées par EnemyMazeChase.
using System.Collections.Generic;
using UnityEngine;

public class MazeLevel : MonoBehaviour
{
    [Header("Maze Configuration")]
    [Tooltip("Taille d'une case de la grille")]
    public float cellSize = 1.0f;

    [Header("Speed")]
    public float playerSpeed = 5f;
    public float enemySpeed = 3.5f;

    [Header("Visual Colors (Inspector)")]
    [Tooltip("Couleur du trait néon sur les bords exposés des murs")]
    public Color wallLineColor = new Color(0f, 0.898f, 1f, 1f); // #00E5FF cyan

    [Tooltip("Couleur de fond sombre des cases murs (opacité 90%)")]
    public Color wallFillColor = new Color(10f / 255f, 16f / 255f, 48f / 255f, 0.90f); // #0A1030

    [Tooltip("Couleur des points (nourriture) et de leur halo")]
    public Color dotColor = new Color(182f / 255f, 1f, 59f / 255f, 1f); // #B6FF3B vert-jaune

    [Header("Visual Scales")]
    [Tooltip("Taille visuelle du joueur")]
    public float playerScale = 0.7f;

    [Tooltip("Taille visuelle des ennemis")]
    public float enemyScale = 0.7f;

    [Header("Camera")]
    public float cameraMargin = 1.5f;

    [Header("Maze Layout (Optionnel - génère un labyrinthe par défaut si vide)")]
    public string[] mazeMap;

    [Header("Events")]
    [Tooltip("Déclenché lorsque tous les points de nourriture du labyrinthe ont été mangés")]
    public System.Action OnAllFoodEaten;

    private int _remainingDots = 0;
    private bool _initialized = false;

    // Sprites partagés générés par code (aucun fichier image sur disque)
    private static Sprite _squareSprite;
    private static Sprite _dotSprite;
    private static Sprite _haloSprite;

    // ------------------------------------------------------------------
    //  Propriétés publiques pour EnemyMazeChase et LevelCompleteScreen
    // ------------------------------------------------------------------
    public int Width  { get; private set; }
    public int Height { get; private set; }

    // ------------------------------------------------------------------
    //  Lifecycle
    // ------------------------------------------------------------------
    private void Awake()
    {
        Initialize();
    }

    private void Start()
    {
        // Si Awake a déjà tout fait, Initialize() ne s'exécute pas deux fois.
        Initialize();
    }

    private void OnDestroy()
    {
        OnAllFoodEaten -= HandleLevelComplete;
    }

    // ------------------------------------------------------------------
    //  Initialisation unique (appelable depuis Awake, Start, ou LevelBootstrap)
    // ------------------------------------------------------------------
    public void Initialize()
    {
        if (_initialized) return;
        _initialized = true;

        OnAllFoodEaten += HandleLevelComplete;

        InitDefaultMapIfNeeded();
        Height = mazeMap.Length;
        Width  = mazeMap[0].Length;

        GenerateSprites();

        // Désactive les Walls existants dans la scène (le labyrinthe les remplace)
        GameObject existingWalls = GameObject.Find("Walls");
        if (existingWalls != null) existingWalls.SetActive(false);

        // Camera : voir tout le labyrinthe
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.transform.position = new Vector3(0f, 0f, cam.transform.position.z);
            float halfH = (Height * cellSize) * 0.5f + cameraMargin;
            float halfW = (Width  * cellSize) * 0.5f + cameraMargin;
            float aspect = cam.aspect > 0.001f ? cam.aspect : 1f;
            cam.orthographicSize = Mathf.Max(halfH, halfW / aspect);
        }

        BuildMaze();
        AdjustCollidersAndScales();

        // Arrête le spawn de nourriture aléatoire du GameManager
        if (GameManager.Instance != null)
            GameManager.Instance.maxFoodOnScreen = 0;
    }

    private void HandleLevelComplete()
    {
        AudioManager.Play(AudioManager.SoundId.LevelComplete);
    }

    // ------------------------------------------------------------------
    //  Initialisation de la carte par défaut
    // ------------------------------------------------------------------
    private void InitDefaultMapIfNeeded()
    {
        if (mazeMap != null && mazeMap.Length > 0 && !string.IsNullOrEmpty(mazeMap[0])) return;

        mazeMap = new string[]
        {
            "###################",
            "#E.......#........#",
            "#.##.###.#.###.##.#",
            "#.#.##...#...##.#.#",
            "#.#....#...#....#.#",
            "#...##...P...##...#",
            "#.#....#...#....#.#",
            "#.#.##...#...##.#.#",
            "#.##.###.#.###.##.#",
            "#........#.......E#",
            "###################"
        };
    }

    // ------------------------------------------------------------------
    //  Génération des sprites en mémoire
    // ------------------------------------------------------------------
    private void GenerateSprites()
    {
        if (_squareSprite == null)
        {
            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            _squareSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1);
        }

        if (_dotSprite == null)
        {
            const int res = 16;
            Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            float center = (res - 1) * 0.5f;
            float radius = center;

            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                    tex.SetPixel(x, y, dist <= radius ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            _dotSprite = Sprite.Create(tex, new Rect(0, 0, res, res), new Vector2(0.5f, 0.5f), res);
        }

        if (_haloSprite == null)
        {
            const int res = 32;
            Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            float center = (res - 1) * 0.5f;
            float radius = center;

            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                    float t = Mathf.Clamp01(dist / radius);
                    float alpha = t < 1f ? Mathf.Cos(t * Mathf.PI * 0.5f) : 0f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            _haloSprite = Sprite.Create(tex, new Rect(0, 0, res, res), new Vector2(0.5f, 0.5f), res);
        }
    }

    // ------------------------------------------------------------------
    //  Construction de la grille du labyrinthe
    // ------------------------------------------------------------------
    private void BuildMaze()
    {
        GameObject wallsContainer = new GameObject("MazeWalls");
        wallsContainer.transform.SetParent(transform, false);

        GameObject dotsContainer = new GameObject("MazeDots");
        dotsContainer.transform.SetParent(transform, false);

        // Trouver le player et l'ennemi de base existants dans la scène
        PlayerController playerCtrl = FindAnyObjectByType<PlayerController>();
        EnemyChase baseEnemy = FindAnyObjectByType<EnemyChase>();
        bool baseEnemyUsed = false;

        for (int y = 0; y < Height; y++)
        {
            string row = mazeMap[y];
            for (int x = 0; x < Width && x < row.Length; x++)
            {
                char c = row[x];
                Vector2 pos = CellToWorld(x, y);

                if (c == '#')
                {
                    BuildWallCell(wallsContainer.transform, x, y, pos);
                }
                else if (c == '.')
                {
                    BuildDot(dotsContainer.transform, pos);
                }
                else if (c == 'P')
                {
                    if (playerCtrl != null)
                    {
                        playerCtrl.transform.position = pos;
                        playerCtrl.transform.localScale = Vector3.one * playerScale;

                        // Ajuster la vitesse du joueur
                        Rigidbody2D prb = playerCtrl.GetComponent<Rigidbody2D>();
                        if (prb != null) prb.gravityScale = 0f;

                        // Ajuster la vitesse via le champ speed du PlayerController (s'il existe)
                        var speedField = typeof(PlayerController).GetField("speed",
                            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                        if (speedField != null) speedField.SetValue(playerCtrl, playerSpeed);
                    }
                }
                else if (c == 'E')
                {
                    if (baseEnemy != null && !baseEnemyUsed)
                    {
                        // Premier ennemi : utiliser celui existant
                        baseEnemy.transform.position = pos;
                        baseEnemy.transform.localScale = Vector3.one * enemyScale;
                        baseEnemy.enabled = false; // Désactive la poursuite directe
                        if (baseEnemy.GetComponent<EnemyMazeChase>() == null)
                            baseEnemy.gameObject.AddComponent<EnemyMazeChase>();
                        baseEnemyUsed = true;
                    }
                    else if (baseEnemy != null)
                    {
                        // Ennemis suivants : cloner le premier
                        GameObject clone = Instantiate(baseEnemy.gameObject);
                        clone.name = "EnemyMaze";
                        clone.transform.position = pos;
                        clone.transform.localScale = Vector3.one * enemyScale;
                        EnemyChase cloneChase = clone.GetComponent<EnemyChase>();
                        if (cloneChase != null) cloneChase.enabled = false;
                        if (clone.GetComponent<EnemyMazeChase>() == null)
                            clone.AddComponent<EnemyMazeChase>();
                    }
                }
            }
        }
    }

    // ------------------------------------------------------------------
    //  Case Mur : Fond sombre #0A1030 (90%) + Trait cyan + Lueur extérieure
    // ------------------------------------------------------------------
    private void BuildWallCell(Transform parent, int x, int y, Vector2 worldPos)
    {
        GameObject wallGo = new GameObject($"Wall_{x}_{y}");
        wallGo.transform.SetParent(parent, false);
        wallGo.transform.position = worldPos;

        BoxCollider2D collider = wallGo.AddComponent<BoxCollider2D>();
        collider.size = new Vector2(cellSize, cellSize);

        // 1. Fond sombre de la case
        GameObject fillGo = new GameObject("Fill");
        fillGo.transform.SetParent(wallGo.transform, false);
        fillGo.transform.localScale = new Vector3(cellSize, cellSize, 1f);

        SpriteRenderer fillSr = fillGo.AddComponent<SpriteRenderer>();
        fillSr.sprite = _squareSprite;
        fillSr.color = wallFillColor;
        fillSr.sortingOrder = -5;

        // 2. Détection des côtés exposés
        bool topExposed    = (y == 0 || mazeMap[y - 1][x] != '#');
        bool bottomExposed = (y == Height - 1 || mazeMap[y + 1][x] != '#');
        bool leftExposed   = (x == 0 || mazeMap[y][x - 1] != '#');
        bool rightExposed  = (x == Width - 1 || mazeMap[y][x + 1] != '#');

        float lineThick = 0.05f * cellSize;
        float glowThick = 0.14f * cellSize;
        Color glowColor = new Color(wallLineColor.r, wallLineColor.g, wallLineColor.b, 0.25f);

        if (topExposed)
        {
            Vector2 localPos = new Vector2(0f, (cellSize - lineThick) * 0.5f);
            CreateWallLine(wallGo.transform, localPos, new Vector2(cellSize, glowThick), glowColor, -3);
            CreateWallLine(wallGo.transform, localPos, new Vector2(cellSize, lineThick), wallLineColor, -2);
        }
        if (bottomExposed)
        {
            Vector2 localPos = new Vector2(0f, -(cellSize - lineThick) * 0.5f);
            CreateWallLine(wallGo.transform, localPos, new Vector2(cellSize, glowThick), glowColor, -3);
            CreateWallLine(wallGo.transform, localPos, new Vector2(cellSize, lineThick), wallLineColor, -2);
        }
        if (leftExposed)
        {
            Vector2 localPos = new Vector2(-(cellSize - lineThick) * 0.5f, 0f);
            CreateWallLine(wallGo.transform, localPos, new Vector2(glowThick, cellSize), glowColor, -3);
            CreateWallLine(wallGo.transform, localPos, new Vector2(lineThick, cellSize), wallLineColor, -2);
        }
        if (rightExposed)
        {
            Vector2 localPos = new Vector2((cellSize - lineThick) * 0.5f, 0f);
            CreateWallLine(wallGo.transform, localPos, new Vector2(glowThick, cellSize), glowColor, -3);
            CreateWallLine(wallGo.transform, localPos, new Vector2(lineThick, cellSize), wallLineColor, -2);
        }
    }

    private void CreateWallLine(Transform parent, Vector2 localPos, Vector2 scale, Color color, int sortingOrder)
    {
        GameObject lineGo = new GameObject("Line");
        lineGo.transform.SetParent(parent, false);
        lineGo.transform.localPosition = localPos;
        lineGo.transform.localScale = new Vector3(scale.x, scale.y, 1f);

        SpriteRenderer sr = lineGo.AddComponent<SpriteRenderer>();
        sr.sprite = _squareSprite;
        sr.color = color;
        sr.sortingOrder = sortingOrder;
    }

    // ------------------------------------------------------------------
    //  Point (Food) : Disque vert-jaune + Halo lumineux doux
    // ------------------------------------------------------------------
    private void BuildDot(Transform parent, Vector2 pos)
    {
        _remainingDots++;

        GameObject dotGo = new GameObject("Dot");
        dotGo.transform.SetParent(parent, false);
        dotGo.transform.position = pos;

        FoodPickup fp = dotGo.AddComponent<FoodPickup>();
        fp.points = 10;
        fp.growAmount = 0f;

        dotGo.AddComponent<DotObserver>().level = this;

        CircleCollider2D col = dotGo.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.5f;

        float dotDiameter = 0.22f * cellSize;
        dotGo.transform.localScale = Vector3.one * dotDiameter;

        SpriteRenderer dotSr = dotGo.AddComponent<SpriteRenderer>();
        dotSr.sprite = _dotSprite;
        dotSr.color = dotColor;
        dotSr.sortingOrder = -1;

        GameObject haloGo = new GameObject("Halo");
        haloGo.transform.SetParent(dotGo.transform, false);
        float haloRelativeScale = (0.6f * cellSize) / dotDiameter;
        haloGo.transform.localScale = Vector3.one * haloRelativeScale;

        SpriteRenderer haloSr = haloGo.AddComponent<SpriteRenderer>();
        haloSr.sprite = _haloSprite;
        haloSr.color = new Color(dotColor.r, dotColor.g, dotColor.b, 0.30f);
        haloSr.sortingOrder = -2;
    }

    // ------------------------------------------------------------------
    //  Ajustement des Colliders et Échelles
    // ------------------------------------------------------------------
    private void AdjustCollidersAndScales()
    {
        float targetWorldDiameter = 0.8f * cellSize;
        float targetWorldRadius = targetWorldDiameter * 0.5f;

        // 1. Joueur
        var player = FindAnyObjectByType<PlayerController>();
        if (player != null)
        {
            var col = player.GetComponent<CircleCollider2D>();
            if (col != null)
            {
                float s = Mathf.Max(0.001f, player.transform.localScale.x);
                col.radius = targetWorldRadius / s;
            }
        }

        // 2. Ennemis
        EnemyChase[] enemies = FindObjectsByType<EnemyChase>(FindObjectsInactive.Include);
        foreach (var enemy in enemies)
        {
            if (enemy == null) continue;
            var col = enemy.GetComponent<CircleCollider2D>();
            if (col != null)
            {
                float s = Mathf.Max(0.001f, enemy.transform.localScale.x);
                col.radius = targetWorldRadius / s;
            }
        }
    }

    // ------------------------------------------------------------------
    //  Gestion de la fin du labyrinthe
    // ------------------------------------------------------------------
    public void NotifyDotEaten()
    {
        _remainingDots--;
        if (_remainingDots <= 0)
        {
            OnAllFoodEaten?.Invoke();
        }
    }

    private class DotObserver : MonoBehaviour
    {
        public MazeLevel level;
        private void OnDestroy()
        {
            if (level != null && gameObject.scene.isLoaded)
            {
                level.NotifyDotEaten();
            }
        }
    }

    // ------------------------------------------------------------------
    //  API publique : Coordonnées Grille <-> Monde
    // ------------------------------------------------------------------
    public Vector2 CellToWorld(int x, int y)
    {
        float startX = -(Width * cellSize) * 0.5f + cellSize * 0.5f;
        float startY = (Height * cellSize) * 0.5f - cellSize * 0.5f;
        return new Vector2(startX + x * cellSize, startY - y * cellSize);
    }

    public Vector2Int WorldToCell(Vector2 worldPos)
    {
        float startX = -(Width * cellSize) * 0.5f;
        float startY = (Height * cellSize) * 0.5f;
        int cx = Mathf.FloorToInt((worldPos.x - startX) / cellSize);
        int cy = Mathf.FloorToInt((startY - worldPos.y) / cellSize);
        cx = Mathf.Clamp(cx, 0, Width - 1);
        cy = Mathf.Clamp(cy, 0, Height - 1);
        return new Vector2Int(cx, cy);
    }

    public bool IsWall(Vector2Int cell)
    {
        if (cell.y < 0 || cell.y >= Height || cell.x < 0 || cell.x >= Width) return true;
        return mazeMap[cell.y][cell.x] == '#';
    }
}
