using System.Collections;
using UnityEngine;

/// <summary>
/// Attached to the Player in gameplay levels to periodically persist position, rotation, scale, and scene to SharedDB/playerData.json.
/// </summary>
public class PlayerSaver : MonoBehaviour
{
    [SerializeField] private float saveInterval = 2f;

    private IEnumerator Start()
    {
        PlayerDataManager.EnsureInstance();

        while (true)
        {
            yield return new WaitForSeconds(saveInterval);
            Save();
        }
    }

    private void OnApplicationQuit()
    {
        Save();
    }

    public void Save()
    {
        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.SaveCheckpoint(transform);
        }
    }
}
