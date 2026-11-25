using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Map
{
    internal static class MapMarkerArt
    {
        internal enum Symbol { Player, Npc, Interaction, Ring, Brackets, Stamp, Dot, Badge }
        private const int Resolution = 64;
        private static readonly Texture2D[] textures = new Texture2D[8];
        private static readonly Dictionary<MapDefinition.LandmarkKind, Texture2D> landmarkIcons = new();

        // Matches NecromancerHeadVfx.PlayerColor in the integration branch.
        // The map lab branch does not include the skull VFX assembly yet.
        internal static Color PlayerColor(ulong slot) => (slot % 4) switch
        {
            1 => new Color(.94f,.55f,.14f),
            2 => new Color(.68f,.34f,.92f),
            3 => new Color(.2f,.8f,.48f),
            _ => new Color(.12f,.72f,.76f)
        };

        internal static void Draw(Symbol symbol, Vector2 at, float size, Color color)
        {
            Color previous = GUI.color;
            var rect = new Rect(at.x-size*.5f, at.y-size*.5f, size, size);
            GUI.color = color;
            GUI.DrawTexture(rect, Get(symbol));
            GUI.color = previous;
        }

        internal static void DrawLandmark(MapDefinition.LandmarkKind kind, Vector2 at)
        {
            if (kind == MapDefinition.LandmarkKind.Legacy)
            {
                Draw(Symbol.Interaction, at, 24, new Color(.025f, .027f, .037f, .95f));
                Draw(Symbol.Interaction, at, 19, new Color(.92f, .76f, .50f));
                return;
            }

            if (!landmarkIcons.TryGetValue(kind, out var icon))
            {
                icon = Resources.Load<Texture2D>("Map/Icons/" + kind.ToString().ToLowerInvariant());
                landmarkIcons.Add(kind, icon);
            }

            Draw(Symbol.Badge, at, 25, new Color(.006f, .008f, .012f, .95f));
            if (!icon)
            {
                Draw(Symbol.Interaction, at, 19, new Color(.92f, .76f, .50f));
                return;
            }

            Color previous = GUI.color;
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(at.x - 10, at.y - 10, 20, 20), icon);
            GUI.color = previous;
        }

        private static Texture2D Get(Symbol symbol)
        {
            int index = (int)symbol;
            if (textures[index]) return textures[index];
            var texture = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, false)
            { name = "Map " + symbol, hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[Resolution * Resolution];
            for (int y=0; y<Resolution; y++) for (int x=0; x<Resolution; x++)
            {
                var p = new Vector2((x+.5f)*2/Resolution-1, (y+.5f)*2/Resolution-1);
                float a = Mathf.Abs(p.x), b = Mathf.Abs(p.y);
                float d = symbol switch
                {
                    Symbol.Player => Mathf.Max(-p.y-.54f, a+p.y*.54f-.46f),
                    Symbol.Npc => Mathf.Min((p-new Vector2(0,.32f)).magnitude-.23f,
                        Mathf.Max((p+new Vector2(0,.49f)).magnitude-.55f, p.y*-1-.56f)),
                    Symbol.Interaction => Mathf.Abs(a+b-.64f)-.10f,
                    Symbol.Ring => Mathf.Abs(p.magnitude-.74f)-.055f,
                    Symbol.Brackets => Mathf.Max(Mathf.Abs(Mathf.Max(a,b)-.70f)-.06f,.43f-Mathf.Min(a,b)),
                    Symbol.Stamp => Mathf.Min(Mathf.Abs(a+b-.65f)-.08f,Mathf.Max(a-.045f,Mathf.Abs(p.y+.65f)-.22f)),
                    Symbol.Badge => p.magnitude-.92f,
                    _ => p.magnitude-.26f
                };
                pixels[y*Resolution+x] = new Color32(255,255,255,(byte)(255*Mathf.Clamp01(.5f-d*Resolution*.5f)));
            }
            texture.SetPixels32(pixels); texture.Apply(false,true);
            return textures[index] = texture;
        }
    }
}
