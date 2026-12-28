using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Structure de donnees serialisable pour la sauvegarde JSON.
/// </summary>
[Serializable]
public class SaveData
{
    public string sceneName = "Game";
    public int score = 0;
    public float playerX = 0f;
    public float playerY = 0f;
    public float playerScale = 1f;
    public int lives = 3;
    public List<Vector2> foodPositions = new List<Vector2>();
}

/// <summary>
/// Systeme central de sauvegarde et chargement base sur JsonUtility et PlayerPrefs.
/// </summary>
public static class SaveSystem
{
    private const string SaveKey = "SaveData";

    /// <summary>
    /// Vrai si le joueur a clique sur CONTINUE dans le menu principal pour reprendre sa partie.
    /// </summary>
    public static bool ContinueRequested { get; set; } = false;

    /// <summary>
    /// Indique si une sauvegarde existe dans PlayerPrefs.
    /// </summary>
    public static bool HasSave => PlayerPrefs.HasKey(SaveKey);

    /// <summary>
    /// Nom de la scene sauvegardee (retrocompatibilite).
    /// </summary>
    public static string SavedScene
    {
        get
        {
            SaveData data = Load();
            return !string.IsNullOrEmpty(data?.sceneName) ? data.sceneName : "Game";
        }
    }

    /// <summary>
    /// Score sauvegarde (retrocompatibilite).
    /// </summary>
    public static int SavedScore => Load()?.score ?? 0;

    /// <summary>
    /// Charge les donnees sauvegardees depuis PlayerPrefs.
    /// Retourne null si aucune sauvegarde n'existe ou si le JSON est vide / illisible.
    /// </summary>
    public static SaveData Load()
    {
        if (!HasSave)
        {
            return null;
        }

        string json = PlayerPrefs.GetString(SaveKey, string.Empty);
        if (string.IsNullOrEmpty(json))
        {
            return null;
        }

        try
        {
            SaveData data = JsonUtility.FromJson<SaveData>(json);
            return data;
        }
        catch (Exception e)
        {
            Debug.LogError("[SaveSystem] Erreur lors du parsing JSON de la sauvegarde : " + e.Message);
            return null;
        }
    }

    /// <summary>
    /// Enregistre les donnees au format JSON dans PlayerPrefs et force l'ecriture sur disque.
    /// </summary>
    public static void Save(SaveData d)
    {
        if (d == null) return;

        string json = JsonUtility.ToJson(d);
        PlayerPrefs.SetString(SaveKey, json);
        PlayerPrefs.Save();
    }

    /// <summary>
    /// Supprime la sauvegarde existante dans PlayerPrefs et enregistre immediatement.
    /// </summary>
    public static void Delete()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();
    }
}
