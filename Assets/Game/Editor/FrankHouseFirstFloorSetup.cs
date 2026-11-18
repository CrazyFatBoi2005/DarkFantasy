using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Items;
using DarkFantasy.Net;
using DarkFantasy.Noise;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;

namespace DarkFantasy.EditorTools
{
    public static partial class FrankHouseFirstFloorSetup
    {
        public const string ScenePath = "Assets/Game/Scenes/Tests/FrankHouseFirstFloor.unity";
        const string MaterialPath = "Assets/Game/Materials/UniversalProcedureAnimationTest/";
        const string Evidence = "docs/testing/frank-house-first-floor/";
        const string BasementStairSide = "Basement wall below east stair guard";
        const string BasementLandingFace = "Basement wall below turning landing";
        const float WallHeight = 2.72f, Thickness = .17f, BaseZ = -4.88f, YardZ = 4.88f;
        const float Hall = 4f, Left = -9f, Right = 9f, Living = -3.4f, Kitchen = 2.46f, Service = 5.2f;
        const float KitchenBottom = -3.19f, KitchenTop = 2.82f;
        const float BasementPassageWest = 3.83f;
        const float BasementTurnX = 7.10f, BasementStartZ = -2.41f, BasementTurnZ = -3.65f, WorkshopX = 5.82f;
        const float StairRise = .17f;
        const float LetterWest = -5.75f, WindowZ = -3.93f, WindowSill = .85f, WindowLintel = 2.20f;
        const float WindowHalfWidth = 1.55f/(2*PlanScale), OfficeReturnStart = 7.30f;
        const string OfficeExteriorName = "Office exterior with open window";
        const string WindowPaneName = "Glazed window pane";
        const string OfficeReturnName = "Office | window return";
        const string OfficeHallWall = "Office and nursery from hall";
        const float SheepLength = 1.18f, SheepGripReferenceLength = 1.03f;
        const float PlanScale = 1.04f;
        const float DoorWidth = 1.60f, DoorHeight = 2.30f;
        const float EntryDoorX = (3.15f+4.68f)*.5f;
        const float PorchHalfWidth = 5.6f/(2*PlanScale), PorchDepth = 2.5f/PlanScale;
        const string PorchName = "Entry porch";
        const float Upper = 16 * StairRise, Lower = -15 * StairRise;
        const string DoorDirectory = "Assets/Game/Art/FranksFarmArchitecture";
        const string DoorPath = DoorDirectory + "/FrankHouseGreyboxDoor.prefab";
        const string ExteriorArt = DoorDirectory + "/HouseExterior/";

