using System;

[Serializable]
public class PlayerData
{
    public string playerId;
    public string currentScene;
    public int lastCompletedLevel;
    public bool isGameCompleted;
    public PlayerTransformData transform;
}
