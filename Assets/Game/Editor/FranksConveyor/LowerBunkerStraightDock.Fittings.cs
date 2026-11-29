using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class LowerBunkerStraightDock
    {
        // Each fitting is a reusable source prefab. Only its authored placement and event references live in the farm.
        private static GameObject Fitting(string name, Action<Transform> build)
        {
            string path = PrefabFolder + "/" + name + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing) return existing;
            var go = new GameObject(name);
            try
            {
                build(go.transform);
                return PrefabUtility.SaveAsPrefabAsset(go, path);
            }
            finally { Object.DestroyImmediate(go); }
        }

        private static Transform Part(Transform parent, string name, Mesh mesh, Material material, Vector3 position)
        {
            var t = Group(parent, name, position);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return t;
        }

        private static Mesh MeshAsset(string name, List<Vector3> vertices, List<int> triangles)
        {
            string path = PrefabFolder + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) return existing;
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            var uv = new List<Vector2>(vertices.Count);
            foreach (var p in vertices) uv.Add(new Vector2(p.x + p.z, p.y));
            mesh.SetUVs(0, uv);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static void Quad(List<int> tris, int a, int b, int c, int d)
        { tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(a); tris.Add(c); tris.Add(d); }

        private static Mesh Turned(string name, int segments, params Vector2[] profile)
        {
            // Profile runs from the bottom to the lip. Each profile row has a physical radius in metres.
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < profile.Length; i++)
                for (int j = 0; j < segments; j++)
                {
                    float a = 2 * Mathf.PI * j / segments;
                    v.Add(new Vector3(Mathf.Cos(a) * profile[i].x, profile[i].y, Mathf.Sin(a) * profile[i].x));
                }
            for (int i = 0; i + 1 < profile.Length; i++)
                for (int j = 0; j < segments; j++)
                {
                    int a = i * segments + j, b = i * segments + (j + 1) % segments;
                    Quad(t, a, a + segments, b + segments, b);
                }
            for (int j = 1; j + 1 < segments; j++)
            {
                t.Add(0); t.Add(j); t.Add(j + 1);
                int last = (profile.Length - 1) * segments;
                t.Add(last); t.Add(last + j + 1); t.Add(last + j);
            }
            return MeshAsset(name, v, t);
        }

        private static Mesh NotchedSector()
        {
            var v = new List<Vector3>(); var t = new List<int>();
            const int cuts = 104;
            for (int i = 0; i <= cuts; i++)
            {
                float deg = -59 + 118f * i / cuts;
                float d = Mathf.Abs(deg - Mathf.Clamp(Mathf.Round(deg / 26f), -2, 2) * 26f);
                float outer = .305f - .033f * Mathf.Clamp01(1 - d / 3.0f);
                var axis = new Vector3(Mathf.Sin(deg * Mathf.Deg2Rad), Mathf.Cos(deg * Mathf.Deg2Rad), 0);
                v.Add(axis * outer + Vector3.back * .026f); v.Add(axis * .207f + Vector3.back * .026f);
                v.Add(axis * outer + Vector3.forward * .026f); v.Add(axis * .207f + Vector3.forward * .026f);
                if (i == 0) continue;
                int a = (i - 1) * 4, b = i * 4;
                Quad(t, a, b, b + 1, a + 1); Quad(t, a + 3, b + 3, b + 2, a + 2);
                Quad(t, a + 2, b + 2, b, a); Quad(t, a + 1, b + 1, b + 3, a + 3);
            }
            Quad(t, 0, 1, 3, 2);
            int n = cuts * 4; Quad(t, n, n + 2, n + 3, n + 1);
            return MeshAsset("Five notch brass quadrant", v, t);
        }

        private static void Rod(Transform parent, string name, Vector3 a, Vector3 b, float radius, Material material)
        {
            var rod = Primitive(parent, name, PrimitiveType.Cylinder, (a + b) / 2,
                new Vector3(radius * 2, (b - a).magnitude / 2, radius * 2), material, false);
            rod.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
        }

        private static void Bolts(Transform parent, float width, float height, float z, Materials m)
        {
            var bolt = Turned("Hardware hex bolt", 6, new Vector2(.018f, 0), new Vector2(.018f, .012f), new Vector2(.014f, .016f));
            foreach (float x in new[] { -width / 2, width / 2 })
                foreach (float y in new[] { -height / 2, height / 2 })
                    Part(parent, "Bolt", bolt, m.Brass, new Vector3(x, y, z)).localRotation = Quaternion.Euler(-90, 0, 0);
        }

        private static GameObject SelectorFitting(Materials m) => Fitting("Five-position freight selector", root =>
        {
            var plate = Group(root, "Cast backplate");
            Block(plate, "Foot", new Vector3(0, -.095f, .075f), new Vector3(.85f, .095f, .28f), m.Iron, false);
            Block(plate, "Mount", new Vector3(0, .075f, .07f), new Vector3(.78f, .32f, .10f), m.Iron, false);
            Bolts(plate, .69f, .22f, .011f, m);
            var fulcrum = new Vector3(0, .01f, -.025f);
            Part(root, "Milled quadrant", NotchedSector(), m.Brass, fulcrum);
            for (int i = 0; i < 5; i++)
            {
                float a = (i - 2) * 26 * Mathf.Deg2Rad;
                Label(root, $"Dock {i+1}", (i + 1).ToString(), fulcrum +
                    new Vector3(Mathf.Sin(a) * .25f, Mathf.Cos(a) * .25f, -.038f), 0, .44f, m);
            }
            Rod(root, "Bearing", fulcrum + Vector3.back * .13f, fulcrum + Vector3.forward * .12f, .049f, m.Iron);
            var grip = Group(root, "Selector shaft", fulcrum + Vector3.back * .085f);
            Rod(grip, "Tapered forged arm", Vector3.zero, new Vector3(0,.29f,-.012f), .022f, m.Iron);
            var knob = Turned("Freight lever handgrip", 10, new Vector2(.025f,0), new Vector2(.045f,.018f),
                new Vector2(.054f,.067f), new Vector2(.046f,.113f), new Vector2(.025f,.13f));
            Part(grip, "Burnished handgrip", knob, m.Wood, new Vector3(0,.285f,-.012f));
            Rod(grip, "Polished ferrule", new Vector3(0,.265f,-.012f), new Vector3(0,.296f,-.012f), .031f, m.Brass);
            var needle = Group(root, "Carriage needle", fulcrum + Vector3.back * .126f);
            Rod(needle, "Actual position", Vector3.zero, Vector3.up * .192f, .010f, m.Glow);
            var pawl = Group(root, "Locking pawl", new Vector3(.35f,.025f,-.06f));
            Rod(pawl, "Spring dog", Vector3.zero, new Vector3(-.08f,.08f,0), .018f, m.Brass);
        });

        private static GameObject ServiceFitting(Materials m) => Fitting("Guarded service bolt", root =>
        {
            Block(root, "Keeper plate", Vector3.zero, new Vector3(.63f,.17f,.042f), m.Iron,false);
            Bolts(root,.52f,.11f,-.024f,m);
            foreach (var x in new[]{-.19f,.14f})
            {
                Rod(root, "Guard leg",new Vector3(x,-.054f,-.024f),new Vector3(x,-.054f,-.125f),.018f,m.Iron);
                Rod(root, "Guard bridge",new Vector3(x,-.054f,-.125f),new Vector3(x,.055f,-.125f),.018f,m.Iron);
                Rod(root, "Guard return",new Vector3(x,.055f,-.125f),new Vector3(x,.055f,-.024f),.018f,m.Iron);
            }
            var pin = Group(root, "Sliding pin", new Vector3(0,0,-.086f));
            Rod(pin, "Forged sliding bar",Vector3.left*.25f,Vector3.right*.16f,.024f,m.Brass);
            Rod(pin, "Pull knob stem",Vector3.right*.06f,new Vector3(.06f,0,-.073f),.019f,m.Iron);
            Rod(pin, "Crosswise grip",new Vector3(.06f,-.055f,-.076f),new Vector3(.06f,.055f,-.076f),.021f,m.Wood);
        });

        private static GameObject BellFitting(Materials m) => Fitting("Intake bell and pull", root =>
        {
            var bell = Turned("Cast intake bell", 16, new Vector2(.151f,-.12f),new Vector2(.148f,-.092f),
                new Vector2(.112f,-.07f),new Vector2(.073f,.039f),new Vector2(.066f,.088f),new Vector2(.041f,.106f));
            Part(root,"Bell shell",bell,m.Brass,Vector3.up*.12f);
            var pull=Group(root,"Bell linkage",Vector3.up*.18f);
            Rod(pull,"Clapper arm",Vector3.zero,new Vector3(-.02f,-.24f,0),.014f,m.Iron);
            Rod(pull,"Hammer head",new Vector3(-.055f,-.24f,0),new Vector3(.018f,-.24f,0),.028f,m.Iron);
            Rod(pull,"Braided rope",new Vector3(-.03f,-.26f,0),new Vector3(-.03f,-.49f,0),.011f,m.Wood);
            Rod(pull,"Grip",new Vector3(-.085f,-.49f,0),new Vector3(.025f,-.49f,0),.019f,m.Wood);
        });

        private static GameObject StampFitting(Materials m) => Fitting("Freight ledger press", root =>
        {
            Block(root,"Iron sole",new Vector3(0,-.016f,0),new Vector3(.28f,.034f,.25f),m.Iron,false);
            Rod(root,"Press pillar",new Vector3(0,0,.097f),new Vector3(0,.32f,.097f),.022f,m.Iron);
            Block(root,"Guide bracket",new Vector3(0,.29f,.031f),new Vector3(.106f,.043f,.17f),m.Brass,false);
            var stamp=Group(root,"Stamp plunger",Vector3.up*.13f);
            Block(stamp,"Seal die",Vector3.zero,new Vector3(.138f,.03f,.108f),m.Brass,false);
            Rod(stamp,"Polished plunger",Vector3.up*.012f,Vector3.up*.196f,.018f,m.Brass);
            Part(stamp,"Hand pad",Turned("Stamp palm knob",10,new Vector2(.032f,0),new Vector2(.056f,.035f),
                new Vector2(.051f,.058f),new Vector2(.035f,.067f)),m.Wood,Vector3.up*.195f);
        });
    }
}
