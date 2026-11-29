using System.Collections.Generic;
using System.Linq;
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
    /// Подвальный этаж хаба по assets-review/portalfloor-buildplan.md: круглый зал над озером,
    /// коридор к порталу, спуск на причал. Оболочка — ProBuilder, набивка — Assets/AssetReview.
    /// Идемпотентно: корень сносится и пересобирается. Хелперы — из HubSceneBuilder.
    /// </summary>
    public static class PortalFloorBuilder
    {
        private const string ScenePath = "Assets/Game/Scenes/Game/PortalFloor.unity";
        private const string RootName = "PortalFloor";

        private const float HallR = 9.0f;      // внутренний радиус зала
        private const float WallT = 0.4f;
        private const float HallH = 7.0f;      // низ потолка зала
        private const int WallSegments = 48;   // план просит 24-угольник; 48 нужен, чтобы проёмы попали в сетку

        private const string Dun = "Assets/AssetReview/q_modular-dungeon/FBX_.Updated_Modular_Dungeon_-_May_2019/";
        private const string Props = "Assets/AssetReview/q_fantasy-props-megakit/FBX_Exports/";
        private const string Vill = "Assets/AssetReview/q_medieval-village-megakit/FBX_Medieval_Village_MegaKit[Standard]/";
        private const string Cave = "Assets/AssetReview/modular-cave-kit/FBX_Models/";
        private const string Retro = "Assets/AssetReview/retro-fantasy-kit/FBX_Models/";

        [MenuItem("Dark Fantasy/Build PortalFloor Scene", priority = 41)]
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

            var floorRoot = new GameObject(RootName);
            var t = floorRoot.transform;

            BuildHall(t);
            BuildCounterAndHearth(t);
            BuildGates(t);
            BuildCorridorAndChamber(t);
            BuildPlatformStairsQuay(t);
            BuildRockAndLake(t);
            BuildProps(t);
            BuildPlaceholders(t);
            BuildLights(t);
            BuildCamera();

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.085f, 0.10f, 0.13f);
            RenderSettings.fog = false;
            RenderSettings.skybox = null;

            ColdFogLighting.Apply(true);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            PortalSessionSetup.Install();
            Debug.Log($"[DarkFantasy] PortalFloor scene built at {ScenePath}");
        }

        // ------------------------------------------------------------------ hall

        private static void BuildHall(Transform parent)
        {
            var stone = CastleSurfaceMaterials.Load(CastleSurface.Ashlar);

            Disc(parent, CastleSurfaceMaterials.Load(CastleSurface.HallPaving), "Hall Floor", HallR + WallT, 0.5f, new Vector3(0f, -0.25f, 0f));
            Disc(parent, CastleSurfaceMaterials.Load(CastleSurface.Vault), "Hall Ceiling", HallR + WallT, 0.4f, new Vector3(0f, HallH + 0.2f, 0f));

            // Стена — сегменты 48-угольника. Два проёма: устье коридора на 270°, дверь на 90°.
            // Проём задаётся половинным углом хорды на внутреннем радиусе.
            float corridorHalf = Mathf.Asin(2.0f / HallR) * Mathf.Rad2Deg;  // ширина 4 м
            float doorHalf = Mathf.Asin(0.8f / HallR) * Mathf.Rad2Deg;      // ширина 1.6 м
            float r = HallR + WallT * 0.5f;
            float chord = 2f * r * Mathf.Sin(Mathf.PI / WallSegments) + 0.06f;

            for (var i = 0; i < WallSegments; i++)
            {
                float bearing = (i + 0.5f) * 360f / WallSegments;
                float toCorridor = Mathf.Abs(Mathf.DeltaAngle(bearing, 270f));
                float toDoor = Mathf.Abs(Mathf.DeltaAngle(bearing, 90f));

                float bottom = 0f;
                if (toCorridor < corridorHalf) bottom = 4.5f;      // перемычка над устьем
                else if (toDoor < doorHalf + 4f) bottom = 2.6f;    // перемычка над дверью (+4°: сегменты шире проёма)

                var size = new Vector3(chord, HallH - bottom, WallT);
                var center = new Vector3(
                    Mathf.Sin(bearing * Mathf.Deg2Rad) * r,
                    bottom + size.y * 0.5f,
                    Mathf.Cos(bearing * Mathf.Deg2Rad) * r);
                Seg(parent, stone, $"Hall Wall {i:00}", size, center, bearing);
            }
        }

        private static void BuildCounterAndHearth(Transform parent)
        {
            var stone = CastleSurfaceMaterials.Load(CastleSurface.Ashlar);
            var fire = LoadOrCreateFireMaterial();

            // Кольцевая стойка r 2.6..3.0, высота 1.1 — смотреть поверх неё.
            const float counterR = 2.8f;
            const int counterSegments = 32;
            float chord = 2f * counterR * Mathf.Sin(Mathf.PI / counterSegments) + 0.06f;
            for (var i = 0; i < counterSegments; i++)
            {
                float bearing = (i + 0.5f) * 360f / counterSegments;
                var center = new Vector3(
                    Mathf.Sin(bearing * Mathf.Deg2Rad) * counterR,
                    0.55f,
                    Mathf.Cos(bearing * Mathf.Deg2Rad) * counterR);
                Seg(parent, stone, $"Counter {i:00}", new Vector3(chord, 1.1f, 0.4f), center, bearing);
            }

            Disc(parent, fire, "Hearth", 1.0f, 0.15f, new Vector3(0f, 0.075f, 0f));
        }

        private static void BuildGates(Transform parent)
        {
            var stone = CastleSurfaceMaterials.Load(CastleSurface.Ashlar);
            foreach (var sign in new[] { 1f, -1f })
            {
                var tag = sign > 0 ? "N" : "S";
                HubSceneBuilder.PlaceOnFloor(parent, Cave + "gate-metal-bars.fbx",
                    new Vector3(0f, 0f, 6.0f * sign), 90f, false);
                HubSceneBuilder.Slab(parent, stone, $"Gate {tag} stub inner",
                    new Vector3(0.4f, 4.4f, 0.8f), new Vector3(0f, 2.2f, 3.4f * sign));
                HubSceneBuilder.Slab(parent, stone, $"Gate {tag} stub outer",
                    new Vector3(0.4f, 4.4f, 0.8f), new Vector3(0f, 2.2f, 8.6f * sign));
                HubSceneBuilder.Slab(parent, stone, $"Gate {tag} lintel",
                    new Vector3(0.4f, 2.6f, 6.0f), new Vector3(0f, 5.7f, 6.0f * sign));
            }
        }

        private static void BuildCorridorAndChamber(Transform parent)
        {
            var stone = CastleSurfaceMaterials.Load(CastleSurface.Ashlar);
            var floor = CastleSurfaceMaterials.Load(CastleSurface.Flagstone);
            var vault = CastleSurfaceMaterials.Load(CastleSurface.Vault);
            var hallPaving = CastleSurfaceMaterials.Load(CastleSurface.HallPaving);

            HubSceneBuilder.Slab(parent, floor, "Corridor Floor", new Vector3(12f, 0.5f, 4.4f), new Vector3(-15f, -0.25f, 0f));
            HubSceneBuilder.Slab(parent, stone, "Corridor Wall N", new Vector3(12f, 4.5f, 0.4f), new Vector3(-15f, 2.25f, 2.2f));
            HubSceneBuilder.Slab(parent, stone, "Corridor Wall S", new Vector3(12f, 4.5f, 0.4f), new Vector3(-15f, 2.25f, -2.2f));
            HubSceneBuilder.Slab(parent, vault, "Corridor Ceiling", new Vector3(12f, 0.4f, 4.8f), new Vector3(-15f, 4.7f, 0f));

            HubSceneBuilder.Slab(parent, hallPaving, "Chamber Floor", new Vector3(8.8f, 0.5f, 8.8f), new Vector3(-25f, -0.25f, 0f));
            HubSceneBuilder.Slab(parent, stone, "Chamber Wall W", new Vector3(0.4f, 4.5f, 8.8f), new Vector3(-29.2f, 2.25f, 0f));
            HubSceneBuilder.Slab(parent, stone, "Chamber Wall N", new Vector3(8.4f, 4.5f, 0.4f), new Vector3(-25.2f, 2.25f, 4.2f));
            HubSceneBuilder.Slab(parent, stone, "Chamber Wall S", new Vector3(8.4f, 4.5f, 0.4f), new Vector3(-25.2f, 2.25f, -4.2f));
            HubSceneBuilder.Slab(parent, stone, "Chamber Wall E-N", new Vector3(0.4f, 4.5f, 2.2f), new Vector3(-20.8f, 2.25f, 3.1f));
            HubSceneBuilder.Slab(parent, stone, "Chamber Wall E-S", new Vector3(0.4f, 4.5f, 2.2f), new Vector3(-20.8f, 2.25f, -3.1f));
            HubSceneBuilder.Slab(parent, vault, "Chamber Ceiling", new Vector3(8.8f, 0.4f, 8.8f), new Vector3(-25f, 4.7f, 0f));
            HubSceneBuilder.Slab(parent, hallPaving, "Portal Dais", new Vector3(4f, 0.4f, 4f), new Vector3(-26f, 0.2f, 0f));
        }

        private static void BuildPlatformStairsQuay(Transform parent)
        {
            var floor = CastleSurfaceMaterials.Load(CastleSurface.Flagstone);
            var stone = CastleSurfaceMaterials.Load(CastleSurface.Ashlar);
            var wood = CastleSurfaceMaterials.Load(CastleSurface.Timber);

            HubSceneBuilder.Slab(parent, floor, "Platform", new Vector3(7.0f, 0.5f, 8.0f), new Vector3(12.9f, -0.25f, 0f));
            HubSceneBuilder.Slab(parent, stone, "Platform Parapet", new Vector3(0.4f, 1.0f, 8.0f), new Vector3(16.2f, 0.5f, 0f));

            // Спуск на юг: верх у Z=−4 (кромка площадки), низ на причале. Yaw 0 — модель растёт вдоль +Z.
            HubSceneBuilder.PlaceOnFloor(parent, Cave + "stairs-wide.fbx", new Vector3(12f, -8.55f, -8f), 0f, false);

            HubSceneBuilder.Slab(parent, wood, "Quay", new Vector3(18f, 0.5f, 12f), new Vector3(13f, -8.8f, -18f));

            // Ограждение причала: модули 1 м по трём кромкам к воде.
            for (var i = 0; i < 18; i++)
                HubSceneBuilder.PlaceOnFloor(parent, Retro + "wood-floor-railing.fbx",
                    new Vector3(4.5f + i, -8.55f, -23.7f), 0f, false);
            for (var i = 0; i < 12; i++)
            {
                HubSceneBuilder.PlaceOnFloor(parent, Retro + "wood-floor-railing.fbx",
                    new Vector3(21.7f, -8.55f, -12.5f - i), 90f, false);
                HubSceneBuilder.PlaceOnFloor(parent, Retro + "wood-floor-railing.fbx",
                    new Vector3(4.3f, -8.55f, -12.5f - i), -90f, false);
            }
        }

        private static void BuildRockAndLake(Transform parent)
        {
            var rock = CastleSurfaceMaterials.Load(CastleSurface.Bedrock);

            var cyl = ShapeGenerator.GenerateCylinder(PivotLocation.Center, 24, 10f, 14f, 0);
            cyl.name = "Rock Hall";
            cyl.transform.SetParent(parent, false);
            cyl.transform.position = new Vector3(0f, -7f, 0f);
            cyl.GetComponent<MeshRenderer>().sharedMaterial = rock;
            cyl.ToMesh();
            cyl.Refresh();

            HubSceneBuilder.Slab(parent, rock, "Rock Corridor", new Vector3(20.4f, 14f, 9f), new Vector3(-19f, -7f, 0f));
            HubSceneBuilder.Slab(parent, rock, "Rock Platform", new Vector3(9f, 14f, 13f), new Vector3(12f, -7f, -7.5f));
            HubSceneBuilder.Slab(parent, rock, "Rock Quay", new Vector3(18f, 5.45f, 12f), new Vector3(13f, -11.275f, -18f));

            var water = CastleSurfaceMaterials.Load(CastleSurface.Lake);
            var lake = ShapeGenerator.GeneratePlane(PivotLocation.Center, 400f, 400f, 1, 1, Axis.Up);
            lake.name = "Lake";
            lake.transform.SetParent(parent, false);
            lake.transform.position = new Vector3(0f, -9f, 0f);
            ShapeLake(lake);
            lake.GetComponent<MeshRenderer>().sharedMaterial = water;
        }

        internal static void ShapeLake(ProBuilderMesh lake)
        {
            const float lakeHalfSize = 200f;
            Rect opening = CastleTutorialBuilder.HubLakeClearance;
            var vertices = new List<Vector3>(16);
            var faces = new List<Face>(4);

            AddWaterQuad(-lakeHalfSize, -lakeHalfSize, opening.xMin, lakeHalfSize);
            AddWaterQuad(opening.xMax, -lakeHalfSize, lakeHalfSize, lakeHalfSize);
            AddWaterQuad(opening.xMin, -lakeHalfSize, opening.xMax, opening.yMin);
            AddWaterQuad(opening.xMin, opening.yMax, opening.xMax, lakeHalfSize);

            lake.RebuildWithPositionsAndFaces(vertices, faces);
            lake.ToMesh();
            lake.Refresh();

            void AddWaterQuad(float xMin, float zMin, float xMax, float zMax)
            {
                int i = vertices.Count;
                vertices.Add(new Vector3(xMin, 0f, zMin));
                vertices.Add(new Vector3(xMin, 0f, zMax));
                vertices.Add(new Vector3(xMax, 0f, zMax));
                vertices.Add(new Vector3(xMax, 0f, zMin));
                faces.Add(new Face(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }));
            }
        }

        // ------------------------------------------------------------------ fill

        private static void BuildProps(Transform parent)
        {
            // Портальная камера.
            HubSceneBuilder.PlaceOnFloor(parent, Dun + "Arch.fbx", new Vector3(-26f, 0.4f, 0f), 90f, true);
            HubSceneBuilder.Slab(parent, HubSceneBuilder.LoadOrCreatePortalMaterial(), "Portal Glow",
                new Vector3(0.2f, 3.0f, 2.4f), new Vector3(-26.6f, 2.0f, 0f));

            // Дверь на площадку.
            HubSceneBuilder.PlaceOnFloor(parent, Vill + "DoorFrame_Round_WoodDark.fbx", new Vector3(9.2f, 0f, 0f), -90f, true);
            HubSceneBuilder.PlaceOnFloor(parent, Vill + "Door_8_Round.fbx", new Vector3(9.3f, 0f, 0f), -90f, true);

            // Коридор: свечные стойки под стеной надписей.
            HubSceneBuilder.PlaceOnFloor(parent, Props + "CandleStick_Stand.fbx", new Vector3(-18f, 0f, 1.4f), 0f, true);
            HubSceneBuilder.PlaceOnFloor(parent, Props + "CandleStick_Stand.fbx", new Vector3(-14f, 0f, 1.4f), 0f, true);

            // Котёл у очага.
            HubSceneBuilder.PlaceOnFloor(parent, Props + "Cauldron.fbx", new Vector3(1.6f, 0f, 0.8f), 0f, true);

            // Восточная дуга — жилая и тёплая. Западная остаётся пустой, это по плану.
            PlaceOnArc(parent, Props + "Bookcase_2.fbx", 55f, 8.1f, true);
            PlaceOnArc(parent, Props + "Barrel.fbx", 70f, 7.7f, true);
            PlaceOnArc(parent, Props + "Barrel.fbx", 76f, 7.2f, true);
            PlaceOnArc(parent, Props + "Crate_Wooden.fbx", 108f, 7.8f, true);
            PlaceOnArc(parent, Props + "Chest_Wood.fbx", 122f, 7.4f, true);
            PlaceOnArc(parent, Props + "Chair_1.fbx", 66f, 6.2f, true);
            var bench = HubSceneBuilder.PlaceOnFloor(parent, Props + "Bench.fbx", new Vector3(5.6f, 0f, -0.9f), 90f, true);
            if (bench != null) bench.name = "Bench East";

            // Факелы по восточной дуге, вплотную к стене.
            foreach (var bearing in new[] { 45f, 75f, 105f, 135f })
            {
                var pos = Radial(bearing, HallR - 0.25f);
                HubSceneBuilder.PlaceAt(parent, Props + "Torch_Metal.fbx",
                    new Vector3(pos.x, 2.6f, pos.z), bearing + 180f, true);
            }
        }

        private static void BuildPlaceholders(Transform parent)
        {
            // Кит: на этой дистанции — только масса и силуэт.
            var rock = CastleSurfaceMaterials.Load(CastleSurface.Bedrock);
            HubSceneBuilder.Slab(parent, rock, "Whale", new Vector3(18f, 4f, 4f), new Vector3(60f, -8.5f, -40f));

            Empty(parent, "FishSplash_01", new Vector3(7f, -9f, -31f), 0f);
            Empty(parent, "FishSplash_02", new Vector3(12f, -9f, -33f), 0f);
            Empty(parent, "FishSplash_03", new Vector3(17f, -9f, -30f), 0f);
            Empty(parent, "FishSplash_04", new Vector3(21f, -9f, -32f), 0f);

            Empty(parent, "NPC_Anchor", new Vector3(0f, 0f, -1.9f), 180f);

            Empty(parent, "Pictogram_Arrow_Gate_N", new Vector3(0f, 2.0f, 6.0f), 0f);
            Empty(parent, "Pictogram_Arrow_Gate_S", new Vector3(0f, 2.0f, -6.0f), 180f);
            Empty(parent, "Pictogram_Arrow_Wall_N", Radial(15f, HallR - 0.1f) + Vector3.up * 2f, 15f + 180f);
            Empty(parent, "Pictogram_Arrow_Wall_S", Radial(165f, HallR - 0.1f) + Vector3.up * 2f, 165f + 180f);
            for (var i = 0; i < 4; i++)
                Empty(parent, $"Pictogram_Arrow_Corridor_{i + 1}",
                    new Vector3(-19f + i * 2f, 1.8f, 1.95f), 180f);
            Empty(parent, "Pictogram_Door", new Vector3(9.2f, 2.0f, 0f), -90f);
        }

        private static void BuildLights(Transform parent)
        {
            var holder = new GameObject("Lights");
            holder.transform.SetParent(parent, false);
            var t = holder.transform;

            var candle = new Color(0.851f, 0.541f, 0.235f);   // #D98A3C
            HubSceneBuilder.MakeLight(t, "Hearth", new Vector3(0f, 1.2f, 0f), candle, 18f, 6f);
            HubSceneBuilder.MakeLight(t, "Sign wall A", new Vector3(-18f, 2.2f, 1.4f), candle, 7f, 3f);
            HubSceneBuilder.MakeLight(t, "Sign wall B", new Vector3(-14f, 2.2f, 1.4f), candle, 7f, 3f);
            HubSceneBuilder.MakeLight(t, "Portal", new Vector3(-26.4f, 2.0f, 0f), new Color(0.659f, 0.435f, 0.910f), 9f, 4f);
            HubSceneBuilder.MakeLight(t, "Quay", new Vector3(13f, -7.0f, -14f), candle, 6f, 1.2f);

            // Луна: единственный направленный свет, холодный, с тенями.
            var moon = new GameObject("Moon");
            moon.transform.SetParent(t, false);
            moon.transform.rotation = Quaternion.Euler(55f, 200f, 0f);
            var light = moon.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(0.604f, 0.651f, 0.682f); // #9AA6AE
            light.intensity = 0.35f;
            light.shadows = LightShadows.Soft;
        }

        private static void BuildCamera()
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
            // Проверочный ракурс из плана: от двери через очаг на портал.
            camera.transform.position = new Vector3(8.0f, 1.7f, 0f);
            camera.transform.rotation = Quaternion.LookRotation(Vector3.left, Vector3.up);
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 200f;
            camera.fieldOfView = 70f;
            camera.backgroundColor = new Color(0.0235f, 0.0627f, 0.0941f, 1f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        }



        // --------------------------------------------------------------- helpers

        /// <summary>Диск как невысокий цилиндр (24-угольник читается кругом в 64 колонках).</summary>
        private static void Disc(Transform parent, Material material, string name, float radius, float height, Vector3 center)
        {
            var pb = ShapeGenerator.GenerateCylinder(PivotLocation.Center, 24, radius, height, 0);
            pb.name = name;
            pb.transform.SetParent(parent, false);
            pb.transform.position = center;
            pb.GetComponent<MeshRenderer>().sharedMaterial = material;
            pb.ToMesh();
            pb.Refresh();
            var collider = pb.gameObject.AddComponent<MeshCollider>();
            collider.convex = false;
        }

        /// <summary>Сегмент кольца: куб, повёрнутый касательно к окружности на данном пеленге.</summary>
        private static void Seg(Transform parent, Material material, string name, Vector3 size, Vector3 center, float bearing)
        {
            var pb = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
            pb.name = name;
            pb.transform.SetParent(parent, false);
            pb.transform.position = center;
            pb.transform.rotation = Quaternion.Euler(0f, bearing, 0f);
            pb.GetComponent<MeshRenderer>().sharedMaterial = material;
            pb.ToMesh();
            pb.Refresh();
            pb.gameObject.AddComponent<BoxCollider>();
        }

        private static Vector3 Radial(float bearingDegrees, float radius) => new(
            Mathf.Sin(bearingDegrees * Mathf.Deg2Rad) * radius,
            0f,
            Mathf.Cos(bearingDegrees * Mathf.Deg2Rad) * radius);

        private static void PlaceOnArc(Transform parent, string path, float bearing, float radius, bool zUp)
        {
            // Спиной к стене, лицом к очагу.
            HubSceneBuilder.PlaceOnFloor(parent, path, Radial(bearing, radius), bearing + 180f, zUp);
        }

        private static void Empty(Transform parent, string name, Vector3 position, float yaw)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        private static Material LoadOrCreateFireMaterial()
        {
            var material = HubSceneBuilder.LoadOrCreateMaterial("M_HubFire", new Color(0.35f, 0.18f, 0.06f));
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            material.SetColor("_EmissionColor", new Color(0.851f, 0.541f, 0.235f) * 2.0f);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
