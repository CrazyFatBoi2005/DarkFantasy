using System;
using System.IO;
using DarkFantasy.Equipment;
using DarkFantasy.Inspection;
using DarkFantasy.Items;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static class QuestInspectionLabSetup
    {
        public const string ScenePath = "Assets/Game/Scenes/Tests/QuestInspectionLab.unity";
        private const string AssetFolder = "Assets/Game/Data/QuestInspectionLab";
        private const string GuideFolder = "Assets/Game/Art/QuestGuide";
        [MenuItem("Dark Fantasy/Quests/Build Door And Inspection Lab")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before building the lab.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            { Debug.Log("[DarkFantasy] Quest inspection lab preserved: 0 scenes changed."); return; }
            Directory.CreateDirectory(AssetFolder); Directory.CreateDirectory(Path.GetDirectoryName(ScenePath)); AssetDatabase.Refresh();
            var lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
            if (lit == null || unlit == null) throw new InvalidOperationException("A supported lit and unlit shader are required.");
            var wood = MaterialAsset("Door wood", lit, new Color(.22f, .12f, .06f));
            var stone = MaterialAsset("Old stone", lit, new Color(.24f, .26f, .29f));
            var iron = MaterialAsset("Iron", lit, new Color(.08f, .085f, .09f));
            var paper = MaterialAsset("Quest parchment", unlit, Color.white);
            var back = MaterialAsset("Parchment back", unlit, new Color(.73f, .65f, .46f));
            var drawing = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetFolder + "/QuestDrawingV3.asset");
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(GuideFolder + "/QuestGuide_Drawing.png") != null || AssetDatabase.LoadAssetAtPath<Texture2D>(AssetFolder + "/QuestInkV3.png") != null) drawing = ComposeApprovedDrawing();
            if (drawing == null)
            {
                drawing = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetFolder + "/QuestDrawing.asset");
                if (drawing == null) { drawing = DrawQuest(); AssetDatabase.CreateAsset(drawing, AssetFolder + "/QuestDrawing.asset"); }
            }
            SetPaperMaterial(paper, drawing);
            var generatedPaper = AssetDatabase.LoadAssetAtPath<Texture2D>(GuideFolder + "/QuestGuide_Paper.png");
            if (generatedPaper != null) SetPaperMaterial(back, generatedPaper);
            var classes = new ClassDefinition[3];
            for (int i = 0; i < classes.Length; i++)
            {
                var path = AssetFolder + "/Reader" + i + ".asset";
                classes[i] = AssetDatabase.LoadAssetAtPath<ClassDefinition>(path);
                if (classes[i] == null)
                {
                    classes[i] = ScriptableObject.CreateInstance<ClassDefinition>();
                    var so = new SerializedObject(classes[i]);
                    so.FindProperty("displayName").stringValue = new[] { "Растерянный", "Наблюдательный", "Внимательный" }[i];
                    so.FindProperty("modifiers").FindPropertyRelative("intelligence").intValue = new[] { -1, 1, 4 }[i];
                    so.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.CreateAsset(classes[i], path);
                }
            }
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                Box("Stone floor", new Vector3(0, -.15f, 0), new Vector3(9, .3f, 10), stone);
                Box("Back wall left", new Vector3(-2.4f, 1.65f, 3.35f), new Vector3(3.3f, 3.3f, .5f), stone);
                Box("Back wall right", new Vector3(2.4f, 1.65f, 3.35f), new Vector3(3.3f, 3.3f, .5f), stone);
                Box("Door lintel", new Vector3(0, 2.95f, 3.35f), new Vector3(1.5f, .7f, .5f), stone);
                var door = Box("Necromancer Door — E", new Vector3(0, 1.3f, 3.1f), new Vector3(1.48f, 2.6f, .20f), iron);
                for (int i = 0; i < 3; i++)
                {
                    var strap = Box("Door iron band", new Vector3(0, .4f + i * .85f, 2.98f), new Vector3(1.4f, .09f, .04f), iron);
                    UnityEngine.Object.DestroyImmediate(strap.GetComponent<Collider>());
                }
                var slot = Box("Paper slot", new Vector3(0, 1.35f, 2.96f), new Vector3(.85f, .08f, .04f), iron);
                UnityEngine.Object.DestroyImmediate(slot.GetComponent<Collider>());
                Box("Paper tray", new Vector3(0, 1.30f, 2.62f), new Vector3(.92f, .07f, .7f), wood);
                var source = new GameObject("Quest Sheet — issued copy", typeof(MeshFilter), typeof(MeshRenderer));
                source.transform.position = new Vector3(0, 1.35f, 3.45f); source.transform.rotation = Quaternion.Euler(85, 0, 0); source.transform.localScale = Vector3.one * .65f;
                var meshPath = AssetFolder + "/SheetMesh.asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if (mesh == null) { mesh = SheetMesh(); AssetDatabase.CreateAsset(mesh, meshPath); }
                source.GetComponent<MeshFilter>().sharedMesh = mesh;
                source.GetComponent<MeshRenderer>().sharedMaterials = new[] { paper, back };
                source.AddComponent<BoxCollider>().size = new Vector3(.7f, 1, .035f);
                source.AddComponent<Rigidbody>().isKinematic = true;
                var issuedHeld = source.AddComponent<HeldItem>();
                var sheetCapability = source.AddComponent<InspectableItem>();
                sheetCapability.Configure("quest-drawing", "Necromancer's Note", QuestCopy.Thought(-1), QuestCopy.Thought(1), QuestCopy.Thought(4));
                ItemMetadataMigration.Apply(issuedHeld);
                var receive = new GameObject("Mail receiving compartment"); receive.transform.position = new Vector3(0, 1.35f, 3.30f);
                var exchange = door.AddComponent<QuestItemDoor>(); exchange.Configure(issuedHeld, receive.transform, "lab-seal");
                Box("Side table", new Vector3(-1.8f, .72f, 1.5f), new Vector3(1.1f, .15f, .8f), wood);
                var seal = Box("Necromancer seal — inspectable", new Vector3(-1.8f, .96f, 1.5f), new Vector3(.22f,.22f,.15f), iron);
                seal.AddComponent<Rigidbody>(); seal.AddComponent<HeldItem>();
                seal.AddComponent<InspectableItem>().Configure("lab-seal", "Iron Seal", "Heavy thing. Looks like a tooth?", "There's a mark carved into it. It could leave an imprint.", "This is the owner's seal. It's used to mark what passes through the door.");
                ItemMetadataMigration.Apply(seal.GetComponent<HeldItem>());
                var wrong = Box("Plain block — not inspectable", new Vector3(-2.15f, .96f, 1.5f), new Vector3(.17f,.17f,.17f), wood);
                wrong.AddComponent<Rigidbody>(); wrong.AddComponent<HeldItem>();
                ItemMetadataMigration.Apply(wrong.GetComponent<HeldItem>());
                var moon = new GameObject("Main light", typeof(Light)); moon.GetComponent<Light>().type = LightType.Directional;
                moon.GetComponent<Light>().intensity = .65f; moon.GetComponent<Light>().color = new Color(.70f, .79f, 1);
                moon.transform.rotation = Quaternion.Euler(45, -25, 0);
                var candle = new GameObject("Warm light by door", typeof(Light)); candle.transform.position = new Vector3(-1.0f, 1.9f, 2);
                candle.GetComponent<Light>().type = LightType.Point; candle.GetComponent<Light>().range = 7; candle.GetComponent<Light>().intensity = 3; candle.GetComponent<Light>().color = new Color(1, .66f, .30f);
                var player = new GameObject("Local reader — WASD", typeof(CharacterController));
                player.transform.position = new Vector3(0, 0, -1.2f);
                var capsule = player.GetComponent<CharacterController>(); capsule.height = 1.7f; capsule.center = new Vector3(0, .85f, 0); capsule.radius = .25f;
                var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)); cameraObject.tag = "MainCamera";
                cameraObject.transform.SetParent(player.transform, false); cameraObject.transform.localPosition = new Vector3(0, 1.55f, 0);
                var cam = cameraObject.GetComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.035f, .045f, .055f); cam.cullingMask = ~(1 << 31); cam.nearClipPlane = .05f;
                var mover = player.AddComponent<FirstPersonController>();
                var moverSettings = new SerializedObject(mover); moverSettings.FindProperty("cameraPivot").objectReferenceValue = cameraObject.transform;
                moverSettings.FindProperty("showDebugOverlay").boolValue = false; moverSettings.ApplyModifiedPropertiesWithoutUndo();
                var equipment = player.AddComponent<PlayerEquipment>();
                var settings = new SerializedObject(equipment); settings.FindProperty("initialClass").objectReferenceValue = classes[1]; settings.ApplyModifiedPropertiesWithoutUndo();
                player.AddComponent<PlayerCharacteristics>();
                var socket = new GameObject("ItemSocket_R"); socket.transform.SetParent(cameraObject.transform, false); socket.transform.localPosition = new Vector3(.30f,-.30f,.65f);
                var hands = player.AddComponent<ItemHands>(); var hs = new SerializedObject(hands); hs.FindProperty("rightSocket").objectReferenceValue = socket.transform; hs.FindProperty("lens").objectReferenceValue = cam; hs.FindProperty("reachFallback").floatValue = 2.5f; hs.FindProperty("reachSeconds").floatValue = 0; hs.ApplyModifiedPropertiesWithoutUndo();
                var viewer = player.AddComponent<QuestSheetViewer>(); viewer.Configure(mover, hands);
                player.AddComponent<ItemInspectionInput>();
                var lab = player.AddComponent<QuestDoorLab>(); lab.Configure(cam, exchange, classes);
                lab.SetReviewPipeline(AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.RenderPipelineAsset>("Assets/Game/Art/Sheep/GaitV4/ReviewPipeline.asset"));
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
            AssetDatabase.SaveAssets(); Debug.Log("[DarkFantasy] Quest inspection lab created: 1 scene, 1 physical door, 1 drawing, 3 reader profiles. Local prototype only.");
        }
        [MenuItem("Dark Fantasy/Quests/Rebuild Door And Inspection Lab")]
        public static void Rebuild()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var loaded = SceneManager.GetSceneByPath(ScenePath);
            if (loaded.IsValid() && loaded.isLoaded) throw new InvalidOperationException("Close the lab before rebuilding it.");
            AssetDatabase.DeleteAsset(ScenePath); Build();
        }
        [MenuItem("Dark Fantasy/Quests/Open Door And Inspection Lab")]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Build(); if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
        }
        private static GameObject Box(string name, Vector3 position, Vector3 size, Material material)
        {
            var o = GameObject.CreatePrimitive(PrimitiveType.Cube); o.name = name; o.transform.position = position; o.transform.localScale = size; o.GetComponent<Renderer>().sharedMaterial = material; return o;
        }
        private static Material MaterialAsset(string name, Shader shader, Color color)
        {
            var path = AssetFolder + "/" + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(shader) { name = name, color = color }; if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            AssetDatabase.CreateAsset(m, path); return m;
        }
        private static Mesh SheetMesh()
        {
            var m = new Mesh { name = "Two sided quest parchment" };
            m.vertices = new[] { new Vector3(-.35f,-.5f,-.003f),new Vector3(.35f,-.5f,-.003f),new Vector3(.35f,.5f,-.003f),new Vector3(-.35f,.5f,-.003f),new Vector3(-.35f,-.5f,.003f),new Vector3(.35f,-.5f,.003f),new Vector3(.35f,.5f,.003f),new Vector3(-.35f,.5f,.003f) };
            m.uv = new[] {Vector2.zero,Vector2.right,Vector2.one,Vector2.up,Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
            m.subMeshCount = 2; m.SetTriangles(new[] {0,2,1,0,3,2},0); m.SetTriangles(new[] {4,5,6,4,6,7},1); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
        [MenuItem("Dark Fantasy/Quests/Apply Approved Quest Drawing")]
        public static void ApplyApprovedDrawing()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before changing the quest paper assets.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(AssetFolder + "/Quest parchment.mat");
            if (material == null) throw new InvalidOperationException("Build the quest inspection lab first.");
            var drawing = ComposeApprovedDrawing();
            SetPaperMaterial(material, drawing);
            var paperSource = AssetDatabase.LoadAssetAtPath<Texture2D>(GuideFolder + "/QuestGuide_Paper.png");
            if (paperSource != null)
            {
                SetPaperMaterial(AssetDatabase.LoadAssetAtPath<Material>(AssetFolder + "/Parchment back.mat"), paperSource);
                SetPaperMaterial(AssetDatabase.LoadAssetAtPath<Material>(GuideFolder + "/QuestGuide_Back.mat"), paperSource);
            }
            var guideAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(GuideFolder + "/QuestGuide_Albedo.png");
            if (guideAlbedo != null) SetPaperMaterial(AssetDatabase.LoadAssetAtPath<Material>(GuideFolder + "/QuestGuide_Front.mat"), guideAlbedo);
            AssetDatabase.SaveAssets();
            Debug.Log("[DarkFantasy] Quest paper composed from separate drawing and paper sources; lab and dedicated guide outputs updated, material tints white.");
        }
        private static Texture2D ComposeApprovedDrawing()
        {
            string inkPath = AssetDatabase.LoadAssetAtPath<Texture2D>(GuideFolder + "/QuestGuide_Drawing.png") != null
                ? GuideFolder + "/QuestGuide_Drawing.png" : AssetFolder + "/QuestInkV3.png";
            PrepareSourceTexture(inkPath);
            var ink = AssetDatabase.LoadAssetAtPath<Texture2D>(inkPath);
            string generatedPaperPath = GuideFolder + "/QuestGuide_Paper.png";
            var parchment = AssetDatabase.LoadAssetAtPath<Texture2D>(generatedPaperPath);
            if (parchment != null) { PrepareSourceTexture(generatedPaperPath); parchment = AssetDatabase.LoadAssetAtPath<Texture2D>(generatedPaperPath); }
            else parchment = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetFolder + "/QuestParchmentBase.asset");
            if (parchment == null)
            {
                // Same authored paper pixels as the original DrawQuest, without its temporary diagram.
                parchment = new Texture2D(512, 768, TextureFormat.RGBA32, false) { name = "Quest parchment — editable base", filterMode = FilterMode.Bilinear };
                var pixels = new Color32[512 * 768];
                for (int y = 0; y < 768; y++) for (int x = 0; x < 512; x++)
                { byte shade = (byte)(196 + ((x * 17 + y * 31) % 13)); pixels[y * 512 + x] = new Color32(shade, (byte)(shade - 18), (byte)(shade - 51), 255); }
                parchment.SetPixels32(pixels); parchment.Apply(); AssetDatabase.CreateAsset(parchment, AssetFolder + "/QuestParchmentBase.asset");
            }
            var result = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetFolder + "/QuestDrawingV3.asset");
            if (result == null)
            { result = new Texture2D(ink.width, ink.height, TextureFormat.RGBA32, false) { name = "Approved quest drawing on parchment", filterMode = FilterMode.Bilinear }; AssetDatabase.CreateAsset(result, AssetFolder + "/QuestDrawingV3.asset"); }
            else if (result.width != ink.width || result.height != ink.height) result.Reinitialize(ink.width, ink.height, TextureFormat.RGBA32, false);
            var merged = new Color32[ink.width * ink.height]; var inkPixels = ink.GetPixels32();
            for (int y = 0; y < ink.height; y++) for (int x = 0; x < ink.width; x++)
            {
                Color stroke = inkPixels[y * ink.width + x];
                Color paperPixel = parchment.GetPixelBilinear((x + .5f) / ink.width, (y + .5f) / ink.height);
                Color pixel = Color.Lerp(paperPixel, new Color(stroke.r, stroke.g, stroke.b, 1), stroke.a); pixel.a = paperPixel.a;
                merged[y * ink.width + x] = pixel;
            }
            result.SetPixels32(merged); result.Apply(); EditorUtility.SetDirty(result);
            string guideAlbedoPath = GuideFolder + "/QuestGuide_Albedo.png";
            // Only the derived image is replaced; the drawing and generated paper remain editable sources.
            string guideAlbedoFile = Path.Combine(Path.GetDirectoryName(Application.dataPath), guideAlbedoPath);
            if (File.Exists(guideAlbedoFile))
            {
                File.WriteAllBytes(guideAlbedoFile, result.EncodeToPNG());
                AssetDatabase.ImportAsset(guideAlbedoPath, ImportAssetOptions.ForceUpdate);
                PrepareSourceTexture(guideAlbedoPath);
            }
            return result;
        }
        private static void SetPaperMaterial(Material material, Texture texture)
        {
            if (material == null || texture == null) return;
            material.mainTexture = texture;
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
            EditorUtility.SetDirty(material);
        }
        private static void PrepareSourceTexture(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Import the quest texture first: " + path);
            if (!importer.isReadable || importer.alphaSource != TextureImporterAlphaSource.FromInput || importer.textureCompression != TextureImporterCompression.Uncompressed || importer.npotScale != TextureImporterNPOTScale.None || importer.mipmapEnabled || !importer.alphaIsTransparency)
            {
                importer.isReadable = true; importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true; importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false; importer.npotScale = TextureImporterNPOTScale.None; importer.SaveAndReimport();
            }
        }
        private static Texture2D DrawQuest()
        {
            const int width = 512, height = 768; var t = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = "Necromancer quest — drawings only", filterMode = FilterMode.Bilinear };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++) for (int x = 0; x < width; x++) { byte shade = (byte)(196 + ((x * 17 + y * 31) % 13)); pixels[y * width + x] = new Color32(shade, (byte)(shade - 18), (byte)(shade - 51), 255); }
            t.SetPixels32(pixels);
            Action<int,int> dot = (x,y) => { for (int dx=-2;dx<=2;dx++) for(int dy=-2;dy<=2;dy++) if(x+dx>=0&&x+dx<width&&y+dy>=0&&y+dy<height) t.SetPixel(x+dx,y+dy,new Color(.16f,.12f,.08f)); };
            Action<int,int,int,int> line = (x1,y1,x2,y2) => { int steps=Mathf.Max(Mathf.Abs(x2-x1),Mathf.Abs(y2-y1)); for(int i=0;i<=steps;i++){float a=steps==0?0:(float)i/steps;dot(Mathf.RoundToInt(Mathf.Lerp(x1,x2,a)),Mathf.RoundToInt(Mathf.Lerp(y1,y2,a)));} };
            Action<int,int,int,int> oval = (x,y,rx,ry) => { for(int i=0;i<180;i++){float a=i*Mathf.PI/90;dot(x+Mathf.RoundToInt(Mathf.Cos(a)*rx),y+Mathf.RoundToInt(Mathf.Sin(a)*ry));} };
            Action<int,int,int> sheep = (x,y,s) => { oval(x,y,45*s,25*s);oval(x+48*s,y+3*s,18*s,22*s);line(x-28*s,y-20*s,x-30*s,y-48*s);line(x+22*s,y-20*s,x+23*s,y-48*s);line(x+44*s,y+21*s,x+30*s,y+32*s);dot(x+53*s,y+9*s); };
            // Three visual instructions: enclosure, held gaze, return to the door. No written answer.
            for(int x=65;x<470;x+=65) line(x,558,x,710);
            line(45,587,470,587);line(45,680,470,680); sheep(155,640,1); sheep(335,640,1);
            line(255,550,255,515);line(255,515,242,528);line(255,515,268,528);
            oval(255,409,71,70);line(197,448,158,475);line(158,475,187,416);line(314,448,353,475);line(353,475,324,416);
            oval(224,422,18,10);oval(286,422,18,10);line(216,422,233,422);line(277,422,294,422);
            line(234,380,255,372);line(255,372,278,380);
            line(78,346,135,388);line(135,388,185,401);line(185,401,173,369);line(173,369,137,363);
            line(432,346,375,388);line(375,388,325,401);line(325,401,337,369);line(337,369,373,363);
            line(255,320,255,285);line(255,285,242,298);line(255,285,268,298);
            sheep(145,177,1);line(250,177,287,177);line(287,177,276,188);line(287,177,276,166);
            line(325,87,325,240);line(325,240,430,240);line(430,240,430,87);line(430,87,325,87);oval(409,160,5,5);
            t.Apply(); return t;
        }
    }
}
