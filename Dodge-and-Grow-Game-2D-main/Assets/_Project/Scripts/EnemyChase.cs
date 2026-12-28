// Assets/_Project/Scripts/EnemyChase.cs
// Enemy qui poursuit le joueur – Unity 6 (2D)
// S'arrête si le joueur est mort.
// Génère une explosion rouge à la destruction.
using UnityEngine;

public class EnemyChase : MonoBehaviour
{
    // Vitesse de l'ennemi (plus lente que le joueur qui bouge à 8)
    public float speed = 3f;

    [HideInInspector]
    public bool hasExploded = false;

    private Transform      playerTransform;   // cible à poursuivre
    private PlayerHealth   playerHealth;      // santé du joueur
    private Rigidbody2D    rb;               // corps physique de l'ennemi
    private SpriteRenderer sr;               // pour gérer le flip du sprite

    // ------------------------------------------------------------------
    // Cache les composants nécessaires
    // ------------------------------------------------------------------
    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
    }

    // ------------------------------------------------------------------
    // Recherche du joueur (une seule fois)
    // ------------------------------------------------------------------
    private void Start()
    {
        var player = FindFirstObjectByType<PlayerController>();
        if (player != null)
        {
            playerTransform = player.transform;
            playerHealth = player.GetComponent<PlayerHealth>();
        }
    }

    // ------------------------------------------------------------------
    // Mouvement – physique
    // ------------------------------------------------------------------
    private void FixedUpdate()
    {
        if (playerTransform == null) return;

        // Arrêt si le joueur est mort
        if (playerHealth != null && playerHealth.IsDead)
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 direction = (playerTransform.position - transform.position).normalized;

        // API Unity 6 : linearVelocity
        rb.linearVelocity = direction * speed;

        // Flip du sprite selon la direction horizontale
        if (sr != null && Mathf.Abs(direction.x) > 0.01f)
            sr.flipX = direction.x < 0f;
    }

    // ------------------------------------------------------------------
    // Mort de l'ennemi : explosion rouge
    // ------------------------------------------------------------------
    private void OnDestroy()
    {
        if (!gameObject.scene.isLoaded) return;
        if (hasExploded) return;

        DeathExplosion.SpawnEnemyDeath(transform.position);
    }
}
