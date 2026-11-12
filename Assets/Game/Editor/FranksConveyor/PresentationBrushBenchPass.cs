using System;
using System.Linq;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static class PresentationBrushBenchPass
    {
        const string VisualName = "Presentation | wooden grooming shelf";
        const string UndoLabel = "Replace brush bench visual";
        const string MaterialRoot = "Assets/Game/Art/FranksFarmArchitecture/";

        [MenuItem("Dark Fantasy/Franks Conveyor/Preview Wooden Brush Bench")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != FranksConveyorBuilder.ScenePath || scene.isDirty ||
                EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
                throw new InvalidOperationException("Open the saved FranksConveyor scene in Edit mode first.");

            var bench = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ConveyorInteraction>(true))
                .Single(c => c.name == "Brush bench" && c.Action == FarmAction.Brush);
            if (!bench.isActiveAndEnabled || !bench.TryGetComponent<BoxCollider>(out var box) || !box.enabled ||
                !bench.TryGetComponent<MeshRenderer>(out var placeholder) ||
                (bench.transform.position - new Vector3(2f, 3.5f, 42.17f)).sqrMagnitude > .04f)
                throw new InvalidOperationException("Expected the audited active Brush bench and its existing box.");
            var previous = bench.transform.Find(VisualName);
            if (previous)
            {
                if (placeholder.enabled || previous.GetComponentsInChildren<Collider>(true).Length != 0)
                    throw new InvalidOperationException("Existing grooming shelf differs from the installed state.");
                return;
            }
            if (!placeholder.enabled)
                throw new InvalidOperationException("Original Brush bench visual is already disabled.");

            var oak = Load("Old_oak");
            var plank = Load("Floor_oak_B");
            var bristles = Load("Black_iron");
            var mesh = BuiltinCube();

            Undo.IncrementCurrentGroup();
            var group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(UndoLabel);
            try
            {
                var visual = Child(bench.transform, VisualName, bench.gameObject.layer);
                visual.localPosition = box.center;
                visual.localScale = box.size;

                // The shelf reads from the yard approach along X; the brush lies lengthwise along Z.
                Part(visual, mesh, plank, "Shelf top", V(0,.08f,0), V(.85f,.18f,.91f));
                Part(visual, mesh, oak, "Shelf apron", V(.35f,-.09f,0), V(.13f,.18f,.87f));
                foreach (var side in new[] { -.32f, .32f })
                {
                    Part(visual, mesh, oak, "Oak shelf bracket", V(-.08f,-.23f,side), V(.65f,.44f,.15f));
                    Part(visual, mesh, bristles, "Dark peg", V(.422f,-.07f,side), V(.04f,.068f,.074f));
                }
                Part(visual, mesh, oak, "Brush handle", V(.04f,.23f,-.10f), V(.12f,.11f,.51f));
                Part(visual, mesh, oak, "Brush head", V(.04f,.245f,.19f), V(.38f,.13f,.31f));
                for (var x = -1; x <= 1; x++)
                for (var z = -1; z <= 1; z++)
                    Part(visual, mesh, bristles, "Brush bristles", V(.04f+x*.105f,.37f,.19f+z*.08f),
                        V(.064f,.12f,.051f));

                Undo.RecordObject(placeholder, UndoLabel);
                placeholder.enabled = false;
                EditorSceneManager.MarkSceneDirty(scene);
                Undo.CollapseUndoOperations(group);
                Debug.Log("[DarkFantasy] Brush bench presentation: 17 render parts inside the original box; " +
                          "interaction, collider and root transform unchanged. Preview before saving.");
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }

        static Mesh BuiltinCube()
        {
            var primitive = GameObject.CreatePrimitive(PrimitiveType.Cube);
            primitive.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                return primitive.GetComponent<MeshFilter>().sharedMesh;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(primitive);
            }
        }

        static Material Load(string name) =>
            AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot + name + ".mat")
                ?? throw new InvalidOperationException("Missing existing material: " + name);

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static Transform Child(Transform parent, string name, int layer)
        {
            var child = new GameObject(name) { layer = layer };
            Undo.RegisterCreatedObjectUndo(child, UndoLabel);
            Undo.SetTransformParent(child.transform, parent, UndoLabel);
            child.transform.localPosition = Vector3.zero;
            child.transform.localRotation = Quaternion.identity;
            child.transform.localScale = Vector3.one;
            return child.transform;
        }

        static void Part(Transform parent, Mesh cube, Material material, string name, Vector3 position, Vector3 size)
        {
            var part = Child(parent, name, parent.gameObject.layer);
            part.localPosition = position;
            part.localScale = size;
            Undo.AddComponent<MeshFilter>(part.gameObject).sharedMesh = cube;
            Undo.AddComponent<MeshRenderer>(part.gameObject).sharedMaterial = material;
        }
    }
}
