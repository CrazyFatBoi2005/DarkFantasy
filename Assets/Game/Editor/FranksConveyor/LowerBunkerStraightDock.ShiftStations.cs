using System;
using System.Collections.Generic;
using System.Linq;
using DarkFantasy.FranksConveyor;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static partial class LowerBunkerStraightDock
    {
        private const string Outfit = "First shift equipment";
        private const string Interior = "Assets/Game/Art/FranksFarmArchitecture/HouseInteriorR1/Prefabs/";
        private static void DressShift(Scene scene, Transform lower)
        {
            var dock = Require(lower, RootName);
            var existing = dock.Find(Outfit);
            if (existing)
            {
                FinishFirstDuty(scene, existing);
                return;
            }
            var all = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<ConveyorInteraction>(true)).ToArray();
            Transform Control(FarmAction a) => all.Single(c => c.Action == a).transform;
            var level = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<ConveyorLevel>(true)).Single();
            var sorting = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<ConveyorSorting>(true)).Single();
            var root = Group(dock, Outfit);
            var m = new Materials(true);
            var hardware = root.gameObject.AddComponent<LowerDockHardware>();
            var data = new SerializedObject(hardware);
            Assign(data,"level",level); Assign(data,"sorting",sorting);
            var translations = new List<(TMP_Text text,string ru,string en)>();
            void Sign(Transform parent,string name,string ru,string en,Vector3 pos,float yaw,float size)
            { translations.Add((Label(parent,name,ru,pos,yaw,size,m),ru,en)); }
            void Existing(string path,string ru,string en)
            {
                var text=Require(dock,path).GetComponent<TMP_Text>(); text.text=ru; translations.Add((text,ru,en));
            }
            Existing("Inspection booth/Inspection sign","ОСМОТР","INSPECTION");
            Existing("Dispatch stations/Dispatcher sign","ДИСПЕТЧЕРСКАЯ","DISPATCH");
            Existing("Bell and junction/Mine-side wayfinding","ПРИЁМНЫЙ КОЛОКОЛ","INTAKE BELL");
            Existing("Bell and junction/Return wayfinding","ЛИФТ  /  КОЙКИ","LIFT  /  BUNKS");
            foreach (string path in new[]{"Inspection booth/Service latch plate","Dispatch stations/Manifest tab","Dispatch stations/Catalogue tab"})
                Retire(Require(dock,path));
            foreach (var a in new[]{FarmAction.StartDelivery,FarmAction.Operator,FarmAction.Release,FarmAction.Inspect,
                FarmAction.Catalogue,FarmAction.Clerk})
            {
                var c=Control(a);
                if (c.Find("Station label")) Retire(c.Find("Station label"));
                if (c.Find("Straight Dock | "+a)) Retire(c.Find("Straight Dock | "+a));
            }

            // Both operators stand east of the inspection counter, facing west. Local -Z faces their hands.
            var dial = Control(FarmAction.Operator);
            var selector = PlacePrefab(SelectorFitting(m),dial,Vector3.zero);
            Assign(data,"lever",Require(selector,"Selector shaft")); Assign(data,"positionNeedle",Require(selector,"Carriage needle"));
            Assign(data,"pawl",Require(selector,"Locking pawl"));
            Surface(dial,new Vector3(0,.19f,-.076f),new Vector3(.56f,.43f,.19f));
            // Two physical stops flank the entire moving grip without overlapping its selection surface.
            for (int i=-1;i<=1;i+=2)
            {
                var button=NewControl(root,level,i<0?FarmAction.PreviousDock:FarmAction.NextDock,
                    i<0?"Previous detent":"Next detent",dial.TransformPoint(new Vector3(i*.43f,.17f,-.15f)),dial.rotation,
                    new Vector3(.145f,.21f,.16f));
                Block(button,"Knurled thumb stop",Vector3.zero,new Vector3(.14f,.16f,.10f),m.Brass,false);
                Label(button,"Direction",i<0?"←":"→",Vector3.back*.066f,0,.9f,m);
            }
            Assign(data,"address",Label(dial,"Dock telegraph", "УПОР / 1",new Vector3(0,.52f,-.04f),0,.80f,m));
            var latch=Control(FarmAction.Release);
            var bolt=PlacePrefab(ServiceFitting(m),latch,Vector3.zero);
            Assign(data,"servicePin",Require(bolt,"Sliding pin"));
            Surface(latch,new Vector3(.06f,0,-.07f),new Vector3(.69f,.20f,.17f));
            Sign(latch,"Bolt engraving","СЕРВИС / 1","SERVICE / 1",new Vector3(0,.15f,-.106f),0,.72f);
            var inspect=Control(FarmAction.Inspect);
            Surface(inspect,new Vector3(0,.08f,-.07f),new Vector3(.36f,.27f,.20f));
            Block(inspect,"Hinged shutter catch",Vector3.zero,new Vector3(.29f,.063f,.20f),m.Iron,false);
            Rod(inspect,"Lift tab",new Vector3(-.07f,.10f,-.08f),new Vector3(.07f,.10f,-.08f),.028f,m.Brass);
            foreach(float x in new[]{-.07f,.07f}) Rod(inspect,"Pin",new Vector3(x,.019f,-.08f),new Vector3(x,.095f,-.08f),.014f,m.Iron);
            Sign(inspect,"Window engraving","ОСМОТР","INSPECT",new Vector3(0,.20f,-.09f),0,.7f);
            var bell=Control(FarmAction.StartDelivery);
            var intake=PlacePrefab(BellFitting(m),bell,Vector3.up*.17f);
            Assign(data,"bellPull",Require(intake,"Bell linkage"));
            Surface(bell,new Vector3(0,.08f,0),new Vector3(.36f,.73f,.31f));

            var catalogue=Control(FarmAction.Catalogue);
            var press=Control(FarmAction.Clerk);
            var book=Group(catalogue,"Open field guide",new Vector3(0,.012f,0));
            book.localRotation=Quaternion.Euler(46,0,0);
            Block(book,"Bound oak cover",Vector3.zero,new Vector3(1.13f,.64f,.052f),m.Wood,false);
            foreach(float x in new[]{-.273f,.273f})
                Block(book,"Paper block",new Vector3(x,0,-.034f),new Vector3(.53f,.59f,.032f),m.Brass,false);
            var leaf=Group(book,"Loose leaf",Vector3.back*.056f);
            Block(leaf,"Page edge",new Vector3(-.066f,.01f,-.003f), new Vector3(.127f,.52f,.006f),m.Wood,false);
            Assign(data,"pageLeaf",leaf);
            var guide=Label(book,"Field guide entry","КАТАЛОГ",new Vector3(.246f,.015f,-.062f),0,.51f,m);
            guide.rectTransform.sizeDelta=new Vector2(.54f,.58f);
            guide.color=new Color(.11f,.085f,.055f);
            Assign(data,"guide",guide);
            var symbols=new List<UnityEngine.Object>();
            for(int i=0;i<5;i++)
            {
                var icon=Group(book,"Field plate "+(i+1),new Vector3(-.262f,.015f,-.071f),180);
                var pen=Require(dock,$"Receiving pens/Dock {i+1} | "+new[]{"Owlbear","Cockatrice","Rust monster","Blink dog","Basilisk"}[i]+"/Species stamp");
                var stampCopy=UnityEngine.Object.Instantiate(pen.gameObject,icon,false);
                stampCopy.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity); stampCopy.transform.localScale=Vector3.one*.33f;
                foreach(var r in stampCopy.GetComponentsInChildren<Renderer>()) r.sharedMaterial=m.Iron;
                symbols.Add(icon.gameObject); icon.gameObject.SetActive(false);
            }
            AssignArray(data,"pageSymbols",symbols);
            Surface(catalogue,Vector3.zero,new Vector3(.96f,.23f,.44f));
            for(int i=-1;i<=1;i+=2)
            {
                var tab=NewControl(root,level,i<0?FarmAction.CataloguePrevious:FarmAction.CatalogueNext,
                    i<0?"Previous field page":"Next field page",catalogue.TransformPoint(new Vector3(i*.62f,.025f,-.14f)),
                    catalogue.rotation,new Vector3(.19f,.14f,.19f));
                Block(tab,"Book tab",Vector3.zero,new Vector3(.16f,.07f,.16f),m.Wood,false);
                Label(tab,"Page turn",i<0?"←":"→",new Vector3(0,.045f,-.085f),0,.73f,m);
            }

            Move(press, lower.TransformPoint(new Vector3(RegistryX-.48f,1.04f,DispatchZ+.13f)),FacePens);
            Surface(press,new Vector3(0,.16f,0),new Vector3(.30f,.39f,.25f));
            var machine=PlacePrefab(StampFitting(m),press,Vector3.zero);
            Assign(data,"stamp",Require(machine,"Stamp plunger"));
            Assign(data,"stampStatus",Label(press,"Impression counterfoil","ПЕЧАТЬ",new Vector3(0,.04f,-.158f),0,.62f,m));
            for(int i=0;i<2;i++)
            {
                var field=NewControl(root,level,i==0?FarmAction.ManifestSpecies:FarmAction.ManifestPen,
                    i==0?"Species field":"Pen field",lower.TransformPoint(new Vector3(RegistryX+.10f+i*.42f,1.045f,DispatchZ+.12f)),
                    FacePens,new Vector3(.39f,.29f,.29f));
                Block(field,"Hinged brass index",new Vector3(0,.028f,0),new Vector3(.386f,.24f,.165f),m.Iron,false);
                Assign(data,i==0?"speciesField":"penField",Label(field,"Manifest field","",new Vector3(0,.04f,-.094f),0,.47f,m));
                Assign(data,i==0?"redUnderline":"penUnderline",Block(field,"Correction mark",new Vector3(0,-.061f,-.096f),new Vector3(.326f,.018f,.012f),m.Glow,false).gameObject);
            }
            var call=all.Single(c=>c.Action==FarmAction.LiftDown && c.name=="Call lift from pier");
            var gauge=Group(root,"Lower landing semaphore");
            gauge.SetPositionAndRotation(call.transform.position+Vector3.up*.40f,call.transform.rotation);
            Block(gauge,"Cast indicator plate",new Vector3(0,.08f,.055f),new Vector3(.48f,.36f,.06f),m.Iron,false);
            var pointer=Group(gauge,"Landing pointer",Vector3.zero);
            Rod(pointer,"Semaphore hand",Vector3.zero,Vector3.up*.17f,.015f,m.Brass);
            Assign(data,"liftPointer",pointer); Assign(data,"lift",call.Lift);
            Assign(data,"liftStatus",Label(gauge,"Lift position","ЛИФТ",new Vector3(0,.27f,-.045f),0,.82f,m));
            var signal=NewControl(root,level,FarmAction.Signal,"Dispatch signal cord",
                lower.TransformPoint(new Vector3(16.82f,1.25f,DispatchZ+.04f)),FacePens,new Vector3(.21f,.49f,.18f));
            Rod(signal,"Braided signal cord",new Vector3(0,-.19f,0),new Vector3(0,.75f,0),.014f,m.Wood);
            Rod(signal,"Cord handle",new Vector3(-.068f,-.15f,0),new Vector3(.068f,-.15f,0),.022f,m.Brass);
            var flag=Group(dial,"Dispatch semaphore",new Vector3(-.51f,.51f,-.079f));
            Block(flag,"Semaphore brass blade",new Vector3(.09f,0,0),new Vector3(.19f,.062f,.022f),m.Brass,false);
            Assign(data,"signalFlag",flag);
            AddShiftDressing(root,dock,m);
            InstallObserver(scene,root,level,sorting,m);
            AssignArray(data,"signs",translations.Select(x=>(UnityEngine.Object)x.text).ToList());
            SetStrings(data.FindProperty("russianSigns"),translations.Select(x=>x.ru).ToList());
            SetStrings(data.FindProperty("englishSigns"),translations.Select(x=>x.en).ToList());
            data.ApplyModifiedPropertiesWithoutUndo();
            FinishFirstDuty(scene, root);
        }

        private static void FinishFirstDuty(Scene scene, Transform root)
        {
            var level = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<ConveyorLevel>(true)).Single();
            var sorting = new SerializedObject(level.GetComponent<ConveyorSorting>());
            var controls = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<ConveyorInteraction>(true)).ToArray();
            Transform Station(FarmAction action) => controls.Single(c => c.Action == action).transform;
            var call = controls.Single(c => c.Action == FarmAction.LiftDown && c.name == "Call lift from pier");
            var m = new Materials(true);
            var platform = (Transform)sorting.FindProperty("platform").objectReferenceValue;
            var cage = Require(platform, "Straight Dock Carriage");
            if (!cage.Find("Worn inner inspection comb"))
                foreach (float z in new[]{-.167f, .179f})
                    Rod(cage, "Worn inner inspection comb", new Vector3(-1.218f,.62f,z), new Vector3(-1.218f,.89f,z), .024f, m.Iron);
            // The approach winds behind rock. The worker waits until someone can see and hear his gesture at the window.
            var introduction = Require(root, "First arrival volume");
            introduction.localPosition = new Vector3(21.8f, 1.5f, 48.7f);
            introduction.GetComponent<BoxCollider>().size = new Vector3(12.0f, 3.0f, 8.1f);
            if (!root.Find("First turn intake arrow"))
            {
                var arrow = Group(root, "First turn intake arrow", new Vector3(.55f, 3.46f, 7.17f), 12);
                Block(arrow, "Worn timber back", Vector3.zero, new Vector3(1.23f,.40f,.059f), m.Wood, false);
                Rod(arrow, "Brass wayfinding shaft", new Vector3(-.38f,-.078f,-.053f), new Vector3(.41f,-.078f,-.053f),.019f,m.Brass);
                Rod(arrow, "Upper barb", new Vector3(.24f,.01f,-.053f), new Vector3(.41f,-.078f,-.053f),.021f,m.Brass);
                Rod(arrow, "Lower barb", new Vector3(.24f,-.16f,-.053f), new Vector3(.41f,-.078f,-.053f),.021f,m.Brass);
                var label = Label(arrow, "Intake", "ПРИЁМКА", new Vector3(0,.089f,-.038f), 0, 1.02f, m);
                var hardware = new SerializedObject(root.GetComponent<LowerDockHardware>());
                var signs = hardware.FindProperty("signs");
                var ru = hardware.FindProperty("russianSigns");
                var en = hardware.FindProperty("englishSigns");
                int index = signs.arraySize;
                signs.arraySize = ru.arraySize = en.arraySize = index + 1;
                signs.GetArrayElementAtIndex(index).objectReferenceValue = label;
                ru.GetArrayElementAtIndex(index).stringValue = "ПРИЁМКА";
                en.GetArrayElementAtIndex(index).stringValue = "INTAKE";
                hardware.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach (var label in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (label.name is "Direction" or "Page turn")
                    label.text = label.transform.parent.name.StartsWith("Previous", StringComparison.Ordinal) ? "←" : "→";
                else if (label.name == "Talk plate") label.text = "...";
            }
            foreach (var action in new[]{FarmAction.StartDelivery, FarmAction.Operator, FarmAction.Catalogue,
                FarmAction.Clerk, FarmAction.Release, FarmAction.Inspect})
            {
                var control = Station(action);
                foreach (var oldModel in new[]{"Station iron control", "Station ledger"})
                {
                    var hidden = control.Find(oldModel);
                    if (!hidden) continue;
                    Retire(hidden);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(hidden.gameObject);
                }
            }
            var oldLiftHandle = call.transform.Find("Control | dark metal and stone");
            if (oldLiftHandle) Retire(oldLiftHandle);
            var windowGrille = Require(root, "Cast speaking grille");
            windowGrille.localPosition = new Vector3(18.82f, 1.18f, 51.51f);
            var voice = Require(root, "Voice at speaking grille");
            voice.localPosition = new Vector3(18.82f, 1.18f, 51.50f);
            var originalNpc = root.Find("OldWorker_DIALOGUE_PLACEHOLDER");
            if (!originalNpc) originalNpc = root.Find("Old worker | intercom");
            if (originalNpc) originalNpc.localPosition = new Vector3(18.82f,-.22f,51.42f);
            Require(root, "Glass knock plate").localPosition = new Vector3(20.14f,1.23f,51.44f);
            var book = Require(Station(FarmAction.Catalogue), "Open field guide");
            var paper = Surface64(Load<Material>("Assets/Game/Art/FranksFarmArchitecture/HouseInteriorR1/Materials/Paper.mat"));
            foreach (Transform child in book)
                if (child.name == "Paper block") child.GetComponent<Renderer>().sharedMaterial = paper;
            var dock = root.parent;
            // An opening between the two fixed side guards leaves both eyes and the low creature silhouettes visible.
            var guards = Require(dock, "Inspection booth/Inspection safety bars");
            var centreBar = guards.Cast<Transform>().Single(t => Mathf.Abs(t.localPosition.z) < .01f);
            Retire(centreBar);
            if (!guards.Find("Centre window guard"))
                foreach (float z in new[]{-.24f,.24f})
                    Block(guards, "Centre window guard", new Vector3(0,1.46f,z), new Vector3(.034f,2.18f,.023f), m.Iron);
            var booth = Require(dock, "Inspection booth");
            var sill = Require(booth, "Window sill");
            sill.localPosition = new Vector3(23.5f,.2f,39.91f);
            sill.localScale = new Vector3(.26f,.40f,4.15f);
            var cageSill = Require(cage,"Inspection side sill");
            cageSill.localPosition = new Vector3(-1.47f,.235f,0);
            cageSill.localScale = new Vector3(.13f,.18f,2.89f);
            Retire(Require(booth,"Inspection counter"));
            if (!booth.Find("Service ledge"))
            {
                // The latch and selector have independent benches. Keep a low sightline to the feet of small cargo.
                Block(booth,"Service ledge", new Vector3(23.74f,.84f,38.75f),new Vector3(.65f,.22f,1.40f),m.Wood);
                Block(booth,"Selector ledge", new Vector3(23.74f,.84f,41.04f),new Vector3(.65f,.22f,1.38f),m.Wood);
            }
            var inspectControl = Station(FarmAction.Inspect);
            inspectControl.position = root.TransformPoint(new Vector3(23.83f,1.00f,39.34f));
            var bell = Station(FarmAction.StartDelivery);
            bell.SetPositionAndRotation(root.TransformPoint(new Vector3(28.50f,1.22f,44.10f)), FacePens);
            var intake = Require(dock, "Bell and junction/Mine-side wayfinding").GetComponent<TMP_Text>();
            var junction = intake.transform.parent;
            if (!junction.Find("Two-sided oak direction board"))
                Block(junction, "Two-sided oak direction board", new Vector3(Bell.x,1.94f,Bell.z),
                    new Vector3(2.04f,.44f,.09f), m.Wood, false);
            // From the mine the bell is ahead. A returning carrier sees the route to the lift on the other face.
            intake.transform.SetLocalPositionAndRotation(new Vector3(Bell.x,1.94f,Bell.z-.051f), Quaternion.identity);
            intake.fontSize = 1.22f;
            var back = Require(dock, "Bell and junction/Return wayfinding").GetComponent<TMP_Text>();
            back.transform.SetLocalPositionAndRotation(new Vector3(Bell.x,1.94f,Bell.z+.051f), Quaternion.Euler(0,180,0));
            back.fontSize = 1.18f;
            var taskLamp = root.Find("Ledger task lantern");
            if (!taskLamp)
            {
                taskLamp = PlacePrefab(Load<GameObject>(PrefabFolder+"/Caged lantern.prefab"),root,new Vector3(14.38f,1.60f,45.03f));
                taskLamp.name = "Ledger task lantern";
                taskLamp.localScale = Vector3.one*.74f;
                Rod(root,"Ledger lamp bracket",new Vector3(14.38f,.02f,44.23f),new Vector3(14.38f,1.91f,44.23f),.032f,m.Iron);
                Rod(root,"Ledger lamp arm",new Vector3(14.38f,1.91f,44.23f),new Vector3(14.38f,1.91f,45.03f),.024f,m.Iron);
                Rod(root,"Ledger lamp hook",new Vector3(14.38f,1.91f,45.03f),new Vector3(14.38f,1.77f,45.03f),.012f,m.Iron);
            }
            var glow = taskLamp.GetComponentInChildren<Light>();
            glow.range = 3.4f;
            glow.intensity = 2.75f;
            var faceLight = root.Find("Light through the speaking grille");
            if (!faceLight)
                faceLight = Group(root,"Light through the speaking grille",new Vector3(19.35f,1.78f,51.84f));
            var softLight = faceLight.GetComponent<Light>();
            if (!softLight) softLight = faceLight.gameObject.AddComponent<Light>();
            softLight.type = LightType.Point;
            softLight.range = 2.1f;
            softLight.intensity = 1.6f;
            softLight.color = glow.color;
            softLight.shadows = LightShadows.None;
            var oldName = root.Find("Old worker | intercom");
            if (oldName) oldName.name = "OldWorker_DIALOGUE_PLACEHOLDER";
            if (!call.transform.Find("Lower landing call plunger"))
            {
                var body = Group(call.transform, "Lower landing call plunger");
                var surface = call.GetComponent<BoxCollider>();
                if (surface) body.localPosition = surface.center;
                var oldRenderer = call.GetComponent<MeshRenderer>();
                if (oldRenderer) oldRenderer.enabled = false;
                Block(body, "Flanged back plate", Vector3.zero, new Vector3(.30f,.31f,.08f), m.Iron, false);
                Rod(body, "Push rod", Vector3.back*.035f, Vector3.back*.11f,.038f,m.Iron);
                Rod(body, "Brass thumb plate", Vector3.back*.105f, Vector3.back*.14f,.072f,m.Brass);
                Surface(call.transform, body.localPosition + Vector3.back*.055f, new Vector3(.31f,.32f,.18f));
            }
            Light FreightLamp(Transform mount, string name, Vector3 mountPosition, float size, float power, float radius)
            {
                var lamp = mount.Find(name);
                if (!lamp)
                {
                    lamp = PlacePrefab(Load<GameObject>(PrefabFolder+"/Caged lantern.prefab"), mount, mountPosition);
                    lamp.name = name;
                    lamp.localScale = Vector3.one * size;
                }
                var point = lamp.GetComponentInChildren<Light>();
                point.intensity = power;
                point.range = radius;
                point.shadows = LightShadows.None;
                return point;
            }
            FreightLamp(cage, "Inspection cage lamp", new Vector3(-1.12f,1.86f,.77f), .54f, 3.1f, 3.8f);
            var pens = Require(dock,"Receiving pens");
            for (int i = 0; i < 5; i++)
            {
                var pen = pens.GetChild(i);
                FreightLamp(pen, "Feeding hatch lamp", new Vector3(-1.7f,1.95f,-3.78f), .67f, 4.1f, 4.8f);
            }
            var audio = level.GetComponent<LowerConveyorAudio>();
            if (!audio) audio = level.gameObject.AddComponent<LowerConveyorAudio>();
            var so = new SerializedObject(audio);
            Assign(so, "bellClip", Load<AudioClip>(ConveyorArt + "DeliveryBell.wav"));
            Assign(so, "bellPoint", Station(FarmAction.StartDelivery));
            Assign(so, "carriagePoint", platform);
            Assign(so, "operatorPoint", Station(FarmAction.Operator));
            Assign(so, "inspectionPoint", Station(FarmAction.Inspect));
            Assign(so, "cataloguePoint", Station(FarmAction.Catalogue));
            Assign(so, "manifestPoint", Station(FarmAction.Clerk));
            Assign(so, "latchPoint", Station(FarmAction.Release));
            Assign(so, "signalPoint", Require(Station(FarmAction.Operator), "Dispatch semaphore"));
            Assign(so, "lift", call.Lift);
            Assign(so, "liftLowerPoint", call.transform);
            Assign(so, "workerGlassPoint", Require(root, "Voice at speaking grille"));
            so.FindProperty("penGatePoints").arraySize = sorting.FindProperty("gates").arraySize;
            for (int i = 0; i < sorting.FindProperty("gates").arraySize; i++)
                so.FindProperty("penGatePoints").GetArrayElementAtIndex(i).objectReferenceValue =
                    sorting.FindProperty("gates").GetArrayElementAtIndex(i).objectReferenceValue;
            so.ApplyModifiedPropertiesWithoutUndo();
            ApplyDockSignType(dock.parent, scene.GetRootGameObjects().Single(go => go.name == RailsRoot).transform, call.transform);
        }

        private static void Assign(SerializedObject so,string name,UnityEngine.Object value) =>
            so.FindProperty(name).objectReferenceValue=value;
        private static void AssignArray(SerializedObject so,string name,List<UnityEngine.Object> values)
        {
            var array=so.FindProperty(name); array.arraySize=values.Count;
            for(int i=0;i<values.Count;i++) array.GetArrayElementAtIndex(i).objectReferenceValue=values[i];
        }
        private static void SetStrings(SerializedProperty array,List<string> values)
        {
            array.arraySize=values.Count;
            for(int i=0;i<values.Count;i++) array.GetArrayElementAtIndex(i).stringValue=values[i];
        }
        private static void Surface(Transform c,Vector3 center,Vector3 size)
        {
            var hit=c.GetComponent<BoxCollider>();
            if(!hit) hit=c.gameObject.AddComponent<BoxCollider>();
            hit.center=center; hit.size=size;
            var volume = c.GetComponentsInChildren<DarkFantasy.Interaction.InteractionVolume>(true)
                .FirstOrDefault(v => v.PhysicalCollider == hit);
            if(volume) { volume.Shape.center=center; volume.Shape.size=size+Vector3.one*.022f; }
        }
        private static Transform NewControl(Transform parent,ConveyorLevel level,FarmAction action,string name,
            Vector3 world,Quaternion rotation,Vector3 size)
        {
            var t=Group(parent,name);
            t.SetPositionAndRotation(world,rotation); Surface(t,Vector3.zero,size);
            t.gameObject.AddComponent<ConveyorInteraction>().Configure(action,name,level);
            return t;
        }
    }
}
