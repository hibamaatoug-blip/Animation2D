using System;
using System.IO;
using UnityEngine;

public class PlayerDatabase
{
    private readonly string filePath;

    public string FilePath => filePath;

    public PlayerDatabase()
    {
        filePath = Path.GetFullPath(Path.Combine(
            Application.dataPath, "..", "..",
            "SharedDB", "playerData.json"
        ));

        string directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        Debug.Log("DATABASE FILE PATH: " + filePath);
        Debug.Log("DATABASE FILE EXISTS: " + File.Exists(filePath));

        if (!File.Exists(filePath))
        {
            File.WriteAllText(filePath, "{}");
            Debug.Log("Database created: " + filePath);
        }
    }

    public DateTime GetLastWriteUtc()
    {
        if (!File.Exists(filePath))
            return DateTime.MinValue;

        try
        {
            return File.GetLastWriteTimeUtc(filePath);
        }
        catch
        {
            return DateTime.MinValue;
        }
    }

    public PlayerData GetPlayer()
    {
        try
        {
            if (!File.Exists(filePath))
            {
                Debug.LogError("Database file does not exist!");
                return null;
            }

            string json = File.ReadAllText(filePath);
            if (string.IsNullOrWhiteSpace(json) || json.Trim() == "{}")
            {
                Debug.LogWarning("Database file is empty.");
                return null;
            }

            PlayerData player = JsonUtility.FromJson<PlayerData>(json);
            if (player == null || string.IsNullOrEmpty(player.playerId))
            {
                Debug.LogError("Player data could not be loaded or playerId is missing.");
                return null;
            }

            return player;
        }
        catch (Exception e)
        {
            Debug.LogError("Database read error: " + e);
            return null;
        }
    }

    public bool SavePlayer(PlayerData player)
    {
        if (player == null || string.IsNullOrEmpty(player.playerId))
            return false;

        try
        {
            string json = JsonUtility.ToJson(player, true);
            File.WriteAllText(filePath, json);
            Debug.Log("DATABASE UPDATED:\n" + json);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError("Database write error: " + e.Message);
            return false;
        }
    }
}
