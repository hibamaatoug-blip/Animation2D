using UnityEngine;

/// <summary>
/// Fait apparaitre la nourriture aleatoirement dans la zone de jeu au demarrage.
/// </summary>
[DefaultExecutionOrder(-10)]
public class FoodSpawner : MonoBehaviour
{
    [SerializeField] private GameObject foodPrefab;
    [SerializeField] private int count = 15;
    [SerializeField] private Vector2 area = new Vector2(8f, 4.5f);

    /// <summary>
    /// Prefab de la nourriture utilise pour l'instanciation.
    /// </summary>
    public GameObject FoodPrefab => foodPrefab;

    private void Start()
    {
        // Ne genere pas la nourriture aleatoire si le joueur a demande de reprendre une sauvegarde
        if (!SaveSystem.ContinueRequested)
        {
            SpawnAllFood();
        }
    }

    /// <summary>
    /// Instancie le nombre demande d'elements de nourriture a des positions aleatoires.
    /// </summary>
    public void SpawnAllFood()
    {
        if (foodPrefab == null)
        {
            Debug.LogWarning("[FoodSpawner] foodPrefab n'est pas assigne.");
            return;
        }

        for (int i = 0; i < count; i++)
        {
            float randX = Random.Range(-area.x, area.x);
            float randY = Random.Range(-area.y, area.y);
            Vector3 spawnPos = new Vector3(randX, randY, 0f);
            Instantiate(foodPrefab, spawnPos, Quaternion.identity);
        }
    }
}
