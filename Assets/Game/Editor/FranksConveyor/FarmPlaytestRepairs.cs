using System;
using System.IO;
using System.Linq;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Locomotion;
using DarkFantasy.Paths;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class FarmPlaytestRepairs
    {
        private const string ScenePath = "Assets/Game/Scenes/FranksConveyor.unity";
        private const string Architecture = "Assets/Game/Art/FranksFarmArchitecture/";
        private const string Review = "output/farm-coop-fixes/retest/";

        public static void Apply()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            Transform Find(string name) => all.Single(t => t && t.name == name);
            Directory.CreateDirectory(Review);
            var rollback = Review + "FranksConveyor.before.unity";
            if (!File.Exists(rollback)) File.Copy(ScenePath, rollback);

            Find("Front door | locked at night").gameObject.SetActive(true);
            var privy = Find("Privy door");
            if (!privy.GetComponentInParent<DoorInteract>())
            {
                var siding = privy.GetComponent<Renderer>();
                var panel = privy.GetComponent<BoxCollider>();
                var hinge = New("Privy hinge", privy.parent);
                hinge.SetPositionAndRotation(panel.bounds.center - privy.right * (panel.bounds.size.x * .5f), privy.rotation);
                privy.SetParent(hinge, true);
                hinge.gameObject.AddComponent<DoorInteract>();
                hinge.gameObject.AddComponent<ConveyorInteraction>().Configure(FarmAction.Door, "открыть дверь", null);
                siding.enabled = true;
                var iron = AssetDatabase.LoadAssetAtPath<Material>(Architecture + "Black_iron.mat");
                var timber = siding.sharedMaterial;
                float w = panel.bounds.size.x, h = panel.bounds.size.y;
                for (int i = 0; i < 5; i++)
                    Trim("Weathered plank", hinge, new Vector3(w * (i + .5f) / 5, 0, -.09f), new Vector3(w / 5 - .022f, h * .98f, .04f), timber);
                foreach (float y in new[] { -.64f, .52f })
                    Trim("Forged hinge strap", hinge, new Vector3(w * .19f, y, -.12f), new Vector3(w * .35f, .085f, .038f), iron);
                Trim("Iron latch", hinge, new Vector3(w * .83f, -.11f, -.14f), new Vector3(.14f, .16f, .11f), iron);
            }

            foreach (var t in all.Where(t => t && t.GetComponent<TextMesh>()
                && (t.name.StartsWith("F — поговорить") || t.GetComponent<TextMesh>().text.Contains("ПРОТОТИП"))))
                Object.DestroyImmediate(t.gameObject);
            var oldWorkerBlock = all.FirstOrDefault(t => t && t.name.StartsWith("PLACEHOLDER — replace with approved worker"));
            if (oldWorkerBlock && oldWorkerBlock.TryGetComponent<Renderer>(out var marker)) marker.enabled = false;

            foreach (var t in all.Where(t => t && t.GetComponent<Renderer>() && t.position.y > 2f
                && t.position.z > -8f && t.position.z < 20f && Mathf.Abs(t.position.x) < 14f
                && (t.name == "Crate_Wooden" || t.name == "Barrel_Apples" || t.name == "Chopping block"
                    || t.name.Contains("| west work bay") || t.name.Contains("| east threshold side"))))
                AddPropCollider(t);

            // Consecutive segments turned toward the following point shared a coplanar face.
            foreach (var t in all.Where(t => t && t.name == "Bridge parapet masonry" && t.parent.name == "Overnight | relief and meadow r1"))
                if (t.localScale.z >= 1.499f) t.localScale -= Vector3.forward * .045f;

            var lift = Object.FindAnyObjectByType<RuneFreightLift>();
            var glow = Find("Local blue floor glow");
            if (!glow.TryGetComponent<LiftFloorGlow>(out _))
                SetLiftGlow(lift, glow, Find("Magic under carved slots").GetComponent<Renderer>());
            foreach (var t in all.Where(t => t && t.name == "Stone threshold | fixed landing" && t.parent == lift.Cabin.parent))
            {
                // Retain the continuous path for collision. Keep the drawn stone from sitting in the platform plane.
                var surface = t.GetComponent<Renderer>();
                if (!surface.enabled) continue;
                var skin = Object.Instantiate(t.gameObject, t.parent);
                skin.name = "Fixed landing stone finish";
                Object.DestroyImmediate(skin.GetComponent<Collider>());
                skin.transform.position -= Vector3.up * .022f;
                surface.enabled = false;
            }

            var terrain = Find("Relief | Continuous authoritative terrain").GetComponent<Collider>();
            if (!Object.FindAnyObjectByType<FarmRoadWagon>())
            {
                var path = all.Where(t => t && t.TryGetComponent<WaypointPath>(out var candidate) && candidate.Points.Count >= 2)
                    .Select(t => t.GetComponent<WaypointPath>()).First(v => v.name.Contains("Main approach"));
                AddWagon(path, terrain);
            }
            var playerPrefab = PrefabUtility.LoadPrefabContents("Assets/Game/Art/FarmSheepIntake/FarmCoopPlayer.prefab");
            try
            {
                var rig = playerPrefab.GetComponent<ProceduralRig>();
                var settings = new SerializedObject(rig);
                settings.FindProperty("poseFps").intValue = 8;
                if (settings.ApplyModifiedPropertiesWithoutUndo())
                    PrefabUtility.SaveAsPrefabAsset(playerPrefab, "Assets/Game/Art/FarmSheepIntake/FarmCoopPlayer.prefab");
            }
            finally { PrefabUtility.UnloadPrefabContents(playerPrefab); }

            Physics.SyncTransforms();
            if (!privy.GetComponentInParent<DoorInteract>() || !Find("Front door | locked at night").gameObject.activeSelf
                || !Object.FindAnyObjectByType<FarmRoadWagon>() || !glow.GetComponent<LiftFloorGlow>()
                || lift.Cabin.parent.Cast<Transform>().Count(t => t.name == "Fixed landing stone finish") != 4)
                throw new InvalidOperationException("Farm repair scene assertions failed.");
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save farm.");
            Debug.Log("Applied Frank's Farm playtest repairs.");
        }

        private static Transform New(string name, Transform parent)
        {
            var result = new GameObject(name).transform;
            result.SetParent(parent, false);
            return result;
        }

        private static void Trim(string name, Transform parent, Vector3 center, Vector3 size, Material material)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = center;
            g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(g.GetComponent<Collider>());
        }

        private static void AddPropCollider(Transform t)
        {
            if (t.GetComponentInChildren<Collider>() || !t.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) return;
            var collider = t.gameObject.AddComponent<BoxCollider>();
            collider.center = filter.sharedMesh.bounds.center;
            collider.size = filter.sharedMesh.bounds.size;
        }

        private static void SetLiftGlow(RuneFreightLift lift, Transform lamp, Renderer subfloor)
        {
            var t = New("Cold motes rising from circular floor joints", lift.Cabin);
            t.localPosition = Vector3.up * .014f;
            t.localRotation = Quaternion.Euler(-90, 0, 0);
            var motes = t.gameObject.AddComponent<ParticleSystem>();
            var main = motes.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.6f, 1.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.15f, .65f);
            main.startSize = new ParticleSystem.MinMaxCurve(.022f, .062f);
            main.startColor = new Color(.28f, .58f, .81f, .64f);
            main.maxParticles = 52;
            var shape = motes.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.39f;
            shape.radiusThickness = .36f;
            shape.alignToDirection = false;
            var velocity = motes.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.y = .65f;
            var emission = motes.emission;
            emission.rateOverTime = 4f;
            motes.GetComponent<ParticleSystemRenderer>().sharedMaterial =
                AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/FranksConveyor/AirMotes.mat");
            lamp.gameObject.AddComponent<LiftFloorGlow>().Configure(lift, motes, subfloor);
        }

        private static void AddWagon(WaypointPath path, Collider ground)
        {
            if (!WaypointPathEditor.TrySampleCenterline(path.Points.Select(v => v.position).ToArray(),
                float.MaxValue, .65f, out var curve, out var error, path.Smoothness))
                throw new InvalidOperationException(error);
            var route = curve.Where(v => v.z is < -33 and > -135).OrderByDescending(v => v.z)
                .Select(v =>
                {
                    if (!ground.Raycast(new Ray(new Vector3(v.x, 50, v.z), Vector3.down), out var hit, 120))
                        throw new InvalidOperationException("Wagon route leaves ground at " + v);
                    return hit.point + Vector3.up * .025f;
                }).ToArray();
            if (route.Length < 25 || route[0].z - route[^1].z < 45)
                throw new InvalidOperationException("Wagon route does not cross the road from the farm.");
            var modelPath = "Assets/AssetReview/q_fantasy-props-megakit/FBX_Exports/Stall_Cart_Empty.fbx";
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            var root = New("Intro | passing covered wagon", null);
            root.position = route[0];
            var visual = New("Wagon movement", root);
            var cart = (GameObject)PrefabUtility.InstantiatePrefab(source, visual);
            var renderers = cart.GetComponentsInChildren<Renderer>();
            Bounds bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            if (bounds.size.x > bounds.size.z) cart.transform.localRotation = Quaternion.Euler(0, 90, 0);
            bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            cart.transform.localScale *= 3.5f / Mathf.Max(bounds.size.z, .01f);
            bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            cart.transform.position += root.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            root.gameObject.AddComponent<FarmRoadWagon>().Configure(visual, route);
        }
    }
}
