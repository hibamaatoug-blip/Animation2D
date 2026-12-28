using System.Collections;
using UnityEngine;
using TMPro;

/// <summary>
/// Gestionnaire central de la partie : gestion du score, affichage UI et boucle de spawn.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [SerializeField] private TextMeshProUGUI scoreText;

    public int maxFoodOnScreen = 8;
    public float spawnInterval = 1.5f;
    public float edgeMargin = 1.5f;
    public float minDistanceFromPlayer = 2f;
    public float maxPlayerScale = 3.5f;
    public Color foodColor = new Color(0.224f, 1f, 0.078f, 1f); // Vert neon (#39FF14)
    public bool showDebugGUI = false;

    public int Score { get; private set; }
    public int FoodEaten { get; private set; }

    private Transform playerTransform;
    private Vector3 initialPlayerScale = new Vector3(2f, 2f, 1f);
    private Transform foodContainer;
    private Sprite foodSprite;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Start()
    {
        PlayerController pc = FindFirstObjectByType<PlayerController>();
        if (pc != null)
        {
            playerTransform = pc.transform;
            initialPlayerScale = playerTransform.localScale;
        }

        foodSprite = CreateCircleSprite();
        GetFoodContainer();

        UpdateScoreText();
        StartCoroutine(SpawnRoutine());
    }

    /// <summary>
    /// Ajoute des points au score et rafraichit l'affichage. Ne sauvegarde rien.
    /// </summary>
    public void AddScore(int amount)
    {
        Score += amount;
        UpdateScoreText();
    }

    /// <summary>
    /// Definit directement la valeur du score (utilise pour le chargement d'une sauvegarde).
    /// </summary>
    public void SetScore(int value)
    {
        Score = value;
        UpdateScoreText();
    }

    /// <summary>
    /// Met a jour l'element TextMeshPro affiche a l'ecran.
    /// </summary>
    private void UpdateScoreText()
    {
        if (scoreText != null)
        {
            scoreText.text = "SCORE  " + Score;
        }
    }

    /// <summary>
    /// Methode de retrocompatibilite pour FoodPickup.
    /// </summary>
    public void OnFoodEaten(FoodPickup food)
    {
        if (food != null)
        {
            AddScore(food.points);
            FoodEaten++;
        }

        if (playerTransform == null)
        {
            PlayerController pc = FindFirstObjectByType<PlayerController>();
            if (pc != null)
            {
                playerTransform = pc.transform;
                initialPlayerScale = playerTransform.localScale;
            }
        }

        if (playerTransform != null)
        {
            float grow = (food != null) ? food.growAmount : 0.1f;
            Vector3 currentScale = playerTransform.localScale;
            float newScaleX = Mathf.Min(currentScale.x + grow, maxPlayerScale);
            float newScaleY = Mathf.Min(currentScale.y + grow, maxPlayerScale);
            playerTransform.localScale = new Vector3(newScaleX, newScaleY, 1f);
        }
    }

    public void ResetGrowth()
    {
        if (playerTransform != null)
        {
            playerTransform.localScale = initialPlayerScale;
        }
    }

    private Transform GetFoodContainer()
    {
        if (foodContainer == null)
        {
            GameObject containerGo = GameObject.Find("FoodContainer");
            if (containerGo == null)
            {
                containerGo = new GameObject("FoodContainer");
            }
            foodContainer = containerGo.transform;
        }
        return foodContainer;
    }

    private Sprite CreateCircleSprite()
    {
        int size = 16;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;

        Color[] pixels = new Color[size * size];
        float radiusSqr = 7.5f * 7.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) - (size / 2f);
                float dy = (y + 0.5f) - (size / 2f);

                if ((dx * dx) + (dy * dy) <= radiusSqr)
                {
                    pixels[y * size + x] = Color.white;
                }
                else
                {
                    pixels[y * size + x] = Color.clear;
                }
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();

        return Sprite.Create(
            texture,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            32f
        );
    }

    private IEnumerator SpawnRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(Mathf.Max(0.1f, spawnInterval));

            Transform container = GetFoodContainer();
            if (container != null && container.childCount < maxFoodOnScreen)
            {
                TrySpawnFood();
            }
        }
    }

    private void TrySpawnFood()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        float camHeight = cam.orthographicSize;
        float camWidth = camHeight * cam.aspect;
        Vector3 camPos = cam.transform.position;

        float effectiveMarginX = Mathf.Min(edgeMargin, camWidth * 0.8f);
        float effectiveMarginY = Mathf.Min(edgeMargin, camHeight * 0.8f);

        float minX = camPos.x - camWidth + effectiveMarginX;
        float maxX = camPos.x + camWidth - effectiveMarginX;
        float minY = camPos.y - camHeight + effectiveMarginY;
        float maxY = camPos.y + camHeight - effectiveMarginY;

        if (minX > maxX || minY > maxY) return;

        if (playerTransform == null)
        {
            PlayerController pc = FindFirstObjectByType<PlayerController>();
            if (pc != null)
            {
                playerTransform = pc.transform;
                initialPlayerScale = playerTransform.localScale;
            }
        }

        Vector2 spawnPos = Vector2.zero;
        bool foundValidPos = false;

        for (int attempt = 0; attempt < 20; attempt++)
        {
            float randX = Random.Range(minX, maxX);
            float randY = Random.Range(minY, maxY);
            Vector2 candidate = new Vector2(randX, randY);

            if (playerTransform != null)
            {
                if (Vector2.Distance(candidate, playerTransform.position) >= minDistanceFromPlayer)
                {
                    spawnPos = candidate;
                    foundValidPos = true;
                    break;
                }
            }
            else
            {
                spawnPos = candidate;
                foundValidPos = true;
                break;
            }
        }

        if (foundValidPos)
        {
            GameObject foodGO = new GameObject("Food");
            foodGO.transform.position = new Vector3(spawnPos.x, spawnPos.y, 0f);
            foodGO.transform.SetParent(GetFoodContainer());

            SpriteRenderer sr = foodGO.AddComponent<SpriteRenderer>();
            sr.sprite = foodSprite;
            sr.color = foodColor;
            sr.sortingOrder = -1;

            CircleCollider2D col = foodGO.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.25f;

            foodGO.AddComponent<FoodPickup>();
        }
    }

    private void OnGUI()
    {
        if (showDebugGUI)
        {
            GUIStyle scoreStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 28,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.UpperRight
            };
            scoreStyle.normal.textColor = Color.white;

            float width = 300f;
            float height = 50f;
            float margin = 20f;
            Rect rect = new Rect(Screen.width - width - margin, margin, width, height);

            GUI.Label(rect, $"Score : {Score}", scoreStyle);
        }
    }
}
