using System.Linq;
using AsciiRenderer;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Blockout of the hub (design/15: дом некроманта, одна комната, шесть точек) in its own
    /// scene. Shell is ProBuilder, набивка — из отобранных CC0 паков в Assets/AssetReview.
    /// Idempotent: the generated root is wiped and rebuilt on every run.
    /// </summary>
    public static class HubSceneBuilder
    {
        private const string ScenePath = "Assets/Game/Scenes/Game/HubScene.unity";
        private const string MaterialFolder = "Assets/Game/Art/Hub";
        private const string RendererPath = "Assets/SourceFiles/Settings/PC_Renderer.asset";
        private const string AsciiMaterialPath = "Assets/AsciiRenderer/Materials/AsciiB1.mat";
        private const string AsciiAtlasPath = "Assets/AsciiRenderer/Textures/ascii-glyph-atlas.png";
        private const string FeatureName = "ASCII Renderer B1";
        private const string RootName = "Hub";

        // Room: x -8..8, z -6..6, потолок 5. Яма в полу к югу от центра.
        private const float RoomX = 16f, RoomZ = 12f, WallH = 5f, WallT = 0.4f;
        private static readonly Vector2 PitCenter = new(0f, -2.65f);
        private const float PitSize = 2.7f, PitDepth = 3f;

        private const string Dun = "Assets/AssetReview/q_modular-dungeon/FBX_.Updated_Modular_Dungeon_-_May_2019/";
        private const string Props = "Assets/AssetReview/q_fantasy-props-megakit/FBX_Exports/";
        private const string Vill = "Assets/AssetReview/q_medieval-village-megakit/FBX_Medieval_Village_MegaKit[Standard]/";

        [MenuItem("Dark Fantasy/Build Hub Scene", priority = 40)]
        public static void Build()
        {
            Scene scene;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            else
            {
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }

            foreach (var root in scene.GetRootGameObjects()
                         .Where(go => go.name == RootName || go.name == "Main Camera"))
            {
                Object.DestroyImmediate(root);
            }

            var hub = new GameObject(RootName);

            BuildShell(hub.transform);
            BuildMasterDoor(hub.transform);
            BuildPortal(hub.transform);
            BuildPit(hub.transform);
            BuildShop(hub.transform);
            BuildStitching(hub.transform);
            BuildPictogramWall(hub.transform);
            BuildCommons(hub.transform);
            BuildLights(hub.transform);
            BuildCamera();
            WireAscii(scene);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.085f, 0.10f, 0.13f);
            RenderSettings.fog = false;
            RenderSettings.skybox = null;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[DarkFantasy] Hub scene built at {ScenePath}");
        }

        // ---------------------------------------------------------------- shell

        private static void BuildShell(Transform parent)
        {
            var stone = WallMaterial();
            var floor = LoadOrCreateMaterial("M_HubFloor", new Color(0.20f, 0.185f, 0.17f));
            var wood = LoadOrCreateMaterial("M_HubWood", new Color(0.29f, 0.23f, 0.16f));

            float px = PitCenter.x, pz = PitCenter.y, half = PitSize * 0.5f;
            float xw = RoomX * 0.5f, zw = RoomZ * 0.5f;

            // Пол четырьмя плитами вокруг ямы.
            Slab(parent, floor, "Floor N",
                new Vector3(RoomX, 0.5f, zw - (pz + half)),
                new Vector3(0f, -0.25f, (zw + pz + half) * 0.5f));
            Slab(parent, floor, "Floor S",
                new Vector3(RoomX, 0.5f, (pz - half) + zw),
                new Vector3(0f, -0.25f, ((pz - half) - zw) * 0.5f));
            Slab(parent, floor, "Floor E",
                new Vector3(xw - (px + half), 0.5f, PitSize),
                new Vector3((xw + px + half) * 0.5f, -0.25f, pz));
            Slab(parent, floor, "Floor W",
                new Vector3((px - half) + xw, 0.5f, PitSize),
                new Vector3(((px - half) - xw) * 0.5f, -0.25f, pz));

            Slab(parent, stone, "Wall N", new Vector3(RoomX + WallT * 2f, WallH, WallT),
                new Vector3(0f, WallH * 0.5f, zw + WallT * 0.5f));
            Slab(parent, stone, "Wall S", new Vector3(RoomX + WallT * 2f, WallH, WallT),
                new Vector3(0f, WallH * 0.5f, -zw - WallT * 0.5f));
            Slab(parent, stone, "Wall E", new Vector3(WallT, WallH, RoomZ),
                new Vector3(xw + WallT * 0.5f, WallH * 0.5f, 0f));
            Slab(parent, stone, "Wall W", new Vector3(WallT, WallH, RoomZ),
                new Vector3(-xw - WallT * 0.5f, WallH * 0.5f, 0f));

            Slab(parent, wood, "Ceiling", new Vector3(RoomX + WallT * 2f, WallT, RoomZ + WallT * 2f),
                new Vector3(0f, WallH + WallT * 0.5f, 0f));
        }

        private static void BuildPit(Transform parent)
        {
            var dark = LoadOrCreateMaterial("M_HubPit", new Color(0.06f, 0.055f, 0.05f));
            float px = PitCenter.x, pz = PitCenter.y, half = PitSize * 0.5f;

            Slab(parent, dark, "Pit Wall N", new Vector3(PitSize + 0.4f, PitDepth, 0.2f),
                new Vector3(px, -PitDepth * 0.5f, pz + half + 0.1f));
            Slab(parent, dark, "Pit Wall S", new Vector3(PitSize + 0.4f, PitDepth, 0.2f),
                new Vector3(px, -PitDepth * 0.5f, pz - half - 0.1f));
            Slab(parent, dark, "Pit Wall E", new Vector3(0.2f, PitDepth, PitSize + 0.4f),
                new Vector3(px + half + 0.1f, -PitDepth * 0.5f, pz));
            Slab(parent, dark, "Pit Wall W", new Vector3(0.2f, PitDepth, PitSize + 0.4f),
                new Vector3(px - half - 0.1f, -PitDepth * 0.5f, pz));
            Slab(parent, dark, "Pit Bottom", new Vector3(PitSize + 0.6f, 0.2f, PitSize + 0.6f),
                new Vector3(px, -PitDepth - 0.1f, pz));

            // Ограда с трёх сторон, южная — открытый подход.
            PlaceOnFloor(parent, Dun + "Fence_Straight_Modular.fbx", new Vector3(px, 0f, pz + half + 0.35f), 0f, true);
            PlaceOnFloor(parent, Dun + "Fence_Straight_Modular.fbx", new Vector3(px + half + 0.35f, 0f, pz), 90f, true);
            PlaceOnFloor(parent, Dun + "Fence_Straight_Modular.fbx", new Vector3(px - half - 0.35f, 0f, pz), 90f, true);

            PlaceOnFloor(parent, Dun + "Skull.fbx", new Vector3(px + 1.1f, 0f, pz - 1.9f), 35f, true);
            PlaceOnFloor(parent, Dun + "Bag_Coins.fbx", new Vector3(px - 1.4f, 0f, pz - 1.7f), -20f, true);
            PlaceOnFloor(parent, Dun + "Coin_Pile.fbx", new Vector3(px + 1.7f, 0f, pz + 0.4f), 0f, true);
        }

        // ------------------------------------------------------------- stations

        private static void BuildMasterDoor(Transform parent)
        {
            float wallZ = RoomZ * 0.5f;
            PlaceOnFloor(parent, Vill + "DoorFrame_Round_WoodDark.fbx", new Vector3(0f, 0f, wallZ - 0.28f), 180f, true);
            PlaceOnFloor(parent, Vill + "Door_8_Round.fbx", new Vector3(0f, 0f, wallZ - 0.18f), 180f, true);
            PlaceAt(parent, Dun + "Banner_wall.fbx", new Vector3(-2.3f, 2.9f, wallZ - 0.32f), 0, true);
            PlaceAt(parent, Dun + "Banner_wall.fbx", new Vector3(2.3f, 2.9f, wallZ - 0.32f), 0, true);
            PlaceOnFloor(parent, Props + "CandleStick_Stand.fbx", new Vector3(-1.4f, 0f, wallZ - 0.65f), 0f, true);
            PlaceOnFloor(parent, Props + "CandleStick_Stand.fbx", new Vector3(1.4f, 0f, wallZ - 0.65f), 0f, true);
            PlaceOnFloor(parent, Props + "Bookcase_2.fbx", new Vector3(3.6f, 0f, wallZ - 0.5f), 180f, true);
            PlaceOnFloor(parent, Dun + "Skull.fbx", new Vector3(-2.1f, 0f, wallZ - 0.9f), -60f, true);
        }

        private static void BuildPortal(Transform parent)
        {
            float wallX = RoomX * 0.5f;
            PlaceOnFloor(parent, Dun + "Arch.fbx", new Vector3(-wallX + 0.75f, 0f, 0f), 90f, true);

            var glowMaterial = LoadOrCreatePortalMaterial();
            var glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            glow.name = "Portal Glow";
            glow.transform.SetParent(parent, false);
            glow.transform.position = new Vector3(-wallX + 0.55f, 1.85f, 0f);
            glow.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
            glow.transform.localScale = new Vector3(2.4f, 3.0f, 1f);
            glow.GetComponent<MeshRenderer>().sharedMaterial = glowMaterial;
            Object.DestroyImmediate(glow.GetComponent<Collider>());

            PlaceOnFloor(parent, Dun + "Statue_Horse.fbx", new Vector3(-6.6f, 0f, -4.2f), 55f, true);
        }

        private static void BuildShop(Transform parent)
        {
            float wallX = RoomX * 0.5f;
            PlaceOnFloor(parent, Props + "Stall_Empty.fbx", new Vector3(wallX - 2.1f, 0f, 3.2f), -90f, true);
            PlaceAt(parent, Props + "Shelf_Arch.fbx", new Vector3(wallX - 0.45f, 2.3f, 3.2f), -90f, true);
            PlaceAt(parent, Props + "Shelf_Small_Bottles.fbx", new Vector3(wallX - 0.42f, 1.35f, 4.5f), -90f, true);
            PlaceOnFloor(parent, Dun + "Chest_Gold.fbx", new Vector3(wallX - 1.6f, 0f, 1.5f), -115f, true);
            PlaceAt(parent, Props + "Coin_Pile.fbx", new Vector3(wallX - 2.05f, 1.02f, 3.05f), 0f, true);
            PlaceAt(parent, Props + "Key_Gold.fbx", new Vector3(wallX - 2.0f, 1.06f, 3.55f), 40f, true);
            PlaceAt(parent, Props + "Cage_Small.fbx", new Vector3(wallX - 0.9f, 2.5f, 4.9f), 0f, true);
            PlaceOnFloor(parent, Props + "Barrel.fbx", new Vector3(wallX - 0.8f, 0f, 5.2f), 0f, true);
        }

        private static void BuildStitching(Transform parent)
        {
            float wallX = RoomX * 0.5f;
            PlaceOnFloor(parent, Props + "Workbench.fbx", new Vector3(wallX - 1.0f, 0f, -3.4f), -90f, true);
            PlaceOnFloor(parent, Dun + "Table_Small.fbx", new Vector3(wallX - 2.9f, 0f, -2.7f), 15f, true);
            PlaceAt(parent, Props + "Table_Knife.fbx", new Vector3(wallX - 2.9f, 0.9f, -2.6f), 70f, true);
            PlaceAt(parent, Props + "Table_Fork.fbx", new Vector3(wallX - 2.75f, 0.9f, -2.9f), -15f, true);
            PlaceOnFloor(parent, Props + "Cage_Small.fbx", new Vector3(wallX - 1.4f, 0f, -5.1f), 20f, true);
            PlaceOnFloor(parent, Dun + "Bucket.fbx", new Vector3(wallX - 3.3f, 0f, -3.9f), 0f, true);
            PlaceAt(parent, Props + "Lantern_Wall.fbx", new Vector3(wallX - 0.42f, 2.4f, -3.4f), -90f, true);
            PlaceAt(parent, Props + "Rope_1.fbx", new Vector3(wallX - 0.42f, 1.8f, -2.2f), -90f, true);
            PlaceOnFloor(parent, Props + "Dummy.fbx", new Vector3(wallX - 2.2f, 0f, -4.8f), -140f, true);
        }

        private static void BuildPictogramWall(Transform parent)
        {
            float wallZ = RoomZ * 0.5f;
            // Центр стены оставлен пустым — это холст под пиктограммы (декали позже).
            PlaceAt(parent, Dun + "Banner_wall.fbx", new Vector3(-4.6f, 2.9f, -wallZ + 0.32f), 180f, true);
            PlaceAt(parent, Dun + "Banner_wall.fbx", new Vector3(4.6f, 2.9f, -wallZ + 0.32f), 180f, true);
            PlaceAt(parent, Dun + "Torch.fbx", new Vector3(-3.1f, 2.6f, -wallZ + 0.3f), 180f, true);
            PlaceAt(parent, Dun + "Torch.fbx", new Vector3(3.1f, 2.6f, -wallZ + 0.3f), 180f, true);
            PlaceOnFloor(parent, Props + "Bench.fbx", new Vector3(0f, 0f, -wallZ + 1.5f), 180f, true);
        }

        private static void BuildCommons(Transform parent)
        {
            // Очаг в северо-западном углу.
            PlaceOnFloor(parent, Dun + "Woodfire.fbx", new Vector3(-6.8f, 0f, 4.8f), 0f, true);
            PlaceAt(parent, Props + "Cauldron.fbx", new Vector3(-6.8f, 0.55f, 4.8f), 0f, true);
            PlaceOnFloor(parent, Props + "Bucket_Wooden_1.fbx", new Vector3(-5.9f, 0f, 5.1f), 25f, true);
            PlaceOnFloor(parent, Props + "Pot_1.fbx", new Vector3(-6.1f, 0f, 4.2f), 0f, true);
            PlaceOnFloor(parent, Dun + "Barrel.fbx", new Vector3(-7.3f, 0f, 3.4f), 0f, true);
            PlaceOnFloor(parent, Props + "Crate_Wooden.fbx", new Vector3(-6.5f, 0f, 2.7f), 15f, true);

            // Общий стол партии.
            PlaceOnFloor(parent, Props + "Table_Large.fbx", new Vector3(-2.8f, 0f, 1.2f), 10f, true);
            PlaceAt(parent, Props + "CandleStick_Triple.fbx", new Vector3(-2.8f, 1.15f, 1.2f), 0f, true);
            PlaceAt(parent, Props + "Mug.fbx", new Vector3(-2.2f, 1.14f, 0.9f), 80f, true);
            PlaceAt(parent, Props + "Book_Stack_1.fbx", new Vector3(-3.4f, 1.14f, 1.5f), -30f, true);
            PlaceOnFloor(parent, Props + "Bench.fbx", new Vector3(-2.8f, 0f, 0.25f), 190f, true);
            PlaceOnFloor(parent, Props + "Stool.fbx", new Vector3(-1.5f, 0f, 1.9f), 0f, true);
            PlaceOnFloor(parent, Dun + "Chair.fbx", new Vector3(-4.1f, 0f, 1.9f), -120f, true);

            // Люстра и паутина.
            PlaceAt(parent, Props + "Chandelier.fbx", new Vector3(0f, 4.15f, 0.4f), 0f, true);
            PlaceAt(parent, Dun + "Cobweb.fbx", new Vector3(-7.5f, 4.3f, 5.5f), 0f, true);
            PlaceAt(parent, Dun + "Cobweb.fbx", new Vector3(7.5f, 4.3f, -5.5f), 180f, true);
        }

        private static void BuildLights(Transform parent)
        {
            var holder = new GameObject("Lights");
            holder.transform.SetParent(parent, false);
            var t = holder.transform;

            MakeLight(t, "Portal", new Vector3(-6.7f, 2.3f, 0f), new Color(0.65f, 0.30f, 1f), 8f, 4.5f);
            MakeLight(t, "Pit Glow", new Vector3(PitCenter.x, -0.8f, PitCenter.y), new Color(0.40f, 1f, 0.60f), 4.5f, 2.2f);
            MakeLight(t, "Hearth", new Vector3(-6.4f, 1.3f, 4.4f), new Color(1f, 0.55f, 0.24f), 7f, 3.8f);
            MakeLight(t, "Door Candle L", new Vector3(-1.4f, 1.6f, 5.2f), new Color(1f, 0.78f, 0.45f), 4f, 2.1f);
            MakeLight(t, "Door Candle R", new Vector3(1.4f, 1.6f, 5.2f), new Color(1f, 0.78f, 0.45f), 4f, 2.1f);
            MakeLight(t, "Shop", new Vector3(6.0f, 2.1f, 3.3f), new Color(1f, 0.70f, 0.36f), 6f, 2.6f);
            MakeLight(t, "Stitching", new Vector3(6.9f, 2.5f, -3.4f), new Color(1f, 0.82f, 0.54f), 6f, 2.4f);
            MakeLight(t, "Torch S L", new Vector3(-3.1f, 2.9f, -5.2f), new Color(1f, 0.60f, 0.30f), 6f, 2.7f);
            MakeLight(t, "Torch S R", new Vector3(3.1f, 2.9f, -5.2f), new Color(1f, 0.60f, 0.30f), 6f, 2.7f);
            MakeLight(t, "Chandelier", new Vector3(0f, 3.6f, 0.4f), new Color(1f, 0.72f, 0.40f), 10f, 1.9f);
        }

        private static void BuildCamera()
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
            camera.transform.position = new Vector3(4.6f, 1.75f, -4.8f);
            camera.transform.LookAt(new Vector3(-3.2f, 1.6f, 2.2f));
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 60f;
            camera.fieldOfView = 65f;
            camera.backgroundColor = new Color(0.0235f, 0.0627f, 0.0941f, 1f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
        }

        private static void WireAscii(Scene scene)
        {
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            var material = AssetDatabase.LoadAssetAtPath<Material>(AsciiMaterialPath);
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(AsciiAtlasPath);
            var feature = rendererData == null
                ? null
                : rendererData.rendererFeatures.OfType<FullScreenPassRendererFeature>()
                    .FirstOrDefault(f => f != null && f.name == FeatureName);
            if (feature == null || material == null || atlas == null)
            {
                Debug.LogError("[DarkFantasy] ASCII feature/material/atlas missing — run 'Dark Fantasy/Install ASCII Feature' first.");
                return;
            }

            var host = scene.GetRootGameObjects().FirstOrDefault(go => go.name == FeatureName)
                       ?? new GameObject(FeatureName);
            var controller = host.GetComponent<AsciiRuntimeController>()
                             ?? host.AddComponent<AsciiRuntimeController>();
            var serialized = new SerializedObject(controller);
            serialized.FindProperty("rendererFeature").objectReferenceValue = feature;
            serialized.FindProperty("materialTemplate").objectReferenceValue = material;
            serialized.FindProperty("glyphAtlas").objectReferenceValue = atlas;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            controller.Apply();
        }

        // -------------------------------------------------------------- helpers

        internal static void Slab(Transform parent, Material material, string name, Vector3 size, Vector3 center)
        {
            var pb = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
            pb.name = name;
            pb.transform.SetParent(parent, false);
            pb.transform.position = center;
            pb.GetComponent<MeshRenderer>().sharedMaterial = material;
            pb.ToMesh();
            pb.Refresh();
            pb.gameObject.AddComponent<BoxCollider>();
        }

        /// <summary>Ставит модель так, чтобы низ габарита лёг на floorPos.y (пивоты у паков врут).</summary>
        internal static GameObject PlaceOnFloor(Transform parent, string path, Vector3 floorPos, float yaw, bool zUp, float scale = 1f)
        {
            return Place(parent, path, floorPos, yaw, zUp, scale, snapToFloor: true);
        }

        /// <summary>Ставит модель центром габарита в точку (настенное, подвесное).</summary>
        internal static GameObject PlaceAt(Transform parent, string path, Vector3 center, float yaw, bool zUp, float scale = 1f)
        {
            return Place(parent, path, center, yaw, zUp, scale, snapToFloor: false);
        }

        private static GameObject Place(Transform parent, string path, Vector3 target, float yaw, bool zUp, float scale, bool snapToFloor)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null)
            {
                Debug.LogWarning($"[DarkFantasy] Hub prop missing: {path}");
                return null;
            }

            var wrapper = new GameObject(asset.name);
            wrapper.transform.SetParent(parent, false);
            wrapper.transform.position = target;
            wrapper.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            instance.transform.SetParent(wrapper.transform, false);
            // Blender-FBX компенсируют fileScale=0.01 масштабом корня (100) — множим, не затираем.
            instance.transform.localScale *= scale;

            // Часть блендеровских FBX лежит Z-вверх, часть уже стоит. Решает не пак, а
            // сам меш: если он заметно глубже, чем выше, — ставим на ноги.
            var bounds = WorldBounds(instance);
            if (zUp && bounds.size.z > bounds.size.y * 1.2f)
            {
                instance.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            }

            var renderers = instance.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return wrapper;
            bounds = WorldBounds(instance);

            var offset = snapToFloor
                ? new Vector3(target.x - bounds.center.x, target.y - bounds.min.y, target.z - bounds.center.z)
                : target - bounds.center;
            instance.transform.position += offset;
            return wrapper;
        }

        private static Bounds WorldBounds(GameObject instance)
        {
            var renderers = instance.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(instance.transform.position, Vector3.zero);
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return bounds;
        }

        internal static void MakeLight(Transform parent, string name, Vector3 position, Color color, float range, float intensity)
        {
            var go = new GameObject($"Light {name}");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
        }

        private static Material WallMaterial() =>
            LoadOrCreateMaterial("M_HubStone", new Color(0.27f, 0.25f, 0.23f));

        internal static Material LoadOrCreateMaterial(string name, Color color)
        {
            EnsureFolder();
            var path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.04f);
            EditorUtility.SetDirty(material);
            return material;
        }

        internal static Material LoadOrCreatePortalMaterial()
        {
            EnsureFolder();
            var path = $"{MaterialFolder}/M_HubPortal.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "M_HubPortal" };
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", new Color(0.28f, 0.10f, 0.45f));
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            material.SetColor("_EmissionColor", new Color(0.5f, 0.2f, 0.9f) * 1.1f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void EnsureFolder()
        {
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
                AssetDatabase.CreateFolder("Assets/Game/Art", "Hub");
        }
    }
}
