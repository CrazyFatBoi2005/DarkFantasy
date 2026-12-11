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
        private const float ApronWest = -15.45f;
        private const float ApronEast = 23.27f;
        private const string CisternDressing = "Cistern waterline and coping";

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
                if (t.name != CisternDressing) Object.DestroyImmediate(t.gameObject);
            var roof = Require(hall, "Low saloon vault");
            roof.localPosition = new Vector3(7.52f, 4.66f, 36.67f);
            roof.localScale = new Vector3(41.7f, .45f, 11.54f);

            var steel = new InspectionSteel();
            var tile = PackTile("Kenney fitted stone", StonePack+"floor_stone.png", new RectInt(0,0,64,64));
            var stone = MetalMaterial("Freight platform stone", tile, new Color(.60f,.61f,.60f), 0, .19f);
            var assembly = track.Find("Freight bridges");
            if (!assembly)
            {
                assembly = Group(track, "Freight bridges");
                BuildFreightBridges(assembly, steel, stone);
                foreach (float x in new[]{IntakeX, WestTransfer})
                    BuildShaftMouth(assembly, platform, x, steel, stone);
            }
            FitFreightShaftPortals(assembly,steel);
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
            Deck(assembly, "Inspection landing", ApronEast, DeckMaxX, DeckMinZ, DeckJointZ, stone);
            Deck(assembly, "Dispatch lip", ApronWest, ApronEast, ApronEdge, DeckJointZ, stone);
            for (int i=0; i<5; i++)
            {
                float x = DockX(i);
                foreach(float z in new[]{PenBackZ+.22f, GateZ-.2f})
                    Block(assembly,"Pen pier",new Vector3(x,-1.5f,z),new Vector3(.78f,2.72f,.71f),stone,false);
            }
            Weldment(assembly, "Freight bridge ironwork", mesh => FreightIronwork(mesh, s));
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

        private static void FreightIronwork(Transform mesh, InspectionSteel s)
        {
            const float start = WestTransfer-1.1f, end = IntakeX+1.1f;
            foreach (float z in new[]{RailZ,BackTrack})
                FreightSpan(Group(mesh,"Longitudinal track",new Vector3(start,0,z)),
                    end-start,.24f,0f,.058f,.075f,.12f,s);
            foreach (float x in new[]{WestTransfer,IntakeX})
                FreightSpan(Group(mesh,"Transfer track",new Vector3(x,0,BackTrack),-90),
                    RailZ-BackTrack,1.65f,1.1f,.05f,.065f,.11f,s);

            // The west end turns in place. The east end crosses on fixed rails.
            foreach (float z in new[]{RailZ,BackTrack})
                TurntableBed(mesh,new Vector3(WestTransfer,0,z),s);
            foreach (float z in new[]{RailZ-.92f,BackTrack+.92f})
                foreach (float side in new[]{-.92f,.92f})
                    Panel(mesh,new Vector3(IntakeX+side,-.052f,z),new Vector3(.46f,.11f,.46f),s.Edge);

            // Knee-height edge along the work aisle, with broad openings below eye level.
            const float guardEnd = 23.25f, guardStart = -15.4f;
            Panel(mesh,new Vector3((guardStart+guardEnd)/2,.48f,ApronEdge+.04f),
                new Vector3(guardEnd-guardStart,.058f,.067f),s.Edge);
            for(float x=guardStart+.12f; x<guardEnd; x+=2.4f)
                Panel(mesh,new Vector3(x,.24f,ApronEdge+.04f),new Vector3(.065f,.49f,.065f),s.Plate);
        }

        private static void FreightSpan(Transform span, float length, float firstSleeper, float endInset,
            float crownY, float crownHeight, float crownWidth, InspectionSteel s)
        {
            const float gaugeHalf = .92f;
            int railCount = Mathf.CeilToInt(length / 3.32f);
            float railLength = length / railCount;
            foreach(float z in new[]{-gaugeHalf,gaugeHalf})
            {
                Panel(span,new Vector3(length*.5f,-.21f,z),new Vector3(length,.48f,.16f),s.Plate);
                Panel(span,new Vector3(length*.5f,-.401f,z),new Vector3(length,.078f,.239f),s.Edge);
                for(int rail=0; rail<railCount; rail++)
                {
                    float start = rail*railLength;
                    Panel(span,new Vector3(start+railLength*.5f,crownY,z),
                        new Vector3(railLength-.015f,crownHeight,crownWidth),s.Edge);
                    if (rail > 0) RailSplice(span,start,z,s);
                }
            }
            for(float x=firstSleeper; x<length-endInset; x+=.83f)
            {
                Panel(span,new Vector3(x,-.14f,0),new Vector3(.18f,.12f,2.18f),s.Plate);
                foreach(float z in new[]{-gaugeHalf,gaugeHalf})
                {
                    Panel(span,new Vector3(x,-.065f,z),new Vector3(.238f,.042f,.395f),s.Edge);
                    Panel(span,new Vector3(x,-.014f,z+Mathf.Sign(z)*.139f),
                        new Vector3(.076f,.073f,.081f),s.Plate);
                }
            }
        }

        private static void RailSplice(Transform span, float x, float railZ, InspectionSteel s)
        {
            foreach(float side in new[]{-1f,1f})
            {
                float z=railZ+side*.093f;
                Panel(span,new Vector3(x,-.089f,z),new Vector3(.425f,.144f,.034f),s.Edge);
                foreach(float offset in new[]{-.131f,.131f})
                    Rod(span,"Rail splice bolt",new Vector3(x+offset,-.089f,z),
                        new Vector3(x+offset,-.089f,z+side*.036f),.027f,s.Plate);
            }
        }

        private static void TurntableBed(Transform mesh, Vector3 at, InspectionSteel s)
        {
            // Below the existing running faces and clear of the dispatch deck lip.
            Primitive(mesh,"Turntable bearing",PrimitiveType.Cylinder,at+Vector3.down*.31f,
                new Vector3(3.25f,.11f,3.25f),s.Plate,false);
            Primitive(mesh,"Turntable rim",PrimitiveType.Cylinder,at+Vector3.down*.18f,
                new Vector3(3.17f,.04f,3.17f),s.Edge,false);
            Primitive(mesh,"Turntable bed",PrimitiveType.Cylinder,at+Vector3.down*.12f,
                new Vector3(2.78f,.034f,2.78f),s.Plate,false);
            Primitive(mesh,"Centre bearing cover",PrimitiveType.Cylinder,at+Vector3.down*.068f,
                new Vector3(.52f,.021f,.52f),s.Edge,false);
            foreach (float side in new[]{-1f,1f})
                foreach (float cross in new[]{-1f,1f})
                    Rod(mesh,"Turntable rim fixing",at+new Vector3(side*1.035f,-.148f,cross*1.035f),
                        at+new Vector3(side*1.035f,-.113f,cross*1.035f),.065f,s.Edge);
        }

        private static void FreightTrestles(Transform frame, InspectionSteel s, Material stone)
        {
            for (int i=0; i<5; i++)
            {
                float x = DockX(i)-.82f;
                foreach (float z in new[]{RailZ-.92f,RailZ+.92f})
                {
                    Panel(frame,new Vector3(x,-2.02f,z),new Vector3(.45f,2.88f,.42f),stone);
                    Panel(frame,new Vector3(x,-.508f,z),new Vector3(.66f,.144f,.55f),s.Edge);
                    Panel(frame,new Vector3(x,-.78f,z),new Vector3(.485f,.145f,.455f),s.Plate);
                }
                Panel(frame,new Vector3(x,-1.92f,RailZ),new Vector3(.33f,.24f,2.12f),s.Plate);
                foreach (float sign in new[]{-1f,1f})
                    Rod(frame,"Trestle diagonal",new Vector3(x,-.59f,RailZ+sign*.84f),
                        new Vector3(x,-1.22f,RailZ+sign*.21f),.055f,s.Edge);
                Panel(frame,new Vector3(x,-1.26f,RailZ),new Vector3(.20f,.14f,1.94f),s.Plate);
            }
            foreach(float x in new[]{WestTransfer,IntakeX})
            {
                const float crossZ = PortalZ+2.5f;
                foreach(float side in new[]{-.92f,.92f})
                {
                    Panel(frame,new Vector3(x+side,-2.06f,crossZ),new Vector3(.48f,2.90f,.45f),stone);
                    Panel(frame,new Vector3(x+side,-.52f,crossZ),new Vector3(.55f,.17f,.66f),s.Edge);
                }
                Panel(frame,new Vector3(x,-.85f,crossZ),new Vector3(2.13f,.19f,.42f),s.Plate);
            }
            foreach(float z in new[]{RailZ,BackTrack})
            {
                var at = new Vector3(WestTransfer,-1.58f,z);
                Primitive(frame,"Turntable masonry pier",PrimitiveType.Cylinder,at,
                    new Vector3(1.34f,1.28f,1.34f),stone,false);
                Primitive(frame,"Turntable seat",PrimitiveType.Cylinder,at+Vector3.up*1.21f,
                    new Vector3(1.65f,.11f,1.65f),s.Edge,false);
            }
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
            var steel = new InspectionSteel();
            var stone = Load<Material>(PrefabFolder + "/Freight platform stone.mat");
            Weldment(bridge, "Freight bridge trestles", frame => FreightTrestles(frame, steel, stone));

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
            FitCisternWaterAndEdge(bunker, bridge, basin, tile, stone);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static void FitCisternWaterAndEdge(Transform bunker, Transform bridge, Transform basin, Texture2D tile, Material stone)
        {
            var deepWater = new Color(.69f,.67f,.65f);
            var water = MetalMaterial("Cistern water at freight pier",tile,deepWater,.08f,.57f);
            water.SetColor("_BaseColor",deepWater);
            water.SetFloat("_Smoothness",.57f);
            water.SetTextureScale("_BaseMap",new Vector2(basin.localScale.x/3.2f,basin.localScale.z/3.2f));
            EditorUtility.SetDirty(water);
            basin.GetComponent<Renderer>().sharedMaterial = water;

            float waterY = bunker.InverseTransformPoint(basin.GetComponent<Renderer>().bounds.max).y;
            InstallCisternRipples(bridge,waterY+.018f,tile);
            var coping = Load<Material>(PrefabFolder+"/Split ashlar.mat");
            var wetTint = new Color(.40f,.43f,.41f);
            var wet = MetalMaterial("Cistern wet foundation stone",stone.GetTexture("_BaseMap") as Texture2D,
                wetTint,0,.42f);
            wet.SetColor("_BaseColor",wetTint);
            EditorUtility.SetDirty(wet);
            var edges = Require(bunker,RootName+"/Water edges");
            var dressing = Weldment(edges,CisternDressing,mesh=>CisternEdgeMesh(mesh,waterY,coping,stone,wet));
            dressing.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static void CisternEdgeMesh(Transform mesh, float waterY, Material coping, Material stone, Material wet)
        {
            // Coping projects over the lip. Only its thin surface sits above the existing walk plane.
            const int stones = 29;
            float step = (ApronEast-ApronWest)/stones;
            for(int i=0; i<stones; i++)
            {
                float x = ApronWest+(i+.5f)*step;
                float face = ApronEdge+(i%3-1)*.012f;
                Panel(mesh,new Vector3(x,-.036f,face+.074f),new Vector3(step-.012f,.084f,.326f),coping);
                Panel(mesh,new Vector3(x,-.223f,face+.038f),new Vector3(step-.020f,.28f,.188f),stone);
            }

            void TideMark(float x,float z,float width,float depth)
            {
                const float submerged = .045f;
                float height = .155f + Mathf.Sin(x*2.38f+z*.61f)*.027f;
                Panel(mesh,new Vector3(x,waterY+(height-submerged)*.5f,z),
                    new Vector3(width+.012f,height+submerged,depth+.012f),wet);
                // Broken dark contact ribbons lie below the existing animated ripple surface.
                Panel(mesh,new Vector3(x-width*.06f,waterY+.010f,z+depth*.5f+.027f),
                    new Vector3(width*.9f,.006f,.070f),wet);
                Panel(mesh,new Vector3(x+width*.5f+.025f,waterY+.010f,z-depth*.12f),
                    new Vector3(.063f,.006f,depth*.66f),wet);
            }
            for(int i=0; i<5; i++)
                foreach(float z in new[]{RailZ-.92f,RailZ+.92f})
                    TideMark(DockX(i)-.82f,z,.45f,.42f);
            foreach(float x in new[]{WestTransfer,IntakeX})
                foreach(float side in new[]{-.92f,.92f})
                    TideMark(x+side,PortalZ+2.5f,.48f,.45f);
            foreach(float z in new[]{RailZ,BackTrack})
            {
                var at = new Vector3(WestTransfer,waterY,z);
                Primitive(mesh,"Damp turntable foot",PrimitiveType.Cylinder,at+Vector3.up*.061f,
                    new Vector3(1.354f,.103f,1.354f),wet,false);
                Primitive(mesh,"Turntable water contact",PrimitiveType.Cylinder,at+Vector3.up*.010f,
                    new Vector3(1.48f,.004f,1.48f),wet,false);
            }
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
            material.SetFloat("_Speed", .32f);
            material.SetFloat("_FoamAmount", .13f);
            material.SetFloat("_RippleAmount", .54f);
            material.SetFloat("_Opacity", .58f);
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

        private static void FitFreightShaftPortals(Transform assembly, InspectionSteel steel)
        {
            var ashlar = Load<Material>(PrefabFolder+"/Split ashlar.mat");
            var copper = Load<Material>(PrefabFolder+"/Brass 805b56 64.mat");
            var intake = Require(assembly,"Intake shaft");
            var exit = Require(assembly,"Return shaft");
            Weldment(assembly,"Freight shaft portals",mesh =>
            {
                DressShaft(mesh,intake.localPosition,1,steel,ashlar,copper);
                DressShaft(mesh,exit.localPosition,-1,steel,ashlar,steel.Edge);
            });
            var lantern = Load<GameObject>(PrefabFolder+"/Caged lantern.prefab");
            FitShaftLantern(intake,lantern,1);
            FitShaftLantern(exit,lantern,-1);
        }

        private static void FitShaftLantern(Transform shaft, GameObject prefab, int direction)
        {
            var lamp = shaft.Find("Threshold lantern");
            if (!lamp)
            {
                lamp = PlacePrefab(prefab,shaft,Vector3.zero);
                lamp.name = "Threshold lantern";
            }
            lamp.localPosition = new Vector3(-direction*1.23f,3.39f,1.53f);
            lamp.localScale = Vector3.one*.72f;
            PrefabUtility.RecordPrefabInstancePropertyModifications(lamp);
        }

        private static void DressShaft(Transform mesh, Vector3 origin, int direction, InspectionSteel steel,
            Material stone, Material marking)
        {
            var portal = Group(mesh,"Shaft face",origin);
            // The new cheeks sit outside the original 3.56 m opening. The drop gate stays behind this face.
            foreach(float side in new[]{-1f,1f})
            {
                for(int course=0; course<5; course++)
                {
                    float width = course%2==0 ? .395f : .35f;
                    Panel(portal,new Vector3(side*(1.79f+width*.5f),.38f+course*.765f,1.115f),
                        new Vector3(width,.744f,.29f),stone);
                }
                Panel(portal,new Vector3(side*1.867f,1.86f,1.278f),new Vector3(.135f,3.58f,.10f),steel.Plate);
                Panel(portal,new Vector3(side*1.833f,1.82f,1.335f),new Vector3(.052f,3.45f,.030f),steel.Edge);
                foreach(float y in new[]{.36f,1.75f,3.16f})
                {
                    Panel(portal,new Vector3(side*1.923f,y,1.299f),new Vector3(.29f,.15f,.074f),steel.Edge);
                    Rod(portal,"Portal strap rivet",new Vector3(side*1.983f,y,1.333f),
                        new Vector3(side*1.983f,y,1.367f),.032f,steel.Plate);
                }
                Panel(portal,new Vector3(side*2.035f,-1.34f,1.055f),new Vector3(.48f,2.74f,.49f),stone);
                Panel(portal,new Vector3(side*2.035f,.016f,1.072f),new Vector3(.50f,.19f,.56f),steel.Plate);
            }
            Panel(portal,new Vector3(0,3.949f,1.112f),new Vector3(4.32f,.504f,.324f),stone);
            Panel(portal,new Vector3(0,3.741f,1.291f),new Vector3(4.08f,.20f,.095f),steel.Plate);
            Panel(portal,new Vector3(0,3.668f,1.347f),new Vector3(3.91f,.047f,.028f),steel.Edge);
            Panel(portal,new Vector3(0,3.927f,1.299f),new Vector3(1.83f,.378f,.091f),steel.Plate);
            Panel(portal,new Vector3(0,4.104f,1.354f),new Vector3(1.76f,.035f,.032f),steel.Edge);
            float lampX = -direction*1.23f;
            Panel(portal,new Vector3(lampX,3.699f,1.437f),new Vector3(.12f,.09f,.28f),steel.Plate);
            Panel(portal,new Vector3(lampX,3.614f,1.53f),new Vector3(.037f,.20f,.037f),steel.Edge);

            // The lintel repeats the track marker as a diagram of an arrow crossing a threshold.
            float symbolZ = 1.36f;
            Panel(portal,new Vector3(-.48f,3.93f,symbolZ),new Vector3(.046f,.278f,.024f),steel.Edge);
            Panel(portal,new Vector3(-.33f,4.051f,symbolZ),new Vector3(.30f,.037f,.024f),steel.Edge);
            Panel(portal,new Vector3(-.33f,3.810f,symbolZ),new Vector3(.30f,.037f,.024f),steel.Edge);
            var icon = Group(portal,"Threshold direction diagram",new Vector3(.15f,3.929f,symbolZ));
            icon.localRotation = Quaternion.LookRotation(Vector3.right*direction,Vector3.forward);
            FreightDirectionArrow(icon,.59f,.26f,.039f,marking);

            // A low service plate bridges two existing sleepers. Its arrow shows the actual travel axis.
            Panel(portal,new Vector3(0,-.085f,1.835f),new Vector3(1.79f,.051f,1.19f),steel.Plate);
            foreach(float x in new[]{-.79f,.79f})
                Panel(portal,new Vector3(x,-.050f,1.835f),new Vector3(.073f,.031f,1.16f),steel.Edge);
            var route = Group(portal,"Axial rail marker",new Vector3(0,-.053f,1.835f),direction==1?0:180);
            FreightDirectionArrow(route,.85f,.62f,.087f,marking);
        }

        private static void FreightDirectionArrow(Transform mark, float length, float width, float stroke, Material metal)
        {
            float half = length*.5f;
            Panel(mark,new Vector3(0,0,-half*.36f),new Vector3(stroke,.016f,length*.64f),metal);
            foreach(float side in new[]{-1f,1f})
            {
                var segment = new Vector3(side*width*.5f,0,-half*.88f);
                var piece = Block(mark,"Chevron",new Vector3(0,0,half)+segment*.5f,
                    new Vector3(stroke,.016f,segment.magnitude+stroke*.5f),metal,false);
                piece.localRotation = Quaternion.LookRotation(segment,Vector3.up);
            }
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
