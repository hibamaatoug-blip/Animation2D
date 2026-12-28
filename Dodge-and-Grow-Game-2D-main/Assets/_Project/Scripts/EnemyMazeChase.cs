// Assets/_Project/Scripts/EnemyMazeChase.cs
// Ennemi de labyrinthe avec pathfinding BFS sur la grille de MazeLevel.
// Supporte différents comportements (Chaser, Patrol, Ambusher).
// Utilise rb.linearVelocity (Unity 6), recalcule le chemin toutes les 0.2 s.
using System.Collections.Generic;
using UnityEngine;

#pragma warning disable CS0618

public class EnemyMazeChase : MonoBehaviour
{
    public enum BehaviorType
    {
        Chaser,
        Patrol,
        Ambusher
    }

    [Header("Comportement")]
    public BehaviorType behavior = BehaviorType.Chaser;
    public float speedMultiplier = 1.0f;
    public Vector2Int patrolPointA;
    public Vector2Int patrolPointB;
    private bool _patrolToB = true;

    private MazeLevel      _maze;
    private Transform      _playerTransform;
    private PlayerHealth   _playerHealth;
    private Rigidbody2D    _playerRb;
    private Rigidbody2D    _rb;
    private SpriteRenderer _sr;

    private float _pathTimer    = 0f;
    private float _pathInterval = 0.2f;
    private Vector2Int _nextCell;
    private bool _hasNext = false;

    // BFS réutilisable
    private static readonly Vector2Int[] Dirs =
    {
        new Vector2Int( 0,  1), // bas
        new Vector2Int( 0, -1), // haut
        new Vector2Int( 1,  0), // droite
        new Vector2Int(-1,  0)  // gauche
    };

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _sr = GetComponent<SpriteRenderer>();
        if (_rb != null) _rb.gravityScale = 0f;
    }

    private void Start()
    {
        _maze = FindAnyObjectByType<MazeLevel>();

        PlayerController pc = FindAnyObjectByType<PlayerController>();
        if (pc != null)
        {
            _playerTransform = pc.transform;
            _playerHealth    = pc.GetComponent<PlayerHealth>();
            _playerRb        = pc.GetComponent<Rigidbody2D>();
        }
    }

    private void FixedUpdate()
    {
        if (_maze == null || _playerTransform == null || _rb == null) return;

        // Arrêt si le joueur est mort
        if (_playerHealth != null && _playerHealth.IsDead)
        {
            _rb.linearVelocity = Vector2.zero;
            return;
        }

        _pathTimer -= Time.fixedDeltaTime;
        if (_pathTimer <= 0f)
        {
            _pathTimer = _pathInterval;
            ComputeNextCell();
        }

        if (_hasNext)
        {
            Vector2 target = _maze.CellToWorld(_nextCell.x, _nextCell.y);
            Vector2 diff   = target - (Vector2)transform.position;
            float dist     = diff.magnitude;

            // Vitesse de l'ennemi (lue depuis le MazeLevel + multiplicateur propre)
            float speed = _maze.enemySpeed * speedMultiplier;

            if (dist < 0.05f)
            {
                // Arrivé sur la case cible — recalcul immédiat
                _pathTimer = 0f;
                _rb.linearVelocity = Vector2.zero;
            }
            else
            {
                Vector2 dir = diff.normalized;
                _rb.linearVelocity = dir * speed;

                // Flip du sprite
                if (_sr != null && Mathf.Abs(dir.x) > 0.01f)
                    _sr.flipX = dir.x < 0f;
            }
        }
    }

    private void ComputeNextCell()
    {
        _hasNext = false;
        if (_maze == null || _playerTransform == null) return;

        Vector2Int start = _maze.WorldToCell(transform.position);
        Vector2Int goal  = _maze.WorldToCell(_playerTransform.position);

        // Adaptation du but selon le comportement
        if (behavior == BehaviorType.Patrol && patrolPointA != patrolPointB)
        {
            float distToPlayer = Vector2.Distance(transform.position, _playerTransform.position);
            // Si le joueur est loin (> 6 unités), patrouiller entre les deux points
            if (distToPlayer > 6.0f)
            {
                Vector2Int targetPatrol = _patrolToB ? patrolPointB : patrolPointA;
                if (start == targetPatrol)
                {
                    _patrolToB = !_patrolToB;
                    targetPatrol = _patrolToB ? patrolPointB : patrolPointA;
                }
                goal = targetPatrol;
            }
        }
        else if (behavior == BehaviorType.Ambusher && _playerRb != null)
        {
            // Ambusher : anticipe de 2 cases dans la direction du joueur si possible
            if (_playerRb.linearVelocity.sqrMagnitude > 0.1f)
            {
                Vector2 playerVelDir = _playerRb.linearVelocity.normalized;
                Vector2Int lead = new Vector2Int(Mathf.RoundToInt(playerVelDir.x * 2f), -Mathf.RoundToInt(playerVelDir.y * 2f));
                Vector2Int anticipated = goal + lead;
                if (!_maze.IsWall(anticipated))
                {
                    goal = anticipated;
                }
            }
        }

        if (start == goal) return;

        // BFS
        Queue<Vector2Int> queue = new Queue<Vector2Int>();
        Dictionary<Vector2Int, Vector2Int> cameFrom = new Dictionary<Vector2Int, Vector2Int>();

        queue.Enqueue(start);
        cameFrom[start] = start;

        bool found = false;
        while (queue.Count > 0)
        {
            Vector2Int current = queue.Dequeue();
            if (current == goal) { found = true; break; }

            for (int i = 0; i < Dirs.Length; i++)
            {
                Vector2Int next = current + Dirs[i];
                if (_maze.IsWall(next)) continue;
                if (cameFrom.ContainsKey(next)) continue;

                cameFrom[next] = current;
                queue.Enqueue(next);
            }
        }

        if (!found) return;

        // Reconstruit le chemin en arrière pour trouver la première case
        Vector2Int step = goal;
        while (cameFrom.ContainsKey(step) && cameFrom[step] != start)
        {
            step = cameFrom[step];
        }

        _nextCell = step;
        _hasNext  = true;
    }
}