        [MenuItem("Dark Fantasy/Review/Open Frank House Greybox")]
        public static void Open()
        {
            if (!EditorApplication.isPlaying && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        public static void BuildAndCapture()
        {
            if (EditorApplication.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Save the active scene and stop Play Mode first.");

            if (AssetDatabase.LoadAssetAtPath<GameObject>(FrankHousePrefabIntegration.PrefabPath))
                throw new InvalidOperationException("The saved house is now a shared prefab; open and edit it instead of regenerating the scene.");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Frank's house | three-floor greybox").transform;
            root.localScale = new Vector3(PlanScale, 1, PlanScale);
            var floor = Material("StageFloor");
            var wall = Material("StageGrid");
            var stairs = Material("StageAxisZ");
            var down = Material("StageAxisX");
            var plaster = ExteriorMaterial("HousePlaster64","Aged_lime_plaster",new Color(.62f,.60f,.55f));
            var slate = ExteriorMaterial("HouseSlate64","Slate_tiles");
            EnsureDoorPrefab();
            var shell = Group(root, "Shell");
            var partitions = Group(root, "Rooms");
            var circulation = Group(root, "Stairs and landings");

            Slab(shell, "Living room and main floor", Left, Service, BaseZ, YardZ, 0, floor);
            Slab(shell, "East rooms", Service, Right, BasementStartZ, YardZ, 0, floor);
            Slab(shell, "Front approach", 2.5f, EntryDoorX+PorchHalfWidth, BaseZ-3, BaseZ-PorchDepth, 0, floor);
            Slab(shell, "Yard approach", 2.5f, 5.4f, YardZ, YardZ + 3, 0, floor);

            // Coordinates follow the author's plan from left to right or from entrance to yard.
            WindowWalls(shell,wall,false);
            Wall(partitions, "Living room and kitchen divider", true, Living, KitchenBottom, YardZ, wall, (-2.80f,-1.78f,0,2.15f), (3.13f,4.37f,0,2.15f));
            Wall(partitions, "Kitchen south", false, KitchenBottom, Living, Kitchen, wall);
            Wall(partitions, "Kitchen north", false, KitchenTop, Living, Kitchen, wall);
            Wall(partitions, "Kitchen east", true, Kitchen, BaseZ, KitchenTop, wall);
            Wall(partitions, "East rooms and basement entrance", true, Service, BaseZ, YardZ, wall, (-1.85f,-.48f,0,2.15f), (1.32f,2.52f,0,2.15f));
            Wall(partitions, "Unnamed east room", false, .52f, Service, Right, wall);

            Flight(circulation, "Upstairs", new Vector3(MainStairStart, 0, MainStairCenterZ), Vector3.right, MainStairRun, 1.56f, 16, StairRise, stairs);
            Flight(circulation, "Basement south flight", new Vector3(8.04f,0,BasementStartZ), Vector3.back, 1.24f, 1.83f, 6, -StairRise, down);
            Slab(circulation, "Basement turning landing", BasementTurnX, Right, BaseZ, BasementTurnZ, -6 * StairRise, down);
            Flight(circulation, "Basement west flight", new Vector3(BasementTurnX,-6*StairRise,-4.26f), Vector3.left, 1.90f, 1.18f, 9, -StairRise, down);
            Block(circulation, "Basement retaining wall north",
                new Vector3((Service+WorkshopX)*.5f,-1.32f,BasementStartZ),
                new Vector3(WorkshopX-Service,2.64f,Thickness),wall);
            // The workshop owns this face below the slab. Only close the seam above its wall.
            Block(circulation, "Basement retaining wall lintel",
                new Vector3((WorkshopX+BasementTurnX)*.5f,-.11f,BasementStartZ),
                new Vector3(BasementTurnX-WorkshopX,.22f,Thickness),wall);
            const float guardBottom = -.555f;
            const float sideRun = BasementStartZ-BasementTurnZ, sideMiddle = (BasementStartZ+BasementTurnZ)*.5f;
            BuildStairCornerWalls(circulation);
            var belowStairs = Group(circulation, "Basement stair enclosure");
            Block(belowStairs, BasementStairSide,
                new Vector3(BasementTurnX,(Lower+guardBottom)*.5f,sideMiddle),
                new Vector3(.09f,guardBottom-Lower,sideRun),wall);
            const float landingBase = -6*StairRise-.22f;
            Block(belowStairs, BasementLandingFace,
                new Vector3(BasementTurnX+.045f,(Lower+landingBase)*.5f,(BasementTurnZ+BaseZ)*.5f),
                new Vector3(.09f,landingBase-Lower,BasementTurnZ-BaseZ),wall);

            var upper = Group(root, "Second floor");
            upper.localPosition = Vector3.up * Upper;
            UpperFloor(upper, floor, wall, stairs);
            var roof = BuildRoof(root,slate,plaster,floor);
            BuildPorch(root,slate);
            ApplyExteriorFinish(root,shell,upper,plaster,wall);
            var lower = Group(root, "Basement");
            lower.localPosition = Vector3.up * Lower;
            Basement(lower, floor, wall);
            var noise = new GameObject("Frank house | shared noise").AddComponent<NoiseChannel>();
            var sleeper = Group(upper, "Frank's sleep").gameObject.AddComponent<FrankSleepDisturbance>();
            sleeper.transform.localPosition = new Vector3(-6.3f,1.4f,2.3f);
            var lamp = Group(sleeper.transform,"Bedroom wake light").gameObject.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.range = 6;
            lamp.intensity = 4;
            lamp.color = new Color(1f,.66f,.35f);
            lamp.enabled = false;
            sleeper.Configure(noise,lamp);
            Outside(root, floor, noise);
            AddBasementFlightWall(circulation);
            FinishReferenceExterior(root);
            FinishReferenceInterior(root);
            BuildStairCornerHearth(root);

            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Player.prefab");
            if (!player || !player.GetComponent<NetPlayer>() || !player.GetComponent<ItemHands>()
                || !player.GetComponent<ConveyorPlayerInteraction>() ||
                !player.TryGetComponent<ConveyorAimHighlight>(out var highlight) ||
                !new SerializedObject(highlight).FindProperty("outlineMaterial").objectReferenceValue)
                throw new InvalidOperationException("The shared player prefab is missing gameplay or its interaction outline.");
            var session = new GameObject("Frank house | local playtest");
            session.transform.position = PlanPoint(new Vector3(Hall,.045f,BaseZ-1.8f));
            var manager = session.AddComponent<NetworkManager>();
            manager.NetworkConfig ??= new NetworkConfig();
            var transport = session.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", 17944, "127.0.0.1");
            manager.NetworkConfig.NetworkTransport = transport;
            manager.NetworkConfig.PlayerPrefab = player;
            manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Clear();
            session.AddComponent<FrankHousePlaytest>().ConfigureNavigation(root);

            var key = new GameObject("Review light").AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(52,-37,0);
            key.intensity = 1.5f;
            key.shadows = LightShadows.Soft;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.38f,.39f,.42f);
            InstallHouseLighting(root,key);
            AddHouseWindowLight(root);
            AssertLayout();
            AssertPorch(root.Find(PorchName));
            AssertRoof(roof);
            AssertStairCorner();
            Debug.Log("[Frank house] PASS: full roof and ceiling, shell openings, window landing, office sightline, basement stair side and reveal, and linked doors.");
            foreach (var fire in root.Find(MountedLightingName).GetComponentsInChildren<DarkFantasy.Rendering.Fire>())
                fire.SuspendGeneratedVisual();
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new InvalidOperationException("Could not save house blockout.");
            var networkProblem = CastleTutorialBuilder.FinalizeNetworkIds(scene);
            if (networkProblem != null) throw new InvalidOperationException(networkProblem);
            foreach (var networkObject in UnityEngine.Object.FindObjectsByType<NetworkObject>())
                if (PrefabUtility.IsPartOfPrefabInstance(networkObject))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(networkObject);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save network identities.");
            ApplyFurnishedInterior();
            AssetDatabase.SaveAssets();

            var outside = root.Find("Outer route");
            var camera = new GameObject("Capture only", typeof(Camera)).GetComponent<Camera>();
            camera.fieldOfView = 62;
            camera.nearClipPlane = .03f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(44,45,53,255);
            CaptureExterior(root,roof,camera,plaster,wall);
            roof.gameObject.SetActive(false);
            upper.gameObject.SetActive(false);
            outside.gameObject.SetActive(false);
            Capture(camera, "overview", new Vector3(0,24,0), Quaternion.Euler(90,0,0), true);
            Capture(camera, "hall", new Vector3(Hall,1.665f,BaseZ-1.8f), Quaternion.identity, false);
            Capture(camera, "stairs", new Vector3(-2.75f,1.7f,-4.0f),
                Quaternion.LookRotation(new Vector3(5f,1.3f,0)), false);
            Capture(camera, "basement", new Vector3(6.61f,1.7f,-1.05f),
                Quaternion.LookRotation(new Vector3(1.10f,-.82f,-2.2f)), false);
            shell.gameObject.SetActive(false);
            partitions.gameObject.SetActive(false);
            circulation.Find("Upstairs").gameObject.SetActive(false);
            Capture(camera, "basement-seam", new Vector3(8.34f,-.63f,-3.72f),
                Quaternion.LookRotation(new Vector3(.50f,.10f,-1)), false);
            Capture(camera, "basement-overview", new Vector3(3.57f,.28f,-1.51f), Quaternion.Euler(90,0,0), true, 3.95f);
            circulation.Find("Upstairs").gameObject.SetActive(true);
            partitions.gameObject.SetActive(true);
            shell.gameObject.SetActive(true);
            upper.gameObject.SetActive(true);
            outside.gameObject.SetActive(true);
            Capture(camera, "upper-overview", new Vector3(2.85f,24,0), Quaternion.Euler(90,0,0), true, 7.02f);
            Capture(camera, "window-approach", new Vector3(14.2f,2.05f,-6.2f),
                Quaternion.LookRotation(new Vector3(-5.0f,1.25f,2.3f)), false);
            Capture(camera, "letter-room", new Vector3(1.4f,Upper+1.62f,-2.65f),
                Quaternion.LookRotation(new Vector3(-7.5f,-.33f,1.75f)), false);
            CaptureOfficeSightline(upper, camera);
            var stairSide = circulation.Find("Basement stair enclosure").gameObject;
            var stairEye = new Vector3(6.23f,Lower+1.45f,-3.60f);
            var stairLook = Quaternion.LookRotation(new Vector3(1,-.25f,.52f));
            stairSide.SetActive(false);
            Capture(camera,"basement-stair-side-before",stairEye,stairLook,false);
            stairSide.SetActive(true);
            Capture(camera,"basement-stair-side-after",stairEye,stairLook,false);
            roof.gameObject.SetActive(true);
            UnityEngine.Object.DestroyImmediate(camera.gameObject);
        }

        static Material ExteriorMaterial(string tile, string template, Color? tint = null, TextureWrapMode wrap = TextureWrapMode.Repeat, bool mipmaps = true)
        {
            var texturePath = ExteriorArt + tile + ".png";
            var importer = AssetImporter.GetAtPath(texturePath) as TextureImporter;
            if (!importer) throw new InvalidOperationException("Missing house texture " + texturePath);
            if (importer.filterMode != FilterMode.Point || importer.wrapMode != wrap || importer.mipmapEnabled != mipmaps ||
                importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.filterMode = FilterMode.Point;
                importer.wrapMode = wrap;
                importer.mipmapEnabled = mipmaps;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (!texture || texture.width != 64 || texture.height != 64)
                throw new InvalidOperationException("House material must use a 64 × 64 tile: " + texturePath);
            var path = ExteriorArt + tile + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            var original = AssetDatabase.LoadAssetAtPath<Material>(DoorDirectory + "/" + template + ".mat");
            if (!original) throw new InvalidOperationException("Missing farm material " + template);
            material = new Material(original) { name = tile };
            material.SetTexture("_BaseMap",texture);
            material.SetTexture("_MainTex",texture);
            if (tint.HasValue) material.SetColor("_BaseColor",tint.Value);
            MakeHouseSurfaceMatte(material);
            AssetDatabase.CreateAsset(material,path);
            return material;
        }

        static Transform BuildRoof(Transform parent, Material slate, Material plaster, Material ceiling)
        {
            var roof = Group(parent,"House | full roof");
            const float spring = Upper+WallHeight, rise = 3.45f, overhang = .42f;
            const float run = YardZ+overhang;
            const float drop = rise*overhang/YardZ;
            float angle = Mathf.Atan2(rise,YardZ)*Mathf.Rad2Deg;
            float length = Mathf.Sqrt(run*run+(rise+drop)*(rise+drop));
            foreach (float side in new[] { -1f, 1f })
            {
                var slope = Block(roof,side < 0f ? "Front | slate slope" : "Rear | slate slope",
                    new Vector3(0,spring+(rise-drop)*.5f,side*run*.5f),
                    new Vector3(Right-Left+2*overhang,.20f,length),slate);
                slope.transform.localRotation = Quaternion.Euler(side*angle,0,0);
                MapArchitectureUv(slope,null);
            }
            var ridge = Block(roof,"Slate ridge",new Vector3(0,spring+rise+.05f,0),
                new Vector3(Right-Left+2*overhang,.19f,.24f),slate);
            MapArchitectureUv(ridge,null);

            foreach (float x in new[] { Left,Right })
            {
                // The solid triangular prism meets the slopes; its bottom shares the exterior wall.
                float a = x-Thickness*.5f, b = x+Thickness*.5f, baseY = spring, peak = spring+rise;
                var v = new[] {
                    new Vector3(a,baseY,BaseZ),new Vector3(a,baseY,YardZ),new Vector3(a,peak,0),
                    new Vector3(b,baseY,BaseZ),new Vector3(b,baseY,YardZ),new Vector3(b,peak,0)
                };
                var gable = ProBuilderMesh.Create(v,new[] {
                    new Face(new[] {0,1,2}), new Face(new[] {3,5,4}),
                    new Face(new[] {0,3,4,0,4,1}), new Face(new[] {0,2,5,0,5,3}),
                    new Face(new[] {1,4,5,1,5,2})
                });
                gable.name = x < 0f ? "West plaster gable" : "East plaster gable";
                gable.transform.SetParent(roof,false);
                gable.GetComponent<MeshRenderer>().sharedMaterial = plaster;
                MapArchitectureUv(gable,parent);
                if (!gable.TryGetComponent<MeshCollider>(out var collider))
                    collider = gable.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = gable.GetComponent<MeshFilter>().sharedMesh;
            }
            Block(roof,"Full upstairs ceiling",new Vector3(0,spring-.03f,0),
                new Vector3(Right-Left,.12f,YardZ-BaseZ),ceiling);
            return roof;
        }

        static void ApplyExteriorFinish(Transform origin, Transform shell, Transform upper, Material finish, Material clay)
        {
            foreach (var group in new[] { shell.Find("Entry wall"),shell.Find("Yard wall"),
                shell.Find("Living room outside wall"),shell.Find("Service outside wall"),
                upper.Find("Upper north exterior"),upper.Find("Upper south exterior"),
                upper.Find("Upper west exterior"),upper.Find(OfficeExteriorName) })
            foreach (var mesh in group.GetComponentsInChildren<ProBuilderMesh>())
            {
                if (mesh.GetComponent<MeshRenderer>().sharedMaterial != clay) continue;
                MapArchitectureUv(mesh,origin);
                mesh.GetComponent<MeshRenderer>().sharedMaterial = finish;
            }
        }

        static void MapArchitectureUv(ProBuilderMesh builder, Transform origin)
        {
            builder.ToMesh();
            builder.Refresh();
            var mesh = builder.GetComponent<MeshFilter>().sharedMesh;
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var uv = new Vector2[vertices.Length];
            for (int i=0;i<vertices.Length;++i)
            {
                var v = origin ? origin.InverseTransformPoint(builder.transform.TransformPoint(vertices[i])) : vertices[i];
                var n = normals[i];
                uv[i] = Mathf.Abs(n.y)>.65f ? new Vector2(v.x,v.z) :
                    (Mathf.Abs(n.x)>.65f ? new Vector2(v.z,v.y) : new Vector2(v.x,v.y));
            }
            foreach (var face in builder.faces) face.manualUV = true;
            builder.textures = uv;
            mesh.uv = uv;
        }

        static void CaptureExterior(Transform root, Transform roof, Camera camera,
            Material plaster, Material clay)
        {
            var exterior = Array.FindAll(root.GetComponentsInChildren<MeshRenderer>(),
                r => r.sharedMaterial == plaster && !r.transform.IsChildOf(roof));
            var positions = new[] { new Vector3(12.8f,7.0f,-14.7f), new Vector3(-12.8f,8.0f,14.7f) };
            foreach (bool before in new[] { true,false })
            {
                roof.gameObject.SetActive(!before);
                foreach (var surface in exterior) surface.sharedMaterial = before ? clay : plaster;
                for (int i=0;i<positions.Length;++i)
                {
                    var look = Quaternion.LookRotation(new Vector3(0,3.65f,0)-positions[i]);
                    Capture(camera,$"house-exterior-{(i==0 ? "entry" : "yard")}-{(before ? "before" : "after")}",
                        positions[i],look,false);
                }
            }
        }

        static void AssertRoof(Transform roof)
        {
            Physics.SyncTransforms();
            foreach (float x in new[] { Left+.25f,0,Right-.25f })
            foreach (float z in new[] { BaseZ+.20f,-2f,0,2f,YardZ-.20f })
            {
                if (!Physics.Raycast(PlanPoint(new Vector3(x,12,z)),Vector3.down,out var hit,7f) ||
                    !hit.transform.IsChildOf(roof) || hit.collider.name == "Full upstairs ceiling")
                    throw new InvalidOperationException($"Missing roof above {x}, {z}.");
            }
            foreach (float x in new[] { -7f,0,7.5f })
            {
                if (!Physics.Raycast(PlanPoint(new Vector3(x,Upper+1.7f,-4.05f)),Vector3.up,out var ceiling,1.1f) ||
                    ceiling.collider.name != "Full upstairs ceiling")
                    throw new InvalidOperationException($"Open upstairs ceiling above {x}.");
            }
        }

        static void CaptureOfficeSightline(Transform upper, Camera camera)
        {
            var screen = upper.Find(OfficeReturnName).gameObject;
            var door = upper.Find(OfficeHallWall).GetComponentInChildren<DoorInteract>().transform;
            var closed = door.localRotation;
            var eye = new Vector3(Right+.69f,Upper+WindowSill+.08f+.92f,WindowZ);
            var rotation = Quaternion.LookRotation(new Vector3(Service,Upper+1.2f,-1.725f)-eye);
            try
            {
                door.localRotation = closed * Quaternion.Euler(0,-90f,0);
                screen.SetActive(false);
                Capture(camera,"office-sightline-before",eye,rotation,false);
                screen.SetActive(true);
                Capture(camera,"office-sightline-after",eye,rotation,false);
            }
            finally
            {
                screen.SetActive(true);
                door.localRotation = closed;
            }
        }

        static void BuildPorch(Transform root, Material slate)
        {
            var porch = Group(root,PorchName);
            var oak = AssetDatabase.LoadAssetAtPath<Material>(DoorDirectory + "/Old_oak.mat");
            float front = BaseZ-PorchDepth;
            Slab(porch,"Covered porch deck",EntryDoorX-PorchHalfWidth,EntryDoorX+PorchHalfWidth,front,BaseZ,0,oak);
            const float low = 2.91f, rise = .48f, eave = .16f;
            float run = PorchDepth+eave;
            var canopy = Block(porch,"Porch | slate canopy",
                new Vector3(EntryDoorX,low+rise*.5f,BaseZ-run*.5f),
                new Vector3(2*(PorchHalfWidth+eave),.18f,Mathf.Sqrt(run*run+rise*rise)),slate);
            canopy.transform.localRotation = Quaternion.Euler(-Mathf.Atan2(rise,run)*Mathf.Rad2Deg,0,0);
            MapArchitectureUv(canopy,null);
            foreach (var side in new[] { -1f,1f })
                Block(porch,"Porch | oak post",
                    new Vector3(EntryDoorX+side*(PorchHalfWidth-.15f),low*.5f,front+.13f),
                    new Vector3(.18f,low,.18f),oak);
            Block(porch,"Porch | front beam",new Vector3(EntryDoorX,low-.075f,front+.13f),
                new Vector3(2*PorchHalfWidth,.15f,.20f),oak);
        }

        static void WindowWalls(Transform root, Material wall, bool upstairs)
        {
            var front = RegularWindow(-4.58f);
            var yard = RegularWindow(-6.26f);
            var east = RegularWindow(1.51f);
            if (upstairs)
            {
                Wall(root, "Upper north exterior", false, YardZ, Left, Right, wall, yard);
                Wall(root, "Upper south exterior", false, BaseZ, Left, Right, wall, front);
                Wall(root, OfficeExteriorName, true, Right, BaseZ, YardZ, wall,
                    (WindowZ-WindowHalfWidth,WindowZ+WindowHalfWidth,WindowSill,WindowLintel), east);
            }
            else
            {
                Wall(root, "Yard wall", false, YardZ, Left, Right, wall, yard, RegularWindow(1.445f), (3.2f,4.8f,0,2.25f));
                Wall(root, "Entry wall", false, BaseZ, Left, Right, wall, front, (3.15f,4.68f,0,2.25f));
                Wall(root, "Living room outside wall", true, Left, BaseZ, YardZ, wall, RegularWindow(-2.02f), RegularWindow(2.02f));
                Wall(root, "Service outside wall", true, Right, BaseZ, YardZ, wall, east);
            }

            static (float,float,float,float) RegularWindow(float center)
            {
                const float halfWidth = 1.24f/(2*PlanScale);
                return (center-halfWidth,center+halfWidth,1.06f,2.10f);
            }
        }

        static void AssertPorch(Transform porch)
        {
            Physics.SyncTransforms();
            var deck = porch.Find("Covered porch deck").GetComponent<BoxCollider>().bounds;
            if (Mathf.Abs(deck.size.x-5.6f)>.005f || Mathf.Abs(deck.size.z-2.5f)>.005f)
                throw new InvalidOperationException("Wrong covered porch footprint.");
            var start = PlanPoint(new Vector3(EntryDoorX,1.1f,BaseZ-2.85f));
            if (Physics.SphereCast(start,.52f,Vector3.forward,out _,2.05f,~0,QueryTriggerInteraction.Ignore))
                throw new InvalidOperationException("Blocked route into the covered porch.");
            foreach (float x in new[] { EntryDoorX,EntryDoorX+PorchHalfWidth-.15f,Right+.35f })
            {
                var point = PlanPoint(new Vector3(x,1.5f,BaseZ-1.6f));
                if (!Physics.Raycast(point,Vector3.down,out var ground,2f) || Mathf.Abs(ground.point.y)>.01f)
                    throw new InvalidOperationException("Unwalkable seam between porch and side path.");
            }
            var east = PlanPoint(new Vector3(Right+1.02f,1.05f,BaseZ-1.6f));
            if (Physics.SphereCast(east,.5f,Vector3.forward,out _,2.14f,~0,QueryTriggerInteraction.Ignore))
                throw new InvalidOperationException("Blocked exterior approach to the office ladder.");
        }

        static void UpperFloor(Transform root, Material floor, Material wall, Material stairs)
        {
            Slab(root, "Upper north floor", Left, Right, -3.23f, YardZ, 0, floor);
            Slab(root, "Upper southwest floor", Left, -1.86f, BaseZ, -3.23f, 0, floor);
            Slab(root, "Upper landing and office", 2.39f, Right, BaseZ, -3.23f, 0, floor);

            WindowWalls(root,wall,true);
            Wall(root, "Upper west exterior", true, Left, BaseZ, YardZ, wall);
            WallAt(root, "Frank's bedroom", true, Living, .35f, YardZ, wall, WallHeight, true, (3.45f,4.52f,0,2.15f));
            Wall(root, "Bedroom and letter room north boundary", false, .35f, LetterWest, 2.39f, wall);
            Wall(root, "Key vestibule and north reserve", false, 2.7f, Living, Service, wall,
                (-2.90f,-1.48f,0,2.15f), (1.05f,2.23f,0,2.15f));
            Wall(root, "Key vestibule east", true, -.8f, 2.7f, YardZ, wall);
            WallAt(root, "Letter room", true, 2.39f, -3.23f, .35f, wall, WallHeight, true, (-2.48f,-1.25f,0,2.15f));
            Wall(root, "Letter room west wall", true, LetterWest, BaseZ, .35f, wall);
            Wall(root, OfficeHallWall, true, Service, BaseZ, YardZ, wall,
                (-2.14f,-1.31f,0,2.15f), (1.05f,2.35f,0,2.15f));
            Wall(root, "Office and nursery divider", false, -.8f, Service, Right, wall);
            Wall(root, OfficeReturnName, false, WindowZ+WindowHalfWidth+Thickness*.5f,
                OfficeReturnStart, Right-Thickness*.5f, wall);
            Block(root, "Stair opening guard north", new Vector3(.265f,.46f,-3.17f), new Vector3(4.25f,.92f,.09f), wall);
            Block(root, "Stair opening guard west", new Vector3(-1.90f,.46f,-4.05f), new Vector3(.09f,.92f,1.62f), wall);
            Block(root, "Key marker | placeholder", new Vector3(-2.13f,.70f,4.14f), new Vector3(.25f,.28f,.25f), Material("StageAccent"));
            Block(root, "Letter marker | placeholder", new Vector3(-2.43f,.25f,-1.45f), new Vector3(.62f,.5f,.39f), stairs);
        }

        static void Basement(Transform root, Material floor, Material wall)
        {
            const float west = -1.85f, north = 1.86f, passageWest = BasementPassageWest;
            const float ceiling = 2.33f;
            Slab(root, "Basement slab and stair landing", west,Right,BaseZ,north,0,floor);
            WallAt(root, "Basement exterior north", false,north,west,Right,wall,ceiling,false);
            WallAt(root, "Basement exterior east", true,Right,BaseZ,north,wall,-Lower,false);
            WallAt(root, "Basement exterior south", false,BaseZ,west,Right,wall,-Lower,false);
            WallAt(root, "Basement exterior west", true,west,BaseZ,north,wall,ceiling,false);
            WallAt(root, "Store and meat room doors", true,passageWest,BaseZ,north,wall,ceiling,true,
                (-4.44f,-3.52f,0,2.10f), (-.86f,.4f,0,2.10f));
            WallAt(root, "Store and meat divider", false,-2.37f,west,passageWest,wall,ceiling,false);
            WallAt(root, "Sightline partition in store", true,.67f,-1.40f,north,wall,ceiling,false);
            WallAt(root, "Workshop door", true,WorkshopX,BasementStartZ,north,wall,ceiling,false,(-.65f,.55f,0,2.10f));
            WallAt(root, "Workshop south", false,BasementStartZ,WorkshopX,Right,wall,ceiling,false);

            var accent = Material("StageAccent");
            Block(root, "Discovery marker | placeholder", new Vector3(-.65f,.82f,1.68f), new Vector3(.35f,1.45f,.16f), accent);
            Block(root, "Animal meat store marker | placeholder", new Vector3(.87f,.34f,-3.32f), new Vector3(1.4f,.68f,.64f), accent);
            Block(root, "Workshop marker | placeholder", new Vector3(7.60f,.43f,.90f), new Vector3(1.55f,.86f,.56f), floor);
        }

        static void Outside(Transform root, Material floor, NoiseChannel noise)
        {
            var outside = Group(root, "Outer route");
            Slab(outside, "Path from the front door", EntryDoorX+PorchHalfWidth, 14.8f, BaseZ-3, -5.35f, 0, floor);
            Slab(outside, "Ladder approach", Right, 14.8f, -5.35f, -2.20f, 0, floor);
            PlaceOfficeLadder(outside);

            var sheep = new GameObject("Овца для проверки броска");
            sheep.transform.SetPositionAndRotation(PlanPoint(new Vector3(12.4f,.05f,-3.05f)), Quaternion.identity);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Sheep/GaitV4/AnimatedSheepV4.prefab");
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(model,sheep.transform);
            var gait = visual.GetComponentInChildren<Animator>();
            var bones = visual.GetComponentsInChildren<Transform>();
            var head = Array.Find(bones, bone => bone.name == "head");
            var hips = Array.Find(bones, bone => bone.name == "Hips");
            if (!gait || !head || !hips) throw new InvalidOperationException("The sheep's shared walk rig is incomplete.");
            var forward = Vector3.ProjectOnPlane(head.position - hips.position, Vector3.up);
            visual.transform.localRotation = Quaternion.Inverse(Quaternion.LookRotation(forward));
            var renderers = visual.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) throw new InvalidOperationException("Sheep visual has no renderers.");
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            float size = SheepLength / Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z);
            visual.transform.localScale *= size;
            visual.transform.localPosition -= (bounds.center - sheep.transform.position) * size;
            sheep.transform.position += Vector3.up * (bounds.extents.y * size);
            PrefabUtility.RecordPrefabInstancePropertyModifications(visual.transform);
            var collider = sheep.AddComponent<BoxCollider>();
            collider.size = bounds.size * size;

            var body = sheep.AddComponent<Rigidbody>();
            body.mass = 4;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var item = new SerializedObject(sheep.AddComponent<HeldItem>());
            item.FindProperty("displayName").stringValue = "Овца";
            item.FindProperty("handCount").intValue = 2;
            item.FindProperty("bulkyThrowable").boolValue = true;
            var right = Group(sheep.transform,"Right palm under flank");
            var left = Group(sheep.transform,"Left palm under chest");
            float gripScale = SheepLength / SheepGripReferenceLength;
            right.localPosition = new Vector3(-.10f,-.065f,-.23f) * gripScale;
            left.localPosition = new Vector3(-.10f,-.055f,.20f) * gripScale;
            right.localRotation = Quaternion.Euler(0,90,0);
            item.FindProperty("grip").objectReferenceValue = right;
            item.FindProperty("secondaryGrip").objectReferenceValue = left;
            item.ApplyModifiedPropertiesWithoutUndo();
            sheep.AddComponent<NetworkObject>();
            sheep.AddComponent<NetworkArtifactCarry>();
            var voice = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Game/Art/FranksConveyor/SheepBleat.ogg");
            if (!voice) throw new InvalidOperationException("Sheep bleat audio is missing.");
            var sheepBehaviour = sheep.AddComponent<HouseSheep>();
            sheepBehaviour.Configure(noise,voice,gait,head);
            var windowCentre = Group(outside,"Office window clearance");
            windowCentre.localPosition = new Vector3(Right,Upper+(WindowSill+WindowLintel)*.5f,WindowZ);
            sheepBehaviour.ConfigureWindow(windowCentre,new Vector3(.36f,
                (WindowLintel-WindowSill)*.5f,WindowHalfWidth));
            var audio = sheep.GetComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1;
            audio.maxDistance = 25;
        }

        static void EnsureDoorPrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(DoorPath)) return;
            var hinge = new GameObject("FrankHouseGreyboxDoor");
            try
            {
                var leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
                leaf.name = "Replaceable greybox panel";
                leaf.transform.SetParent(hinge.transform, false);
                leaf.transform.localPosition = new Vector3(.5f,.5f,0);
                leaf.transform.localScale = new Vector3(1,1,.095f);
                leaf.GetComponent<Renderer>().sharedMaterial = Material("StageAccent");
                hinge.AddComponent<DoorInteract>().Configure(-90f);
                hinge.AddComponent<ConveyorInteraction>().Configure(FarmAction.Door, "открыть дверь", null);
                if (!PrefabUtility.SaveAsPrefabAsset(hinge, DoorPath))
                    throw new InvalidOperationException("Could not save the greybox door prefab.");
            }
            finally { UnityEngine.Object.DestroyImmediate(hinge); }
        }

