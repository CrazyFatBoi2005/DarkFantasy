using DarkFantasy.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.Map
{
    // Read the source prefab components so the Atlas follows subsequent HUD art changes.
    internal sealed class AtlasUiAssets : ScriptableObject
    {
        [SerializeField] private Image ashenPanelFrame;
        [SerializeField] private GameplayHudView hud;
        [SerializeField] private Texture2D paperGrain;
        internal Texture2D PaperGrain => paperGrain;
        internal Sprite Frame => ashenPanelFrame.sprite;
        internal GameplayHudView Hud => hud;
    }
}
