using UnityEngine;

/// <summary>
/// Element de nourriture ramassable par le joueur dans la scene.
/// </summary>
public class Food : MonoBehaviour
{
    [SerializeField] private int points = 20;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.AddScore(points);
            }

            PlayerGrowth growth = other.GetComponent<PlayerGrowth>();
            if (growth != null)
            {
                growth.Grow();
            }

            Destroy(gameObject);
        }
    }
}
