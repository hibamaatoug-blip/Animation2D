// Assets/_Project/Scripts/EnemyContact.cs
// Gère l'attaque de l'ennemi au contact du joueur.
// Déclenche l'explosion de mort rouge néon à chaque attaque !
using System.Collections;
using UnityEngine;

public class EnemyContact : MonoBehaviour
{
    [Header("Damage Settings")]
    [Tooltip("Dégâts infligés par contact (défaut : 1 vie)")]
    public int damage = 1;

    [Tooltip("Délai minimum entre deux attaques")]
    public float attackCooldown = 1.2f;

    [Header("Explosion & Feedback")]
    [Tooltip("Déclenche une explosion rouge néon à chaque attaque")]
    public bool explodeOnAttack = true;

    [Tooltip("Force d'éjection physique appliquée à l'ennemi lors de l'impact")]
    public float knockbackForce = 6f;

    [Tooltip("Si activé, l'ennemi disparaît dans l'explosion et réapparaît après un délai")]
    public bool respawnAfterAttack = false;
    public float respawnDelay = 2.0f;

    [Tooltip("Si activé, détruit définitivement l'ennemi lors de l'attaque")]
    public bool destroyOnAttack = false;

    private float _lastAttackTime = -999f;
    private Vector3 _startPosition;
    private Rigidbody2D _rb;
    private SpriteRenderer _sr;
    private Collider2D _col;
    private EnemyChase _chase;

    private void Awake()
    {
        _startPosition = transform.position;
        _rb = GetComponent<Rigidbody2D>();
        _sr = GetComponent<SpriteRenderer>();
        _col = GetComponent<Collider2D>();
        _chase = GetComponent<EnemyChase>();
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        TryAttack(collision.collider);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryAttack(other);
    }

    private void TryAttack(Collider2D other)
    {
        if (other == null) return;
        if (Time.time - _lastAttackTime < attackCooldown) return;

        PlayerHealth ph = other.GetComponent<PlayerHealth>();
        if (ph == null) ph = other.GetComponentInParent<PlayerHealth>();
        if (ph == null || ph.IsDead) return;

        _lastAttackTime = Time.time;

        // 💥 DÉCLENCHEMENT DE L'EXPLOSION DE MORT
        if (explodeOnAttack)
        {
            DeathExplosion.SpawnEnemyDeath(transform.position);
        }

        // Infliger les dégâts au joueur (si 0 vies restantes -> explosion cyan du joueur)
        ph.TakeDamage(damage);
        Debug.Log($"[EnemyContact] Ennemi a attaqué le joueur ! Vies restantes : {ph.CurrentLives}");

        // Comportement post-attaque
        if (destroyOnAttack)
        {
            if (_chase != null) _chase.hasExploded = true;
            Destroy(gameObject);
        }
        else if (respawnAfterAttack)
        {
            StartCoroutine(ExplodeAndRespawn());
        }
        else
        {
            // Recul physique immédiat pour libérer le joueur
            if (_rb != null)
            {
                Vector2 pushDir = ((Vector2)transform.position - (Vector2)other.transform.position).normalized;
                if (pushDir.sqrMagnitude < 0.01f) pushDir = Vector2.up;
                _rb.linearVelocity = pushDir * knockbackForce;
            }
        }
    }

    private IEnumerator ExplodeAndRespawn()
    {
        if (_sr != null) _sr.enabled = false;
        if (_col != null) _col.enabled = false;
        if (_chase != null) _chase.enabled = false;
        if (_rb != null) _rb.linearVelocity = Vector2.zero;

        yield return new WaitForSeconds(respawnDelay);

        transform.position = _startPosition;
        if (_sr != null) _sr.enabled = true;
        if (_col != null) _col.enabled = true;
        if (_chase != null) _chase.enabled = true;
    }
}
