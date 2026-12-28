using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Manages persistent player state (scene, transform, progress) shared with the Server project via SharedDB/playerData.json.
/// Supports Continue from MainMenu, periodic saving during gameplay, skipping levels, and live reloading when the server edits playerData.json.
/// </summary>
public class PlayerDataManager : MonoBehaviour
{
    public static PlayerDataManager Instance { get; private set; }

    private const float FilePollInterval = 0.25f;

    private PlayerData playerData;
    private string filePath;
    private bool isLoading;
    private bool pendingRestoreFromLoad;
    private bool pendingSpawnSave;

    private DateTime lastKnownFileWriteUtc = DateTime.MinValue;
    private string lastWrittenJson = string.Empty;
    private float nextPollTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        EnsureInstance();
    }

    public static PlayerDataManager EnsureInstance()
    {
        if (Instance != null)
            return Instance;

        PlayerDataManager existing = FindAnyObjectByType<PlayerDataManager>();
        if (existing != null)
        {
            Instance = existing;
            return Instance;
        }

        GameObject go = new GameObject("PlayerDataManager");
        Instance = go.AddComponent<PlayerDataManager>();
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        filePath = Path.GetFullPath(Path.Combine(
            Application.dataPath, "..", "..",
            "SharedDB", "playerData.json"
        ));

        Debug.Log("[PlayerDataManager] Database path: " + filePath);

        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;

        LoadData();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        if (isLoading)
            return;

        if (Time.unscaledTime >= nextPollTime)
        {
            nextPollTime = Time.unscaledTime + FilePollInterval;
            CheckForExternalChanges();
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!IsGameplayScene(scene.name))
            return;

        EnsurePlayerSaverInScene();

        // If LoadSavedGame is restoring an explicit saved/server transform, it handles restoration after 1 frame.
        if (pendingRestoreFromLoad)
            return;

        StartCoroutine(SaveInitialSceneSpawnNextFrame(scene.name));
    }

    private IEnumerator SaveInitialSceneSpawnNextFrame(string sceneName)
    {
        // Wait one frame so MazeLevel / directors finish placing the player at the level spawn point.
        yield return null;

        if (isLoading || pendingRestoreFromLoad)
            yield break;

        if (SceneManager.GetActiveScene().name != sceneName)
            yield break;

        Transform player = FindPlayerTransform();
        if (player == null)
            yield break;

        if (playerData == null)
        {
            playerData = new PlayerData
            {
                playerId = "Player01",
                lastCompletedLevel = 0,
                isGameCompleted = false
            };
        }
        else if (string.IsNullOrEmpty(playerData.playerId))
        {
            playerData.playerId = "Player01";
        }

        playerData.currentScene = sceneName;
        SaveTransform(player);
        WriteJSON();
        pendingSpawnSave = false;
    }

    private void EnsurePlayerSaverInScene()
    {
        Transform player = FindPlayerTransform();
        if (player == null)
            return;

        if (!player.gameObject.CompareTag("Player"))
        {
            player.gameObject.tag = "Player";
        }

        if (player.GetComponent<PlayerSaver>() == null)
        {
            player.gameObject.AddComponent<PlayerSaver>();
        }
    }

    public bool LoadData()
    {
        playerData = null;

        if (!File.Exists(filePath))
        {
            Debug.LogWarning("[PlayerDataManager] Database file not found: " + filePath);
            return false;
        }

        try
        {
            string json = File.ReadAllText(filePath);
            if (string.IsNullOrWhiteSpace(json) || json.Trim() == "{}")
            {
                return false;
            }

            PlayerData parsed = JsonUtility.FromJson<PlayerData>(json);
            if (parsed == null)
                return false;

            parsed.currentScene = NormalizeSceneName(parsed.currentScene);
            playerData = parsed;
            lastKnownFileWriteUtc = File.GetLastWriteTimeUtc(filePath);
            lastWrittenJson = json;
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError("[PlayerDataManager] Cannot read database: " + e.Message);
            return false;
        }
    }

    public bool HasValidSave()
    {
        if (!LoadData() || playerData == null)
            return false;

        string targetScene = NormalizeSceneName(playerData.currentScene);
        return IsGameplayScene(targetScene) && Application.CanStreamedLevelBeLoaded(targetScene);
    }

    // MAIN MENU: Start New Game button
    public void StartNewGame(string sceneToLoad = "Game")
    {
        if (isLoading)
            return;

        Time.timeScale = 1f;
        pendingRestoreFromLoad = false;
        pendingSpawnSave = true;

        string initialGameplayScene = IsGameplayScene(sceneToLoad) ? sceneToLoad : "Game";

        playerData = new PlayerData
        {
            playerId = "Player01",
            currentScene = initialGameplayScene,
            lastCompletedLevel = 0,
            isGameCompleted = false,
            transform = new PlayerTransformData
            {
                positionX = 0f,
                positionY = 0f,
                rotationX = 0f,
                rotationY = 0f,
                scaleX = 2f,
                scaleY = 2f
            }
        };

        WriteJSON();
        SceneManager.LoadScene(sceneToLoad);
    }

    // MAIN MENU: Continue button
    public void ContinueGame()
    {
        if (isLoading)
            return;

        if (!LoadData() || playerData == null)
        {
            Debug.LogError("[PlayerDataManager] Continue failed: no saved data.");
            return;
        }

        string targetScene = NormalizeSceneName(playerData.currentScene);

        if (string.IsNullOrEmpty(targetScene))
        {
            Debug.LogError("[PlayerDataManager] Saved gameplay scene is empty.");
            return;
        }

        if (!IsGameplayScene(targetScene))
        {
            Debug.LogError("[PlayerDataManager] Saved scene is not a gameplay scene: " + targetScene);
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(targetScene))
        {
            Debug.LogError("[PlayerDataManager] Scene not found in Build Settings: " + targetScene);
            return;
        }

        Time.timeScale = 1f;
        StartCoroutine(LoadSavedGame(targetScene));
    }

    // GAMEPLAY: Skip current level without interacting with enemies or winning (Levels 1 & 2 only)
    public void SkipToNextLevel()
    {
        if (isLoading)
            return;

        string currentScene = SceneManager.GetActiveScene().name;
        string nextScene = GetNextLevelScene(currentScene);
        if (string.IsNullOrEmpty(nextScene))
        {
            Debug.LogWarning("[PlayerDataManager] No next level to skip to from scene: " + currentScene);
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(nextScene))
        {
            Debug.LogError("[PlayerDataManager] Next scene not found in Build Settings: " + nextScene);
            return;
        }

        Time.timeScale = 1f;
        pendingRestoreFromLoad = false;
        pendingSpawnSave = true;

        int completedLevel = GetLevelNumber(currentScene);
        int nextLevel = GetLevelNumber(nextScene);

        if (playerData == null)
        {
            playerData = new PlayerData
            {
                playerId = "Player01",
                transform = new PlayerTransformData
                {
                    scaleX = 1f,
                    scaleY = 1f
                }
            };
        }

        playerData.lastCompletedLevel = Mathf.Max(playerData.lastCompletedLevel, completedLevel);
        playerData.currentScene = nextScene;
        playerData.isGameCompleted = false;

        if (nextLevel > 0)
        {
            LevelSelectMenu.UnlockLevel(nextLevel);
        }

        WriteJSON();
        SceneManager.LoadScene(nextScene);
    }

    private IEnumerator LoadSavedGame(string sceneName)
    {
        isLoading = true;
        pendingRestoreFromLoad = true;
        pendingSpawnSave = false;

        yield return SceneManager.LoadSceneAsync(sceneName);

        // Wait one frame for MazeLevel / scene initialization to complete before overriding transform.
        yield return null;

        EnsurePlayerSaverInScene();
        Transform player = FindPlayerTransform();

        if (player == null)
        {
            Debug.LogError("[PlayerDataManager] No Player found in " + sceneName);
        }
        else
        {
            RestoreTransform(player);
            Debug.Log("[PlayerDataManager] Player restored in " + sceneName);
        }

        pendingRestoreFromLoad = false;
        isLoading = false;
    }

    // GAMEPLAY ONLY: Register a new player
    public void RegisterPlayer(Transform player)
    {
        if (isLoading || player == null)
            return;

        if (!IsGameplayScene())
        {
            return;
        }

        if (File.Exists(filePath) && LoadData())
        {
            return;
        }

        playerData = new PlayerData
        {
            playerId = "Player01",
            currentScene = SceneManager.GetActiveScene().name,
            lastCompletedLevel = 0,
            isGameCompleted = false
        };

        SaveTransform(player);
        WriteJSON();
    }

    // GAMEPLAY ONLY: Save checkpoint
    public void SaveCheckpoint(Transform player)
    {
        if (isLoading || pendingRestoreFromLoad || pendingSpawnSave || player == null || !IsGameplayScene())
            return;

        // If the server updated playerData.json externally, apply that change instead of overwriting it.
        if (CheckForExternalChanges())
            return;

        if (playerData == null)
        {
            RegisterPlayer(player);
            return;
        }

        playerData.currentScene = SceneManager.GetActiveScene().name;
        SaveTransform(player);
        WriteJSON();
    }

    private bool CheckForExternalChanges()
    {
        if (!File.Exists(filePath))
            return false;

        DateTime currentWriteUtc;
        try
        {
            currentWriteUtc = File.GetLastWriteTimeUtc(filePath);
        }
        catch
        {
            return false;
        }

        if (currentWriteUtc == lastKnownFileWriteUtc)
            return false;

        string json;
        try
        {
            json = File.ReadAllText(filePath);
        }
        catch
        {
            // File may be mid-write by the server; try again on next poll.
            return false;
        }

        if (string.IsNullOrWhiteSpace(json) || json.Trim() == "{}")
            return false;

        if (json == lastWrittenJson)
        {
            lastKnownFileWriteUtc = currentWriteUtc;
            return false;
        }

        PlayerData externalData;
        try
        {
            externalData = JsonUtility.FromJson<PlayerData>(json);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[PlayerDataManager] Ignoring invalid external JSON update: " + e.Message);
            return false;
        }

        if (externalData == null)
            return false;

        externalData.currentScene = NormalizeSceneName(externalData.currentScene);
        playerData = externalData;
        lastKnownFileWriteUtc = currentWriteUtc;
        lastWrittenJson = json;

        Debug.Log("[PlayerDataManager] External server update detected. Scene=" + playerData.currentScene);

        if (!IsGameplayScene())
            return true;

        string activeScene = SceneManager.GetActiveScene().name;
        string targetScene = playerData.currentScene;

        if (!string.IsNullOrEmpty(targetScene) &&
            targetScene != activeScene &&
            IsGameplayScene(targetScene) &&
            Application.CanStreamedLevelBeLoaded(targetScene))
        {
            StartCoroutine(LoadSavedGame(targetScene));
            return true;
        }

        Transform player = FindPlayerTransform();
        if (player != null)
        {
            RestoreTransform(player);
        }

        return true;
    }

    private void SaveTransform(Transform player)
    {
        Rigidbody2D rb = player.GetComponent<Rigidbody2D>();

        Vector2 position = rb != null
            ? rb.position
            : (Vector2)player.position;

        float rotation = rb != null
            ? rb.rotation
            : player.eulerAngles.z;

        playerData.transform = new PlayerTransformData
        {
            positionX = position.x,
            positionY = position.y,
            rotationX = 0f,
            rotationY = rotation,
            scaleX = player.localScale.x,
            scaleY = player.localScale.y
        };
    }

    public void RestoreTransform(Transform player)
    {
        if (playerData == null || playerData.transform == null)
        {
            Debug.LogError("[PlayerDataManager] Saved transform is missing.");
            return;
        }

        PlayerTransformData saved = playerData.transform;
        Vector2 position = new Vector2(saved.positionX, saved.positionY);

        Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            rb.position = position;
            rb.rotation = saved.rotationY;
        }

        player.position = new Vector3(position.x, position.y, player.position.z);
        player.rotation = Quaternion.Euler(0f, 0f, saved.rotationY);

        float scaleX = (Mathf.Approximately(saved.scaleX, 0f) && Mathf.Approximately(saved.scaleY, 0f)) ? 1f : saved.scaleX;
        float scaleY = (Mathf.Approximately(saved.scaleX, 0f) && Mathf.Approximately(saved.scaleY, 0f)) ? 1f : saved.scaleY;
        player.localScale = new Vector3(scaleX, scaleY, player.localScale.z);

        Physics2D.SyncTransforms();
        Debug.Log("[PlayerDataManager] 2D Transform restored successfully.");
    }

    private void WriteJSON()
    {
        try
        {
            string dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonUtility.ToJson(playerData, true);
            File.WriteAllText(filePath, json);

            lastWrittenJson = json;
            lastKnownFileWriteUtc = File.GetLastWriteTimeUtc(filePath);
        }
        catch (Exception e)
        {
            Debug.LogError("[PlayerDataManager] Failed to write JSON: " + e.Message);
        }
    }

    public static bool IsGameplayScene()
    {
        return IsGameplayScene(SceneManager.GetActiveScene().name);
    }

    public static bool IsGameplayScene(string sceneName)
    {
        return sceneName == "Game" || sceneName == "Level2" || sceneName == "Level3";
    }

    public static string NormalizeSceneName(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
            return string.Empty;

        string trimmed = sceneName.Trim();
        if (trimmed.Equals("Level1", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("Region_1", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("Game", StringComparison.OrdinalIgnoreCase))
        {
            return "Game";
        }

        if (trimmed.Equals("Level2", StringComparison.OrdinalIgnoreCase))
            return "Level2";

        if (trimmed.Equals("Level3", StringComparison.OrdinalIgnoreCase))
            return "Level3";

        return trimmed;
    }

    public static string GetNextLevelScene(string currentScene)
    {
        if (currentScene == "Game") return "Level2";
        if (currentScene == "Level2") return "Level3";
        return null;
    }

    public static int GetLevelNumber(string sceneName)
    {
        if (sceneName == "Game") return 1;
        if (sceneName == "Level2") return 2;
        if (sceneName == "Level3") return 3;
        return 0;
    }

    private static Transform FindPlayerTransform()
    {
        GameObject playerGo = null;
        try
        {
            playerGo = GameObject.FindGameObjectWithTag("Player");
        }
        catch
        {
            // Ignore if tag isn't defined yet.
        }

        if (playerGo == null)
        {
            PlayerController pc = FindAnyObjectByType<PlayerController>();
            if (pc != null)
            {
                playerGo = pc.gameObject;
            }
        }

        return playerGo != null ? playerGo.transform : null;
    }

    public PlayerData GetPlayerData()
    {
        return playerData;
    }
}
