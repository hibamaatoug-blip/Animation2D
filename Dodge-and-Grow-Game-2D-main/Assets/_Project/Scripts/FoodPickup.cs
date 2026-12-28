using UnityEngine;

public class FoodPickup : MonoBehaviour
{
    public int points = 20;
    public float growAmount = 0.1f;

    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerController player = other.GetComponent<PlayerController>();
        if (player == null)
        {
            player = other.GetComponentInParent<PlayerController>();
        }

        if (player != null)
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnFoodEaten(this);
            }

            AudioManager.Play(AudioManager.SoundId.Eat);
            Destroy(gameObject);
        }
    }
}
