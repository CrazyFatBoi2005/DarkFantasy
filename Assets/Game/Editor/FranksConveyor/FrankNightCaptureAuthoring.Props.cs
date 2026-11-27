using System;
using System.Collections.Generic;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class FrankNightCaptureAuthoring
    {
        private const string Props = "Assets/Game/Art/FranksConveyor/NightCapture";
        private const string HouseArt = "Assets/Game/Art/FranksFarmArchitecture";
        private const float CellHalfWidth = .91f, CellDepth = 1.44f, CellHeight = 2.14f;
        private const string GateName = "Cell gate | hinge";

        private static GameObject BuildCell()
        {
            var iron = Asset<Material>(HouseArt + "/Black_iron.mat");
            var oak = Asset<Material>(HouseArt + "/HouseExterior/HouseInteriorOak64.mat");
            return SavePrefab("FrankBasementCell", root =>
            {
                Block(root, "Oak cell base", new Vector3(0, .055f, 0),
                    new Vector3(1.97f, .11f, 1.56f), oak, true);
                var left = Group("West side", root);
                var right = Group("East side", root);
                var back = Group("Rear wall", root);
                var ceiling = Group("Roof", root);
                for (int i = 0; i <= 7; i++)
                {
                    float z = Mathf.Lerp(-CellDepth / 2, CellDepth / 2, i / 7f);
                    Block(left, "Upright", new Vector3(-CellHalfWidth, CellHeight / 2, z),
                        new Vector3(.047f, CellHeight, .047f), iron);
                    Block(right, "Upright", new Vector3(CellHalfWidth, CellHeight / 2, z),
                        new Vector3(.047f, CellHeight, .047f), iron);
                }
                for (int i = 0; i <= 9; i++)
                {
                    float x = Mathf.Lerp(-CellHalfWidth, CellHalfWidth, i / 9f);
                    Block(back, "Upright", new Vector3(x, CellHeight / 2, -CellDepth / 2),
                        new Vector3(.047f, CellHeight, .047f), iron);
                    Block(ceiling, "Roof bar", new Vector3(x, CellHeight, 0),
                        new Vector3(.043f, .047f, CellDepth), iron);
                }

                foreach (float y in new[] { .16f, 1.02f, CellHeight })
                {
                    Block(left, "Iron tie", new Vector3(-CellHalfWidth, y, 0),
                        new Vector3(.065f, .066f, CellDepth), iron);
                    Block(right, "Iron tie", new Vector3(CellHalfWidth, y, 0),
                        new Vector3(.065f, .066f, CellDepth), iron);
                    Block(back, "Iron tie", new Vector3(0, y, -CellDepth / 2),
                        new Vector3(2 * CellHalfWidth, .066f, .065f), iron);
                }
                AddBox(left, new Vector3(-CellHalfWidth, CellHeight / 2, 0),
                    new Vector3(.07f, CellHeight, CellDepth));
                AddBox(right, new Vector3(CellHalfWidth, CellHeight / 2, 0),
                    new Vector3(.07f, CellHeight, CellDepth));
                AddBox(back, new Vector3(0, CellHeight / 2, -CellDepth / 2),
                    new Vector3(2 * CellHalfWidth, CellHeight, .07f));
                AddBox(ceiling, new Vector3(0, CellHeight, 0),
                    new Vector3(2 * CellHalfWidth, .08f, CellDepth));

                var gate = Group(GateName, root);
                gate.localPosition = new Vector3(-CellHalfWidth, 0, CellDepth / 2);
                float gateWidth = 2 * CellHalfWidth;
                for (int i = 0; i <= 9; i++)
                    Block(gate, "Gate bar", new Vector3(gateWidth * i / 9f, CellHeight / 2, 0),
                        new Vector3(.049f, CellHeight, .049f), iron);
                foreach (float y in new[] { .16f, 1.02f, CellHeight })
                    Block(gate, "Gate crossbar", new Vector3(gateWidth / 2, y, 0),
                        new Vector3(gateWidth, .065f, .075f), iron);
                Block(gate, "Latch plate", new Vector3(gateWidth - .13f, 1.10f, .035f),
                    new Vector3(.23f, .20f, .07f), iron);
                AddBox(gate, new Vector3(gateWidth / 2, CellHeight / 2, 0),
                    new Vector3(gateWidth, CellHeight, .085f));
                gate.gameObject.AddComponent<DoorInteract>().Configure(-100f, true);
            });
        }

        private static GameObject BuildBody()
        {
            var linen = Asset<Material>(HouseArt + "/HouseInteriorR1/Materials/Cloth.mat");
            var cloth = Asset<Material>(HouseArt + "/HouseInteriorR1/Materials/RugRust.mat");
            var mesh = BodyMesh();
            return SavePrefab("FrankWifesBody", root =>
            {
                root.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                root.gameObject.AddComponent<MeshRenderer>().sharedMaterials = new[] { linen, cloth };
            });
        }

        private static Mesh BodyMesh()
        {
            // Cross sections give the shroud a shoulder, hip, knees and a head silhouette at native resolution.
            var sections = new[]
            {
                new Vector4(-.85f, .13f, .08f, .01f), new Vector4(-.70f, .20f, .13f, -.02f),
                new Vector4(-.37f, .23f, .19f, -.02f), new Vector4(-.12f, .30f, .25f, .01f),
                new Vector4(.14f, .24f, .26f, -.03f), new Vector4(.40f, .34f, .34f, .02f),
                new Vector4(.59f, .19f, .27f, .035f), new Vector4(.71f, .105f, .24f, .035f),
                new Vector4(.80f, .14f, .31f, .046f), new Vector4(.91f, .126f, .27f, .053f),
                new Vector4(.98f, .07f, .16f, .065f)
            };
            const int sides = 8;
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var seam = new List<int>();
            var fabric = new List<int>();
            for (int k = 0; k < sections.Length; k++)
            {
                var s = sections[k];
                for (int side = 0; side <= sides; side++)
                {
                    float angle = side * Mathf.PI * 2 / sides;
                    float crease = Mathf.Sin(k * 2.8f + side * 1.6f) * .014f;
                    vertices.Add(new Vector3(s.w + Mathf.Cos(angle) * s.y, .035f +
                        Mathf.Max(0, Mathf.Sin(angle)) * (s.z + crease), s.x));
                    uv.Add(new Vector2((float)side / sides, (s.x + 1) / 2));
                    if (k == 0 || side == 0) continue;
                    int i = vertices.Count - 1;
                    int p = i - sides - 1;
                    var slot = k == 5 ? seam : fabric;
                    slot.AddRange(new[] { p - 1, p, i - 1, i - 1, p, i });
                }
            }
            for (int side = 1; side < sides - 1; side++)
            {
                fabric.AddRange(new[] { 0, side + 1, side });
                int last = (sections.Length - 1) * (sides + 1);
                fabric.AddRange(new[] { last, last + side, last + side + 1 });
            }
            var mesh = new Mesh { name = "Shrouded body" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(fabric, 0);
            mesh.SetTriangles(seam, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            string path = Props + "/FrankWifesShroud.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!existing)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        private static GameObject BuildKey()
        {
            var iron = Asset<Material>(HouseArt + "/HouseExterior/HouseIron64.mat");
            return SavePrefab("FrankCellKey", root =>
            {
                for (int i = 0; i < 8; i++)
                {
                    var turn = Quaternion.Euler(0, 0, i * 45);
                    var bow = Block(root, "Bow", turn * new Vector3(.047f, 0, 0),
                        new Vector3(.018f, .05f, .025f), iron);
                    bow.localRotation = turn;
                }
                Block(root, "Key shaft", new Vector3(.109f, 0, 0), new Vector3(.14f, .021f, .024f), iron);
                Block(root, "Double bit", new Vector3(.17f, -.031f, 0), new Vector3(.045f, .066f, .026f), iron);
                Block(root, "Notch", new Vector3(.132f, -.019f, 0), new Vector3(.019f, .037f, .026f), iron);
                AddBox(root, new Vector3(.06f, 0, 0), new Vector3(.37f, .17f, .21f), true);
            });
        }

        private static GameObject SavePrefab(string name, Action<Transform> build)
        {
            var source = new GameObject(name);
            try
            {
                build(source.transform);
                var asset = PrefabUtility.SaveAsPrefabAsset(source, Props + "/" + name + ".prefab");
                if (!asset) throw new InvalidOperationException($"Failed to save {name}.");
                return asset;
            }
            finally { Object.DestroyImmediate(source); }
        }

        private static Transform Block(Transform parent, string name, Vector3 position, Vector3 size,
            Material material, bool solid = false)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            var t = cube.transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            t.localScale = size;
            cube.GetComponent<MeshRenderer>().sharedMaterial = material;
            if (!solid) Object.DestroyImmediate(cube.GetComponent<BoxCollider>());
            return t;
        }

        private static void AddBox(Transform parent, Vector3 center, Vector3 size, bool trigger = false)
        {
            var box = parent.gameObject.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            box.isTrigger = trigger;
        }
    }
}
