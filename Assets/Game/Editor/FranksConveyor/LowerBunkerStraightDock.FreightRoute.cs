using System.Linq;
using DarkFantasy.FranksConveyor;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class LowerBunkerStraightDock
    {
        private const float WestTransfer = -11f;
        private const float BackTrack = 26f;
        private const float PortalZ = 33.7f;
        private const float ApronEdge = 41.71f;

        public static void InstallFreightRoute(Scene scene)
        {
            var bunker = scene.GetRootGameObjects().Single(o => o.name == LowerBunkerPass.RootName).transform;
            var dock = Require(bunker, RootName);
            var markers = Require(dock, "Markers");
            var freight = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<ConveyorSorting>(true)).Single();
            var data = new SerializedObject(freight);
            var platform = (Transform)data.FindProperty("platform").objectReferenceValue;
            BindTransform(data, "carriageBody", Require(platform, "Straight Dock Carriage"));
            void Stop(string field, string name, float x, float z)
            {
                var marker = markers.Find(name);
                if (!marker) marker = Group(markers, name);
                marker.SetLocalPositionAndRotation(new Vector3(x, 0, z), FacePens);
                BindTransform(data, field, marker);
            }
            Stop("inspectionStop", "Inspection stop", IntakeX, RailZ);
            Stop("incomingStart", "Loaded mine siding", IntakeX, BackTrack);
            Stop("exitTurn", "Empty transfer", WestTransfer, RailZ);
            Stop("emptyExit", "Hidden return siding", WestTransfer, BackTrack);
            Move(platform, bunker.TransformPoint(new Vector3(IntakeX, 0, BackTrack)), FacePens);

            var pens = Require(dock, "Receiving pens");
            var anchors = ReadTransforms(data, "docks");
            var gates = ReadTransforms(data, "gates");
            var exits = ReadTransforms(data, "releasePoints");
            var thresholds = ReadTransforms(data, "penThresholds");
            var second = ReadTransforms(data, "secondPenSlots");
            for (int i = 0; i < anchors.Length; i++)
            {
                float x = DockX(i);
                var pen = pens.GetChild(i);
                pen.localPosition = new Vector3(x, 0, GateZ);
                Require(dock, Outfit + "/Pen environment " + (i+1)).localPosition = pen.localPosition;
                void At(Transform t, float positionX)
                {
                    var p = bunker.InverseTransformPoint(t.position);
                    p.x = positionX;
                    t.position = bunker.TransformPoint(p);
                }
                At(anchors[i], x);
                At(gates[i], x - GateWidth / 2);
                At(thresholds[i], x);
                At(exits[i], x - (i is 1 or 3 ? .85f : 0f));
                At(second[i], x + .85f);
            }
            data.ApplyModifiedPropertiesWithoutUndo();
            var hall = Require(dock, "Working deck");
            var track = Require(dock, "Straight freight track");
            // Remove the superseded straight track and its obsolete water-line guards in this authored area.
            foreach (Transform t in hall.Cast<Transform>().ToArray())
                if (t.name is "Level pier" or "Stone pier" or "Dispatcher curb" or "Dispatcher curb post"
                    or "Dispatcher handrail" or "End of track" or "North retaining wall")
                    Object.DestroyImmediate(t.gameObject);
            foreach (Transform t in track.Cast<Transform>().ToArray())
                if (t.name is "Iron runner" or "Rail sleeper" or "Overhead guide" or "Guide wall strap" or "Runner stop plate")
                    Object.DestroyImmediate(t.gameObject);
            foreach (Transform t in Require(dock, "Water edges").Cast<Transform>().ToArray())
                Object.DestroyImmediate(t.gameObject);
            var roof = Require(hall, "Low saloon vault");
            roof.localPosition = new Vector3(7.52f, 4.66f, 36.67f);
            roof.localScale = new Vector3(41.7f, .45f, 11.54f);

            var steel = new InspectionSteel();
            var tile = PackTile("Kenney fitted stone", StonePack+"floor_stone.png", new RectInt(0,0,64,64));
            var stone = MetalMaterial("Freight platform stone", tile, new Color(.60f,.61f,.60f), 0, .19f);
            if (!track.Find("Freight bridges"))
            {
                var assembly = Group(track, "Freight bridges");
                BuildFreightBridges(assembly, steel, stone);
                foreach (float x in new[]{IntakeX, WestTransfer})
                    BuildShaftMouth(assembly, platform, x, steel, stone);
            }
            InstallFreightCistern(scene);
            UpdateSelectorScale();
            var hardware = dock.GetComponentInChildren<LowerDockHardware>(true);
            var signs = new SerializedObject(hardware);
            for (int i=0; i<signs.FindProperty("signs").arraySize; i++)
            {
                var sign = (TMP_Text)signs.FindProperty("signs").GetArrayElementAtIndex(i).objectReferenceValue;
                if (!sign || sign.name != "Bolt engraving") continue;
                sign.text = "СЕРВИС";
                signs.FindProperty("russianSigns").GetArrayElementAtIndex(i).stringValue = "СЕРВИС";
                signs.FindProperty("englishSigns").GetArrayElementAtIndex(i).stringValue = "SERVICE";
            }
            signs.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static void BuildFreightBridges(Transform assembly, InspectionSteel s, Material stone)
        {
            // Separate bearing decks leave open water directly under the wagon bridge.
            Deck(assembly, "Pen foundations", DockX(4)-2.70f, DockX(0)+2.70f, PenBackZ-.22f, GateZ+.43f, stone);
            Deck(assembly, "Inspection landing", 23.27f, DeckMaxX, DeckMinZ, DeckJointZ, stone);
            Deck(assembly, "Dispatch lip", -15.45f, 23.27f, ApronEdge, DeckJointZ, stone);
            for (int i=0; i<5; i++)
            {
                float x = DockX(i);
                foreach(float z in new[]{PenBackZ+.22f, GateZ-.2f})
                    Block(assembly,"Pen pier",new Vector3(x,-1.5f,z),new Vector3(.78f,2.72f,.71f),stone,false);
            }
            Weldment(assembly, "Freight bridge ironwork", mesh =>
            {
                void Span(float a, float b, float z)
                {
                    float mid = (a+b)*.5f;
                    foreach(float dz in new[]{-.92f,.92f})
                    {
                        Panel(mesh,new Vector3(mid,-.21f,z+dz),new Vector3(b-a,.48f,.16f),s.Plate);
                        Panel(mesh,new Vector3(mid,.058f,z+dz),new Vector3(b-a,.075f,.12f),s.Edge);
                    }
                    for(float x=a+.24f; x<b; x+=.83f)
                        Panel(mesh,new Vector3(x,-.14f,z),new Vector3(.14f,.12f,2.18f),s.Edge);
                }
                Span(WestTransfer-1.1f,IntakeX+1.1f,RailZ);
                Span(WestTransfer-1.1f,IntakeX+1.1f,BackTrack);
                foreach(float x in new[]{WestTransfer,IntakeX})
                {
                    float mid=(RailZ+BackTrack)*.5f;
                    foreach(float dx in new[]{-.92f,.92f})
                    {
                        Panel(mesh,new Vector3(x+dx,-.20f,mid),new Vector3(.16f,.42f,RailZ-BackTrack),s.Plate);
                        Panel(mesh,new Vector3(x+dx,.050f,mid),new Vector3(.11f,.065f,RailZ-BackTrack),s.Edge);
                    }
                    for(float z=BackTrack+1.65f; z<RailZ-1.1f; z+=.83f)
                        Panel(mesh,new Vector3(x,-.14f,z),new Vector3(2.18f,.12f,.14f),s.Edge);
                }
                // Knee-height edge along the work aisle, with broad openings below eye level.
                const float end = 23.25f, first = -15.4f;
                Panel(mesh,new Vector3((first+end)/2,.48f,ApronEdge+.04f),new Vector3(end-first,.058f,.067f),s.Edge);
                for(float x=first+.12f; x<end; x+=2.4f)
                    Panel(mesh,new Vector3(x,.24f,ApronEdge+.04f),new Vector3(.065f,.49f,.065f),s.Plate);
            });
            IronCollider(assembly,new Vector3(3.925f,.265f,ApronEdge+.04f),new Vector3(38.65f,.53f,.10f));
            // The rear side of each pen and the two portal shoulders conceal the return gallery.
            WallStrip(assembly, "Pen retaining masonry", WestTransfer+1.88f, IntakeX-1.88f, PenBackZ, stone);
            WallStrip(assembly, "West tunnel shoulder", -16.95f, WestTransfer-1.88f, PenBackZ, stone);
            WallStrip(assembly, "Booth tunnel shoulder", IntakeX+1.88f, DeckMaxX, PenBackZ, stone);
            WallStrip(assembly, "Return gallery back wall", WestTransfer-2.0f, IntakeX+2.0f, BackTrack-2.02f, stone);
            float back = BackTrack-2.02f;
            foreach(float x in new[]{WestTransfer-1.99f,IntakeX+1.99f})
                Block(assembly,"Return gallery side",new Vector3(x,2.24f,(back+PenBackZ)/2),
                    new Vector3(.20f,4.52f,PenBackZ-back+.25f),stone);
            Block(assembly,"Return gallery soffit",new Vector3((WestTransfer+IntakeX)/2,4.45f,(back+PenBackZ)/2),
                new Vector3(IntakeX-WestTransfer+4.06f,.35f,PenBackZ-back+.38f),stone);
        }

        // May also be applied on its own to an already generated straight dock.
        public static void InstallFreightCistern(Scene scene)
        {
            if (scene.path != FranksConveyorBuilder.ScenePath || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new System.InvalidOperationException("The freight cistern belongs to FranksConveyor in edit mode.");
            var bunker = scene.GetRootGameObjects().Single(o => o.name == LowerBunkerPass.RootName).transform;
            var bridge = Require(bunker, RootName + "/Straight freight track/Freight bridges");
            var basin = Require(bunker, "03 | Water hall and two tiers of pens/Cistern water");
            var tile = PackTile("Kenney cistern water", StonePack + "floor_ground_water.png", new RectInt(0, 0, 64, 64));
            var water = MetalMaterial("Cistern water at freight pier", tile, new Color(.70f, .76f, .80f), .08f, .64f);
            water.SetTextureScale("_BaseMap", new Vector2(basin.localScale.x / 3.2f, basin.localScale.z / 3.2f));
            EditorUtility.SetDirty(water);
            basin.GetComponent<Renderer>().sharedMaterial = water;
            var steel = new InspectionSteel();
            var stone = Load<Material>(PrefabFolder + "/Freight platform stone.mat");
            Weldment(bridge, "Freight bridge trestles", frame =>
            {
                for (int i = 0; i < 5; i++)
                {
                    float x = DockX(i) - .82f;
                    // Each bearing touches the main runner's lower flange. The piles continue under the water.
                    foreach (float z in new[] {RailZ - .92f, RailZ + .92f})
                    {
                        Panel(frame, new Vector3(x, -2.02f, z), new Vector3(.45f, 2.88f, .42f), stone);
                        Panel(frame, new Vector3(x, -.508f, z), new Vector3(.62f, .144f, .50f), steel.Edge);
                    }
                    Panel(frame, new Vector3(x, -1.92f, RailZ), new Vector3(.33f, .24f, 2.12f), steel.Plate);
                }
            });

            // As on the pier above, the warm light has a physical lamp. Mount these clear of both
            // rails beneath the dispatch lip; the cage and Watcher pass above the brackets.
            var lampPrefab = Load<GameObject>(PrefabFolder + "/Caged lantern.prefab");
            foreach (int dock in new[] {0, 2, 4})
            {
                float x = DockX(dock);
                string name = "Cistern inspection lamp " + (dock + 1);
                var lamp = bridge.Find(name);
                if (!lamp)
                {
                    var bracket = Block(bridge, name + " bracket", new Vector3(x, -.32f, ApronEdge - .07f),
                        new Vector3(.11f, .12f, .57f), steel.Plate, false);
                    Block(bracket.parent, name + " hanger", new Vector3(x, -.51f, ApronEdge - .31f),
                        new Vector3(.048f, .36f, .048f), steel.Edge, false);
                    lamp = PlacePrefab(lampPrefab, bridge, new Vector3(x, -.84f, ApronEdge - .31f));
                    lamp.name = name;
                    lamp.localScale = Vector3.one * .81f;
                }
                var point = lamp.GetComponent<Light>();
                point.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(point);
                // Confine the cistern light to the water and foundations; the inspection cage is above it.
                var shade = lamp.Find("Downward water light");
                if (!shade) shade = Group(lamp, "Downward water light");
                shade.localRotation = Quaternion.LookRotation(new Vector3(0, -1, -.26f), Vector3.forward);
                var bulb = shade.GetComponent<Light>();
                if (!bulb) bulb = shade.gameObject.AddComponent<Light>();
                bulb.type = LightType.Spot;
                bulb.color = point.color;
                bulb.spotAngle = 128f;
                bulb.innerSpotAngle = 75f;
                bulb.range = 8.1f;
                bulb.intensity = 7f;
            }
            InstallCisternRipples(bridge, basin.localPosition.y + basin.localScale.y * .5f + .018f, tile);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static void InstallCisternRipples(Transform bridge, float y, Texture2D mask)
        {
            const string name = "Cistern surface ripples";
            string path = PrefabFolder + "/" + name;
            var material = AssetDatabase.LoadAssetAtPath<Material>(path + ".mat");
            if (!material)
            {
                material = new Material(Load<Material>("Assets/Game/Art/WaterCliffWaves/OpenWaterOverlay.mat")) {name = name};
                AssetDatabase.CreateAsset(material, path + ".mat");
            }
            material.SetTexture("_Masks", mask);
            material.SetFloat("_Scale", 2.2f);
            material.SetFloat("_Speed", .48f);
            material.SetFloat("_FoamAmount", .21f);
            material.SetFloat("_RippleAmount", .72f);
            material.SetFloat("_Opacity", .65f);
            EditorUtility.SetDirty(material);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path + ".asset");
            if (!mesh)
            {
                // This level's ripple shader uses shoreline-distance UVs in metres for edge fading.
                // The bridge looks into the middle of the cistern, away from the shoreline foam.
                float left = -15.38f, right = 23.31f, near = GateZ + .30f, far = ApronEdge + .08f;
                mesh = new Mesh {name = name,
                    vertices = new[] {new Vector3(left,0,near),new Vector3(left,0,far),new Vector3(right,0,far),new Vector3(right,0,near)},
                    uv = new[] {new Vector2(16,20),new Vector2(16,26),new Vector2(55,26),new Vector2(55,20)},
                    triangles = new[] {0,1,2,0,2,3}};
                mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh,path + ".asset");
            }
            var surface = bridge.Find(name);
            if (!surface) surface = Group(bridge,name);
            surface.localPosition = Vector3.up * y;
            if (!surface.TryGetComponent<MeshFilter>(out var filter)) filter = surface.gameObject.AddComponent<MeshFilter>();
            if (!surface.TryGetComponent<MeshRenderer>(out var renderer)) renderer = surface.gameObject.AddComponent<MeshRenderer>();
            filter.sharedMesh = mesh;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static void WallStrip(Transform root, string name, float left, float right, float z, Material stone)
        {
            Block(root,name,new Vector3((left+right)/2,2.25f,z),new Vector3(right-left,4.50f,.38f),stone);
        }

        private static void BuildShaftMouth(Transform root, Transform platform, float x, InspectionSteel s, Material stone)
        {
            var portal = Group(root, x==IntakeX ? "Intake shaft" : "Return shaft", new Vector3(x,0,PortalZ));
            const float rear = BackTrack-PortalZ+1.78f, front = 1.06f;
            foreach (float side in new[]{-1.89f,1.89f})
                Block(portal,"Cut rock reveal",new Vector3(side,2.08f,(rear+front)/2),
                    new Vector3(.22f,4.16f,front-rear),stone);
            Block(portal,"Lined portal roof",new Vector3(0,4.20f,(rear+front)/2),new Vector3(3.99f,.35f,front-rear),stone);
            var leaf = Group(portal,"Drop gate");
            Block(leaf,"Sliding iron partition",new Vector3(0,1.55f,0),new Vector3(3.70f,3.13f,.085f),s.Plate,false);
            foreach(float y in new[]{.16f,.87f,1.62f,2.36f,3.04f})
                Block(leaf,"Rib",new Vector3(0,y,.057f),new Vector3(3.65f,.045f,.045f),s.Edge,false);
            Block(portal,"Head casing",new Vector3(0,3.59f,.05f),new Vector3(3.86f,1.03f,.23f),s.Plate);
            var gate=portal.gameObject.AddComponent<FreightTunnelGate>();
            var obj=new SerializedObject(gate);
            BindTransform(obj,"carriage",platform);
            BindTransform(obj,"leaf",leaf);
            obj.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EngraveStops(Transform root, Vector3 centre, Materials m)
        {
            for(int stop=0; stop<6; stop++)
            {
                float angle=(-52 + stop*20.8f)*Mathf.Deg2Rad;
                var point=centre+new Vector3(Mathf.Sin(angle)*.25f,Mathf.Cos(angle)*.25f,-.038f);
                if (stop==0)
                {
                    // A magnifying glass remains legible in either language.
                    if (root.Find("Inspection mark")) continue;
                    var mark=Group(root,"Inspection mark",point);
                    const float r=.024f;
                    for(int j=0;j<8;j++)
                    {
                        float a=j*Mathf.PI/4,b=(j+1)*Mathf.PI/4;
                        Rod(mark,"Lens rim",new Vector3(Mathf.Cos(a)*r,Mathf.Sin(a)*r,0),
                            new Vector3(Mathf.Cos(b)*r,Mathf.Sin(b)*r,0),.0045f,m.Iron);
                    }
                    Rod(mark,"Handle",new Vector3(.017f,-.017f,0),new Vector3(.041f,-.041f,0),.006f,m.Iron);
                    continue;
                }
                var label=root.Find("Dock "+stop);
                if(label) label.localPosition=point;
                else Label(root,"Dock "+stop,stop.ToString(),point,0,.44f,m);
            }
        }

        private static void UpdateSelectorScale()
        {
            string path=PrefabFolder+"/Five-position freight selector.prefab";
            var prefab=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var quadrant=Require(prefab.transform,"Milled quadrant");
                quadrant.GetComponent<MeshFilter>().sharedMesh=NotchedSector();
                EngraveStops(prefab.transform,quadrant.localPosition,new Materials(true));
                PrefabUtility.SaveAsPrefabAsset(prefab,path);
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
        }
    }
}
