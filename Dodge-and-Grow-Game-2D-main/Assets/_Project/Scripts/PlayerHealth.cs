// Assets/_Project/Scripts/PlayerHealth.cs
// Gestion des vies du joueur, avec explosion cyan néon à la mort.
using UnityEngine;

public class PlayerHealth : MonoBehaviour
{
    public int  maxLives      = 3;
    public int  CurrentLives  = 3;
    public bool showDebugGUI  = true;   // désactivé par LevelHUD au démarrage

    private bool _isDead = false;

    public bool IsDead => _isDead;
    public System.Action OnDied;

    private void Awake()
    {
        CurrentLives = maxLives;
        _isDead      = false;
    }

    // ------------------------------------------------------------------
    //  Dégâts subis
    // ------------------------------------------------------------------
    public void TakeDamage(int damage = 1)
    {
        if (_isDead) return;

        if (damage > 0)
        {
            AudioManager.Play(AudioManager.SoundId.Hit);
        }

        CurrentLives = Mathf.Max(0, CurrentLives - damage);

        if (CurrentLives <= 0)
        {
            _isDead = true;
            Debug.Log("[PlayerHealth] Player a perdu toutes ses vies ! Explosion de mort.");

            OnDied?.Invoke();

            // Explosion cyan néon à la position du joueur
            DeathExplosion.SpawnPlayerDeath(transform.position);

            // Désactivation des contrôles et du visuel du joueur
            var pc = GetComponent<PlayerController>();
            if (pc != null) pc.enabled = false;

            var sr = GetComponent<SpriteRenderer>();
            if (sr != null) sr.enabled = false;

            var rb = GetComponent<Rigidbody2D>();
            if (rb != null) rb.linearVelocity = Vector2.zero;

            var col = GetComponent<Collider2D>();
            if (col != null) col.enabled = false;
        }
        else
        {
            // Petit éclat de particules cyan pour indiquer le coup reçu
            DeathExplosion.SpawnExplosion(transform.position, new Color(0f, 0.898f, 1f, 1f), 6);
        }
    }

    // ------------------------------------------------------------------
    //  Soin
    // ------------------------------------------------------------------
    public void Heal(int amount = 1)
    {
        CurrentLives = Mathf.Min(maxLives, CurrentLives + amount);
        if (CurrentLives > 0 && _isDead)
        {
            ResetHealth();
        }
    }

    // ------------------------------------------------------------------
    //  Réinitialisation (restart / revivre)
    // ------------------------------------------------------------------
    public void ResetHealth()
    {
        CurrentLives = maxLives;
        _isDead      = false;

        var pc = GetComponent<PlayerController>();
        if (pc != null) pc.enabled = true;

        var sr = GetComponent<SpriteRenderer>();
        if (sr != null) sr.enabled = true;

        var col = GetComponent<Collider2D>();
        if (col != null) col.enabled = true;
    }

    // ------------------------------------------------------------------
    //  Affichage debug temporaire
    // ------------------------------------------------------------------
    private void OnGUI()
    {
        if (!showDebugGUI) return;

        GUIStyle style = new GUIStyle(GUI.skin.label)
        {
            fontSize  = 28,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.UpperLeft
        };
        style.normal.textColor = Color.white;
        GUI.Label(new Rect(20f, 20f, 300f, 50f), $"Vies : {CurrentLives}", style);
    }
}
