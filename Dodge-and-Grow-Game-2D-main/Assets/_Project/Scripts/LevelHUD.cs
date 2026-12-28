using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class LevelHUD : MonoBehaviour
{
    private TextMeshProUGUI scoreValueText;
    private TextMeshProUGUI livesValueText;
    private TextMeshProUGUI foodValueText;
    private Transform heartsContainer;
    private readonly List<Image> heartImages = new List<Image>();
    private Sprite heartSprite;
    private Sprite appleSprite;

    private GameManager gameManager;
    private PlayerHealth playerHealth;

    private static readonly Color CyanNeon = new Color(0f, 229f / 255f, 1f, 1f); // #00E5FF
    private static readonly Color CyanGlow = new Color(0f, 229f / 255f, 1f, 0.25f);
    private static readonly Color WhiteColor = Color.white;

    private void Start()
    {
        // Génération des sprites par code
        heartSprite = CreateHeartSprite();
        appleSprite = CreateAppleSprite();

        // Références aux gestionnaires de jeu et de vie
        gameManager = GameManager.Instance != null ? GameManager.Instance : FindFirstObjectByType<GameManager>();
        playerHealth = FindFirstObjectByType<PlayerHealth>();

        // Désactivation des affichages temporaires OnGUI
        if (gameManager != null)
        {
            gameManager.showDebugGUI = false;
        }
        if (playerHealth != null)
        {
            playerHealth.showDebugGUI = false;
        }

        BuildHUD();
    }

    private void Update()
    {
        if (gameManager == null)
        {
            gameManager = GameManager.Instance != null ? GameManager.Instance : FindFirstObjectByType<GameManager>();
            if (gameManager != null)
            {
                gameManager.showDebugGUI = false;
            }
        }

        if (playerHealth == null)
        {
            playerHealth = FindFirstObjectByType<PlayerHealth>();
            if (playerHealth != null)
            {
                playerHealth.showDebugGUI = false;
            }
        }

        // Mise à jour du score
        if (gameManager != null && scoreValueText != null)
        {
            scoreValueText.text = gameManager.Score.ToString();
        }

        // Mise à jour de la nourriture mangée
        if (gameManager != null && foodValueText != null)
        {
            foodValueText.text = gameManager.FoodEaten.ToString();
        }

        // Mise à jour des vies et des cœurs
        int currentLives = 3;
        int maxLives = 3;
        if (playerHealth != null)
        {
            currentLives = playerHealth.CurrentLives;
            maxLives = Mathf.Max(1, playerHealth.maxLives);
        }

        if (livesValueText != null)
        {
            livesValueText.text = currentLives.ToString();
        }

        UpdateHearts(currentLives, maxLives);
    }

    private void BuildHUD()
    {
        // 1. Canvas Screen Space - Overlay
        GameObject canvasGo = new GameObject("LevelHUDCanvas");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        // 2. Cadre néon (4 rectangles fins avec lueur derrière)
        CreateNeonFrame(canvasGo.transform);

        // 3. Section SCORE (haut gauche)
        CreateText(canvasGo.transform, "SCORE", 40f, CyanNeon, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(60f, -45f), new Vector2(160f, 48f), TextAlignmentOptions.Left);
        scoreValueText = CreateText(canvasGo.transform, "0", 48f, WhiteColor, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(230f, -42f), new Vector2(260f, 54f), TextAlignmentOptions.Left);

        // 4. Section LIVES (sous SCORE)
        CreateText(canvasGo.transform, "LIVES", 40f, CyanNeon, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(60f, -95f), new Vector2(160f, 48f), TextAlignmentOptions.Left);
        livesValueText = CreateText(canvasGo.transform, "3", 48f, WhiteColor, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(230f, -92f), new Vector2(100f, 54f), TextAlignmentOptions.Left);

        // 5. Rangée de cœurs sous "LIVES"
        GameObject heartsGo = new GameObject("HeartsContainer");
        heartsGo.transform.SetParent(canvasGo.transform, false);
        heartsContainer = heartsGo.transform;
        RectTransform heartsRect = heartsGo.AddComponent<RectTransform>();
        heartsRect.anchorMin = new Vector2(0f, 1f);
        heartsRect.anchorMax = new Vector2(0f, 1f);
        heartsRect.pivot = new Vector2(0f, 1f);
        heartsRect.anchoredPosition = new Vector2(60f, -145f);
        heartsRect.sizeDelta = new Vector2(300f, 30f);

        int initialMax = (playerHealth != null) ? Mathf.Max(1, playerHealth.maxLives) : 3;
        int initialLives = (playerHealth != null) ? playerHealth.CurrentLives : 3;
        UpdateHearts(initialLives, initialMax);

        // 6. Section FOOD (haut droite : FOOD + Icône Pomme + Compteur)
        CreateText(canvasGo.transform, "FOOD", 40f, CyanNeon, new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-360f, -45f), new Vector2(140f, 48f), TextAlignmentOptions.Right);

        // Icône Pomme
        GameObject appleGo = new GameObject("AppleIcon");
        appleGo.transform.SetParent(canvasGo.transform, false);
        Image appleImg = appleGo.AddComponent<Image>();
        appleImg.sprite = appleSprite;
        appleImg.raycastTarget = false;
        RectTransform appleRect = appleGo.GetComponent<RectTransform>();
        appleRect.anchorMin = new Vector2(1f, 1f);
        appleRect.anchorMax = new Vector2(1f, 1f);
        appleRect.pivot = new Vector2(0.5f, 0.5f);
        appleRect.anchoredPosition = new Vector2(-195f, -65f);
        appleRect.sizeDelta = new Vector2(32f, 32f);

        // Compteur nourriture
        foodValueText = CreateText(canvasGo.transform, "0", 48f, WhiteColor, new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-160f, -42f), new Vector2(120f, 54f), TextAlignmentOptions.Left);
    }

    private void CreateNeonFrame(Transform parent)
    {
        GameObject frameGo = new GameObject("NeonFrame");
        frameGo.transform.SetParent(parent, false);
        RectTransform frameRect = frameGo.AddComponent<RectTransform>();
        frameRect.anchorMin = Vector2.zero;
        frameRect.anchorMax = Vector2.one;
        frameRect.sizeDelta = Vector2.zero;

        // Bords : Haut, Bas, Gauche, Droite (20 px des bords de l'écran)
        // Pour chaque bord : un rectangle de lueur (16 px, opacité 25%) puis le rectangle net (6 px)
        CreateFrameBar(frameGo.transform, "TopBar", new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(20f, 0f), new Vector2(-20f, 0f), -20f, 6f, 16f, true);
        CreateFrameBar(frameGo.transform, "BottomBar", new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(20f, 0f), new Vector2(-20f, 0f), 20f, 6f, 16f, true);
        CreateFrameBar(frameGo.transform, "LeftBar", new Vector2(0f, 0f), new Vector2(0f, 1f),
            new Vector2(0f, 20f), new Vector2(0f, -20f), 20f, 6f, 16f, false);
        CreateFrameBar(frameGo.transform, "RightBar", new Vector2(1f, 0f), new Vector2(1f, 1f),
            new Vector2(0f, 20f), new Vector2(0f, -20f), -20f, 6f, 16f, false);
    }

    private void CreateFrameBar(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 offsetMin, Vector2 offsetMax, float pos, float coreThickness, float glowThickness, bool isHorizontal)
    {
        // 1. Lueur (glow)
        GameObject glowGo = new GameObject(name + "_Glow");
        glowGo.transform.SetParent(parent, false);
        Image glowImg = glowGo.AddComponent<Image>();
        glowImg.color = CyanGlow;
        glowImg.raycastTarget = false;
        RectTransform glowRect = glowGo.GetComponent<RectTransform>();
        glowRect.anchorMin = anchorMin;
        glowRect.anchorMax = anchorMax;
        glowRect.offsetMin = offsetMin;
        glowRect.offsetMax = offsetMax;

        // 2. Ligne centrale nette
        GameObject coreGo = new GameObject(name + "_Core");
        coreGo.transform.SetParent(parent, false);
        Image coreImg = coreGo.AddComponent<Image>();
        coreImg.color = CyanNeon;
        coreImg.raycastTarget = false;
        RectTransform coreRect = coreGo.GetComponent<RectTransform>();
        coreRect.anchorMin = anchorMin;
        coreRect.anchorMax = anchorMax;
        coreRect.offsetMin = offsetMin;
        coreRect.offsetMax = offsetMax;

        if (isHorizontal)
        {
            glowRect.pivot = new Vector2(0.5f, 0.5f);
            glowRect.anchoredPosition = new Vector2(0f, pos);
            glowRect.sizeDelta = new Vector2(glowRect.sizeDelta.x, glowThickness);

            coreRect.pivot = new Vector2(0.5f, 0.5f);
            coreRect.anchoredPosition = new Vector2(0f, pos);
            coreRect.sizeDelta = new Vector2(coreRect.sizeDelta.x, coreThickness);
        }
        else
        {
            glowRect.pivot = new Vector2(0.5f, 0.5f);
            glowRect.anchoredPosition = new Vector2(pos, 0f);
            glowRect.sizeDelta = new Vector2(glowThickness, glowRect.sizeDelta.y);

            coreRect.pivot = new Vector2(0.5f, 0.5f);
            coreRect.anchoredPosition = new Vector2(pos, 0f);
            coreRect.sizeDelta = new Vector2(coreThickness, coreRect.sizeDelta.y);
        }
    }

    private TextMeshProUGUI CreateText(Transform parent, string text, float fontSize, Color color,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta, TextAlignmentOptions alignment)
    {
        GameObject textGo = new GameObject("Text_" + text);
        textGo.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = textGo.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.raycastTarget = false;

        RectTransform rect = textGo.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = anchorMin;
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = sizeDelta;

        return tmp;
    }

    private void UpdateHearts(int currentLives, int maxLives)
    {
        if (heartsContainer == null) return;

        // Instanciation des cœurs manquants jusqu'à maxLives
        while (heartImages.Count < maxLives)
        {
            int index = heartImages.Count;
            GameObject heartGo = new GameObject("Heart_" + index);
            heartGo.transform.SetParent(heartsContainer, false);
            Image img = heartGo.AddComponent<Image>();
            img.sprite = heartSprite;
            img.raycastTarget = false;

            RectTransform rect = heartGo.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(index * 35f, 0f);
            rect.sizeDelta = new Vector2(27f, 24f);

            heartImages.Add(img);
        }

        // Affichage des cœurs actifs selon les vies restantes
        for (int i = 0; i < heartImages.Count; i++)
        {
            if (heartImages[i] != null)
            {
                heartImages[i].gameObject.SetActive(i < currentLives);
            }
        }
    }

    private Sprite CreateHeartSprite()
    {
        int width = 9;
        int height = 8;
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color red = new Color(1f, 43f / 255f, 74f / 255f, 1f); // #FF2B4A
        Color shine = new Color(1f, 160f / 255f, 180f / 255f, 1f);
        Color clear = Color.clear;

        // Bitmap 9x8 (1 = rouge, 2 = reflet, 0 = transparent)
        int[,] pattern = new int[8, 9]
        {
            { 0, 1, 1, 0, 0, 0, 1, 1, 0 },
            { 1, 2, 1, 1, 0, 1, 1, 1, 1 },
            { 1, 1, 1, 1, 1, 1, 1, 1, 1 },
            { 1, 1, 1, 1, 1, 1, 1, 1, 1 },
            { 0, 1, 1, 1, 1, 1, 1, 1, 0 },
            { 0, 0, 1, 1, 1, 1, 1, 0, 0 },
            { 0, 0, 0, 1, 1, 1, 0, 0, 0 },
            { 0, 0, 0, 0, 1, 0, 0, 0, 0 }
        };

        Color[] pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            int row = 7 - y; // Inverse Y pour Texture2D
            for (int x = 0; x < width; x++)
            {
                int val = pattern[row, x];
                if (val == 1) pixels[y * width + x] = red;
                else if (val == 2) pixels[y * width + x] = shine;
                else pixels[y * width + x] = clear;
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        return Sprite.Create(tex, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 8f);
    }

    private Sprite CreateAppleSprite()
    {
        int size = 10;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color red = new Color(1f, 43f / 255f, 74f / 255f, 1f); // #FF2B4A
        Color shine = new Color(1f, 164f / 255f, 176f / 255f, 1f);
        Color green = new Color(57f / 255f, 1f, 20f / 255f, 1f); // Feuille verte néon
        Color stem = new Color(139f / 255f, 69f / 255f, 19f / 255f, 1f); // Tige marron
        Color clear = Color.clear;

        // Bitmap 10x10 (0 = vide, 1 = rouge, 2 = reflet, 3 = tige, 4 = feuille)
        int[,] pattern = new int[10, 10]
        {
            { 0, 0, 0, 0, 3, 4, 4, 0, 0, 0 },
            { 0, 0, 0, 0, 3, 0, 4, 0, 0, 0 },
            { 0, 0, 1, 1, 0, 1, 1, 1, 0, 0 },
            { 0, 1, 2, 1, 1, 1, 1, 1, 1, 0 },
            { 1, 1, 2, 1, 1, 1, 1, 1, 1, 1 },
            { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 },
            { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 },
            { 0, 1, 1, 1, 1, 1, 1, 1, 1, 0 },
            { 0, 0, 1, 1, 1, 1, 1, 1, 0, 0 },
            { 0, 0, 0, 1, 1, 1, 1, 0, 0, 0 }
        };

        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            int row = 9 - y;
            for (int x = 0; x < size; x++)
            {
                int val = pattern[row, x];
                if (val == 1) pixels[y * size + x] = red;
                else if (val == 2) pixels[y * size + x] = shine;
                else if (val == 3) pixels[y * size + x] = stem;
                else if (val == 4) pixels[y * size + x] = green;
                else pixels[y * size + x] = clear;
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 10f);
    }
}
