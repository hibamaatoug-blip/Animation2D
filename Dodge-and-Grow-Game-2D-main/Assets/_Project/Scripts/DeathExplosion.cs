// Assets/_Project/Scripts/DeathExplosion.cs
// Effet d'explosion à la mort : particules sprite générées par code.
// Aucun Particle System, aucun fichier image, aucun warning.
// Usage : DeathExplosion.SpawnPlayerDeath(pos) ou DeathExplosion.SpawnEnemyDeath(pos);
using System.Collections;
using UnityEngine;

public class DeathExplosion : MonoBehaviour
{
    // -----------------------------------------------------------------------
    //  Paramètres (modifiables dans l'inspecteur)
    // -----------------------------------------------------------------------
    [Header("Particle Settings")]
    public int   particleCount     = 16;
    public float minSpeed          = 3f;
    public float maxSpeed          = 7f;
    public float lifetime          = 0.7f;    // durée totale en secondes
    public float minSize           = 0.10f;
    public float maxSize           = 0.28f;

    [Header("Colors")]
    public Color playerDeathColor  = new Color(0f,   0.898f, 1f,    1f);  // #00E5FF cyan néon
    public Color enemyDeathColor   = new Color(1f,   0.169f, 0.29f, 1f);  // #FF2B4A rouge néon
    public Color foodDeathColor    = new Color(0.22f,1f,     0.08f, 1f);  // #39FF14 vert néon

    // -----------------------------------------------------------------------
    //  Singleton avec auto-création si absent
    // -----------------------------------------------------------------------
    private static DeathExplosion _instance;
    public static DeathExplosion Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<DeathExplosion>();
                if (_instance == null)
                {
                    GameObject go = new GameObject("DeathExplosion");
                    _instance = go.AddComponent<DeathExplosion>();
                }
            }
            return _instance;
        }
    }

    private Sprite _particleSprite;   // sprite cercle 8×8 généré par code

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        if (_particleSprite == null)
        {
            _particleSprite = CreateCircleSprite(8);
        }
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    // -----------------------------------------------------------------------
    //  API publique statique
    // -----------------------------------------------------------------------

    /// <summary>Spawn une explosion cyan (mort du joueur).</summary>
    public static void SpawnPlayerDeath(Vector3 position)
    {
        Instance.StartExplosion(position, Instance.playerDeathColor, Instance.particleCount);
    }

    /// <summary>Spawn une explosion rouge (mort ou attaque d'un ennemi).</summary>
    public static void SpawnEnemyDeath(Vector3 position)
    {
        Instance.StartExplosion(position, Instance.enemyDeathColor, Instance.particleCount);
    }

    /// <summary>Spawn une explosion de couleur personnalisée.</summary>
    public static void SpawnExplosion(Vector3 position, Color color, int count = -1)
    {
        int n = count > 0 ? count : Instance.particleCount;
        Instance.StartExplosion(position, color, n);
    }

    // -----------------------------------------------------------------------
    //  Lancement de l'explosion
    // -----------------------------------------------------------------------
    private void StartExplosion(Vector3 position, Color color, int count)
    {
        if (_particleSprite == null)
        {
            _particleSprite = CreateCircleSprite(8);
        }

        // Conteneur temporaire
        GameObject container = new GameObject("Explosion_" + Random.Range(1000, 9999));
        container.transform.position = position;

        for (int i = 0; i < count; i++)
        {
            float angle  = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            Vector2 dir  = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float speed  = Random.Range(minSpeed, maxSpeed);
            float size   = Random.Range(minSize, maxSize);

            // Variation de luminosité pour l'effet néon
            float bright = Random.Range(0.85f, 1.25f);
            Color col = new Color(
                Mathf.Clamp01(color.r * bright),
                Mathf.Clamp01(color.g * bright),
                Mathf.Clamp01(color.b * bright),
                1f);

            StartCoroutine(AnimateParticle(container.transform, dir, speed, size, col));
        }

        // Destruction du conteneur après la fin de l'effet
        Destroy(container, lifetime + 0.15f);
    }

    // -----------------------------------------------------------------------
    //  Animation individuelle d'une particule
    // -----------------------------------------------------------------------
    private IEnumerator AnimateParticle(Transform parent, Vector2 direction, float speed, float size, Color color)
    {
        GameObject particle = new GameObject("P");
        particle.transform.SetParent(parent, false);
        particle.transform.position   = parent.position;
        particle.transform.localScale = Vector3.one * size;

        SpriteRenderer sr = particle.AddComponent<SpriteRenderer>();
        sr.sprite          = _particleSprite;
        sr.color           = color;
        sr.sortingOrder    = 50;   // au-dessus du gameplay

        float elapsed = 0f;

        while (elapsed < lifetime)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / lifetime;   // 0 → 1

            // Décélération progressive (ease-out)
            float easedT = 1f - (1f - t) * (1f - t);
            Vector3 pos = (Vector2)parent.position + direction * (speed * lifetime * easedT);
            particle.transform.position = pos;

            // Rétrécissement sur la seconde moitié
            float scaleFactor = t < 0.4f ? 1f : 1f - (t - 0.4f) / 0.6f;
            particle.transform.localScale = Vector3.one * (size * Mathf.Max(0.01f, scaleFactor));

            // Fondu alpha
            float alpha = t < 0.3f ? 1f : 1f - (t - 0.3f) / 0.7f;
            sr.color = new Color(color.r, color.g, color.b, Mathf.Clamp01(alpha));

            yield return null;
        }

        if (particle != null) Destroy(particle);
    }

    // -----------------------------------------------------------------------
    //  Génération du sprite cercle par code (8×8, fond transparent)
    // -----------------------------------------------------------------------
    private static Sprite CreateCircleSprite(int diameter)
    {
        Texture2D tex = new Texture2D(diameter, diameter, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode   = TextureWrapMode.Clamp
        };

        float center = (diameter - 1) * 0.5f;
        float radius = center;

        for (int y = 0; y < diameter; y++)
        for (int x = 0; x < diameter; x++)
        {
            float dx   = x - center;
            float dy   = y - center;
            float dist = Mathf.Sqrt(dx * dx + dy * dy);
            tex.SetPixel(x, y, dist <= radius ? Color.white : Color.clear);
        }
        tex.Apply();

        return Sprite.Create(tex,
            new Rect(0, 0, diameter, diameter),
            new Vector2(0.5f, 0.5f),
            diameter);   // PPU = diameter
    }
}
