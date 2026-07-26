using UnityEngine;

namespace DarkFantasy.Knowledge
{
    /// <summary>
    /// A class of thing the players can learn about. Knowledge is tracked per definition, never
    /// per scene instance: recognising one dagger recognises every dagger.
    /// </summary>
    [CreateAssetMenu(menuName = "Dark Fantasy/Item Definition", fileName = "Item")]
    public sealed class ItemDefinition : ScriptableObject
    {
        [Tooltip("Stable id used by the knowledge registry and the network. Falls back to the asset name.")]
        [SerializeField] private string id;

        [Tooltip("Reserved for the intelligence check that will gate identification later.")]
        [SerializeField] private int identifyDifficulty = 10;

        public string Id => string.IsNullOrWhiteSpace(id) ? name : id;

        public int IdentifyDifficulty => identifyDifficulty;
    }
}
