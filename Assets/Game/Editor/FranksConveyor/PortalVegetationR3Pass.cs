using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class PortalVegetationR3Pass
    {
        private const string GroupName = "Portal intro | grounded woodland R3";
        private const string Output = "output/portal-vegetation-r3";
        private const string Nature = "Assets/AssetReview/q_stylized-nature-megakit/FBX_q_stylized-nature-megakit/FBX (Unity)/";
        private const string Generated = "Assets/Game/Art/PortalVegetationR3";
        private const float Near = -164, Far = -12, West = -29, East = 28;
        private static readonly string[] TreeModels = { "Pine_3", "Pine_5", "Pine_2", "CommonTree_3", "CommonTree_5", "DeadTree_3" };
        private static readonly string[] LowModels = { "Fern_1", "Bush_Common", "Grass_Wispy_Short", "Grass_Common_Short" };
        // Same measured centerline as ForestRouteProof; preserve its width before planting.
        private static readonly float[] TurnZ = { -102, -110, -121, -131, -142, -151, -164 };
        private static readonly float[] TurnX = { 0, 3.65f, 3.8f, .4f, -6.6f, -12.4f, -16 };

        [MenuItem("Dark Fantasy/Franks Conveyor/Renew portal intro vegetation R3")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != FranksConveyorBuilder.ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Use saved FranksConveyor in stable Edit Mode.");
            var roots = scene.GetRootGameObjects();
            var terrainRoot = roots.Single(go => go.name == TerrainRemodelPass.RootName).transform;
            if (terrainRoot.Find(GroupName)) { Debug.Log("[DarkFantasy] Portal woodland R3 already installed."); return; }
            var ground = terrainRoot.GetComponentsInChildren<MeshCollider>().Single(c => c.name == "Relief | Continuous authoritative terrain");
            var shader = Shader.Find("DarkFantasy/Vegetation Wind Lit");
            if (!shader || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Vegetation wind shader missing or invalid.");
            if (!roots.Any(go => go.GetComponentInChildren<VegetationWindController>()))
                throw new InvalidOperationException("Shared authored wind controller missing.");
            var models = TreeModels.Concat(LowModels).ToDictionary(n => n,n => AssetDatabase.LoadAssetAtPath<GameObject>(Nature+n+".fbx"));
            foreach (var pair in models.Where(pair=>!pair.Value)) throw new FileNotFoundException("Missing existing vegetation model "+pair.Key);

            Physics.SyncTransforms();
            var original = roots.SelectMany(go=>go.GetComponentsInChildren<Transform>(true)).ToArray();
            var landmarks = original.Where(t=>Protected(t.name) && t.gameObject.activeInHierarchy).ToArray();
            var protectedPoses = landmarks.Select(t => new Pose(t)).ToArray();
            if (!landmarks.Any(t=>t.name=="Wayfinding destination | first forest bend") ||
                !landmarks.Any(t=>t.name=="Distant castle and long bridge | 2D backdrop"))
                throw new InvalidOperationException("Expected protected waypoint and castle anchors.");
            var candidate = original.Where(t=>t.gameObject.activeInHierarchy && IsPlant(t.name) && Owned(t.position)).ToArray();
            var candidates = new HashSet<Transform>(candidate);
            var plants = candidate.Where(t=>!Ancestors(t).Any(candidates.Contains) &&
                t.GetComponentsInChildren<MeshRenderer>().Any(r=>r.enabled) &&
                !landmarks.Any(landmark=>landmark==t || landmark.IsChildOf(t))).ToArray();
            var solid = plants.Where(t=>t.GetComponentsInChildren<Collider>().Any(c=>c.enabled&&!c.isTrigger)).ToArray();
            var replace = plants.Except(solid).Where(t=>!t.GetComponentsInChildren<Collider>().Any(c=>c.enabled)).ToArray();
            var outOfBoundsColliderPlants = solid.Where(t=>t.GetComponentsInChildren<Collider>().Any(c=>c.enabled&&!c.isTrigger&&
                Reserved(c.bounds.center.x,c.bounds.center.z,Mathf.Max(c.bounds.extents.x,c.bounds.extents.z),true))).ToArray();
            var report = new List<string> { "Portal intro woodland R3; scope x=-29..28, z=-164..-12, terrain/cliff support.",
                "Cart corridor, existing foot path, +X shoulder turn, apron and castle view reserved. No backyard or terrain changes.",
                $"Replaceable plants={replace.Length}; retained authored plants with active collision={solid.Length}; base meadow retained." };
            foreach (var plant in outOfBoundsColliderPlants)
                report.Add($"COLLIDABLE PLANT IN RESERVED CORRIDOR: {plant.name} at {plant.position:F2}; retained for route check.");
            if (replace.Length < 8) throw new InvalidOperationException("No recognizable existing intro planting in scope.");
            Directory.CreateDirectory(Output);
            string stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff");
            File.Copy(scene.path,Output+"/before-"+stamp+".unity");
            if (!AssetDatabase.IsValidFolder(Generated)) AssetDatabase.CreateFolder("Assets/Game/Art","PortalVegetationR3");
            string folder = Generated+"/Run_"+stamp.Replace('-','_');
            AssetDatabase.CreateFolder(Generated,Path.GetFileName(folder));
            var materials = new Dictionary<(Material,bool),Material>();
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Renew portal and intro woodland");
            try
            {
                var group = Group(terrainRoot,GroupName);
                var canopy = Group(group,"01 | Grey pine canopy and mixed trunks");
                var understory = Group(group,"02 | Fern, scrub and shoulder clumps");
                var rng = new System.Random(64952);
                var treeSites = new List<Vector3>(solid.Select(t=>t.position));
                var placed = new List<(Vector3 foot,float terrain)>();
                int trees=0, low=0;
                // Interleaved rows with deterministic gaps and density patches, rather than a visible planting grid.
                for(float z=Near+1;z<Far;z+=4.2f)
                for(float x=West+1;x<East;x+=4.35f)
                {
                    float xx=x+Range(rng,-1.7f,1.7f), zz=z+Range(rng,-1.65f,1.65f);
                    float grove=.58f+.19f*Mathf.Sin(xx*.32f+zz*.20f)+.13f*Mathf.Cos(zz*.31f-xx*.15f);
                    if(rng.NextDouble()>grove || !Owned(new Vector3(xx,0,zz)) || Reserved(xx,zz,.62f,true) ||
                        treeSites.Any(t=>Vector2.Distance(new Vector2(xx,zz),new Vector2(t.x,t.z))<2.65f))continue;
                    if (!Sample(ground,xx,zz,.58f,out var at)) continue;
                    int variant=rng.Next(100);
                    string model=variant<29?TreeModels[0]:variant<56?TreeModels[1]:variant<73?TreeModels[2]:
                        variant<83?TreeModels[3]:variant<93?TreeModels[4]:TreeModels[5];
                    float height=variant>=93?Range(rng,4.0f,6.4f):Range(rng,4.4f,9.0f);
                    if(zz<-110&&xx>0)height*=.72f;
                    var foot=Plant(models[model],canopy,at,height,Range(rng,0,360),Range(rng,.80f,1.10f),true,
                        shader,folder,materials,ground,out float groundY);
                    treeSites.Add(foot);placed.Add((foot,groundY));trees++;
                }
                var lowSites = new List<Vector3>();
                for(float z=Near+.8f;z<Far;z+=2.65f)
                for(float x=West+.9f;x<East;x+=2.95f)
                {
                    float xx=x+Range(rng,-1.2f,1.2f), zz=z+Range(rng,-1.0f,1.0f);
                    float patch=.42f+.19f*Mathf.Cos(xx*.34f-zz*.42f);
                    if(rng.NextDouble()>patch || !Owned(new Vector3(xx,0,zz)) || Reserved(xx,zz,.35f,false) ||
                        treeSites.Any(t=>Vector2.Distance(new Vector2(xx,zz),new Vector2(t.x,t.z))<.72f) ||
                        lowSites.Any(t=>Vector2.Distance(new Vector2(xx,zz),new Vector2(t.x,t.z))<1.10f))continue;
                    if (!Sample(ground,xx,zz,.53f,out var at))continue;
                    int variant=rng.Next(100);
                    string model=variant<39?LowModels[0]:variant<61?LowModels[1]:variant<82?LowModels[2]:LowModels[3];
                    float height=variant<39?Range(rng,.29f,.69f):variant<61?Range(rng,.43f,.81f):Range(rng,.19f,.46f);
                    if(xx>2&&zz< -91&&zz> -105) height=Mathf.Min(height,.37f);
                    var foot=Plant(models[model],understory,at,height,Range(rng,0,360),Range(rng,.81f,1.18f),false,
                        shader,folder,materials,ground,out float groundY);
                    lowSites.Add(foot);placed.Add((foot,groundY));low++;
                }
                if (trees<30 || low<45) throw new InvalidOperationException($"Insufficient valid woodland sites ({trees} trees, {low} understory); no legacy planting retired.");

                int retired=0;
                foreach(var old in replace)
                foreach(var renderer in old.GetComponentsInChildren<MeshRenderer>())
                {
                    if(!renderer.enabled) continue;
                    Undo.RecordObject(renderer,"Retire replaced intro vegetation renderer");
                    renderer.enabled=false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                    retired++;
                }
                if (protectedPoses.Any(p=>!p.Matches()) || group.GetComponentsInChildren<Collider>(true).Length!=0)
                    throw new InvalidOperationException("Protected landmark or collision ownership changed.");
                float worst=placed.Max(p=>Mathf.Abs(p.foot.y-p.terrain));
                report.Add($"Planted {trees} trees and {low} understory clumps; retired {retired} exact legacy renderers.");
                report.Add($"Max ground-seat distance (including authored sink): {worst:F3}m; no new colliders; {protectedPoses.Length} protected landmark matrices/active states unchanged.");
                report.Add("Native Play proof still needed for clearance and landmark visibility from the actual camera.");
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Unable to save portal vegetation R3.");
                Undo.CollapseUndoOperations(undo);
                File.WriteAllLines(Output+"/result.txt",report);
                Debug.Log($"[DarkFantasy] Portal intro R3: {trees} trees, {low} understory, {retired} replaced renderers.");
            }
            catch (Exception e)
            {
                Undo.RevertAllDownToGroup(undo);
                File.WriteAllLines(Output+"/error.txt",report.Concat(new[]{e.ToString()}));
                throw;
            }
        }

        [MenuItem("Dark Fantasy/Franks Conveyor/Densify installed portal woodland")]
        public static void DensifyCanopy()
        {
            const string revision = "03 | R3 canopy mass and shaded understory";
            var scene = SceneManager.GetActiveScene();
            if (scene.path != FranksConveyorBuilder.ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Use saved FranksConveyor in stable Edit Mode.");
            var roots = scene.GetRootGameObjects();
            var terrainRoot = roots.Single(go => go.name == TerrainRemodelPass.RootName).transform;
            var planted = terrainRoot.Find(GroupName);
            if (!planted) throw new InvalidOperationException("Install Portal Woodland R3 first.");
            if (planted.Find(revision)) { Debug.Log("[DarkFantasy] R3 canopy mass correction already installed."); return; }
            var canopy = planted.Find("01 | Grey pine canopy and mixed trunks");
            var low = planted.Find("02 | Fern, scrub and shoulder clumps");
            if (!canopy || !low) throw new InvalidOperationException("Expected original R3 planting groups.");
            var ground = terrainRoot.GetComponentsInChildren<MeshCollider>().Single(c=>c.name=="Relief | Continuous authoritative terrain");
            var shader = Shader.Find("DarkFantasy/Vegetation Wind Lit");
            if (!shader || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Vegetation wind shader invalid.");
            var models = new[] {"Pine_5","Pine_2","CommonTree_3","CommonTree_5"}
                .Select(name=>AssetDatabase.LoadAssetAtPath<GameObject>(Nature+name+".fbx")).ToArray();
            if (models.Any(model=>!model)) throw new InvalidOperationException("Existing canopy variants missing.");
            if (canopy.GetComponentsInChildren<Collider>(true).Length!=0 || low.GetComponentsInChildren<Collider>(true).Length!=0)
                throw new InvalidOperationException("R3 plants acquired authored collision; inspect before resizing.");
            var landmarks = roots.SelectMany(go=>go.GetComponentsInChildren<Transform>(true))
                .Where(t=>Protected(t.name) && t.gameObject.activeInHierarchy).Select(t=>new Pose(t)).ToArray();
            Directory.CreateDirectory(Output);
            string stamp=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff");
            File.Copy(scene.path,Output+"/before-canopy-"+stamp+".unity");
            string folder=Generated+"/Canopy_"+stamp.Replace('-','_');
            AssetDatabase.CreateFolder(Generated,Path.GetFileName(folder));

            Undo.IncrementCurrentGroup();
            int undo=Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Densify existing portal woodland");
            try
            {
                var group=Group(planted,revision);
                var backing=Group(group,"Closed canopy backing | mixed established trees");
                var rng=new System.Random(51487);
                var originals=canopy.Cast<Transform>().ToArray();
                bool bendMoved=MoveBendPine(originals,ground);
                var sites=originals.Select(t=>t.position).ToList();
                int grown=0, newTrees=0;
                foreach (var tree in originals)
                {
                    var p=tree.position;
                    if (!CanopyBand(p.z) || Reserved(p.x,p.z,.70f,true) ||
                        tree.name.StartsWith("DeadTree_",StringComparison.Ordinal) ||
                        Mathf.Sin(p.z*.29f+p.x*.39f)+.45f*Mathf.Cos(p.x*.24f-p.z*.15f)<-.21f) continue;
                    var wind=tree.GetComponent<VegetationWind>();
                    var renderers=tree.GetComponentsInChildren<MeshRenderer>().Where(r=>r.enabled).ToArray();
                    if (!wind || renderers.Length==0) continue;
                    var before=BoundsOf(renderers);
                    // Keep the originally tested trunk footprint fixed; this edit changes crown mass only.
                    if (!Sample(ground,p.x,p.z,.46f,out var support)) continue;
                    Undo.RecordObject(tree,"Increase established canopy height and spread");
                    Undo.RecordObject(wind,"Rebind wind around resized canopy");
                    wind.enabled=false;
                    before=BoundsOf(renderers);
                    float height=Mathf.Max(before.size.y,Range(rng,8.7f,11.8f));
                    float ratio=height/Mathf.Max(.05f,before.size.y);
                    float spread=Range(rng,1.17f,1.43f)*Mathf.Lerp(1,1.16f,Mathf.InverseLerp(1,2,ratio));
                    tree.localScale=Vector3.Scale(tree.localScale,new Vector3(spread,ratio,spread));
                    var after=BoundsOf(renderers);
                    tree.position+=Vector3.up*(support.y-.065f-after.min.y);
                    BindWind(wind,renderers,height);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(tree);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(wind);
                    grown++;
                }
                var materials=new Dictionary<(Material,bool),Material>();
                // Offset from the cart or away-route center, with wide and narrow stands separated by existing gaps.
                for(float z=-160;z<=-26;z+=3.9f)
                {
                    if(!CanopyBand(z))continue;
                    for(int lane=0;lane<4;lane++)
                    {
                        float sign=lane%2==0?-1:1;
                        float zz=z+Range(rng,-1.2f,1.2f);
                        float route=zz<=-102?RightTurnCentre(zz):TerrainRemodelPass.HillRoadCentre(zz);
                        float xx=route+sign*(lane<2?Range(rng,4.7f,7.6f):Range(rng,8.5f,12.7f));
                        if(!Owned(new Vector3(xx,0,zz)) || Reserved(xx,zz,.78f,true) || zz>=-109&&zz<=-93 ||
                            sites.Any(site=>Vector2.Distance(new Vector2(xx,zz),new Vector2(site.x,site.z))<3.65f) ||
                            !Sample(ground,xx,zz,.58f,out var at))continue;
                        var model=models[rng.Next(models.Length)];
                        var basePoint=Plant(model,backing,at,Range(rng,8.2f,11.5f),Range(rng,0,360),Range(rng,.94f,1.22f),
                            true,shader,folder,materials,ground,out _);
                        sites.Add(basePoint);
                        newTrees++;
                        if(newTrees>=36)break;
                    }
                    if(newTrees>=36)break;
                }
                int grouped=ClusterFerns(low,sites,ground,rng);
                int muted=ShadeUnderstory(low,folder);
                if (grown<10 || newTrees<7 || muted==0 || landmarks.Any(p=>!p.Matches()) ||
                    planted.GetComponentsInChildren<Collider>(true).Length!=0)
                    throw new InvalidOperationException($"Canopy correction failed ownership/coverage checks ({grown} grown, {newTrees} backing, {muted} understory).");
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene))throw new IOException("Unable to save canopy correction.");
                Undo.CollapseUndoOperations(undo);
                File.WriteAllText(Output+"/canopy.txt",$"Increased {grown} established crowns; added {newTrees} backing trees; subdued {muted} existing understory renderers.\n"+
                    $"Bend pine moved away from lane: {bendMoved}; clustered {grouped} existing fern clumps near tree bases.\n"+
                    $"Rebound wind after resizing and terrain seating. Protected landmarks exact; no added colliders.\n"+
                    "Cart/foot/away route reserves and eastern castle opening held. Review matched Game View and rerun native traversals.\n");
                Debug.Log($"[DarkFantasy] R3 canopy correction: {grown} resized, {newTrees} backing, {muted} understory muted.");
            }
            catch
            {
                Undo.RevertAllDownToGroup(undo);
                throw;
            }
        }

        private static bool MoveBendPine(Transform[] trees,Collider ground)
        {
            var target=new Vector3(.874f,0,-121.065f);
            var pine=trees.FirstOrDefault(t=>t.name.StartsWith("Pine_3",StringComparison.Ordinal) &&
                Vector2.Distance(new Vector2(t.position.x,t.position.z),new Vector2(target.x,target.z))<.4f);
            if(!pine)return false;
            foreach(var candidate in new[]{new Vector2(-1.37f,-122.35f),new Vector2(-1.95f,-121.45f)})
            {
                if(!Owned(new Vector3(candidate.x,0,candidate.y)) || Reserved(candidate.x,candidate.y,.78f,true) ||
                    trees.Any(t=>t!=pine && Vector2.Distance(candidate,new Vector2(t.position.x,t.position.z))<2.7f) ||
                    !Sample(ground,candidate.x,candidate.y,.58f,out var support))continue;
                return MovePlanted(pine,support,true);
            }
            return false;
        }

        private static int ClusterFerns(Transform low,List<Vector3> trees,Collider ground,System.Random rng)
        {
            int grouped=0;
            var occupied=low.Cast<Transform>().Select(t=>t.position).ToList();
            foreach(var fern in low.Cast<Transform>().Where(t=>t.name.StartsWith("Fern_1",StringComparison.Ordinal)).ToArray())
            {
                var old=fern.position;
                if(grouped>=42 || old.z>=-109&&old.z<=-93 || rng.NextDouble()>.64)continue;
                var tree=trees.OrderBy(t=>new Vector2(t.x-old.x,t.z-old.z).sqrMagnitude).First();
                var gap=new Vector2(tree.x-old.x,tree.z-old.z).magnitude;
                if(gap<2.1f||gap>7f)continue;
                for(int attempt=0;attempt<3;attempt++)
                {
                    float angle=Range(rng,0,Mathf.PI*2);
                    float radius=Range(rng,.86f,1.60f);
                    float x=tree.x+Mathf.Cos(angle)*radius,z=tree.z+Mathf.Sin(angle)*radius;
                    if(!Owned(new Vector3(x,0,z)) || Reserved(x,z,.42f,false) ||
                        occupied.Any(t=>new Vector2(x-t.x,z-t.z).sqrMagnitude<.45f) ||
                        !Sample(ground,x,z,.53f,out var support))continue;
                    if(!MovePlanted(fern,support,false))break;
                    occupied.Add(fern.position);
                    grouped++;
                    break;
                }
            }
            return grouped;
        }

        private static bool MovePlanted(Transform plant,Vector3 support,bool tree)
        {
            var wind=plant.GetComponent<VegetationWind>();
            var renderers=plant.GetComponentsInChildren<MeshRenderer>().Where(r=>r.enabled).ToArray();
            if(!wind||renderers.Length==0)return false;
            Undo.RecordObject(plant,"Reposition established woodland planting");
            Undo.RecordObject(wind,"Rebind moved woodland planting");
            wind.enabled=false;
            var bounds=BoundsOf(renderers);
            var delta=support-plant.position;
            delta.y=support.y-bounds.min.y-(tree ? .065f : .025f);
            plant.position+=delta;
            float h=bounds.size.y;
            if(tree)BindWind(wind,renderers,h);
            else
            {
                wind.Configure(renderers,BoundsOf(renderers),h*.13f,h*.027f,h*.024f,1.75f,5.1f);
                wind.enabled=true;
                EditorUtility.SetDirty(wind);
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(plant);
            PrefabUtility.RecordPrefabInstancePropertyModifications(wind);
            return true;
        }

        private static bool CanopyBand(float z) =>
            (z>=-162 && z<=-148) || (z>=-143 && z<=-129) || (z>=-127 && z<=-120) ||
            (z>=-92 && z<=-85) || (z>=-82 && z<=-68) || (z>=-62 && z<=-47) || (z>=-42 && z<=-26);

        private static void BindWind(VegetationWind wind,MeshRenderer[] renderers,float height)
        {
            wind.Configure(renderers,BoundsOf(renderers),height*.035f,height*.005f,height*.008f,2.45f,4.1f);
            wind.enabled=true;
            EditorUtility.SetDirty(wind);
        }

        private static int ShadeUnderstory(Transform scope,string folder)
        {
            var palette=new Dictionary<Material,Material>();
            int touched=0;
            foreach(var renderer in scope.GetComponentsInChildren<MeshRenderer>())
            {
                var p=renderer.transform.position;
                if(p.z<-164 || p.z>-12)continue;
                var slots=renderer.sharedMaterials;
                bool changed=false;
                for(int i=0;i<slots.Length;i++)
                {
                    var original=slots[i];
                    if(!original || !original.HasProperty("_BaseColor"))continue;
                    if(!palette.TryGetValue(original,out var shaded))
                    {
                        shaded=new Material(original){name=original.name+" | shaded groundcover"};
                        var tint=original.GetColor("_BaseColor");
                        shaded.SetColor("_BaseColor",tint*new Color(.72f,.59f,.55f,1));
                        shaded.DisableKeyword("_EMISSION");
                        if(shaded.HasProperty("_EmissionColor"))shaded.SetColor("_EmissionColor",Color.black);
                        AssetDatabase.CreateAsset(shaded,folder+"/Groundcover_"+palette.Count.ToString("D2")+".mat");
                        palette.Add(original,shaded);
                    }
                    slots[i]=shaded;changed=true;
                }
                if(!changed)continue;
                Undo.RecordObject(renderer,"Subdue bright intro groundcover");
                renderer.sharedMaterials=slots;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                touched++;
            }
            return touched;
        }

        private static bool Owned(Vector3 p) => p.z>=Near&&p.z<=Far&&p.x>=West&&p.x<=East&&
            p.x>TerrainRemodelPass.HillWestX(p.z)+.65f&&p.x<TerrainRemodelPass.HillCoastTopX(p.z)-.75f;

        private static bool Reserved(float x,float z,float radius,bool tree)
        {
            if(z>=Near&&z<=-102&&Mathf.Abs(x-RightTurnCentre(z))<1.55f+radius)return true;
            if(z> -102&&Mathf.Abs(x-TerrainRemodelPass.HillRoadCentre(z))<(z>-31?3.85f:3.13f)+radius)return true;
            if(z>=-89.36f&&z<=-34&&Mathf.Abs(x-ForestApproachPass.FootRouteCentre(z))<1.05f+radius)return true;
            if(z>=-101&&z<=-86&&Mathf.Abs(x-Mathf.Lerp(4.55f,5.65f,Mathf.InverseLerp(-101,-90,z)))<.84f+radius)return true;
            if(z>=-106.3f&&z<=-96.2f&&x>=-10.1f&&x<=4.1f)return true;
            // Keep the eastern opening from the arrival apron to the castle silhouette.
            if(tree&&z>=-109&&z<=-93&&x>1.9f)return true;
            if(z> -26&&Mathf.Abs(x)<(tree?8.7f:5.6f))return true;
            return false;
        }

        private static float RightTurnCentre(float z)
        {
            for(int i=0;i<TurnZ.Length-1;i++)
                if(z>=TurnZ[i+1])return Mathf.Lerp(TurnX[i],TurnX[i+1],
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(TurnZ[i],TurnZ[i+1],z)));
            return TurnX[TurnX.Length-1];
        }

        private static bool IsPlant(string n)
        {
            if(n.StartsWith("Forest ",StringComparison.OrdinalIgnoreCase))n=n.Substring(7);
            return new[]{"Pine_","CommonTree_","DeadTree_","TwistedTree_","Meshy tree ",
                "Bush_","Grass_","Fern_","Reed_","Shrub_"}.Any(prefix=>n.StartsWith(prefix,StringComparison.OrdinalIgnoreCase));
        }
        private static bool Protected(string n) => n.StartsWith("Stone portal",StringComparison.OrdinalIgnoreCase) ||
            n.StartsWith("Portal |",StringComparison.OrdinalIgnoreCase) || n.StartsWith("Portal arrival",StringComparison.OrdinalIgnoreCase) ||
            n.StartsWith("Distant castle",StringComparison.OrdinalIgnoreCase) || n.StartsWith("Wayfinding ",StringComparison.OrdinalIgnoreCase) ||
            n.IndexOf("sign",StringComparison.OrdinalIgnoreCase)>=0 || n.StartsWith("Front stair",StringComparison.OrdinalIgnoreCase) ||
            n.StartsWith("Meshy porch",StringComparison.OrdinalIgnoreCase) || n.StartsWith("Frank |",StringComparison.OrdinalIgnoreCase);
        private static IEnumerable<Transform> Ancestors(Transform t) { for(var p=t.parent;p;p=p.parent)yield return p; }
        private static float Range(System.Random r,float a,float b) => Mathf.Lerp(a,b,(float)r.NextDouble());

        private static bool Sample(Collider ground,float x,float z,float minimumNormal,out Vector3 point)
        {
            bool found=ground.Raycast(new Ray(new Vector3(x,25,z),Vector3.down),out var hit,70)&&hit.normal.y>=minimumNormal&&hit.point.y>-15;
            point=found?hit.point:default;
            return found;
        }

        private static Vector3 Plant(GameObject model,Transform parent,Vector3 at,float height,float yaw,float width,bool tree,
            Shader windShader,string folder,Dictionary<(Material,bool),Material> copies,Collider ground,out float terrainY)
        {
            var plant=(GameObject)PrefabUtility.InstantiatePrefab(model,parent);
            Undo.RegisterCreatedObjectUndo(plant,"Plant "+model.name);
            plant.name=model.name+" | R3";
            plant.transform.SetPositionAndRotation(at,Quaternion.Euler(0,yaw,0));
            foreach(var collider in plant.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
            var renderers=plant.GetComponentsInChildren<MeshRenderer>().Where(r=>r.enabled).ToArray();
            if(renderers.Length==0)throw new InvalidOperationException("No plant renderer in "+model.name);
            Bounds combined=BoundsOf(renderers);
            if(combined.size.y<.02f)throw new InvalidOperationException("Degenerate plant bounds in "+model.name);
            float scale=height/combined.size.y;
            plant.transform.localScale=Vector3.Scale(plant.transform.localScale,new Vector3(scale*width,scale,scale*width));
            combined=BoundsOf(renderers);
            // Prefer the woody base renderer; canopy or leaf planes can be wider than the visible roots.
            var bark=renderers.Where(r=>r.sharedMaterials.Any(m=>m&&m.name.IndexOf("Bark",StringComparison.OrdinalIgnoreCase)>=0))
                .OrderBy(r=>r.bounds.min.y).FirstOrDefault();
            var baseBounds=bark?bark.bounds:renderers.OrderBy(r=>r.bounds.min.y).First().bounds;
            Vector3 foot=new Vector3(baseBounds.center.x,combined.min.y,baseBounds.center.z);
            float sink=tree ? .065f : .025f;
            // The bark base, not the imported origin or canopy center, seats at the tested terrain point.
            plant.transform.position+=at-foot-Vector3.up*sink;
            foot=at-Vector3.up*sink;
            if(!Sample(ground,foot.x,foot.z,.47f,out var support))
                throw new InvalidOperationException("Planting point lost authoritative ground support.");
            terrainY=support.y;
            combined=BoundsOf(renderers);
            foreach(var renderer in renderers)
            {
                var source=renderer.sharedMaterials;
                for(int slot=0;slot<source.Length;slot++)
                    if(source[slot])source[slot]=WindMaterial(source[slot],tree,windShader,folder,copies);
                renderer.sharedMaterials=source;
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject,GameObjectUtility.GetStaticEditorFlags(renderer.gameObject)&~StaticEditorFlags.BatchingStatic);
            }
            var wind=plant.GetComponent<VegetationWind>()??Undo.AddComponent<VegetationWind>(plant);
            wind.Configure(renderers,combined,tree?height*.035f:height*.13f,tree?height*.005f:height*.027f,
                tree?height*.008f:height*.024f,tree?2.45f:1.75f,tree?4.1f:5.1f);
            EditorUtility.SetDirty(wind);
            return foot;
        }

        private static Bounds BoundsOf(MeshRenderer[] renderers)
        {
            var b=renderers[0].bounds;
            foreach(var r in renderers)b.Encapsulate(r.bounds);
            return b;
        }

        private static Material WindMaterial(Material input,bool tree,Shader shader,string folder,Dictionary<(Material,bool),Material> copies)
        {
            var key=(input,tree);
            if(copies.TryGetValue(key,out var existing))return existing;
            // Prefer the project atlas variants already curated for this forest; never edit shared assets.
            string clean=input.name.Replace('/','_');
            var local=AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/FranksConveyor/Prop_"+clean+".mat");
            var source=local?local:input;
            var output=new Material(shader){name="Intro woodland | "+input.name};
            if(source.shader.name=="Universal Render Pipeline/Lit"||source.shader==shader)output.CopyPropertiesFromMaterial(source);
            var tex=source.HasProperty("_BaseMap")?source.GetTexture("_BaseMap"):source.HasProperty("_MainTex")?source.GetTexture("_MainTex"):null;
            output.SetTexture("_BaseMap",tex);
            var color=source.HasProperty("_BaseColor")?source.GetColor("_BaseColor"):source.HasProperty("_Color")?source.GetColor("_Color"):Color.white;
            output.SetColor("_BaseColor",color*(tree?new Color(.85f,.88f,.88f,1):new Color(.70f,.77f,.74f,1)));
            output.SetFloat("_Metallic",0);output.SetFloat("_Smoothness",.08f);
            output.SetFloat("_SpecularHighlights",0);output.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            output.SetFloat("_EnvironmentReflections",0);output.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            output.SetFloat("_CaptureTime",-1);output.SetShaderPassEnabled("MotionVectors",false);
            AssetDatabase.CreateAsset(output,folder+"/Wind_"+copies.Count.ToString("D2")+".mat");
            copies.Add(key,output);
            return output;
        }

        private static Transform Group(Transform parent,string name)
        {
            var go=new GameObject(name);Undo.RegisterCreatedObjectUndo(go,"Create "+name);go.transform.SetParent(parent,false);return go.transform;
        }

        private readonly struct Pose
        {
            private readonly Transform transform;
            private readonly Matrix4x4 matrix;
            private readonly bool active;
            internal Pose(Transform t){transform=t;matrix=t.localToWorldMatrix;active=t.gameObject.activeSelf;}
            internal bool Matches()=>transform&&transform.localToWorldMatrix.Equals(matrix)&&transform.gameObject.activeSelf==active;
        }
    }
}