        static void PlaceDoor(Transform parent, bool alongZ, float axis, float lo, float hi, float height, bool swingWest)
        {
            if (OpenTransition(parent.name,(lo+hi)*.5f)) return;
            var asset = ExteriorDoor(parent.name)
                ? AssetDatabase.LoadAssetAtPath<GameObject>(DoorPath) : EnsureInteriorDoorPrefab();
            var door = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            door.name = parent.name + " | door";
            door.transform.localPosition = alongZ ? new Vector3(axis,0,swingWest ? lo : hi) : new Vector3(lo,0,axis);
            door.transform.localRotation = Quaternion.Euler(0, alongZ ? (swingWest ? -90 : 90) : 0, 0);
            door.transform.localScale = new Vector3(hi-lo,height,1);
            PrefabUtility.RecordPrefabInstancePropertyModifications(door.transform);
        }

        static Transform Group(Transform parent, string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        static Vector3 PlanPoint(Vector3 p) => new Vector3(p.x * PlanScale, p.y, p.z * PlanScale);

        static Material Material(string name) => AssetDatabase.LoadAssetAtPath<Material>(MaterialPath + name + ".mat");

        static ProBuilderMesh Block(Transform parent, string name, Vector3 position, Vector3 dimensions, Material material)
        {
            var mesh = ShapeGenerator.GenerateCube(PivotLocation.Center, dimensions);
            mesh.name = name;
            mesh.transform.SetParent(parent, false);
            mesh.transform.localPosition = position;
            mesh.GetComponent<MeshRenderer>().sharedMaterial = material;
            if (mesh.TryGetComponent<MeshCollider>(out var authored)) UnityEngine.Object.DestroyImmediate(authored);
            var box = mesh.GetComponent<BoxCollider>();
            if (!box) box = mesh.gameObject.AddComponent<BoxCollider>();
            box.size = dimensions;
            box.center = Vector3.zero;
            return mesh;
        }

        static void Slab(Transform parent, string name, float x0, float x1, float z0, float z1, float top, Material material) =>
            Block(parent, name, new Vector3((x0+x1)*.5f,top-.11f,(z0+z1)*.5f), new Vector3(x1-x0,.22f,z1-z0), material);

        static void Wall(Transform parent, string name, bool alongZ, float axis, float start, float end, Material material,
            params (float lo, float hi, float sill, float lintel)[] cuts)
        {
            WallAt(parent,name,alongZ,axis,start,end,material,WallHeight,false,cuts);
        }

        static void WallAt(Transform parent, string name, bool alongZ, float axis, float start, float end, Material material,
            float height, bool swingWest, params (float lo, float hi, float sill, float lintel)[] cuts)
        {
            var wall = Group(parent, name);
            void Segment(float a, float b, float y0, float y1, bool lintel = false)
            {
                if (b <= a || y1 <= y0) return;
                var length = b - a;
                var mid = (a+b)*.5f;
                var point = alongZ ? new Vector3(axis,(y0+y1)*.5f,mid) : new Vector3(mid,(y0+y1)*.5f,axis);
                var size = alongZ ? new Vector3(Thickness,y1-y0,length) : new Vector3(length,y1-y0,Thickness);
                Block(wall, lintel ? name + " | lintel" : name, point, size, material);
            }
            var cursor = start;
            foreach (var c in cuts)
            {
                var isDoor = c.sill == 0;
                var center = (c.lo+c.hi)*.5f;
                var halfWidth = DoorWidth/(2*PlanScale);
                var lo = isDoor ? center-halfWidth : c.lo;
                var hi = isDoor ? center+halfWidth : c.hi;
                var lintel = isDoor ? DoorHeight : c.lintel;
                if (lo < cursor || hi > end || lintel >= height)
                    throw new InvalidOperationException($"Opening does not fit in {name}.");
                Segment(cursor,lo,0,height);
                Segment(lo,hi,0,c.sill);
                Segment(lo,hi,lintel,height,true);
                if (isDoor) PlaceDoor(wall,alongZ,axis,lo,hi,lintel,swingWest);
                else if (name != OfficeExteriorName || !Mathf.Approximately(center,WindowZ))
                {
                    var y = (c.sill+lintel)*.5f;
                    var position = alongZ ? new Vector3(axis,y,center) : new Vector3(center,y,axis);
                    var size = new Vector3(alongZ ? .05f : hi-lo,lintel-c.sill,alongZ ? hi-lo : .05f);
                    var pane = Block(wall,WindowPaneName,position,size,HouseGlass());
                    DisableGlassShadows(pane.GetComponent<MeshRenderer>());
                }
                cursor = hi;
            }
            Segment(cursor,end,0,height);
        }

        static void Flight(Transform parent, string name, Vector3 start, Vector3 direction, float run,
            float width, int count, float rise, Material material)
        {
            var flight = Group(parent, name);
            float tread = run / count;
            for (int i = 0; i < count; i++)
            {
                var point = start + direction * ((i + .5f) * tread);
                point.y += rise * (i + 1) - .105f;
                var size = direction.x != 0 ? new Vector3(tread,.21f,width) : new Vector3(width,.21f,tread);
                Block(flight, $"Tread {i+1}", point, size, material);
            }
        }

        static void AssertLayout()
        {
            var doors = UnityEngine.Object.FindObjectsByType<DoorInteract>(FindObjectsSortMode.None);
            if (doors.Length != 13) throw new InvalidOperationException("Expected 13 door prefab instances, found " + doors.Length);
            var panels = Array.ConvertAll(doors, door =>
            {
                if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(door.gameObject) !=
                    (ExteriorDoor(door.transform.parent.name) ? DoorPath : InteriorDoorPath))
                    throw new InvalidOperationException("Door lost its prefab link: " + door.name);
                return door.GetComponentInChildren<BoxCollider>();
            });
            foreach (var panel in panels) panel.enabled = false;
            try
            {
                Physics.SyncTransforms();
                void Clear(Vector3 a, Vector3 b)
                {
                    a = PlanPoint(a);
                    b = PlanPoint(b);
                    var d=b-a;
                    if (Physics.Raycast(a,d.normalized,out var hit,d.magnitude,~0,QueryTriggerInteraction.Ignore))
                        throw new InvalidOperationException($"Blocked passage {a} to {b} by {hit.collider.name}");
                }
                void Height(float x,float z,float from,float expected)
                {
                    if (!Physics.Raycast(PlanPoint(new Vector3(x,from,z)),Vector3.down,out var hit,9,~0,QueryTriggerInteraction.Ignore)
                        || Mathf.Abs(hit.point.y-expected)>.02f)
                        throw new InvalidOperationException($"Wrong floor or tread at {x}, {z}, expected {expected}");
                }
                foreach (var panel in panels)
                {
                    var hinge = panel.transform.parent;
                    var center = panel.transform.position;
                    var widthAxis = hinge.right;
                    var floor = hinge.position.y;
                    bool WallAtOffset(float sideways, float height)
                    {
                        var point = new Vector3(center.x,floor+height,center.z)+widthAxis*sideways;
                        var normal = hinge.forward;
                        return Physics.Raycast(point-normal*.3f,normal,.6f,~0,QueryTriggerInteraction.Ignore);
                    }
                    var half = DoorWidth*.5f;
                    if (WallAtOffset(-half+.01f,1.3f) || WallAtOffset(half-.01f,1.3f)
                        || !WallAtOffset(-half-.01f,1.3f) || !WallAtOffset(half+.01f,1.3f)
                        || WallAtOffset(0,DoorHeight-.01f) || !WallAtOffset(0,DoorHeight+.01f))
                        throw new InvalidOperationException($"Doorway is not {DoorWidth:F2} × {DoorHeight:F2} m: {hinge.parent.name}");
                }
                Clear(new Vector3(Hall,1.25f,BaseZ-.4f),new Vector3(Hall,1.25f,YardZ+.4f));
                Clear(new Vector3(-4,1.25f,3.68f),new Vector3(1,1.25f,3.68f));
                Clear(new Vector3(-4,1.25f,-2.25f),new Vector3(-2.8f,1.25f,-2.25f));
                Clear(new Vector3(4.8f,1.25f,-1.2f),new Vector3(7.65f,1.25f,-1.2f));
                Clear(new Vector3(3.25f,Upper+1.3f,-4.02f),new Vector3(3.25f,Upper+1.3f,1.60f));
                Clear(new Vector3(3.25f,Upper+1.3f,1.60f),new Vector3(-2.13f,Upper+1.3f,1.60f));
                Clear(new Vector3(-2.13f,Upper+1.3f,1.60f),new Vector3(-2.13f,Upper+1.3f,3.70f));
                Clear(new Vector3(9.85f,Upper+1.3f,WindowZ),new Vector3(7.58f,Upper+1.3f,WindowZ));
                Clear(new Vector3(8.3f,Upper+1.3f,WindowZ),new Vector3(6.85f,Upper+1.3f,WindowZ));
                Clear(new Vector3(6.85f,Upper+1.3f,WindowZ),new Vector3(6.85f,Upper+1.3f,-1.72f));
                Clear(new Vector3(6.85f,Upper+1.3f,-1.72f),new Vector3(4.39f,Upper+1.3f,-1.72f));

                // Shoot through the open doorway (panels disabled above), from the actual ladder approach.
                var ladderEye = PlanPoint(new Vector3(Right+.69f,Upper+WindowSill+.08f+.92f,WindowZ));
                foreach (float z in new[] { -2.27f,-1.725f,-1.18f })
                {
                    var line = PlanPoint(new Vector3(Service,Upper+1.3f,z)) - ladderEye;
                    if (!Physics.Raycast(ladderEye,line.normalized,out var cover,line.magnitude,~0,QueryTriggerInteraction.Ignore)
                        || cover.collider.name != OfficeReturnName)
                        throw new InvalidOperationException($"The open office door is visible from the ladder at z={z} ({cover.collider}).");
                }
                Clear(new Vector3(4.72f,Lower+1.25f,-4.25f),new Vector3(4.72f,Lower+1.25f,-.1f));
                Clear(new Vector3(4.72f,Lower+1.25f,-.1f),new Vector3(6.7f,Lower+1.25f,-.1f));
                Clear(new Vector3(2,Lower+1.25f,-1.9f),new Vector3(-.65f,Lower+1.25f,-1.9f));
                Clear(new Vector3(-.65f,Lower+1.25f,-1.9f),new Vector3(-.65f,Lower+1.25f,1.16f));
                var fromDoor = PlanPoint(new Vector3(4,Lower+1.55f,-.1f));
                var discovery = PlanPoint(new Vector3(-.65f,Lower+1.5f,1.68f));
                var direction = discovery-fromDoor;
                if (!Physics.Raycast(fromDoor,direction.normalized,out var blocker,direction.magnitude) ||
                    blocker.collider.name != "Sightline partition in store")
                    throw new InvalidOperationException("The store partition no longer conceals the discovery from the door.");
                foreach (float y in new[] {Upper+1.24f,Upper+2.3f})
                    if (!Physics.Raycast(PlanPoint(new Vector3(.58f,y,-3.52f)),Vector3.forward,out var stairSide,.55f)
                        || stairSide.collider.name!=UpperStairSide)
                        throw new InvalidOperationException("The letter room is visible from the main stairs.");
                foreach (float x in new[] {5.42f,6.12f,6.94f})
                foreach (float y in new[] {.12f,1.10f,2.15f})
                    if (!Physics.Raycast(PlanPoint(new Vector3(x,y,-3.84f)),Vector3.forward,out var closed,.43f)
                        || closed.collider.name!=BasementFlightClosure)
                        throw new InvalidOperationException("Unclosed masonry above the basement stair flight.");
                Clear(new Vector3(-4.1f,1.2f,3.75f),new Vector3(-2.7f,1.2f,3.75f));
                Clear(new Vector3(1.64f,Upper+1.2f,2.1f),new Vector3(1.64f,Upper+1.2f,3.2f));
                Height(-1.73f,-4.01f,2,StairRise);
                Height(3.10f,-4.01f,4,Upper);
                Clear(new Vector3(8.04f,.75f,BasementStartZ+.25f),new Vector3(8.04f,.75f,-4.26f));
                Clear(new Vector3(8.04f,-.48f,-4.26f),new Vector3(Service+.14f,-.48f,-4.26f));
                Height(8.04f,BasementStartZ-.04f,2,-StairRise);
                Height(8.64f,-4.24f,2,-6*StairRise);
                Height(5.30f,-4.25f,2,Lower);
                AssertFrankRoute();
                foreach (float x in new[] { 5.36f,6.12f,6.98f })
                foreach (float y in new[] { Lower+.15f,-1.50f,-.20f })
                    if (!Physics.Raycast(PlanPoint(new Vector3(x,y,-3.83f)),Vector3.forward,out var flightWall,.35f,
                        ~0,QueryTriggerInteraction.Ignore) || flightWall.collider.name != BasementFlightWallName)
                        throw new InvalidOperationException("Open return beside the descending basement stairs.");
                foreach (float z in new[] { -3.50f,-3.05f,-2.58f })
                foreach (float height in new[] { Lower+.08f,-1.45f,-.64f })
                {
                    var eye = PlanPoint(new Vector3(BasementTurnX-.35f,height,z));
                    if (!Physics.Raycast(eye,Vector3.right,out var side,.62f,~0,QueryTriggerInteraction.Ignore)
                        || side.collider.name != BasementStairSide)
                        throw new InvalidOperationException($"Open side beneath basement stair guard at y={height}, z={z}.");
                }
                foreach (float z in new[] { -4.72f,-4.26f,-3.72f })
                {
                    var eye = PlanPoint(new Vector3(BasementTurnX-.35f,Lower+.12f,z));
                    if (!Physics.Raycast(eye,Vector3.right,out var support,.62f,~0,QueryTriggerInteraction.Ignore)
                        || support.collider.name != BasementLandingFace)
                        throw new InvalidOperationException($"Open side beneath basement landing at z={z}.");
                }
                foreach (var (point, directionToWall) in new[]
                {
                    (new Vector3(Right-.3f,-.10f,-4.25f), Vector3.right),
                    (new Vector3(8.3f,-.10f,BaseZ+.3f), Vector3.back),
                    (new Vector3(Right-.3f,Upper-.01f,0), Vector3.right)
                })
                    if (!Physics.Raycast(PlanPoint(point),directionToWall,.45f))
                        throw new InvalidOperationException($"Open wall seam at {point}");
                var windows = Array.FindAll(UnityEngine.Object.FindObjectsByType<BoxCollider>(),
                    box => box.name == WindowPaneName);
                if (windows.Length != 9) throw new InvalidOperationException("Expected nine glazed windows.");
                foreach (var pane in windows)
                {
                    var center = pane.bounds.center;
                    var normal = pane.size.x < pane.size.z ? Vector3.right : Vector3.forward;
                    if (!Physics.Raycast(center+normal*.3f,-normal,out var hit,.6f,~0,QueryTriggerInteraction.Ignore)
                        || hit.collider != pane)
                        throw new InvalidOperationException("Ordinary window is open or obstructed: "+pane.transform.parent.name);
                }
                bool WindowSolid(float y,float z) =>
                    Physics.Raycast(PlanPoint(new Vector3(Right+.25f,Upper+y,WindowZ+z)),Vector3.left,.5f,
                        ~0,QueryTriggerInteraction.Ignore);
                var middle = (WindowSill+WindowLintel)*.5f;
                if (!WindowSolid(WindowSill-.01f,0) || !WindowSolid(WindowLintel+.01f,0) ||
                    WindowSolid(WindowSill+.01f,0) || WindowSolid(WindowLintel-.01f,0) ||
                    WindowSolid(middle,-WindowHalfWidth+.01f) || WindowSolid(middle,WindowHalfWidth-.01f) ||
                    !WindowSolid(middle,-WindowHalfWidth-.01f) || !WindowSolid(middle,WindowHalfWidth+.01f))
                    throw new InvalidOperationException("The clear office window no longer matches its sill, lintel or jambs.");
            }
            finally { foreach (var panel in panels) panel.enabled = true; }
            Physics.SyncTransforms();
            var playerCapsule = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Player.prefab")
                .GetComponent<CharacterController>();
            foreach (var panel in panels)
            {
                var center = panel.bounds.center;
                var forward = panel.transform.forward;
                if (!panel.Raycast(new Ray(center+forward*.25f,-forward),out _,.5f))
                    throw new InvalidOperationException("Closed door is missing its panel collider.");
                var hinge = panel.transform.parent;
                var closed = hinge.localRotation;
                try
                {
                    var open = new SerializedObject(hinge.GetComponent<DoorInteract>()).FindProperty("openEuler").vector3Value;
                    hinge.localRotation = closed*Quaternion.Euler(open);
                    Physics.SyncTransforms();
                    var threshold = new Vector3(center.x,hinge.position.y,center.z);
                    var sideways = Vector3.Cross(Vector3.up,forward);
                    foreach (float offset in new[] { -.20f,0f,.20f })
                        CheckOpenDoor(threshold+sideways*offset,forward,playerCapsule.radius,playerCapsule.height,hinge.name);
                    // Leave room for Frank's authored 2.20 m height, with a wider proxy than the player.
                    CheckOpenDoor(threshold,forward,.48f,FrankCharacterBuilder.Height,hinge.name);
                }
                finally { hinge.localRotation = closed; }
            }

            static void CheckOpenDoor(Vector3 feet, Vector3 forward, float radius, float height, string door)
            {
                var start = feet-forward*.59f;
                var bottom = start+Vector3.up*(radius+.045f);
                var top = start+Vector3.up*(height-radius+.045f);
                foreach (int side in new[] { 1,-1 })
                {
                    var delta = side==1 ? Vector3.zero : 1.18f*forward;
                    if (Physics.CheckCapsule(bottom+delta,top+delta,radius,~0,QueryTriggerInteraction.Ignore) ||
                        Physics.CapsuleCast(bottom+delta,top+delta,radius,side*forward,out var hit,1.18f,~0,QueryTriggerInteraction.Ignore))
                        throw new InvalidOperationException($"Open doorway lacks capsule clearance: {door}, r={radius:F2}, h={height:F2}.");
                }
            }
        }

