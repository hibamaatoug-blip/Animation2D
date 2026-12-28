using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Gestionnaire de sauvegarde automatique et de restauration de l'etat de jeu pour la scene Game.
/// </summary>
[DefaultExecutionOrder(10)]
public class GameSaver : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField] private FoodSpawner foodSpawner;

    private void Awake()
    {
        FindReferencesIfNull();
    }

    private void Start()
    {
        FindReferencesIfNull();

        // Restauration de la sauvegarde si demandee par le menu principal
        if (SaveSystem.ContinueRequested)
        {
            LoadAndApplySave();
            SaveSystem.ContinueRequested = false;
        }

        // Sauvegarde automatique reguliere toutes les 5 secondes (utilisation exacte de "Save")
        InvokeRepeating("Save", 5f, 5f);
    }

    private void FindReferencesIfNull()
    {
        if (player == null)
        {
            GameObject playerGo = GameObject.FindWithTag("Player");
            if (playerGo == null)
            {
                PlayerController pc = FindFirstObjectByType<PlayerController>();
                if (pc != null) playerGo = pc.gameObject;
            }

            if (playerGo != null)
            {
                player = playerGo.transform;
            }
        }

        if (foodSpawner == null)
        {
            foodSpawner = FindFirstObjectByType<FoodSpawner>();
        }
    }

    /// <summary>
    /// Charge les donnees sauvegardees et retablit l'etat du joueur, du score et de la nourriture.
    /// </summary>
    private void LoadAndApplySave()
    {
        SaveData data = SaveSystem.Load();
        if (data == null)
        {
            Debug.LogWarning("[Save] Impossible de charger la sauvegarde (donnees nulles ou absentes).");
            return;
        }

        // Position, taille et vitesse du joueur
        if (player != null)
        {
            player.position = new Vector3(data.playerX, data.playerY, player.position.z);
            player.localScale = new Vector3(data.playerScale, data.playerScale, 1f);

            Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
            }
        }

        // Score du GameManager
        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetScore(data.score);
        }

        // Destruction de la nourriture actuelle
        Food[] existingFood = FindObjectsByType<Food>(FindObjectsSortMode.None);
        for (int i = 0; i < existingFood.Length; i++)
        {
            if (existingFood[i] != null)
            {
                Destroy(existingFood[i].gameObject);
            }
        }

        // Recreation de la nourriture aux positions sauvegardees
        if (foodSpawner != null && foodSpawner.FoodPrefab != null && data.foodPositions != null)
        {
            for (int i = 0; i < data.foodPositions.Count; i++)
            {
                Vector2 pos = data.foodPositions[i];
                Instantiate(foodSpawner.FoodPrefab, new Vector3(pos.x, pos.y, 0f), Quaternion.identity);
            }
        }

        Debug.Log($"[Save] Sauvegarde appliquee avec succes : pos=({data.playerX:F1},{data.playerY:F1}), score={data.score}, foodRestante={data.foodPositions?.Count ?? 0}");
    }

    /// <summary>
    /// Collecte l'ensemble de l'etat de la partie et l'enregistre via SaveSystem.
    /// </summary>
    public void Save()
    {
        FindReferencesIfNull();

        if (player == null)
        {
            Debug.LogWarning("[Save] Impossible de sauvegarder : Player est introuvable ou null !");
            return;
        }

        SaveData data = new SaveData();
        data.sceneName = SceneManager.GetActiveScene().name;
        data.playerX = player.position.x;
        data.playerY = player.position.y;
        data.playerScale = player.localScale.x;
        data.score = GameManager.Instance != null ? GameManager.Instance.Score : 0;

        data.foodPositions = new List<Vector2>();
        Food[] activeFood = FindObjectsByType<Food>(FindObjectsSortMode.None);
        for (int i = 0; i < activeFood.Length; i++)
        {
            if (activeFood[i] != null)
            {
                data.foodPositions.Add(new Vector2(activeFood[i].transform.position.x, activeFood[i].transform.position.y));
            }
        }

        SaveSystem.Save(data);
        Debug.Log($"[Save] sauvegarde écrite : scène={data.sceneName}, score={data.score}, pos=({data.playerX:F1},{data.playerY:F1}), foodCount={data.foodPositions.Count}");
    }

    private void OnApplicationQuit()
    {
        Save();
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus)
        {
            Save();
        }
    }

    private void OnDisable()
    {
        Save();
    }

    /// <summary>
    /// Sauvegarde l'etat actuel et retourne au menu principal.
    /// </summary>
    public void ReturnToMenu()
    {
        Save();
        SceneManager.LoadScene("MainMenu");
    }
}
