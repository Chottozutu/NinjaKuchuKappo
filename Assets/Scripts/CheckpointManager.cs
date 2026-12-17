using UnityEngine;

public static class CheckpointManager
{
    public static bool HasCheckpoint { get; private set; }
    public static Vector2 RespawnPosition { get; private set; }

    public static void SetCheckpoint(Vector2 position)
    {
        HasCheckpoint = true;
        RespawnPosition = position;
    }

    public static void ClearCheckpoint()
    {
        HasCheckpoint = false;
        RespawnPosition = Vector2.zero;
    }
}