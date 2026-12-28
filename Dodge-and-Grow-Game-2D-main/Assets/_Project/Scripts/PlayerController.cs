using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    public float speed = 8f;

    private Rigidbody2D rb;
    private Animator animator;
    private SpriteRenderer spriteRenderer;
    private Vector2 moveInput;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    private void Update()
    {
        moveInput = Vector2.zero;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            // Vertical : W, Z (AZERTY) ou Fleche Haut / S ou Fleche Bas
            if (keyboard.wKey.isPressed || keyboard.zKey.isPressed || keyboard.upArrowKey.isPressed)
            {
                moveInput.y += 1f;
            }
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed)
            {
                moveInput.y -= 1f;
            }

            // Horizontal : A, Q (AZERTY) ou Fleche Gauche / D ou Fleche Droite
            if (keyboard.aKey.isPressed || keyboard.qKey.isPressed || keyboard.leftArrowKey.isPressed)
            {
                moveInput.x -= 1f;
            }
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed)
            {
                moveInput.x += 1f;
            }

            // Normalisation pour eviter d'aller plus vite en diagonale
            if (moveInput.sqrMagnitude > 1f)
            {
                moveInput.Normalize();
            }
        }

        // Mise à jour de l'animation de marche / attente
        if (animator != null)
        {
            animator.SetBool("IsMoving", moveInput.sqrMagnitude > 0.01f);
        }

        // Retournement horizontal (flipX) : gauche = true, droite = false
        // Quand il n'y a pas d'input horizontal (moveInput.x == 0), on conserve la dernière valeur
        if (spriteRenderer != null)
        {
            if (moveInput.x < -0.01f)
            {
                spriteRenderer.flipX = true;
            }
            else if (moveInput.x > 0.01f)
            {
                spriteRenderer.flipX = false;
            }
        }
    }

    private void FixedUpdate()
    {
        if (rb != null)
        {
            rb.linearVelocity = moveInput * speed;
        }
    }
}
