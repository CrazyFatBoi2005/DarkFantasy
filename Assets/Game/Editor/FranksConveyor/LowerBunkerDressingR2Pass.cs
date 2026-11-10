using System;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class LowerBunkerDressingR2Pass
    {
        private const string GroupName = "10 | Lower bunker R2 dressing";
        private const string Output = "output/franks-lower-bunker";
        private const string MaterialRoot = "Assets/Game/Art/FranksFarmArchitecture/";
        private static readonly string[] Lamps = { "Rest room lamp", "One booth work light", "One weak lamp behind glass",
            "Junction light", "North turn | weak task light", "East passage | weak threshold light" };

        [MenuItem("Dark Fantasy/Franks Conveyor/Apply lower bunker R2 dressing")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != FranksConveyorBuilder.ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isUpdating || EditorApplication.isCompiling)
                throw new InvalidOperationException("Use the saved FranksConveyor scene in stable Edit Mode.");
            var root = scene.GetRootGameObjects().Single(go => go.name == LowerBunkerPass.RootName).transform;
            if (root.Find(GroupName)) { Debug.Log("[DarkFantasy] Lower bunker R2 dressing already exists."); return; }

            var world = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Transform>(true)).ToArray();
            var booth = root.Find("04 | Southwest barred inspection booth");
            var east = root.Find("02 | East rest and dry storage");
            var observer = root.Find("06 | South inaccessible observer room");
            if (!booth || !east || !observer) throw new InvalidOperationException("Expected the installed bunker layout.");
            Transform Find(Transform parent,string name) => parent.GetComponentsInChildren<Transform>(true).Single(t => t.name == name);
            var sill = Find(booth,"Barred inspection sill").GetComponent<Renderer>();
            var lintel = Find(booth,"Barred inspection lintel").GetComponent<Renderer>();
            var shutter = world.Single(t => t.name == "Independent shutter visual").GetComponent<Renderer>();
            var cage = world.Single(t => t.name == "Opaque cage | verified front aperture").GetComponent<Renderer>();
            var stone = sill.sharedMaterial;
            var wood = Material("Old_oak");
            var iron = Material("Black_iron");
            var cloth = Material("Linen");
            var red = Material("Faded_red_cloth");
            var dark = Material("Damp_foundation_stone");
            var flame = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/LowerBunkerAccents/Generated/TaskGlow.mat");
            if (!flame || !stone) throw new InvalidOperationException("Install the existing local task-light finish first.");
            var existingLights = Lamps.Select(name => Find(root,name).GetComponent<Light>()).ToArray();
            if (existingLights.Any(light => !light)) throw new InvalidOperationException("Expected existing task lights.");
            Physics.SyncTransforms();
            var before = PhysicsSignature(world);
            var cageBefore = cage.transform.localToWorldMatrix;
            var shutterBefore = shutter.transform.localToWorldMatrix;
            Directory.CreateDirectory(Output);
            File.Copy(scene.path, Output + "/before-dressing-r2-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + ".unity");
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Dress lower bunker without changing routes");
            try
            {
                var dressing = Group(root,GroupName);
                var reveal = Group(dressing,"Inspection | continuous stone docking pocket");
                FitDock(reveal,sill.bounds,lintel.bounds,cage.bounds,shutter.bounds,stone,out var opening);

                DressRest(Group(dressing,"Rest room | worn furnishings"),wood,cloth,red,iron);
                DressStore(Group(dressing,"Storage | shelved and stacked supplies"),wood,cloth,dark,iron);
                var desk = world.Single(t => t.name == "Steward desk | behind sealed glass").GetComponent<Renderer>();
                DressObserver(Group(dressing,"Observer | work papers and supplies"),root,desk.bounds,wood,cloth,dark);

                var fixtures = Group(dressing,"Task lights | physical housings");
                var previousGlow = root.GetComponentsInChildren<Renderer>(true).Where(r => r.name == "Task lamp visible ember").ToArray();
                int hidden = 0, supported = 0;
                foreach(var light in existingLights)
                {
                    if (BuildLantern(root,fixtures,light,iron,flame)) supported++;
                    foreach(var glow in previousGlow.Where(r => (r.transform.position-light.transform.position).sqrMagnitude<.0001f && r.enabled))
                    {
                        Undo.RecordObject(glow,"Replace bare ember with physical lantern");
                        glow.enabled=false;
                        hidden++;
                    }
                }
                var after = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Transform>(true)).ToArray();
                if (!before.SequenceEqual(PhysicsSignature(after)) || cageBefore != cage.transform.localToWorldMatrix ||
                    shutterBefore != shutter.transform.localToWorldMatrix || dressing.GetComponentsInChildren<Collider>(true).Length != 0)
                    throw new InvalidOperationException("Dressing changed collision, lighting settings or carriage geometry transforms.");
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Unable to save lower bunker R2 dressing.");
                Undo.CollapseUndoOperations(undo);
                File.WriteAllText(Output + "/dressing-r2.txt",
                    $"Preserved {before.Length} existing collider/light/interaction signatures and exact carriage/shutter transforms.\n" +
                    $"Docking reveal opening {opening}; no new frame, collision or access rule.\n" +
                    $"Six physical lantern housings, {supported} hanging from verified structure, {hidden} matching old ember renderers hidden. Existing light settings unchanged.\n" +
                    "Review matching Game View viewpoints 03/04/05/07/09/10 and check routes in Play.\n");
                Debug.Log("[DarkFantasy] Lower bunker R2 dressing saved; see " + Output + "/dressing-r2.txt.");
            }
            catch { Undo.RevertAllDownToGroup(undo); throw; }
        }

        private static void FitDock(Transform parent, Bounds sill, Bounds lintel, Bounds cage, Bounds shutter, Material stone, out Rect opening)
        {
            float center = sill.center.x;
            float rear = Mathf.Max(cage.max.z,shutter.max.z)+.018f;
            float front = sill.max.z-.014f;
            float depth = front-rear;
            float half = Mathf.Min(1.20f, cage.extents.x*.76f);
            float low = sill.max.y-.016f;
            float high = Mathf.Min(lintel.min.y-.12f,cage.min.y+cage.size.y*.68f);
            if (Mathf.Abs(cage.center.x-center)>.10f || Mathf.Abs(shutter.center.x-center)>.10f ||
                depth<.12f || depth>.85f || half<1.05f || high-low<.95f)
                throw new InvalidOperationException("The cage is not parked at the audited booth dock.");
            opening = new Rect(center-half,low,half*2,high-low);
            float z = (front+rear)*.5f;
            float outerLeft=sill.min.x-.10f, outerRight=sill.max.x+.10f;
            float left=center-half,right=center+half;
            WorldBlock(parent,"West masonry return",new Vector3((outerLeft+left)*.5f,(low+high)*.5f,z),new Vector3(left-outerLeft,high-low,depth),stone);
            WorldBlock(parent,"East masonry return",new Vector3((right+outerRight)*.5f,(low+high)*.5f,z),new Vector3(outerRight-right,high-low,depth),stone);
            float under=sill.min.y-.025f, over=lintel.min.y+.18f;
            WorldBlock(parent,"Sill stone extension",new Vector3(center,(low+under)*.5f,z),new Vector3(outerRight-outerLeft,low-under,depth),stone);
            WorldBlock(parent,"Lintel stone extension",new Vector3(center,(high+over)*.5f,z),new Vector3(outerRight-outerLeft,over-high,depth),stone);
        }

        private static void DressRest(Transform parent,Material wood,Material cloth,Material red,Material iron)
        {
            for(int i=0;i<4;i++)
            {
                float z=19.1f+i*2;
                Block(parent,"Folded pillow",new Vector3(38.49f,.62f,z),new Vector3(.41f,.11f,.62f),i%2==0?cloth:red);
                Block(parent,"Worn blanket fold",new Vector3(37.60f,.585f,z+.02f),new Vector3(.41f,.06f,.73f),i%2==0?red:cloth);
            }
            var table=Group(parent,"Wall-side meal table"); table.localPosition=new Vector3(35.54f,0,26.53f);
            Block(table,"Table planks",new Vector3(0,.79f,0),new Vector3(1.64f,.13f,.73f),wood);
            foreach(float x in new[]{-.65f,.65f})
            foreach(float z in new[]{-.25f,.25f})
                Block(table,"Wood trestle",new Vector3(x,.36f,z),new Vector3(.13f,.73f,.13f),wood);
            Vessel(table,"Tin cup",new Vector3(-.44f,.85f,.11f),.105f,.14f,iron);
            Vessel(table,"Second cup",new Vector3(.31f,.85f,-.13f),.095f,.12f,iron);
            Block(table,"Folded bread cloth",new Vector3(-.06f,.868f,.01f),new Vector3(.41f,.035f,.30f),cloth);
            Block(table,"Bread",new Vector3(-.06f,.923f,.01f),new Vector3(.24f,.085f,.15f),red);
            Block(parent,"Wall peg strip",new Vector3(38.83f,1.61f,22.22f),new Vector3(.09f,.18f,1.18f),wood);
            for(int i=0;i<3;i++)
                Block(parent,"Iron wall peg",new Vector3(38.74f,1.62f,21.87f+i*.35f),new Vector3(.18f,.04f,.035f),iron);
            Block(parent,"Hanging cloth",new Vector3(38.73f,1.26f,22.23f),new Vector3(.08f,.62f,.32f),red);
        }

        private static void DressStore(Transform parent,Material wood,Material cloth,Material clay,Material iron)
        {
            for(int i=0;i<3;i++)
            {
                float z=32.16f+i*.72f;
                Vessel(parent,"Clay pantry jar",new Vector3(38.15f,.95f,z),.23f,.27f,clay);
                Vessel(parent,"Small storage bottle",new Vector3(38.31f,1.50f,z+.27f),.17f,.25f,clay);
            }
            for(int i=0;i<3;i++)
            {
                float x=37.5f-i*.93f;
                Block(parent,"Crate upright bracing",new Vector3(x-.27f,.33f,37.52f),new Vector3(.09f,.65f,.042f),wood);
                Block(parent,"Crate upright bracing",new Vector3(x+.27f,.33f,37.52f),new Vector3(.09f,.65f,.042f),wood);
                Block(parent,"Crate iron catch",new Vector3(x,.41f,37.494f),new Vector3(.17f,.11f,.028f),iron);
            }
            var sacks=Group(parent,"Canvas sacks against storage wall");sacks.localPosition=new Vector3(38.30f,0,36.32f);
            Block(sacks,"Lower folded sack",new Vector3(0,.19f,0),new Vector3(.76f,.37f,.56f),cloth);
            var top=Block(sacks,"Upper folded sack",new Vector3(.03f,.44f,-.03f),new Vector3(.62f,.19f,.49f),cloth);
            top.localRotation=Quaternion.Euler(0,-13,5);
        }

        private static void DressObserver(Transform parent,Transform root,Bounds desk,Material wood,Material cloth,Material clay)
        {
            var ledger=WorldBlock(parent,"Open ledger",new Vector3(desk.center.x-.37f,desk.max.y+.035f,desk.center.z-.07f),new Vector3(.58f,.07f,.38f),cloth);
            ledger.rotation=Quaternion.Euler(0,9,0);
            Block(ledger.parent,"Wall shelf behind glass",new Vector3(18.70f,1.66f,56.62f),new Vector3(2.27f,.115f,.42f),wood);
            for(int i=0;i<3;i++) Vessel(parent,"Observer shelf vessel",new Vector3(18.07f+i*.44f,1.72f,56.64f),.19f,.24f,clay);
            var at=root.InverseTransformPoint(new Vector3(desk.center.x+.44f,desk.max.y,desk.center.z+.02f));
            Vessel(parent,"Ink pot",at,.13f,.10f,clay);
        }

        private static bool BuildLantern(Transform root,Transform parent,Light light,Material iron,Material flame)
        {
            var fixture=Group(parent,light.name+" | iron lantern");
            fixture.position=light.transform.position;
            Block(fixture,"Bottom tray",new Vector3(0,-.18f,0),new Vector3(.29f,.055f,.26f),iron);
            Block(fixture,"Roof",new Vector3(0,.18f,0),new Vector3(.32f,.06f,.28f),iron);
            Block(fixture,"Roof shoulder",new Vector3(0,.229f,0),new Vector3(.19f,.045f,.17f),iron);
            foreach(float x in new[]{-.119f,.119f}) foreach(float z in new[]{-.10f,.10f})
                Block(fixture,"Iron lantern rib",new Vector3(x,0,z),new Vector3(.028f,.34f,.026f),iron);
            Block(fixture,"Amber core",new Vector3(0,-.015f,0),new Vector3(.10f,.18f,.10f),flame);
            var support=Physics.RaycastAll(fixture.position+Vector3.up*.27f,Vector3.up,3.8f,~0,QueryTriggerInteraction.Ignore)
                .Where(hit=>hit.collider.transform.IsChildOf(root)&&hit.normal.y<-.45f).OrderBy(hit=>hit.distance).FirstOrDefault();
            if(!support.collider)
            {
                // A narrow iron stem seats the fixture onto a verified nearby stone or furniture surface.
                var floor=Physics.RaycastAll(fixture.position-Vector3.up*.21f,Vector3.down,3.2f,~0,QueryTriggerInteraction.Ignore)
                    .Where(hit=>hit.collider.transform.IsChildOf(root)&&hit.normal.y>.45f).OrderBy(hit=>hit.distance).FirstOrDefault();
                if(!floor.collider)throw new InvalidOperationException("No physical lantern mount at "+light.name);
                float stem=fixture.position.y-.18f-floor.point.y;
                Block(fixture,"Iron support stem",new Vector3(0,-.18f-stem*.5f,0),new Vector3(.034f,stem,.034f),iron);
                return false;
            }
            float height=support.point.y-fixture.position.y-.25f;
            Block(fixture,"Hanging iron chain silhouette",new Vector3(0,.25f+height*.5f,0),new Vector3(.032f,height,.032f),iron);
            return true;
        }

        private static void Vessel(Transform parent,string name,Vector3 bottom,float width,float height,Material material)
        {
            var vessel=Group(parent,name); vessel.localPosition=bottom;
            Primitive(vessel,"Pot body",PrimitiveType.Cylinder,new Vector3(0,height*.40f,0),new Vector3(width,height*.40f,width),material);
            Primitive(vessel,"Pot lip",PrimitiveType.Cylinder,new Vector3(0,height*.83f,0),new Vector3(width*.76f,height*.17f,width*.76f),material);
        }
        private static string[] PhysicsSignature(Transform[] objects)
        {
            return objects.SelectMany(t=>t.GetComponents<Component>().Where(c=>c is Collider || c is Light || c is DarkFantasy.FranksConveyor.ConveyorInteraction))
                .OrderBy(c=>c.GetEntityId().ToString(),StringComparer.Ordinal).Select(c=>
                {
                    var transform=c.transform;
                    var suffix=c is Light l?$"{l.intensity:R}/{l.range:R}/{l.color}/{l.shadows}/{l.enabled}":
                        c is Collider col?$"{col.enabled}/{col.isTrigger}":"";
                    return c.GetEntityId().ToString()+"|"+transform.gameObject.activeInHierarchy+"|"+transform.localToWorldMatrix.ToString("R",CultureInfo.InvariantCulture)+"|"+suffix;
                }).ToArray();
        }
        private static Material Material(string name) => AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot+name+".mat")
            ?? throw new InvalidOperationException("Missing bunker dressing material: "+name);
        private static Transform Group(Transform parent,string name)
        {
            var go=new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go,"Create "+name);
            go.transform.SetParent(parent,false);
            return go.transform;
        }
        private static Transform WorldBlock(Transform parent,string name,Vector3 position,Vector3 size,Material material)
        {
            return Block(parent,name,parent.InverseTransformPoint(position),size,material);
        }
        private static Transform Block(Transform parent,string name,Vector3 position,Vector3 size,Material material) =>
            Primitive(parent,name,PrimitiveType.Cube,position,size,material);
        private static Transform Primitive(Transform parent,string name,PrimitiveType shape,Vector3 position,Vector3 size,Material material)
        {
            var go=GameObject.CreatePrimitive(shape);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            Undo.RegisterCreatedObjectUndo(go,"Create "+name);
            go.name=name;
            go.transform.SetParent(parent,false);
            go.transform.localPosition=position;
            go.transform.localScale=size;
            go.GetComponent<Renderer>().sharedMaterial=material;
            return go.transform;
        }
    }
}
