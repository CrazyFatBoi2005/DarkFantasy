using DarkFantasy.Equipment;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    // Slot symbols are neutral fallbacks until authored item art is transferred.
    public sealed class EquipmentSlotGlyph : MaskableGraphic
    {
        [SerializeField] private EquipmentSlot slot;
        private static readonly string[][] Patterns =
        {
            new[] { "..#####..", ".##...##.", "##.....##", "#.......#", "#..#.#..#", "##.....##", ".##...##.", "..#####..", "...###..." },
            new[] { ".##...##.", "#########", "##.###.##", "...###...", "...###...", "..#####..", "..#####..", "..#####..", "..#####.." },
            new[] { "....#....", "..#.#.#..", "..#.#.#..", "..#.#.#.#", "..#######", "#.#######", "########.", ".######..", "..####..." },
            new[] { ".........", "...####..", "...####..", "...####..", "...####..", "..#####..", ".######..", "########.", "########." },
            new[] { ".........", "#########", "#..###..#", "#..#.#..#", "#..###..#", "#########", ".........", ".........", "........." },
            new[] { ".###.###.", "#########", "###...###", "##.....##", "#.......#", ".........", ".........", ".........", "........." },
            new[] { ".........", "..#...#..", ".##...##.", ".###.###.", "..#####..", "...###...", "....#....", ".........", "........." },
            new[] { "...###...", "..#####..", "..#...#..", "..#...#..", "..#...#..", "..#####..", "...###...", ".........", "........." }
        };
        public void Configure(EquipmentSlot value, Color tint)
        {
            slot = value; color = tint; raycastTarget = false; SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            int index;
            switch (slot)
            {
                case EquipmentSlot.Head: index = 0; break;
                case EquipmentSlot.Torso: index = 1; break;
                case EquipmentSlot.LeftHand: case EquipmentSlot.RightHand: index = 2; break;
                case EquipmentSlot.LeftFoot: case EquipmentSlot.RightFoot: index = 3; break;
                case EquipmentSlot.Waist: index = 4; break;
                case EquipmentSlot.Shoulders: index = 5; break;
                case EquipmentSlot.Neck: index = 6; break;
                default: index = 7; break;
            }
            var pattern = Patterns[index];
            var rect = rectTransform.rect;
            float pixel = Mathf.Max(1f, Mathf.Floor(Mathf.Min(rect.width, rect.height) / 9f));
            float left = Mathf.Round(rect.center.x - pixel * 4.5f);
            float top = Mathf.Round(rect.center.y + pixel * 4.5f);
            bool mirror = slot == EquipmentSlot.LeftHand || slot == EquipmentSlot.LeftFoot;
            for (int y = 0; y < pattern.Length; y++)
                for (int x = 0; x < pattern[y].Length; x++)
                {
                    if (pattern[y][x] != '#') continue;
                    float px = left + (mirror ? 8 - x : x) * pixel;
                    float py = top - (y + 1) * pixel;
                    int start = mesh.currentVertCount;
                    mesh.AddVert(new Vector3(px, py), color, Vector2.zero);
                    mesh.AddVert(new Vector3(px, py + pixel), color, Vector2.zero);
                    mesh.AddVert(new Vector3(px + pixel, py + pixel), color, Vector2.zero);
                    mesh.AddVert(new Vector3(px + pixel, py), color, Vector2.zero);
                    mesh.AddTriangle(start, start + 1, start + 2);
                    mesh.AddTriangle(start, start + 2, start + 3);
                }
        }
    }
}
