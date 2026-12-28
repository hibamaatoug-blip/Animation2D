using System;
using System.Globalization;
using TMPro;
using UnityEngine;

public class PlayerUIManager : MonoBehaviour
{
    [Header("Scene")]
    public TMP_Dropdown sceneDropdown;

    [Header("Position")]
    public TMP_InputField positionX;
    public TMP_InputField positionY;

    [Header("Rotation")]
    public TMP_InputField rotationX;
    public TMP_InputField rotationY;

    [Header("Scale")]
    public TMP_InputField scaleX;
    public TMP_InputField scaleY;

    private PlayerDatabase database;
    private DateTime lastLoadedWriteUtc = DateTime.MinValue;
    private float nextRefreshTime;

    private void Start()
    {
        database = new PlayerDatabase();
        LoadData();
    }

    private void Update()
    {
        if (database == null)
            return;

        if (Time.unscaledTime < nextRefreshTime)
            return;

        nextRefreshTime = Time.unscaledTime + 0.5f;

        if (IsUserEditingUI())
            return;

        DateTime currentWriteUtc = database.GetLastWriteUtc();
        if (currentWriteUtc != lastLoadedWriteUtc)
        {
            LoadData();
        }
    }

    public void LoadData()
    {
        if (database == null)
            database = new PlayerDatabase();

        PlayerData data = database.GetPlayer();
        lastLoadedWriteUtc = database.GetLastWriteUtc();

        if (data == null)
        {
            Debug.LogWarning("No player record found.");
            return;
        }

        if (sceneDropdown != null && sceneDropdown.options != null && sceneDropdown.options.Count > 0)
        {
            int sceneIndex = FindDropdownIndexForScene(data.currentScene);
            if (sceneIndex >= 0)
            {
                sceneDropdown.value = sceneIndex;
            }
            else
            {
                Debug.LogWarning("Saved scene '" + data.currentScene + "' is not in dropdown.");
            }
            sceneDropdown.RefreshShownValue();
        }

        if (data.transform == null)
            return;

        if (positionX != null) positionX.text = Format(data.transform.positionX);
        if (positionY != null) positionY.text = Format(data.transform.positionY);

        if (rotationX != null) rotationX.text = Format(data.transform.rotationX);
        if (rotationY != null) rotationY.text = Format(data.transform.rotationY);

        if (scaleX != null) scaleX.text = Format(data.transform.scaleX);
        if (scaleY != null) scaleY.text = Format(data.transform.scaleY);

        Debug.Log("Player data loaded successfully.");
    }

    public void ApplyTransform()
    {
        if (database == null)
            database = new PlayerDatabase();

        PlayerData data = database.GetPlayer();
        if (data == null)
        {
            data = new PlayerData
            {
                playerId = "Player01",
                lastCompletedLevel = 0,
                isGameCompleted = false
            };
        }

        if (sceneDropdown != null && sceneDropdown.options != null && sceneDropdown.options.Count > 0)
        {
            string selected = sceneDropdown.options[sceneDropdown.value].text;
            data.currentScene = MapDropdownOptionToGameScene(selected);
        }

        PlayerTransformData transformData = new PlayerTransformData();

        if (!ReadFloat(positionX, out transformData.positionX) ||
            !ReadFloat(positionY, out transformData.positionY) ||
            !ReadFloat(rotationX, out transformData.rotationX) ||
            !ReadFloat(rotationY, out transformData.rotationY) ||
            !ReadFloat(scaleX, out transformData.scaleX) ||
            !ReadFloat(scaleY, out transformData.scaleY))
        {
            Debug.LogError("Invalid transform values.");
            return;
        }

        data.transform = transformData;

        if (database.SavePlayer(data))
        {
            lastLoadedWriteUtc = database.GetLastWriteUtc();
            Debug.Log("Player transform successfully updated in database.");
        }
    }

    private int FindDropdownIndexForScene(string savedScene)
    {
        if (sceneDropdown == null || string.IsNullOrWhiteSpace(savedScene))
            return -1;

        int exact = sceneDropdown.options.FindIndex(
            o => o.text.Equals(savedScene, StringComparison.OrdinalIgnoreCase)
        );
        if (exact >= 0)
            return exact;

        if (savedScene.Equals("Game", StringComparison.OrdinalIgnoreCase))
        {
            return sceneDropdown.options.FindIndex(
                o => o.text.Equals("Level1", StringComparison.OrdinalIgnoreCase)
            );
        }

        if (savedScene.Equals("Level1", StringComparison.OrdinalIgnoreCase))
        {
            return sceneDropdown.options.FindIndex(
                o => o.text.Equals("Game", StringComparison.OrdinalIgnoreCase)
            );
        }

        return -1;
    }

    private static string MapDropdownOptionToGameScene(string optionText)
    {
        if (string.IsNullOrWhiteSpace(optionText))
            return "Game";

        string trimmed = optionText.Trim();
        if (trimmed.Equals("Level1", StringComparison.OrdinalIgnoreCase))
            return "Game";
        if (trimmed.Equals("Level2", StringComparison.OrdinalIgnoreCase))
            return "Level2";
        if (trimmed.Equals("Level3", StringComparison.OrdinalIgnoreCase))
            return "Level3";

        return trimmed;
    }

    private bool IsUserEditingUI()
    {
        if (sceneDropdown != null && sceneDropdown.IsExpanded)
            return true;

        return (positionX != null && positionX.isFocused) ||
               (positionY != null && positionY.isFocused) ||
               (rotationX != null && rotationX.isFocused) ||
               (rotationY != null && rotationY.isFocused) ||
               (scaleX != null && scaleX.isFocused) ||
               (scaleY != null && scaleY.isFocused);
    }

    private static bool ReadFloat(TMP_InputField input, out float value)
    {
        value = 0f;
        if (input == null)
            return false;

        string normalized = (input.text ?? string.Empty).Trim().Replace(',', '.');
        return float.TryParse(
            normalized,
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out value
        );
    }

    private static string Format(float value)
    {
        return value.ToString("G", CultureInfo.InvariantCulture);
    }
}
