using System.Collections.Generic;
using UnityEngine;
using DarkFantasy.UI;

namespace DarkFantasy.Map
{
    internal static class MapMarkerArt
    {
        internal enum Symbol { Player, Npc, Interaction, Ring, Brackets, Stamp, Dot, Badge }
        internal const float LandmarkDiameter = 34f;
        internal const float ActorDiameter = 29f;
        private const int Resolution = 64;
        private static int serial;
        internal static void BeginFrame()=>serial=0;
        private static readonly Color BadgeFill = new Color32(11, 13, 19, 255);
        private static readonly Color BadgeRim = new Color32(215, 216, 204, 255);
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

        internal static void Draw(Symbol symbol, Vector2 at, float size, Color color, UiOverlaySurface surface=null)
        {
            Color previous = GUI.color;
            var rect = new Rect(at.x-size*.5f, at.y-size*.5f, size, size);
            if(surface!=null){surface.Texture("symbol-"+serial++,rect,Get(symbol),color);return;}
            GUI.color = color;
            GUI.DrawTexture(rect, Get(symbol));
            GUI.color = previous;
        }

        internal static void DrawLandmark(MapDefinition.LandmarkKind kind, Vector2 at, UiOverlaySurface surface=null)
        {
            DrawBadge(at, LandmarkDiameter, BadgeRim,surface);
            if (kind == MapDefinition.LandmarkKind.Legacy)
            {
                Draw(Symbol.Interaction, at, 25f, BadgeRim,surface);
                return;
            }

            if (!landmarkIcons.TryGetValue(kind, out var icon))
            {
                icon = Resources.Load<Texture2D>("Map/Icons/" + kind.ToString().ToLowerInvariant());
                landmarkIcons.Add(kind, icon);
            }
            if (!icon)
            {
                Draw(Symbol.Interaction, at, 25f, BadgeRim,surface);
                return;
            }

            const float glyphSize = 28f;
            if(surface!=null){surface.Texture("symbol-"+serial++,new Rect(at.x-glyphSize*.5f,at.y-glyphSize*.5f,glyphSize,glyphSize),icon);return;}
            Color previous = GUI.color;
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(at.x - glyphSize * .5f, at.y - glyphSize * .5f, glyphSize, glyphSize), icon);
            GUI.color = previous;
        }

        internal static void DrawActor(Symbol symbol, Vector2 at, Color tint, UiOverlaySurface surface=null)
        {
            DrawBadge(at, ActorDiameter, tint,surface);
            Draw(symbol, at, 23f, tint,surface);
        }

        private static void DrawBadge(Vector2 at, float size, Color rim,UiOverlaySurface surface)
        {
            Draw(Symbol.Badge, at, size, BadgeFill,surface);
            Draw(Symbol.Badge, at, size - 2f, rim,surface);
            Draw(Symbol.Badge, at, size - 4f, BadgeFill,surface);
        }

        internal static void DrawLandmarkLeader(Vector2 anchor, Vector2 badge,UiOverlaySurface surface=null)
        {
            Vector2 direction = badge - anchor;
            float distance = direction.magnitude;
            if (distance <= LandmarkDiameter * .5f) return;

            if(surface!=null)
            {
                float startAt=Mathf.Min(15f,distance-LandmarkDiameter*.5f), lengthTo=distance-LandmarkDiameter*.4f-startAt;
                var center=anchor+direction.normalized*(startAt+lengthTo*.5f);
                float angle=-Mathf.Atan2(direction.y,direction.x)*Mathf.Rad2Deg;
                surface.Graphic("leader-back-"+serial++,new Rect(center.x-lengthTo*.5f,center.y-2,lengthTo,4),BadgeFill,angle);
                surface.Graphic("leader-"+serial++,new Rect(center.x-lengthTo*.5f,center.y-1,lengthTo,2),BadgeRim,angle);
                return;
            }
            var matrix = GUI.matrix;
            var color = GUI.color;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg, anchor);
            // The first part of the leader is inside the badge that forced this one aside.
            float start = Mathf.Min(15f, distance - LandmarkDiameter * .5f);
            float length = distance - LandmarkDiameter * .4f - start;
            GUI.color = BadgeFill;
            GUI.DrawTexture(new Rect(anchor.x + start, anchor.y - 2f, length, 4f), Texture2D.whiteTexture);
            GUI.color = BadgeRim;
            GUI.DrawTexture(new Rect(anchor.x + start, anchor.y - 1f, length, 2f), Texture2D.whiteTexture);
            GUI.color = color;
            GUI.matrix = matrix;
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
