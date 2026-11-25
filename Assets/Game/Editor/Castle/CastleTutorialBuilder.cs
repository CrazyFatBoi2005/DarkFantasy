using System.Collections.Generic;
using DarkFantasy.Castle;
using DarkFantasy.Inspection;
using DarkFantasy.Items;
using DarkFantasy.Skeleton;
using DarkFantasy.Wardrobe;
using DarkFantasy.Stealth;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Builds the greybox castle tutorial: four parallel corridors (jump, crouch, pick up / put down / throw, skeleton, stealth), a shared
    /// meeting hall with the group-dialogue anchor, the necromancer's orb room with one inspect-and-equip pedestal per corridor, the
    /// gated exit lane and the controller. All sizes come from the measured player capabilities (<see cref="CastleDimensions"/>).
    ///
    /// One geometry routine serves both targets: <see cref="Add"/> adds it to the OPEN hub scene (idempotent, undoable, never saves) and
    /// <see cref="BuildLab"/> creates and saves the standalone test scene. <see cref="Remove"/> deletes an existing root.
    /// </summary>
    public static partial class CastleTutorialBuilder
    {
        public const string RootName = "Castle Tutorial";
        public const string TuningFolder = "Assets/Game/Data/Castle";
        public const string TuningPath = TuningFolder + "/CastleTuning.asset";
        public const string StonePrefabPath = TuningFolder + "/TutorialStone.prefab";
        private const string HubSceneName = "PortalFloor";
        private const string SourceStonePath = "Assets/Game/Prefabs/Item_Stone.prefab";
        private const string MaterialFolder = TuningFolder + "/Materials";
        // Far from the hall, the lake and the quay of the existing hub.
        private static readonly Vector3 HubOrigin = new Vector3(0f, 0f, 140f);
        // Where HubPortal normally places the team (west of the closed gates).
        private static readonly Vector3 HubReturnPoint = new Vector3(-11.5f, 0.15f, 0f);
        private const float CorridorPitch = 10f, CorridorWidth = 5f;
        private static readonly float[] CorridorX = { -15f, -5f, 5f, 15f };

        // ------------------------------------------------------------------ menu entry points

        [MenuItem("Dark Fantasy/Castle/Add Tutorial To Hub")]
        public static void Add()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.name != HubSceneName)
            {
                Debug.LogError($"[Castle] Open the {HubSceneName} scene first (active scene is '{scene.name}').");
                return;
            }
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name != RootName) continue;
                Debug.LogWarning($"[Castle] '{RootName}' already exists in {HubSceneName}; nothing added. Use Dark Fantasy > Castle > Remove Tutorial From Hub first to rebuild.");
                return;
            }
            Undo.SetCurrentGroupName("Add castle tutorial");
            int group = Undo.GetCurrentGroup();
            var caps = CastleCapabilities.Read(NetPlayerPath);
            var context = new Ctx(caps, HubOrigin, lab: false) { ReturnPoint = ReturnPointObject(HubReturnPoint, Quaternion.Euler(0f, -90f, 0f)) };
            var root = Build(context);
            context.ReturnPoint.SetParent(root.transform, true);
            Undo.RegisterCreatedObjectUndo(root, "Add castle tutorial");
            Undo.CollapseUndoOperations(group);
            string idProblem = FinalizeNetworkIds(scene);
            if (idProblem != null) Debug.LogWarning("[Castle] Network ids are not final yet (" + idProblem + "). Save the scene and run Dark Fantasy > Castle > Fix Network Ids (CastleHubInstall.Run does it for you).");
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = root;
            Debug.Log($"[DarkFantasy] Castle tutorial added to {HubSceneName} at {HubOrigin}: 4 corridors, {context.Pieces} greybox pieces, {context.Obstacles.Count} obstacles. Scene NOT saved. Tuning: {TuningPath}");
        }

        [MenuItem("Dark Fantasy/Castle/Add Tutorial To Hub", true)]
        private static bool ValidateAdd() => SceneManager.GetActiveScene().name == HubSceneName;

        /// <summary>Builds the whole tutorial into the active scene with the given capabilities, without Undo and without saving. For tests and previews.</summary>
        public static GameObject BuildForTest(PlayerCapabilities caps)
        {
            var context = new Ctx(caps, Vector3.zero, lab: false) { ReturnPoint = ReturnPointObject(Vector3.zero, Quaternion.identity) };
            var root = Build(context);
            context.ReturnPoint.SetParent(root.transform, false);
            return root;
        }

        /// <summary>Removes the tutorial root from the active scene (undoable, does not save). Returns whether something was removed.</summary>
        [MenuItem("Dark Fantasy/Castle/Remove Tutorial From Hub")]
        private static void RemoveMenu() { if (!Remove()) Debug.Log("[Castle] No tutorial root in the open scene."); }

        public static bool Remove()
        {
            var scene = SceneManager.GetActiveScene();
            bool removed = false;
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name != RootName) continue;
                Undo.DestroyObjectImmediate(go);
                removed = true;
            }
            if (removed) EditorSceneManager.MarkSceneDirty(scene);
            return removed;
        }

        private const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;

        /// <summary>
        /// Gives every in-scene NetworkObject its own GlobalObjectIdHash. Netcode computes it in <c>NetworkObject.OnValidate</c> from the object's
        /// GlobalObjectId, which exists only for a saved scene; objects created or cloned by a builder in one editor call otherwise keep the
        /// prefab's hash (or 0) and collide ("tried to registered with ScenePlacedObjects which already contains the same GlobalObjectIdHash").
        /// Call it after the scene was saved and is in the Build Settings. Returns null when all hashes are non-zero and pairwise different.
        /// </summary>
        public static string FinalizeNetworkIds(Scene scene)
        {
            var validate = typeof(NetworkObject).GetMethod("OnValidate", Any);
            if (validate == null) return "NetworkObject.OnValidate was not found in this Netcode version";
            foreach (var root in scene.GetRootGameObjects())
                foreach (var no in root.GetComponentsInChildren<NetworkObject>(true))
                {
                    validate.Invoke(no, null);
                    EditorUtility.SetDirty(no);
                }
            if (scene.IsValid()) EditorSceneManager.MarkSceneDirty(scene);
            return ValidateNetworkIds(scene);
        }

        /// <summary>Null when every NetworkObject of the scene has a non-zero hash different from all others; otherwise a description.</summary>
        public static string ValidateNetworkIds(Scene scene)
        {
            var field = typeof(NetworkObject).GetField("GlobalObjectIdHash", Any);
            if (field == null) return "NetworkObject.GlobalObjectIdHash was not found in this Netcode version";
            var seen = new Dictionary<uint, string>();
            var problems = new List<string>();
            foreach (var root in scene.GetRootGameObjects())
                foreach (var no in root.GetComponentsInChildren<NetworkObject>(true))
                {
                    uint hash = (uint)field.GetValue(no);
                    string path = no.transform.name;
                    for (var p = no.transform.parent; p != null; p = p.parent) path = p.name + "/" + path;
                    if (hash == 0) problems.Add(path + " has hash 0");
                    else if (seen.TryGetValue(hash, out var other)) problems.Add(path + " shares hash " + hash + " with " + other);
                    else seen[hash] = path;
                }
            return problems.Count == 0 ? null : string.Join("; ", problems);
        }

        [MenuItem("Dark Fantasy/Castle/Fix Network Ids In Open Scene")]
        private static void FixIdsMenu()
        {
            var scene = SceneManager.GetActiveScene();
            string problem = FinalizeNetworkIds(scene);
            if (problem == null) Debug.Log("[Castle] All NetworkObjects in '" + scene.name + "' have unique ids. Save the scene.");
            else Debug.LogError("[Castle] " + problem + " (is the scene saved and in the Build Settings?)");
        }

        /// <summary>True when the open scene has a tutorial root of the current layout version.</summary>
        public static bool HasCurrentLayout(Scene scene)
        {
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name != RootName) continue;
                var tag = go.GetComponent<CastleLayoutTag>();
                return tag != null && tag.Version == CastleLayoutTag.CurrentVersion;
            }
            return false;
        }

        // ------------------------------------------------------------------ context and small helpers

        public sealed class Ctx
        {
            public readonly PlayerCapabilities Caps;
            public readonly Vector3 Origin;
            public readonly bool Lab;
            public Transform Root, ReturnPoint;
            public Material Stone, Floor, HallPaving, Vault, Moat, Wood, Hazard, Mark, Glow, WatcherMat;
            public readonly Transform[] Spawns = new Transform[CastleLayout.MaxCorridors];
            public readonly List<TutorialObstacle> Obstacles = new List<TutorialObstacle>();
            public readonly List<TutorialItemDisplay> Displays = new List<TutorialItemDisplay>();
            public int Pieces;
            public float Ceiling;
            public TutorialVolume OrbRoomVolume;
            public TutorialGate HallGate, ExitGate;
            public Transform HallAnchor;
            public Transform OrbObject;
            public WardrobeItem[] Appearances = new WardrobeItem[0];
            public GameObject StonePrefab;
            public Ctx(PlayerCapabilities caps, Vector3 origin, bool lab) { Caps = caps; Origin = origin; Lab = lab; Ceiling = Mathf.Max(4.5f, caps.StandingHeight + 2.4f); }
        }

        private static Transform ReturnPointObject(Vector3 world, Quaternion rotation)
        {
            var go = new GameObject("Hub Return Point");
            go.transform.SetPositionAndRotation(world, rotation);
            return go.transform;
        }

        private static GameObject Cube(Ctx c, Transform parent, string name, Vector3 center, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = size;
            if (material != null) go.GetComponent<Renderer>().sharedMaterial = material;
            c.Pieces++;
            return go;
        }

        /// <summary>A plain collider with no renderer: the gates have no visual of their own, the hints system supplies it.</summary>
        private static GameObject ColliderOnly(Ctx c, Transform parent, string name, Vector3 center, Vector3 size)
        {
            var go = Cube(c, parent, name, center, size, null);
            Object.DestroyImmediate(go.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(go.GetComponent<MeshFilter>());
            return go;
        }

        private static GameObject Disc(Ctx c, Transform parent, string name, Vector3 center, float radius, float thickness, Material material, bool collider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = new Vector3(radius * 2f, thickness * .5f, radius * 2f);
            go.GetComponent<Renderer>().sharedMaterial = material;
            c.Pieces++;
            return go;
        }

        private static TutorialVolume Vol(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            var volume = go.AddComponent<TutorialVolume>();
            var so = new SerializedObject(volume);
            so.FindProperty("center").vector3Value = Vector3.zero;
            so.FindProperty("size").vector3Value = size;
            so.ApplyModifiedPropertiesWithoutUndo();
            return volume;
        }

        private static Transform Anchor(Transform parent, string name, Vector3 position, float yaw = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return go.transform;
        }

        private static Light AddLight(Transform parent, string name, Vector3 position, Color color, float range, float intensity = 2.5f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point; light.color = color; light.range = range; light.intensity = intensity;
            light.shadows = LightShadows.None;
            return light;
        }

        private static readonly Color Warm = new Color(1f, .62f, .3f);
        private static readonly Color Violet = new Color(.52f, .24f, .85f);
        private static readonly Color Cold = new Color(.55f, .75f, 1f);

        private static void SetRef(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(property);
            if (p == null) throw new System.InvalidOperationException($"{target.GetType().Name} has no serialized field '{property}'.");
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetRefs(Object target, string property, IReadOnlyList<Object> values)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(property);
            p.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Material Mat(string name, Color color, Color? emission = null)
        {
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder(TuningFolder, "Materials");
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", .04f);
            if (emission.HasValue)
            {
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                material.SetColor("_EmissionColor", emission.Value);
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        private static CastleTuning LoadOrCreateTuning()
        {
            if (!AssetDatabase.IsValidFolder(TuningFolder)) AssetDatabase.CreateFolder("Assets/Game/Data", "Castle");
            var tuning = AssetDatabase.LoadAssetAtPath<CastleTuning>(TuningPath);
            if (tuning == null)
            {
                tuning = ScriptableObject.CreateInstance<CastleTuning>();
                tuning.UpgradeToCurrentLayout();
                AssetDatabase.CreateAsset(tuning, TuningPath);
            }
            else if (!tuning.IsCurrentLayout)
            {
                tuning.UpgradeToCurrentLayout();
                EditorUtility.SetDirty(tuning);
                Debug.Log("[Castle] CastleTuning was saved with the old step numbering; upgraded to the current defaults.");
            }
            AssetDatabase.SaveAssets();
            return tuning;
        }

        /// <summary>The tutorial stone: a variant of the project's stone with the server-authoritative item network layer and the tracker.</summary>
        private static GameObject LoadOrCreateStonePrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(StonePrefabPath);
            if (existing != null) return existing;
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(SourceStonePath);
            if (source == null) { Debug.LogWarning("[Castle] Item_Stone prefab is missing; the pick-up obstacle cannot be built."); return null; }
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(source, preview);
                instance.name = "TutorialStone";
                instance.AddComponent<NetworkObject>();
                instance.AddComponent<NetworkArtifactCarry>();
                instance.AddComponent<TutorialStoneTracker>();
                var prefab = PrefabUtility.SaveAsPrefabAsset(instance, StonePrefabPath);
                AssetDatabase.SaveAssets();
                return prefab;
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        // ------------------------------------------------------------------ the build

        private static GameObject Build(Ctx c)
        {
            var tuning = LoadOrCreateTuning();
            var zombie = AssetDatabase.LoadAssetAtPath<GameObject>(NetPlayerPath);
            if (zombie != null) c.Appearances = ReadVisuals(zombie);
            c.StonePrefab = LoadOrCreateStonePrefab();
            c.Stone = CastleSurfaceMaterials.Load(CastleSurface.Ashlar);
            c.Floor = CastleSurfaceMaterials.Load(CastleSurface.Flagstone);
            c.HallPaving = CastleSurfaceMaterials.Load(CastleSurface.HallPaving);
            c.Vault = CastleSurfaceMaterials.Load(CastleSurface.Vault);
            c.Moat = CastleSurfaceMaterials.Load(CastleSurface.Moat);
            c.Wood = CastleSurfaceMaterials.Load(CastleSurface.Timber);
            c.Glow = HubSceneBuilder.LoadOrCreatePortalMaterial();
            c.Hazard = Mat("M_CastleHazard", new Color(.05f, .045f, .045f));
            c.Mark = Mat("M_CastleMark", new Color(.62f, .58f, .48f), new Color(.35f, .3f, .2f));
            c.WatcherMat = Mat("M_CastleWatcher", new Color(.12f, .1f, .12f), new Color(.5f, .08f, .06f));

            var rootGo = new GameObject(RootName);
            rootGo.transform.position = c.Origin;
            rootGo.AddComponent<CastleLayoutTag>();
            c.Root = rootGo.transform;

            float corridorEnd = 0f;
            for (int i = 0; i < CastleLayout.MaxCorridors; i++) corridorEnd = BuildCorridor(c, i, CorridorX[i]);

            float hallZ0 = corridorEnd;   // the hall floor overlaps the corridor floors: no crack behind the last barrier
            var hall = BuildHall(c, hallZ0, out var anchor, out var hallGate);
            c.HallGate = hallGate; c.HallAnchor = anchor;
            float roomZ0 = hallZ0 + HallLength;
            BuildOrbRoom(c, roomZ0, out var orbObject, out var exitGate, out float exitZ1);
            c.ExitGate = exitGate; c.OrbObject = orbObject;
            BuildExit(c, exitZ1);
            BuildSkeletonAuthority(c);

            // The session-level controller lives on its own child: it is the only NetworkObject under the root besides the items.
            var controllerGo = new GameObject("Controller");
            controllerGo.transform.SetParent(c.Root, false);
            controllerGo.AddComponent<NetworkObject>();
            var controller = controllerGo.AddComponent<CastleTutorialController>();
            SetRef(controller, "tuning", tuning);
            SetRefs(controller, "corridorSpawns", c.Spawns);
            SetRefs(controller, "obstacles", c.Obstacles.ConvertAll(o => (Object)o));
            SetRefs(controller, "displays", c.Displays.ConvertAll(d => (Object)d));
            SetRef(controller, "orbPoint", orbObject);
            SetRef(controller, "meetingHall", hall);
            SetRef(controller, "dialogueAnchor", anchor);
            var so = new SerializedObject(controller);
            so.FindProperty("requireGroupDialogue").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            BuildHints(c, hall);
            return rootGo;
        }

        private const float HallLength = 28f, RoomLength = 30f;
        private const float HallXMin = -17.9f, HallXMax = 21.2f;
        private static float HallCenterX => (HallXMin + HallXMax) * .5f;
        private static float HallWidth => HallXMax - HallXMin;

        // ------------------------------------------------------------------ corridor

        private static float BuildCorridor(Ctx c, int i, float x)
        {
            var caps = c.Caps;
            float W = CorridorWidth, ceil = c.Ceiling;
            var corr = new GameObject(CastleLayout.CorridorName(i)).transform;
            corr.SetParent(c.Root, false);
            c.Spawns[i] = Anchor(corr, "Spawn", new Vector3(x, .15f, 1.5f));
            float depth = CastleDimensions.FoundationDepth(caps);

            // ---- 1. Jump: a gap that cannot be walked across
            float startZ = 2.5f, runUp = CastleDimensions.RunUp(caps), gapW = CastleDimensions.GapWidth(caps);
            float gap0 = startZ + runUp, gap1 = gap0 + gapW, jumpEnd = gap1 + 4f;
            var jump = ObstacleRoot(corr, TutorialStep.Jump, x, startZ, jumpEnd, ceil, out var jumpBarrier, out var jumpAnchors, c);
            Floor(c, jump, x, -1f, gap0); Floor(c, jump, x, gap1, jumpEnd);
            Cube(c, jump, "Gap Edge Near", new Vector3(x, .012f, gap0 - .08f), new Vector3(W, .024f, .14f), c.Mark);
            Cube(c, jump, "Gap Edge Far", new Vector3(x, .012f, gap1 + .08f), new Vector3(W, .024f, .14f), c.Mark);
            var pit = Vol(jump, "Pit Volume", new Vector3(x, 0f, (gap0 + gap1) * .5f), new Vector3(W + .6f, 1f, gapW));
            BuildJumpShaft(c, pit);
            var landing = Vol(jump, "Landing Volume", new Vector3(x, 1.5f, gap1 + 1.9f), new Vector3(W - .4f, 3f, 3.2f));
            AddLight(jump, "Light Start", new Vector3(x, ceil - .6f, startZ + 1.5f), Warm, 9f);
            AddLight(jump, "Light Gap", new Vector3(x, 1.6f, (gap0 + gap1) * .5f), Warm, 8f, 3f);
            AddLight(jump, "Light Landing", new Vector3(x, ceil - .8f, gap1 + 2f), Warm, 8f);
            var jumpObstacle = jump.gameObject.AddComponent<JumpObstacle>();
            ConfigureObstacle(jumpObstacle, TutorialStep.Jump, i, jumpAnchors, jumpBarrier);
            SetRef(jumpObstacle, "pit", pit); SetRef(jumpObstacle, "landing", landing);
            AddJumpStations(c, jumpObstacle, gap0);
            c.Obstacles.Add(jumpObstacle);

            // ---- 2. Crouch: a low passage, plus the secret niche beside the entrance
            float z0 = jumpEnd + .3f;
            float cStart = z0 + 1f, beamStart = z0 + 6f, passage = CastleDimensions.CrouchPassageLength(caps), beamEnd = beamStart + passage, crouchEnd = beamEnd + 4f;
            float clearance = CastleDimensions.CrouchClearance(caps);
            var crouch = ObstacleRoot(corr, TutorialStep.Crouch, x, cStart, crouchEnd, ceil, out var crouchBarrier, out var crouchAnchors, c);
            Floor(c, crouch, x, z0 - .3f, crouchEnd);
            Cube(c, crouch, "Low Beam", new Vector3(x, (clearance + ceil) * .5f, (beamStart + beamEnd) * .5f), new Vector3(W, ceil - clearance, passage), c.Wood);
            Cube(c, crouch, "Beam Edge Mark", new Vector3(x, clearance - .04f, beamStart - .06f), new Vector3(W, .08f, .12f), c.Mark);
            var crouchLanding = Vol(crouch, "Landing Volume", new Vector3(x, 1.5f, beamEnd + 1.9f), new Vector3(W - .4f, 3f, 3f));
            AddLight(crouch, "Light Entrance", new Vector3(x, clearance + .5f, beamStart - 1.2f), Warm, 7f, 3f);
            AddLight(crouch, "Light Passage", new Vector3(x, clearance - .25f, (beamStart + beamEnd) * .5f), Warm, 5f, 2f);
            AddLight(crouch, "Light Landing", new Vector3(x, ceil - .8f, beamEnd + 2f), Warm, 8f);
            crouchAnchors[3].localPosition = new Vector3(x - TextSide, clearance + .9f, beamStart - .6f);
            var crouchObstacle = crouch.gameObject.AddComponent<CrouchObstacle>();
            ConfigureObstacle(crouchObstacle, TutorialStep.Crouch, i, crouchAnchors, crouchBarrier);
            SetRef(crouchObstacle, "landing", crouchLanding);
            c.Obstacles.Add(crouchObstacle);
            float nicheZ = z0 + .8f;
            BuildSecret(c, corr, i, x, nicheZ, ceil);

            // ---- 3. Pick up, put down, throw
            z0 = crouchEnd + .3f;
            float tStart = z0 + 1f, stoneZ = z0 + 5f, pedDist = CastleDimensions.PedestalDistance(caps), pedZ = stoneZ + pedDist;
            float throwLine = pedZ + 1.5f, targetDist = CastleDimensions.TargetDistance(caps), targetZ = throwLine + targetDist, throwEnd = targetZ + 5f;
            var pick = ObstacleRoot(corr, TutorialStep.PickupThrow, x, tStart, throwEnd, ceil, out var pickBarrier, out var pickAnchors, c);
            Floor(c, pick, x, z0 - .3f, throwEnd);
            float plinthH = Mathf.Clamp(caps.StandingHeight * .5f, .6f, 1.1f), pedH = plinthH;
            Cube(c, pick, "Stone Plinth", new Vector3(x - 1.2f, plinthH * .5f, stoneZ), new Vector3(.7f, plinthH, .7f), c.Wood);
            var pedestalCube = Cube(c, pick, "Marked Pedestal", new Vector3(x + 1.2f, pedH * .5f, pedZ), new Vector3(.9f, pedH, .9f), c.Wood);
            Disc(c, pedestalCube.transform.parent, "Pedestal Mark", new Vector3(x + 1.2f, pedH + .015f, pedZ), .4f, .03f, c.Mark, false);
            Cube(c, pick, "Throw Line", new Vector3(x, .012f, throwLine), new Vector3(W, .024f, .14f), c.Mark);
            var pedestalVolume = Vol(pick, "Pedestal Volume", new Vector3(x + 1.2f, pedH + .22f, pedZ), new Vector3(.8f, .5f, .8f));
            var arena = Vol(pick, "Arena Volume", new Vector3(x, (ceil - .3f) * .5f, (z0 + throwEnd) * .5f), new Vector3(W, ceil + .3f, throwEnd - z0));
            GameObject stoneObject = null;
            if (c.StonePrefab != null)
            {
                stoneObject = (GameObject)PrefabUtility.InstantiatePrefab(c.StonePrefab, pick);
                stoneObject.name = "Tutorial Stone";
                stoneObject.transform.localPosition = new Vector3(x - 1.2f, plinthH + .15f, stoneZ);
            }
            pickAnchors[3].localPosition = new Vector3(x - 1.2f, plinthH + 1.0f, stoneZ);   // station 1: at the stone
            Anchor(pick, "HintText2", new Vector3(x + 1.2f, pedH + 1.1f, pedZ));            // station 2: at the pedestal
            Anchor(pick, "HintText3", new Vector3(x + TextSide, 1.9f, throwLine));          // station 3: at the throw line, beside the beam
            var pickObstacle = pick.gameObject.AddComponent<PickupThrowObstacle>();
            ConfigureObstacle(pickObstacle, TutorialStep.PickupThrow, i, pickAnchors, pickBarrier);
            SetRef(pickObstacle, "pedestal", pedestalVolume); SetRef(pickObstacle, "arena", arena);
            if (stoneObject != null)
            {
                SetRef(pickObstacle, "stone", stoneObject.GetComponent<NetworkArtifactCarry>());
                SetRef(pickObstacle, "tracker", stoneObject.GetComponent<TutorialStoneTracker>());
            }
            BuildThrowTarget(c, pick, pickObstacle, x, targetZ);
            AddLight(pick, "Light Stone", new Vector3(x - 1.2f, 2.6f, stoneZ), Warm, 6f, 3f);
            AddLight(pick, "Light Pedestal", new Vector3(x + 1.2f, 2.6f, pedZ), Warm, 6f, 3f);
            AddLight(pick, "Light Target", new Vector3(x, 3f, targetZ - 1.5f), Warm, 9f, 3f);
            c.Obstacles.Add(pickObstacle);

            // ---- 4. Skeleton: the body is taken apart and has to be put together
            z0 = throwEnd + .3f;
            float sStart = z0 + 1f, skelEnd = z0 + 12f;
            var skel = ObstacleRoot(corr, TutorialStep.Skeleton, x, sStart, skelEnd, ceil, out var skelBarrier, out var skelAnchors, c);
            Floor(c, skel, x, z0 - .3f, skelEnd);
            float padZ = z0 + 5f;
            var padDisc = Disc(c, skel, "Device Pad", new Vector3(x, .05f, padZ), 1.3f, .1f, c.Glow, false);
            var pad = Vol(skel, "Pad Volume", new Vector3(x, 1.25f, padZ), new Vector3(2.4f, 2.5f, 2.4f));
            var skelBounds = Vol(skel, "Bounds Volume", new Vector3(x, 1.75f, (z0 + skelEnd) * .5f), new Vector3(W, 4.5f, skelEnd - z0 + 1f));
            var padLight = AddLight(skel, "Light Device", new Vector3(x, 2.4f, padZ), Violet, 8f, 4f);
            AddLight(skel, "Light Room", new Vector3(x, ceil - .6f, z0 + 8f), Warm, 9f);
            skelAnchors[3].localPosition = new Vector3(x - TextSide, 2.4f, padZ - 1.0f);   // beside the pad and its beam, not in front of them
            var skelObstacle = skel.gameObject.AddComponent<SkeletonObstacle>();
            ConfigureObstacle(skelObstacle, TutorialStep.Skeleton, i, skelAnchors, skelBarrier);
            SetRef(skelObstacle, "pad", pad); SetRef(skelObstacle, "bounds", skelBounds);
            SetRefs(skelObstacle, "padVisuals", new Object[] { padDisc, padLight.gameObject });
            c.Obstacles.Add(skelObstacle);

            // ---- 5. Stealth: a watcher that uses the real vision system
            z0 = skelEnd + .3f;
            float wStart = z0 + 1f, wLength = 18f, stealthEnd = z0 + wLength;
            var stealth = ObstacleRoot(corr, TutorialStep.Stealth, x, wStart, stealthEnd, ceil, out var stealthBarrier, out var stealthAnchors, c);
            Floor(c, stealth, x, z0 - .3f, stealthEnd);
            Cube(c, stealth, "Cover West A", new Vector3(x - 1.5f, 1.5f, z0 + 5.5f), new Vector3(1.4f, 3f, 1.4f), c.Stone);
            Cube(c, stealth, "Cover West B", new Vector3(x - 1.5f, 1.5f, z0 + 12.5f), new Vector3(1.4f, 3f, 1.4f), c.Stone);
            var watcher = BuildWatcher(c, stealth, x + 1.8f, z0 + 9f);
            var area = Vol(stealth, "Area Volume", new Vector3(x, 1.75f, (z0 + stealthEnd) * .5f), new Vector3(W, 4.5f, wLength));
            var finish = Vol(stealth, "Finish Volume", new Vector3(x, 1.5f, stealthEnd - 1.2f), new Vector3(W - .4f, 3f, 2f));
            AddLight(stealth, "Light Start", new Vector3(x, ceil - .8f, z0 + 2f), Warm, 7f, 2f);
            AddLight(stealth, "Light Finish", new Vector3(x, ceil - .8f, stealthEnd - 2f), Warm, 7f, 2f);
            stealthAnchors[3].localPosition = new Vector3(x + TextSide, 1.9f, z0 + 3f);   // clear of the cover pillars from the start pose and of the beam
            var stealthObstacle = stealth.gameObject.AddComponent<StealthObstacle>();
            ConfigureObstacle(stealthObstacle, TutorialStep.Stealth, i, stealthAnchors, stealthBarrier);
            SetRef(stealthObstacle, "vision", watcher.GetComponent<NpcVision>());
            SetRef(stealthObstacle, "area", area); SetRef(stealthObstacle, "finish", finish);
            c.Obstacles.Add(stealthObstacle);

            // Walls and ceiling over the whole corridor length.
            float wallEnd = stealthEnd + .2f, wallMid = (wallEnd - 1.2f) * .5f, wallLength = wallEnd + 1.2f;
            float wallH = ceil + depth, wallY = (ceil - depth) * .5f;
            Cube(c, corr, "Wall West", new Vector3(x - W * .5f - .2f, wallY, wallMid), new Vector3(.4f, wallH, wallLength), c.Stone);
            // East wall in two pieces around the secret niche opening (interior z from nicheZ to nicheZ + NicheLength).
            float beforeEnd = nicheZ - .4f, afterStart = nicheZ + NicheLength + .4f, endZ = wallEnd;
            Cube(c, corr, "Wall East Before Niche", new Vector3(x + W * .5f + .2f, wallY, (-1.2f + beforeEnd) * .5f), new Vector3(.4f, wallH, beforeEnd + 1.2f), c.Stone);
            Cube(c, corr, "Wall East After Niche", new Vector3(x + W * .5f + .2f, wallY, (afterStart + endZ) * .5f), new Vector3(.4f, wallH, endZ - afterStart), c.Stone);
            Cube(c, corr, "Ceiling", new Vector3(x, ceil + .2f, wallMid), new Vector3(W + .8f, .4f, wallLength), c.Vault);
            Cube(c, corr, "Back Wall", new Vector3(x, (ceil - depth) * .5f, -1.2f), new Vector3(W + .8f, wallH, .4f), c.Stone);
            return stealthEnd;
        }

        /// <summary>The raven perches where a player walking in naturally looks: ahead of the obstacle start, at head height, beside the corridor axis.</summary>
        public const float PerchSide = 1.4f, PerchHeight = 2.3f;
        /// <summary>World texts stand this far beside the corridor axis, so the signal beam (which is on the axis) never cuts through them.</summary>
        public const float TextSide = 1f;
        /// <summary>
        /// Perches are about 3.6 m ahead of every obstacle start (the crouch beam wall is 5 m ahead, the perch sits in front of it), close enough that the
        /// raven placeholder reads big from the start pose.
        /// </summary>
        public const float PerchAheadMetres = 3.6f;
        public static float PerchAhead(TutorialStep step) => PerchAheadMetres;
        /// <summary>How far in front of the perch the raven's approach begins (and its departure ends).</summary>
        public static float FlyIn(TutorialStep step) => step == TutorialStep.Crouch ? 1.2f : 4f;

        private static void Floor(Ctx c, Transform parent, float x, float z0, float z1) =>
            Cube(c, parent, "Floor", new Vector3(x, -.25f, (z0 + z1) * .5f), new Vector3(CorridorWidth + .8f, .5f, z1 - z0), c.Floor);

        // The lake fills the hub at y = -9. Reserve a dry strip underneath all four shafts.
        internal static Rect HubLakeClearance => Rect.MinMaxRect(
            HubOrigin.x + CorridorX[0] - CorridorPitch * .5f, HubOrigin.z,
            HubOrigin.x + CorridorX[CorridorX.Length - 1] + CorridorPitch * .5f, HubOrigin.z + 25f);

        internal static void BuildJumpShaft(Ctx c, TutorialVolume pit)
        {
            const float topDepth = .5f;
            const float thickness = .4f;
            Transform root = pit.transform.parent;
            Vector3 center = pit.transform.localPosition;
            float width = CorridorWidth;
            float length = pit.Size.z;
            float depth = CastleDimensions.ShaftDepth;
            float wallHeight = depth - topDepth;
            float wallY = -(depth + topDepth) * .5f;

            // The inner side faces sit a centimetre inside the corridor walls to avoid coplanar overlap.
            float side = width * .5f + thickness * .5f - .01f;
            Cube(c, root, "Shaft Wall West", new Vector3(center.x - side, wallY, center.z),
                new Vector3(thickness, wallHeight, length + 2f * thickness), c.Moat);
            Cube(c, root, "Shaft Wall East", new Vector3(center.x + side, wallY, center.z),
                new Vector3(thickness, wallHeight, length + 2f * thickness), c.Moat);
            float end = (length + thickness) * .5f;
            Cube(c, root, "Shaft Wall Near", new Vector3(center.x, wallY, center.z - end),
                new Vector3(width, wallHeight, thickness), c.Moat);
            Cube(c, root, "Shaft Wall Far", new Vector3(center.x, wallY, center.z + end),
                new Vector3(width, wallHeight, thickness), c.Moat);

            // The rim mask faces upward so the lip stays visible to a player looking up during a fall.
            // The deeper mask fills the view below the retry volume without introducing a collision surface.
            Vector2 opening = new Vector2(width + .04f, length + .04f);
            AddAbyssMask(root, c.Moat, "Abyss Rim Mask", new Vector3(center.x, -.025f, center.z), opening);
            AddAbyssMask(root, c.Moat, "Abyss Depth Mask",
                new Vector3(center.x, -CastleDimensions.FallRetryDepth - 4f, center.z), opening);

            center.y = -(depth + CastleDimensions.FallRetryDepth) * .5f;
            pit.transform.localPosition = center;
            pit.Configure(Vector3.zero, new Vector3(pit.Size.x, depth - CastleDimensions.FallRetryDepth, length));
        }

        private static void AddAbyssMask(Transform shaft, Material material, string name, Vector3 position, Vector2 size)
        {
            var mask = GameObject.CreatePrimitive(PrimitiveType.Quad);
            mask.name = name;
            mask.transform.SetParent(shaft, false);
            mask.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(90f, 0f, 0f));
            mask.transform.localScale = new Vector3(size.x, size.y, 1f);
            Object.DestroyImmediate(mask.GetComponent<Collider>());

            var renderer = mask.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static void AddJumpStations(Ctx c, JumpObstacle jump, float gapEdge)
        {
            const float length = 1.1f;
            Vector3 start = jump.Start.localPosition;
            float z = start.z + 1.9f;
            float height = Mathf.Min(c.Caps.StepHeight + .14f, CastleDimensions.JumpApex(c.Caps) * .9f);
            Cube(c, jump.transform, "Practice Ledge", new Vector3(start.x, height * .5f, z),
                new Vector3(CorridorWidth + .4f, height, length), c.Floor);
            var marker = Cube(c, jump.transform, "Practice Ledge Mark", new Vector3(start.x, height + .012f, z - length * .5f + .08f),
                new Vector3(CorridorWidth, .024f, .14f), c.Mark);
            Object.DestroyImmediate(marker.GetComponent<Collider>());

            float practiceTop = height + CastleDimensions.JumpApex(c.Caps);
            var practice = Vol(jump.transform, "Practice Landing", new Vector3(start.x, (height + practiceTop) * .5f, z),
                new Vector3(CorridorWidth, practiceTop - height + .05f, length));
            var sprintStart = Anchor(jump.transform, "Sprint Start", new Vector3(start.x, start.y, z + 1.1f));
            SetRef(jump, "practiceLanding", practice);
            SetRef(jump, "sprintStart", sprintStart);

            jump.HintText.localPosition = new Vector3(start.x - TextSide, 2.1f, z - .15f);
            Anchor(jump.transform, "HintText2", new Vector3(start.x - .45f, 2.1f, gapEdge - 1.15f));
        }

        /// <summary>One obstacle group: <c>Corridor N/Obstacle Step/Start|End|HintPerch|HintText|Barrier</c>.</summary>
        private static Transform ObstacleRoot(Transform corridor, TutorialStep step, float x, float startZ, float endZ, float ceiling,
            out GameObject barrier, out Transform[] anchors, Ctx c)
        {
            var root = new GameObject(CastleLayout.ObstacleName(step)).transform;
            root.SetParent(corridor, false);
            var start = Anchor(root, "Start", new Vector3(x, .1f, startZ));
            var end = Anchor(root, "End", new Vector3(x, .1f, endZ - .6f));
            var perch = Anchor(root, "HintPerch", new Vector3(x + PerchSide, .1f + PerchHeight, startZ + PerchAhead(step)));
            var text = Anchor(root, "HintText", new Vector3(x, 2.2f, (startZ + endZ) * .5f));
            barrier = ColliderOnly(c, root, "Barrier", new Vector3(x, ceiling * .5f, endZ), new Vector3(CorridorWidth + .4f, ceiling, .3f));
            anchors = new[] { start, end, perch, text };
            return root;
        }

        private static void ConfigureObstacle(TutorialObstacle obstacle, TutorialStep step, int corridor, Transform[] anchors, GameObject barrier)
        {
            var so = new SerializedObject(obstacle);
            so.FindProperty("step").enumValueIndex = (int)step;
            so.FindProperty("corridor").intValue = corridor;
            so.FindProperty("start").objectReferenceValue = anchors[0];
            so.FindProperty("end").objectReferenceValue = anchors[1];
            so.FindProperty("hintPerch").objectReferenceValue = anchors[2];
            so.FindProperty("hintText").objectReferenceValue = anchors[3];
            so.FindProperty("barrier").objectReferenceValue = barrier;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildThrowTarget(Ctx c, Transform parent, PickupThrowObstacle obstacle, float x, float z)
        {
            float h = CastleDimensions.TargetHeight;
            var post = Cube(c, parent, "Target Post", new Vector3(x, (h - .6f) * .5f, z + .4f), new Vector3(.22f, h - .6f, .22f), c.Wood);
            var go = new GameObject("Throw Target");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x, h, z);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true; box.size = new Vector3(1.6f, 1.6f, 1.0f);
            var disc = Disc(c, go.transform, "Target Disc", Vector3.zero, .7f, .1f, c.Mark, false);
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var inner = Disc(c, go.transform, "Target Bullseye", new Vector3(0f, 0f, -.06f), .28f, .1f, c.Glow, false);
            inner.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var target = go.AddComponent<TutorialThrowTarget>();
            SetRef(target, "obstacle", obstacle);
        }

        private static GameObject BuildWatcher(Ctx c, Transform parent, float x, float z)
        {
            var root = new GameObject("Watcher");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(x, .4f, z);
            root.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);      // faces across the lane, towards the west wall
            var plinth = Cube(c, root.transform, "Plinth", new Vector3(0f, -.2f, 0f), new Vector3(1.4f, .4f, 1.4f), c.Stone);
            plinth.transform.localRotation = Quaternion.identity;
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body"; Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 1f, 0f); body.transform.localScale = new Vector3(.6f, 1f, .6f);
            body.GetComponent<Renderer>().sharedMaterial = c.WatcherMat;
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head"; Object.DestroyImmediate(head.GetComponent<Collider>());
            head.transform.SetParent(root.transform, false);
            head.transform.localPosition = new Vector3(0f, 2.05f, 0f); head.transform.localScale = Vector3.one * .4f;
            head.GetComponent<Renderer>().sharedMaterial = c.WatcherMat;
            var lampGo = new GameObject("Gaze Light");
            lampGo.transform.SetParent(root.transform, false);
            lampGo.transform.localPosition = new Vector3(0f, 1.6f, .3f);
            var lamp = lampGo.AddComponent<Light>();
            lamp.type = LightType.Spot; lamp.spotAngle = 90f; lamp.range = 12f; lamp.intensity = 6f; lamp.color = Cold; lamp.shadows = LightShadows.None;
            root.AddComponent<TutorialWatcher>();
            var vision = root.AddComponent<NpcVision>();
            // A teaching watcher: an upright body in its sight is caught in about a second, so walking past it fails and sneaking is the
            // lesson. With the default five seconds an upright walk crossed its view before the meter filled (automated playthrough, 16 Nov).
            var so = new SerializedObject(vision);
            so.FindProperty("fillSeconds").floatValue = TutorialWatcherFillSeconds;
            so.ApplyModifiedPropertiesWithoutUndo();
            return root;
        }

        private const float NicheLength = 3f, NicheWidth = 3.2f;
        public const float TutorialWatcherFillSeconds = 1.2f;

        /// <summary>
        /// Secret niche on the east side of the corridor, reached by jumping onto a ledge (higher than the automatic step, lower than a
        /// jump). The corridor's east wall has a gap exactly as long as the niche interior (<c>zA</c> to <c>zA + NicheLength</c>).
        /// </summary>
        private static void BuildSecret(Ctx c, Transform corr, int corridor, float x, float zA, float ceil)
        {
            float ledge = CastleDimensions.SecretLedgeHeight(c.Caps);
            float x0 = x + CorridorWidth * .5f, x1 = x0 + .4f + NicheWidth;          // interior from the corridor wall plane to the back wall
            float cx = (x0 + x1) * .5f, cz = zA + NicheLength * .5f;
            var root = new GameObject(CastleLayout.ObstacleName(TutorialStep.Secret)).transform;
            root.SetParent(corr, false);
            Cube(c, root, "Niche Ledge", new Vector3(cx, ledge * .5f, cz), new Vector3(x1 - x0, ledge, NicheLength), c.Wood);
            Cube(c, root, "Niche Wall South", new Vector3(cx, 1.75f, zA - .2f), new Vector3(x1 - x0 + .4f, 3.5f, .4f), c.Stone);
            Cube(c, root, "Niche Wall North", new Vector3(cx, 1.75f, zA + NicheLength + .2f), new Vector3(x1 - x0 + .4f, 3.5f, .4f), c.Stone);
            Cube(c, root, "Niche Wall Back", new Vector3(x1 + .2f, 1.75f, cz), new Vector3(.4f, 3.5f, NicheLength + .8f), c.Stone);
            Cube(c, root, "Niche Ceiling", new Vector3(cx, 3.7f, cz), new Vector3(x1 - x0 + .4f, .4f, NicheLength + .8f), c.Vault);
            Cube(c, root, "Niche Ledge Mark", new Vector3(x0 + .1f, ledge + .012f, cz), new Vector3(.12f, .024f, NicheLength), c.Mark);
            var rewardVolume = Vol(root, "Reward Volume", new Vector3(cx + .4f, ledge + .9f, cz), new Vector3(1.8f, 2f, 1.8f));
            var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.name = "Secret Marker"; Object.DestroyImmediate(marker.GetComponent<Collider>());
            marker.transform.SetParent(root, false);
            marker.transform.localPosition = new Vector3(cx + .4f, ledge + .75f, cz);
            marker.transform.localScale = Vector3.one * .3f;
            marker.GetComponent<Renderer>().sharedMaterial = c.Glow;
            AddLight(root, "Light Niche", new Vector3(cx, ledge + 1.8f, cz), Violet, 5f, 3f);
            var start = Anchor(root, "Start", new Vector3(x + 1.2f, .1f, cz));
            var end = Anchor(root, "End", new Vector3(cx + .4f, ledge, cz));
            var perch = Anchor(root, "HintPerch", new Vector3(cx, 3f, zA + 1f));
            var text = Anchor(root, "HintText", new Vector3(cx + .4f, ledge + 1.4f, cz));
            var barrier = ColliderOnly(c, root, "Barrier", new Vector3(x0, 1.5f, cz), new Vector3(.2f, .2f, .2f));
            barrier.SetActive(false);   // a secret has no gate; the anchor keeps every step's set of authoring points the same
            var obstacle = root.gameObject.AddComponent<TutorialSecretObstacle>();
            ConfigureObstacle(obstacle, TutorialStep.Secret, corridor, new[] { start, end, perch, text }, barrier);
            SetRef(obstacle, "reward", rewardVolume); SetRef(obstacle, "marker", marker);
            c.Obstacles.Add(obstacle);
        }

        // ------------------------------------------------------------------ hall, orb room, exit

        private static TutorialVolume BuildHall(Ctx c, float z0, out Transform anchorOut, out TutorialGate gateOut)
        {
            var root = new GameObject("Meeting Hall").transform;
            root.SetParent(c.Root, false);
            float cx = HallCenterX, z1 = z0 + HallLength, ceil = c.Ceiling + 1f;
            Cube(c, root, "Hall Floor", new Vector3(cx, -.25f, (z0 + z1) * .5f), new Vector3(HallWidth, .5f, HallLength + 1f), c.HallPaving);
            Cube(c, root, "Hall Wall West", new Vector3(HallXMin - .2f, ceil * .5f, (z0 + z1) * .5f), new Vector3(.4f, ceil, HallLength), c.Stone);
            Cube(c, root, "Hall Wall East", new Vector3(HallXMax + .2f, ceil * .5f, (z0 + z1) * .5f), new Vector3(.4f, ceil, HallLength), c.Stone);
            Cube(c, root, "Hall Ceiling", new Vector3(cx, ceil + .2f, (z0 + z1) * .5f), new Vector3(HallWidth + .8f, .4f, HallLength + .4f), c.Vault);
            WallWithDoor(c, root, "Hall Back", z1, ceil);
            var gate = HallGate(c, root, z1, ceil, TutorialGateKind.Hall);
            var anchor = Anchor(root, "GroupDialogueAnchor", new Vector3(cx, 0f, z0 + HallLength * .5f));
            BuildTable(c, root, anchor.localPosition);
            var volume = Vol(root, "Meeting Hall Volume", new Vector3(cx, 1.5f, (z0 + z1) * .5f), new Vector3(HallWidth - 1f, 3f, HallLength - 1f));
            for (int i = 0; i < 6; i++)
                AddLight(root, "Hall Light " + (i + 1), new Vector3(HallXMin + 4f + i * (HallWidth - 8f) / 5f, ceil - 1f, z0 + HallLength * (i % 2 == 0 ? .3f : .7f)), Warm, 14f, 3f);
            anchorOut = anchor; gateOut = gate;
            return volume;
        }

        /// <summary>Segments of the floor ring that marks the meeting circle.</summary>
        public const int RingSegments = 48;

        /// <summary>
        /// The visible target of the group conversation, greybox: a table with a floating orb on it, a robed figure of the necromancer behind it
        /// (facing the corridors), and a thin floor ring drawn at <see cref="CastleLayout.DialogueRadius"/>, the one radius the dialogue source, the
        /// gathered count and the hall raven all use. Materials are the existing palette-neutral ones; there are no colliders on the ring.
        /// </summary>
        private static void BuildTable(Ctx c, Transform hall, Vector3 center)
        {
            var group = new GameObject("Dialogue Table").transform;
            group.SetParent(hall, false);
            group.localPosition = center;
            Cube(c, group, "Table Top", new Vector3(0f, .86f, 0f), new Vector3(2.6f, .14f, 1.3f), c.Wood);
            Cube(c, group, "Table Leg West", new Vector3(-1.1f, .4f, 0f), new Vector3(.18f, .8f, .9f), c.Wood);
            Cube(c, group, "Table Leg East", new Vector3(1.1f, .4f, 0f), new Vector3(.18f, .8f, .9f), c.Wood);
            var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.name = "Table Orb"; Object.DestroyImmediate(orb.GetComponent<Collider>());
            orb.transform.SetParent(group, false);
            orb.transform.localPosition = new Vector3(-.6f, 1.2f, 0f); orb.transform.localScale = Vector3.one * .3f;
            orb.GetComponent<Renderer>().sharedMaterial = c.Glow;
            AddLight(group, "Table Light", new Vector3(0f, 2.2f, -.8f), Violet, 7f, 3f);

            var figure = new GameObject("Necromancer Figure").transform;
            figure.SetParent(group, false);
            figure.localPosition = new Vector3(0f, 0f, 1.35f);
            figure.localRotation = Quaternion.Euler(0f, 180f, 0f);     // faces the corridors the players come from
            var robe = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            robe.name = "Robe"; Object.DestroyImmediate(robe.GetComponent<Collider>());
            robe.transform.SetParent(figure, false);
            robe.transform.localPosition = new Vector3(0f, 1f, 0f); robe.transform.localScale = new Vector3(.8f, 1f, .8f);
            robe.GetComponent<Renderer>().sharedMaterial = c.Hazard;
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head"; Object.DestroyImmediate(head.GetComponent<Collider>());
            head.transform.SetParent(figure, false);
            head.transform.localPosition = new Vector3(0f, 2.15f, 0f); head.transform.localScale = Vector3.one * .38f;
            head.GetComponent<Renderer>().sharedMaterial = c.Mark;
            var staff = Cube(c, figure, "Staff", new Vector3(.55f, 1.1f, .1f), new Vector3(.07f, 2.2f, .07f), c.Wood);
            Object.DestroyImmediate(staff.GetComponent<Collider>());
            var hood = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hood.name = "Hood"; Object.DestroyImmediate(hood.GetComponent<Collider>());
            hood.transform.SetParent(figure, false);
            hood.transform.localPosition = new Vector3(0f, 2.3f, -.02f); hood.transform.localScale = new Vector3(.5f, .24f, .5f);
            hood.GetComponent<Renderer>().sharedMaterial = c.Hazard;
            // The solid parts a body can bump into: the robe's footprint only.
            var block = new GameObject("Figure Block");
            block.transform.SetParent(figure, false);
            var box = block.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 1f, 0f); box.size = new Vector3(.7f, 2f, .7f);

            var ring = new GameObject("Dialogue Ring").transform;
            ring.SetParent(group, false);
            ring.localPosition = Vector3.zero;
            float r = CastleLayout.DialogueRadius, segment = 2f * Mathf.PI * r / RingSegments;
            for (int i = 0; i < RingSegments; i++)
            {
                float angle = (i + .5f) * 2f * Mathf.PI / RingSegments;
                var piece = Cube(c, ring, "Ring " + i, new Vector3(Mathf.Sin(angle) * r, .012f, Mathf.Cos(angle) * r), new Vector3(.14f, .024f, segment * .8f), c.Mark);
                Object.DestroyImmediate(piece.GetComponent<Collider>());
                piece.transform.localRotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg + 90f, 0f);   // the long side runs along the circle
            }
        }

        private static void WallWithDoor(Ctx c, Transform root, string name, float z, float ceil)
        {
            float doorHalf = 3f, cx = HallCenterX;
            float west0 = HallXMin - .4f, west1 = cx - doorHalf, east0 = cx + doorHalf, east1 = HallXMax + .4f;
            Cube(c, root, name + " West", new Vector3((west0 + west1) * .5f, ceil * .5f, z), new Vector3(west1 - west0, ceil, .4f), c.Stone);
            Cube(c, root, name + " East", new Vector3((east0 + east1) * .5f, ceil * .5f, z), new Vector3(east1 - east0, ceil, .4f), c.Stone);
            Cube(c, root, name + " Lintel", new Vector3(cx, ceil - .6f, z), new Vector3(doorHalf * 2f, 1.2f, .4f), c.Stone);
        }

        private static TutorialGate HallGate(Ctx c, Transform root, float z, float ceil, TutorialGateKind kind)
        {
            var gateRoot = new GameObject(kind == TutorialGateKind.Hall ? "Hall Gate" : "Exit Gate");
            gateRoot.transform.SetParent(root, false);
            gateRoot.transform.localPosition = new Vector3(HallCenterX, 0f, z);
            var blocker = ColliderOnly(c, gateRoot.transform, "Gate Blocker", new Vector3(0f, (ceil - 1.2f) * .5f, 0f), new Vector3(6f, ceil - 1.2f, .5f));
            var gate = gateRoot.AddComponent<TutorialGate>();
            SetRef(gate, "blocker", blocker);
            var so = new SerializedObject(gate);
            so.FindProperty("kind").enumValueIndex = (int)kind;
            so.ApplyModifiedPropertiesWithoutUndo();
            return gate;
        }

        private static void BuildOrbRoom(Ctx c, float z0, out Transform orbObject, out TutorialGate exitGate, out float exitZ1)
        {
            var root = new GameObject("Orb Room").transform;
            root.SetParent(c.Root, false);
            float cx = HallCenterX, z1 = z0 + RoomLength, ceil = c.Ceiling + 1f;
            Cube(c, root, "Room Floor", new Vector3(cx, -.25f, (z0 + z1) * .5f), new Vector3(HallWidth, .5f, RoomLength + 1f), c.HallPaving);
            Cube(c, root, "Room Wall West", new Vector3(HallXMin - .2f, ceil * .5f, (z0 + z1) * .5f), new Vector3(.4f, ceil, RoomLength), c.Stone);
            Cube(c, root, "Room Wall East", new Vector3(HallXMax + .2f, ceil * .5f, (z0 + z1) * .5f), new Vector3(.4f, ceil, RoomLength), c.Stone);
            Cube(c, root, "Room Ceiling", new Vector3(cx, ceil + .2f, (z0 + z1) * .5f), new Vector3(HallWidth + .8f, .4f, RoomLength + .4f), c.Vault);
            WallWithDoor(c, root, "Room Back", z1, ceil);
            exitGate = HallGate(c, root, z1, ceil, TutorialGateKind.Exit);
            c.OrbRoomVolume = Vol(root, "Orb Room Volume", new Vector3(cx, 1.5f, (z0 + z1) * .5f), new Vector3(HallWidth - 1f, 3f, RoomLength - 1f));

            float orbZ = z0 + 9f;
            Cube(c, root, "Orb Pedestal", new Vector3(cx, .5f, orbZ), new Vector3(1.4f, 1f, 1.4f), c.Stone);
            var orbObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orbObj.name = "Necromancer Orb";
            orbObj.transform.SetParent(root, false);
            orbObj.transform.localPosition = new Vector3(cx, 1.9f, orbZ);
            orbObj.transform.localScale = Vector3.one * 1.6f;
            orbObj.GetComponent<Renderer>().sharedMaterial = c.Glow;
            var orb = orbObj.AddComponent<NecromancerOrb>();
            SetRef(orb, "pullPoint", orbObj.transform);
            AddLight(orbObj.transform, "Orb Light", Vector3.zero, Violet, 12f, 3.5f);
            for (int i = 0; i < 4; i++) AddLight(root, "Room Light " + (i + 1), new Vector3(HallXMin + 5f + i * (HallWidth - 10f) / 3f, ceil - 1f, z0 + (i % 2 == 0 ? 6f : 20f)), Warm, 14f, 3f);

            // One inspect-and-equip pedestal per corridor, at the corridor's own x. The step belongs to the Corridor N group.
            for (int i = 0; i < CastleLayout.MaxCorridors; i++)
            {
                float x = CorridorX[i], dz = z0 + 24f;
                var corr = c.Root.Find(CastleLayout.CorridorName(i));
                var group = new GameObject(CastleLayout.ObstacleName(TutorialStep.InspectEquip)).transform;
                group.SetParent(corr, false);
                var pedestal = Cube(c, group, "Equip Pedestal", new Vector3(x, .5f, dz), new Vector3(.9f, 1f, .9f), c.Stone);
                var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
                visual.name = "Item Stand-in"; Object.DestroyImmediate(visual.GetComponent<Collider>());
                visual.transform.SetParent(group, false);
                visual.transform.localPosition = new Vector3(x, 1.45f, dz); visual.transform.localRotation = Quaternion.Euler(30f, 45f, 0f);
                visual.transform.localScale = Vector3.one * .38f;
                visual.GetComponent<Renderer>().sharedMaterial = c.Glow;
                var pick = group.gameObject.AddComponent<BoxCollider>();
                pick.center = new Vector3(x, 1.45f, dz); pick.size = Vector3.one * .8f; pick.isTrigger = true;
                var inspectable = group.gameObject.AddComponent<InspectableItem>();
                SetRef(inspectable, "visualRoot", visual.transform);
                var display = group.gameObject.AddComponent<TutorialItemDisplay>();
                var dso = new SerializedObject(display);
                dso.FindProperty("corridor").intValue = i;
                dso.FindProperty("inspectable").objectReferenceValue = inspectable;
                dso.FindProperty("visual").objectReferenceValue = visual;
                dso.FindProperty("pick").objectReferenceValue = pick;
                var apps = dso.FindProperty("appearances"); apps.arraySize = c.Appearances.Length;
                for (int a = 0; a < c.Appearances.Length; a++) apps.GetArrayElementAtIndex(a).objectReferenceValue = c.Appearances[a];
                dso.ApplyModifiedPropertiesWithoutUndo();
                AddLight(group, "Light Display", new Vector3(x, 3f, dz - .5f), Warm, 5f, 3f);
                var start = Anchor(group, "Start", new Vector3(x, .1f, dz - 4f));
                var end = Anchor(group, "End", new Vector3(x, .1f, dz + 1.5f));
                var perch = Anchor(group, "HintPerch", new Vector3(x + PerchSide, .1f + PerchHeight, dz + 2f));
                var text = Anchor(group, "HintText", new Vector3(x, 2.3f, dz - .8f));
                var barrier = ColliderOnly(c, group, "Barrier", new Vector3(x, 1f, dz + 2.2f), new Vector3(.2f, .2f, .2f));
                barrier.SetActive(false);   // no gate here; the anchor keeps the authoring set uniform
                var obstacle = group.gameObject.AddComponent<EquipObstacle>();
                ConfigureObstacle(obstacle, TutorialStep.InspectEquip, i, new[] { start, end, perch, text }, barrier);
                c.Obstacles.Add(obstacle); c.Displays.Add(display);
                // The pedestal collider is solid; the trigger box above it is what the inspection ray hits.
                pedestal.name = "Equip Pedestal " + (i + 1);
            }
            orbObject = orbObj.transform;
            exitZ1 = z1;
        }

        private static void BuildExit(Ctx c, float z0)
        {
            var root = new GameObject("Exit Lane").transform;
            root.SetParent(c.Root, false);
            float cx = HallCenterX, length = 12f, ceil = c.Ceiling;
            Cube(c, root, "Lane Floor", new Vector3(cx, -.25f, z0 + length * .5f), new Vector3(6.8f, .5f, length), c.Floor);
            Cube(c, root, "Lane Wall West", new Vector3(cx - 3.4f, ceil * .5f, z0 + length * .5f), new Vector3(.4f, ceil, length), c.Stone);
            Cube(c, root, "Lane Wall East", new Vector3(cx + 3.4f, ceil * .5f, z0 + length * .5f), new Vector3(.4f, ceil, length), c.Stone);
            Cube(c, root, "Lane End", new Vector3(cx, ceil * .5f, z0 + length + .2f), new Vector3(7.2f, ceil, .4f), c.Stone);
            Cube(c, root, "Lane Ceiling", new Vector3(cx, ceil + .2f, z0 + length * .5f), new Vector3(7.2f, .4f, length), c.Vault);
            AddLight(root, "Lane Light A", new Vector3(cx, ceil - .8f, z0 + 3f), Violet, 10f, 3f);
            AddLight(root, "Lane Light B", new Vector3(cx, ceil - .8f, z0 + 9f), Violet, 10f, 3f);
            var zone = new GameObject("Exit Portal Zone");
            zone.transform.SetParent(root, false);
            zone.transform.localPosition = new Vector3(cx, 1.5f, z0 + length - 1.5f);
            var volume = zone.AddComponent<TutorialVolume>();
            var vso = new SerializedObject(volume);
            vso.FindProperty("size").vector3Value = new Vector3(5.6f, 3f, 2f);
            vso.ApplyModifiedPropertiesWithoutUndo();
            var exit = zone.AddComponent<TutorialExitPortal>();
            SetRef(exit, "returnPoint", c.ReturnPoint);
        }

        /// <summary>The skeleton authority the disassembly obstacle needs. Added once per scene; harmless while no player body has a skeleton.</summary>
        private static void BuildSkeletonAuthority(Ctx c)
        {
            if (Object.FindFirstObjectByType<SkeletonWorld>(FindObjectsInactive.Include) != null) return;
            var go = new GameObject("Castle Skeleton Authority");
            go.transform.SetParent(c.Root, false);
            go.AddComponent<NetworkObject>();
            go.AddComponent<SkeletonWorld>();
        }
    }
}
