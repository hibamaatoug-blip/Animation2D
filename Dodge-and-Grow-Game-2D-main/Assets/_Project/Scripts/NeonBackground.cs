// Assets/_Project/Scripts/NeonBackground.cs
// Fond bleu nuit avec grille cyan discrète ou sol synthwave en perspective.
// Entièrement généré par code via Texture2D (aucune image sur disque).
using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public class NeonBackground : MonoBehaviour
{
    [Header("Synthwave Options")]
    [Tooltip("Active le sol synthwave avec ligne d'horizon et perspective sous l'horizon")]
    public bool synthwaveFloor = true;

    private SpriteRenderer sr;
    private Camera targetCamera;
    private float lastOrthoSize;
    private float lastAspect;
    private bool lastSynthwaveFloor;

    private static readonly Color BgColor = new Color(7f / 255f, 7f / 255f, 24f / 255f, 1f);       // #070718
    private static readonly Color CyanNeon = new Color(0f, 229f / 255f, 1f, 1f);                     // #00E5FF
    private const int PixelsPerUnit = 32;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr == null)
        {
            sr = gameObject.AddComponent<SpriteRenderer>();
        }
        sr.sortingOrder = -100;
    }

    private void Start()
    {
        targetCamera = Camera.main;
        lastSynthwaveFloor = synthwaveFloor;
        RebuildBackground();
    }

    private void LateUpdate()
    {
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
            if (targetCamera == null) return;
        }

        // Si la taille, l'aspect de la caméra ou l'option synthwaveFloor change, on recalcule le fond
        if (Mathf.Abs(targetCamera.orthographicSize - lastOrthoSize) > 0.01f ||
            Mathf.Abs(targetCamera.aspect - lastAspect) > 0.01f ||
            synthwaveFloor != lastSynthwaveFloor)
        {
            RebuildBackground();
        }

        // Suivre la caméra
        Vector3 camPos = targetCamera.transform.position;
        float snappedX = Mathf.Round(camPos.x);
        float snappedY = Mathf.Round(camPos.y);
        transform.position = new Vector3(snappedX, snappedY, 0f);
    }

    public void RebuildBackground()
    {
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
            if (targetCamera == null) return;
        }

        lastOrthoSize = targetCamera.orthographicSize;
        lastAspect = targetCamera.aspect;
        lastSynthwaveFloor = synthwaveFloor;

        float visibleHeight = targetCamera.orthographicSize * 2f;
        float visibleWidth = visibleHeight * targetCamera.aspect;

        // Nombre d'unités paires avec marge pour couvrir au-delà de la vue
        int unitsX = Mathf.CeilToInt(visibleWidth + 6f);
        if (unitsX % 2 != 0) unitsX++;
        int unitsY = Mathf.CeilToInt(visibleHeight + 6f);
        if (unitsY % 2 != 0) unitsY++;

        int texWidth = unitsX * PixelsPerUnit;
        int texHeight = unitsY * PixelsPerUnit;

        Texture2D texture = new Texture2D(texWidth, texHeight, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        Color[] pixels = new Color[texWidth * texHeight];
        Color subtleGridColor = Color.Lerp(BgColor, CyanNeon, 0.12f); // 12% cyan

        if (!synthwaveFloor)
        {
            // Fond classique : grille uniforme sur tout l'écran
            for (int y = 0; y < texHeight; y++)
            {
                bool isH = (y % PixelsPerUnit == 0);
                for (int x = 0; x < texWidth; x++)
                {
                    bool isV = (x % PixelsPerUnit == 0);
                    pixels[y * texWidth + x] = (isH || isV) ? subtleGridColor : BgColor;
                }
            }
        }
        else
        {
            // ── Sol Synthwave ──────────────────────────────────────────────
            // Calcul de la ligne d'horizon à environ 35% de la hauteur visible depuis le bas
            float viewBottomY = (unitsY - visibleHeight) * 0.5f * PixelsPerUnit;
            float viewHeightPx = visibleHeight * PixelsPerUnit;
            int horizonY = Mathf.RoundToInt(viewBottomY + 0.35f * viewHeightPx);
            horizonY = Mathf.Clamp(horizonY, 10, texHeight - 10);

            float vanishingX = texWidth * 0.5f;

            // 1. Remplissage de base
            for (int y = 0; y < texHeight; y++)
            {
                if (y > horizonY + 3)
                {
                    // Au-dessus de l'horizon : fond uni #070718 avec grille discrète à 12%
                    bool isH = (y % PixelsPerUnit == 0);
                    for (int x = 0; x < texWidth; x++)
                    {
                        bool isV = (x % PixelsPerUnit == 0);
                        pixels[y * texWidth + x] = (isH || isV) ? subtleGridColor : BgColor;
                    }
                }
                else
                {
                    // Sous l'horizon : fond sombre par défaut
                    for (int x = 0; x < texWidth; x++)
                    {
                        pixels[y * texWidth + x] = BgColor;
                    }
                }
            }

            // 2. Grille en perspective sous l'horizon
            // 2a. Lignes horizontales de plus en plus espacées vers le bas
            int numHorizLines = 10;
            float floorDepth = horizonY - 4;
            for (int i = 1; i <= numHorizLines; i++)
            {
                float t = i / (float)(numHorizLines + 1); // 0 (haut/horizon) -> 1 (bas)
                float offset = floorDepth * Mathf.Pow(t, 1.8f);
                int lineY = Mathf.RoundToInt(horizonY - 4 - offset);
                if (lineY < 0 || lineY >= horizonY - 3) continue;

                // Opacité moyenne ~35%, plus visible en bas
                float alpha = Mathf.Lerp(0.18f, 0.55f, t);
                Color lineCol = Color.Lerp(BgColor, CyanNeon, alpha);

                for (int x = 0; x < texWidth; x++)
                {
                    pixels[lineY * texWidth + x] = lineCol;
                }
            }

            // 2b. Lignes verticales convergentes vers le point de fuite au centre de l'horizon
            int numVertLines = 22;
            float bottomSpread = texWidth * 1.6f;
            float startX = (texWidth - bottomSpread) * 0.5f;
            float stepX = bottomSpread / (numVertLines - 1);

            for (int j = 0; j < numVertLines; j++)
            {
                float targetBottomX = startX + j * stepX;

                for (int y = 0; y <= horizonY - 4; y++)
                {
                    // Interpolation de x le long de la ligne de fuite
                    float progress = (float)y / (horizonY - 4); // 0 en bas, 1 à l'horizon
                    int x = Mathf.RoundToInt(Mathf.Lerp(targetBottomX, vanishingX, progress));

                    if (x >= 0 && x < texWidth)
                    {
                        float distFromHorizon = 1f - progress; // 0 à l'horizon, 1 en bas
                        float alpha = Mathf.Lerp(0.18f, 0.55f, distFromHorizon);
                        Color vertCol = Color.Lerp(BgColor, CyanNeon, alpha);

                        // Mélange additif / max pour ne pas effacer les lignes horizontales
                        int idx = y * texWidth + x;
                        pixels[idx] = Color.Lerp(pixels[idx], vertCol, 0.85f);
                    }
                }
            }

            // 3. Ligne d'horizon cyan #00E5FF brillante (trait fin + lueur)
            for (int dy = -4; dy <= 4; dy++)
            {
                int y = horizonY + dy;
                if (y < 0 || y >= texHeight) continue;

                float glowFactor;
                switch (Mathf.Abs(dy))
                {
                    case 0: glowFactor = 1.0f; break; // Coeur cyan pur brillant
                    case 1: glowFactor = 0.70f; break;
                    case 2: glowFactor = 0.40f; break;
                    case 3: glowFactor = 0.22f; break;
                    default: glowFactor = 0.10f; break;
                }

                Color rowCol = Color.Lerp(BgColor, CyanNeon, glowFactor);
                for (int x = 0; x < texWidth; x++)
                {
                    pixels[y * texWidth + x] = rowCol;
                }
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();

        Sprite bgSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, texWidth, texHeight),
            new Vector2(0.5f, 0.5f),
            PixelsPerUnit
        );

        if (sr != null)
        {
            sr.sprite = bgSprite;
            sr.sortingOrder = -100;
        }

        Vector3 camPosition = targetCamera.transform.position;
        float snapX = Mathf.Round(camPosition.x);
        float snapY = Mathf.Round(camPosition.y);
        transform.position = new Vector3(snapX, snapY, 0f);
    }
}
