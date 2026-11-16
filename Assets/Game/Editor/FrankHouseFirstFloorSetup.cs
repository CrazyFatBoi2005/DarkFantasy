using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;

namespace DarkFantasy.EditorTools
{
    public static class FrankHouseFirstFloorSetup
    {
        public const string ScenePath = "Assets/Game/Scenes/Tests/FrankHouseFirstFloor.unity";
        const string MaterialPath = "Assets/Game/Materials/UniversalProcedureAnimationTest/";
        const string Evidence = "docs/testing/frank-house-first-floor/";
        const float WallHeight = 2.7f, Thickness = .17f, BaseZ = -4.88f, YardZ = 4.88f;
        const float Hall = 4f, Left = -9f, Right = 9f, Living = -3.4f, Kitchen = 2.46f, Service = 5.2f;
        const float KitchenBottom = -3.19f, KitchenTop = 2.82f;
        const float BasementTurnX = 7.10f, BasementStartZ = -2.41f, BasementTurnZ = -3.65f;
        const float StairRise = .17f;

        [MenuItem("Dark Fantasy/Review/Open Frank House First Floor")]
        public static void Open()
        {
            if (!EditorApplication.isPlaying && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        public static void BuildAndCapture()
        {
            if (EditorApplication.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Save the active scene and stop Play Mode first.");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Frank's house | first-floor graybox").transform;
            var floor = Material("StageFloor");
            var wall = Material("StageGrid");
            var stairs = Material("StageAxisZ");
            var down = Material("StageAxisX");
            var shell = Group(root, "Shell");
            var partitions = Group(root, "Rooms");
            var circulation = Group(root, "Stairs and landings");

            Slab(shell, "Living room and main floor", Left, Service, BaseZ, YardZ, 0, floor);
            Slab(shell, "East rooms", Service, Right, BasementStartZ, YardZ, 0, floor);
            Slab(shell, "Front approach", 2.5f, 5.4f, BaseZ - 3, BaseZ, 0, floor);
            Slab(shell, "Yard approach", 2.5f, 5.4f, YardZ, YardZ + 3, 0, floor);

            // Coordinates follow the author's plan from left to right or from entrance to yard.
            Wall(shell, "Yard wall", false, YardZ, Left, Right, wall, (-2.75f,-1.22f,1.06f,2.1f), (.61f,2.28f,1.06f,2.1f), (3.2f,4.8f,0,2.25f));
            Wall(shell, "Entry wall", false, BaseZ, Left, Right, wall, (3.15f,4.68f,0,2.25f));
            Wall(shell, "Living room outside wall", true, Left, BaseZ, YardZ, wall, (-2.94f,-1.69f,1.06f,2.1f), (-.15f,1.17f,1.06f,2.1f), (2.28f,3.19f,1.06f,2.1f));
            Wall(shell, "Service outside wall", true, Right, BaseZ, YardZ, wall);
            Wall(partitions, "Living room and kitchen divider", true, Living, KitchenBottom, YardZ, wall, (-2.80f,-1.78f,0,2.15f), (3.13f,4.37f,0,2.15f));
            Wall(partitions, "Kitchen south", false, KitchenBottom, Living, Kitchen, wall);
            Wall(partitions, "Kitchen north", false, KitchenTop, Living, Kitchen, wall);
            Wall(partitions, "Kitchen east", true, Kitchen, BaseZ, KitchenTop, wall);
            Wall(partitions, "East rooms and basement entrance", true, Service, BaseZ, YardZ, wall, (-1.85f,-.48f,0,2.15f));
            Wall(partitions, "Unnamed east room", false, .52f, Service, Right, wall);

            Flight(circulation, "Upstairs", new Vector3(-1.86f, 0, -4.01f), Vector3.right, 4.25f, 1.56f, 16, StairRise, stairs);
            Slab(circulation, "Second floor landing only", 2.39f, 4.13f, -4.84f, -3.23f, 16 * StairRise, stairs);
            Flight(circulation, "Basement south flight", new Vector3(8.04f,0,BasementStartZ), Vector3.back, 1.24f, 1.83f, 6, -StairRise, down);
            Slab(circulation, "Basement turning landing", BasementTurnX, Right, BaseZ, BasementTurnZ, -6 * StairRise, down);
            Flight(circulation, "Basement west flight", new Vector3(BasementTurnX,-6*StairRise,-4.26f), Vector3.left, 1.90f, 1.18f, 9, -StairRise, down);
            Slab(circulation, "Basement landing only", 4.1f, Service, BaseZ, -3.65f, -15 * StairRise, down);
            Slab(circulation, "Bottom of visible stairwell", Service, BasementTurnX, BasementTurnZ, BasementStartZ, -15 * StairRise, floor);
            Block(circulation, "Basement retaining wall east", new Vector3(Right,-1.32f,-3.645f), new Vector3(.17f,2.64f,2.47f), wall);
            Block(circulation, "Basement retaining wall south", new Vector3(6.55f,-1.32f,BaseZ), new Vector3(4.9f,2.64f,.17f), wall);
            Block(circulation, "Basement retaining wall north", new Vector3((Service+BasementTurnX)*.5f,-1.32f,BasementStartZ), new Vector3(BasementTurnX-Service,2.64f,.17f), wall);
            Block(circulation, "Stairwell guard north", new Vector3(6.15f,.48f,BasementStartZ), new Vector3(1.9f,.96f,.09f), wall);
            Block(circulation, "Stairwell guard east", new Vector3(BasementTurnX,-.08f,-3.02f), new Vector3(.09f,.95f,1.23f), wall);
            Block(circulation, "Upper landing east guard", new Vector3(4.13f,3.15f,-4.03f), new Vector3(.08f,.86f,1.62f), wall);
            Block(circulation, "Upper landing north guard", new Vector3(3.25f,3.15f,-3.23f), new Vector3(1.74f,.86f,.08f), wall);

            var player = new GameObject("Player");
            player.transform.position = new Vector3(Hall,.045f,BaseZ-1.8f);
            var camera = new GameObject("Player camera").AddComponent<Camera>();
            camera.transform.SetParent(player.transform, false);
            camera.transform.localPosition = Vector3.up * 1.62f;
            camera.tag = "MainCamera";
            camera.fieldOfView = 62;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(44,45,53,255);
            camera.gameObject.AddComponent<AudioListener>();
            var mover = player.AddComponent<FirstPersonController>();
            var settings = new SerializedObject(mover);
            settings.FindProperty("cameraPivot").objectReferenceValue = camera.transform;
            settings.FindProperty("showDebugOverlay").boolValue = false;
            settings.ApplyModifiedPropertiesWithoutUndo();
            var capsule = player.GetComponent<CharacterController>();
            capsule.center = Vector3.up * .9f;
            capsule.height = 1.8f;
            capsule.radius = .27f;
            capsule.stepOffset = .24f;

            var key = new GameObject("Review light").AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(52,-37,0);
            key.intensity = 1.5f;
            key.shadows = LightShadows.Soft;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.38f,.39f,.42f);
            AssertLayout();
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new InvalidOperationException("Could not save house blockout.");
            AssetDatabase.SaveAssets();

            Capture(camera, "overview", new Vector3(0,24,0), Quaternion.Euler(90,0,0), true);
            Capture(camera, "hall", camera.transform.position, camera.transform.rotation, false);
            Capture(camera, "stairs", new Vector3(-2.75f,1.7f,-4.0f),
                Quaternion.LookRotation(new Vector3(5f,1.3f,0)), false);
            Capture(camera, "basement", new Vector3(6.61f,1.7f,-1.05f),
                Quaternion.LookRotation(new Vector3(1.10f,-.82f,-2.2f)), false);
        }

        static Transform Group(Transform parent, string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        static Material Material(string name) => AssetDatabase.LoadAssetAtPath<Material>(MaterialPath + name + ".mat");

        static void Block(Transform parent, string name, Vector3 position, Vector3 dimensions, Material material)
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
        }

        static void Slab(Transform parent, string name, float x0, float x1, float z0, float z1, float top, Material material) =>
            Block(parent, name, new Vector3((x0+x1)*.5f,top-.11f,(z0+z1)*.5f), new Vector3(x1-x0,.22f,z1-z0), material);

        static void Wall(Transform parent, string name, bool alongZ, float axis, float start, float end, Material material,
            params (float lo, float hi, float sill, float lintel)[] cuts)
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
                Segment(cursor,c.lo,0,WallHeight);
                Segment(c.lo,c.hi,0,c.sill);
                Segment(c.lo,c.hi,c.lintel,WallHeight,true);
                cursor = c.hi;
            }
            Segment(cursor,end,0,WallHeight);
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
            Physics.SyncTransforms();
            void Clear(Vector3 a, Vector3 b)
            {
                var d=b-a;
                if (Physics.Raycast(a,d.normalized,d.magnitude,~0,QueryTriggerInteraction.Ignore))
                    throw new InvalidOperationException("Blocked planned passage: "+a+" to "+b);
            }
            void Height(float x,float z,float expected)
            {
                if (!Physics.Raycast(new Vector3(x,4,z),Vector3.down,out var hit,9,~0,QueryTriggerInteraction.Ignore)
                    || Mathf.Abs(hit.point.y-expected)>.02f)
                    throw new InvalidOperationException($"Wrong floor or tread at {x}, {z}, expected {expected}");
            }
            Clear(new Vector3(Hall,1.25f,BaseZ-.4f),new Vector3(Hall,1.25f,YardZ+.4f));
            Clear(new Vector3(-4,1.25f,3.68f),new Vector3(1,1.25f,3.68f));
            Clear(new Vector3(-4,1.25f,-2.25f),new Vector3(-2.8f,1.25f,-2.25f));
            Clear(new Vector3(4.8f,1.25f,-1.2f),new Vector3(7.65f,1.25f,-1.2f));
            Height(-1.73f,-4.01f,StairRise);
            Height(3.10f,-4.01f,16*StairRise);
            Height(8.04f,BasementStartZ-.04f,-StairRise);
            Height(8.64f,-4.24f,-6*StairRise);
            Height(5.30f,-4.25f,-15*StairRise);
            Debug.Log("[Frank house] PASS: clear corridor and three doorways, both stair directions and landings.");
        }

        static void Capture(Camera camera, string name, Vector3 position, Quaternion rotation, bool overhead)
        {
            var t = camera.transform;
            var p = t.position;
            var r = t.rotation;
            var rt = new RenderTexture(1280,720,24);
            var img = new Texture2D(1280,720,TextureFormat.RGB24,false);
            var active = RenderTexture.active;
            var lintels = Array.FindAll(UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None),
                renderer => renderer.gameObject.name.EndsWith(" | lintel", StringComparison.Ordinal));
            try
            {
                t.SetPositionAndRotation(position,rotation);
                if (overhead) foreach (var lintel in lintels) lintel.enabled = false;
                camera.orthographic = overhead;
                camera.orthographicSize = 5.55f;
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
