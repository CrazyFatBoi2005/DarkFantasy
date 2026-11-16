namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Where the one player prefab of the project lives. Every game and test scene uses it; scene builders and
    /// tests load it from here. A new player feature goes on this prefab, never on a copy in a scene.
    /// </summary>
    public static class SharedPlayer
    {
        public const string Path = "Assets/Game/Prefabs/Player.prefab";
    }
}