        static void Capture(Camera camera, string name, Vector3 position, Quaternion rotation, bool overhead, float planSize = 5.55f)
        {
            var t = camera.transform;
            var p = t.position;
            var r = t.rotation;
            var rt = new RenderTexture(1280,720,24);
            var img = new Texture2D(1280,720,TextureFormat.RGB24,false);
            var active = RenderTexture.active;
            var lintels = Array.FindAll(UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None),
                renderer => renderer.gameObject.name.EndsWith(" | lintel", StringComparison.Ordinal)
                    || renderer.gameObject.name.EndsWith(" | ceiling", StringComparison.Ordinal));
            try
            {
                t.SetPositionAndRotation(PlanPoint(position),rotation);
                if (overhead) foreach (var lintel in lintels) lintel.enabled = false;
                camera.orthographic = overhead;
                camera.orthographicSize = planSize * PlanScale;
                camera.targetTexture = rt;
                camera.Render();
                RenderTexture.active = rt;
                img.ReadPixels(new Rect(0,0,1280,720),0,0);
                img.Apply();
                Directory.CreateDirectory(Evidence);
                File.WriteAllBytes(Evidence+name+".png",img.EncodeToPNG());
            }
            finally
            {
                if (overhead) foreach (var lintel in lintels) lintel.enabled = true;
                camera.targetTexture = null;
                camera.orthographic = false;
                t.SetPositionAndRotation(p,r);
                RenderTexture.active = active;
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(img);
            }
        }
    }
}
