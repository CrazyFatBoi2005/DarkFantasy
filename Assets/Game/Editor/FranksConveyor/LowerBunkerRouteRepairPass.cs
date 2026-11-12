using System;
using System.IO;
using System.Linq;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    /// <summary>One-time migration of the installed pre-repair bunker geometry.</summary>
    public static class LowerBunkerRouteRepairPass
    {
        const string Output="output/franks-lower-bunker";
        const string Marker="08 | Lift junction and stair route repaired";

        [MenuItem("Dark Fantasy/Franks Conveyor/Repair Installed Lower Bunker Route")]
        public static void Apply()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=FranksConveyorBuilder.ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Saved idle FranksConveyor is required.");
            var root=scene.GetRootGameObjects().Single(g=>g.name==LowerBunkerPass.RootName).transform;
            if(root.Find(Marker))return;
            var approach=root.Find("01 | Closed lift bypass and old barn branch");
            var booth=root.Find("04 | Southwest barred inspection booth");
            if(!approach || !booth)throw new InvalidOperationException("Expected installed bunker groups.");
            var wall=approach.Find("North retaining masonry");
            var bridge=approach.Find("Old barn access bridge");
            var sides=booth.Cast<Transform>().Where(t=>t.name=="Stair blind side").ToArray();
            if(!wall || !bridge || !wall.TryGetComponent<BoxCollider>(out var solid) || !solid.enabled ||
                Mathf.Abs(wall.localPosition.z-6.15f)>.01f || Mathf.Abs(wall.localScale.x-35.47f)>.015f ||
                Mathf.Abs(bridge.localScale.x-2.8f)>.015f || sides.Length!=2 ||
                sides.Any(t=>Mathf.Abs(t.localPosition.z-47.75f)>.015f || Mathf.Abs(t.localScale.z-6.95f)>.015f) ||
                booth.Find("Accent anchor | stowed door leaf"))
                throw new InvalidOperationException("Installed route does not match the known original dimensions; inspect before migration.");
            var rails=scene.GetRootGameObjects().Single(g=>g.name=="08 | Conveyor rails and pens");
            var actionNames=new[]{FarmAction.StartDelivery,FarmAction.Inspect,FarmAction.Operator,FarmAction.Release,FarmAction.Catalogue,FarmAction.Clerk};
            var controls=actionNames.Select(a=>rails.GetComponentsInChildren<ConveyorInteraction>(true).Single(c=>c.Action==a)).ToArray();
            var review=root.Find("Lower bunker | imported accent review");
            if(!review)throw new InvalidOperationException("Expected active imported lower accent review group.");
            var supervisor=review.GetComponentsInChildren<Transform>().Single(t=>t.name=="Supervisor | static A-pose behind glass");
            var glass=root.GetComponentsInChildren<MeshRenderer>().Single(r=>r.name=="Continuous sealed observer glass");
            if(!glass.sharedMaterial)throw new InvalidOperationException("Expected local observer glass material.");
            const string doorName="Stone door leaf | stowed visual candidate";
            if(review.GetComponentsInChildren<Transform>(true).Any(t=>t.name==doorName))
                throw new InvalidOperationException("A stowed door instance already exists; inspect before route repair.");
            var doorPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/LowerBunkerAccents/Generated/Door.prefab");
            if(!doorPrefab || !doorPrefab.TryGetComponent<MeshFilter>(out var doorFilter) || !doorFilter.sharedMesh ||
                doorPrefab.GetComponentsInChildren<Collider>(true).Length!=0)
                throw new InvalidOperationException("Expected an imported visual-only Door prefab.");
            var doorSize=doorFilter.sharedMesh.bounds.size;
            if(Mathf.Min(doorSize.x,Mathf.Min(doorSize.y,doorSize.z))<.0001f)throw new InvalidOperationException("Degenerate door dimensions.");
            var oldFaces=approach.Cast<Transform>().Where(t=>t.name=="Rough masonry face" && Mathf.Abs(t.localPosition.z-6.45f)<.025f &&
                t.localPosition.x+t.localScale.x*.5f> -1.35f && t.localPosition.x-t.localScale.x*.5f<2.35f).ToArray();

            string run="Assets/Game/Art/FranksConveyor/LowerBunkerRouteRepair_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            Directory.CreateDirectory(run);Directory.CreateDirectory(Output);AssetDatabase.Refresh();
            if(!EditorSceneManager.SaveScene(scene,run+"/Before.unity",true))throw new IOException("Route backup failed.");
            Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Open the lower lift junction and repair original route edges");
            try
            {
                var repairs=Group(root,Marker);
                var west=Object.Instantiate(wall.gameObject,approach).transform;
                Undo.RegisterCreatedObjectUndo(west.gameObject,"Preserve west retaining masonry");
                Undo.RecordObject(wall.gameObject,"Rename east retaining masonry");
                wall.name="North retaining masonry | east of lift";
                west.name="North retaining masonry | west of lift";
                Resize(west,new Vector3(-2.65f,1.6f,6.15f),new Vector3(2.60f,3.2f,.52f),run+"/WestWall.asset");
                Resize(wall,new Vector3(16.935f,1.6f,6.15f),new Vector3(29.17f,3.2f,.52f),run+"/EastWall.asset");
                foreach(var tile in oldFaces)
                {
                    var r=tile.GetComponent<MeshRenderer>();
                    if(!r || !r.enabled)continue;
                    Undo.RecordObject(r,"Clear decorative masonry from the lift opening");r.enabled=false;
                }
                Resize(bridge,new Vector3(-1.625f,-.2f,7.6f),new Vector3(.75f,.40f,2.4f),run+"/BarnJoint.asset");
                for(int i=0;i<sides.Length;i++)
                {
                    var p=sides[i].localPosition;p.z=47.10f;
                    Resize(sides[i],p,new Vector3(.26f,4.68f,5.60f),run+"/StairSide_"+i+".asset");
                }
                var anchor=Group(booth,"Accent anchor | stowed door leaf");
                anchor.localPosition=new Vector3(-11.09f,3.55f,43.97f);
                var door=(GameObject)PrefabUtility.InstantiatePrefab(doorPrefab,review);
                Undo.RegisterCreatedObjectUndo(door,"Place imported stowed magical door");
                door.name=doorName;
                door.transform.SetPositionAndRotation(anchor.position,anchor.rotation);
                door.transform.localScale=new Vector3(1.88f/doorSize.x,2.82f/doorSize.y,.23f/doorSize.z);
                PrefabUtility.RecordPrefabInstancePropertyModifications(door.transform);
                foreach(var c in controls)
                    foreach(var r in c.GetComponents<Renderer>())
                    {Undo.RecordObject(r,"Hide prototype control cube only");r.enabled=false;}
                var supervision=supervisor.GetComponentsInChildren<Renderer>().Where(r=>r.enabled).ToArray();
                if(supervision.Length==0)throw new InvalidOperationException("The imported supervisor has no active renderer.");
                float shoeY=supervision.Min(r=>r.bounds.min.y);
                Undo.RecordObject(supervisor,"Ground supervisor on observer room floor");
                supervisor.position+=Vector3.up*(root.position.y-shoeY);
                PrefabUtility.RecordPrefabInstancePropertyModifications(supervisor);
                var pane=new Material(glass.sharedMaterial){name="Smoked observer glass | low opacity"};
                var color=pane.GetColor("_BaseColor");color.a=.06f;pane.SetColor("_BaseColor",color);
                pane.SetFloat("_Smoothness",0);pane.SetFloat("_EnvironmentReflections",0);
                pane.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");pane.DisableKeyword("_EMISSION");
                if(pane.HasProperty("_EmissionColor"))pane.SetColor("_EmissionColor",Color.black);
                AssetDatabase.CreateAsset(pane,run+"/ObserverGlass.mat");
                Undo.RecordObject(glass,"Improve local glass readability");glass.sharedMaterial=pane;
                var lamp=Group(repairs,"Observer | local warm face light");
                lamp.localPosition=new Vector3(15.2f,2.3f,54f);
                var point=Undo.AddComponent<Light>(lamp.gameObject);point.type=LightType.Point;
                point.color=new Color(1,.72f,.46f);point.range=3.5f;point.intensity=3;point.shadows=LightShadows.None;
                Physics.SyncTransforms();
                AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);
                File.WriteAllLines(Output+"/route-repair.txt",new[]{
                    $"Installed route correction {DateTime.UtcNow:O}. Backup {run}/Before.unity.",
                    "North masonry split to leave a clear lift gap x=-1.35..2.35, local z=6.15. Off-route finishes retained.",
                    $"Hid {oldFaces.Length} decorative stones crossing the opening. Preserved active material references and rebuilt only changed cuboid metric UVs.",
                    "Stair sides end z49.90; barn bridge now x−2..−1.25. Stowed magical door visual placed at the authored non-blocking anchor.",
                    $"Six prototype control cube renderers hidden; colliders/components retained. Supervisor ground corrected from y={shoeY:F3} to {root.position.y:F3}. Freight untouched.",
                    "Observer pane uses local alpha .06, no reflections/emission; added warm point light. Pane collision retained; global rendering unchanged.",
                    "Run the actual CharacterController proof again."
                });
                if(!EditorSceneManager.SaveScene(scene))throw new IOException("Could not save scoped route repair.");
                Undo.CollapseUndoOperations(undo);
                Debug.Log("[DarkFantasy] Lower bunker route repair saved. Run fresh Play proof.");
            }
            catch{Undo.RevertAllDownToGroup(undo);throw;}
        }

        static void Resize(Transform t,Vector3 center,Vector3 size,string path)
        {
            Undo.RecordObject(t,"Fit repaired lower collision and visual extents");
            t.localPosition=center;t.localScale=size;
            var filter=t.GetComponent<MeshFilter>();
            if(!filter || !filter.sharedMesh || !filter.sharedMesh.name.StartsWith("Bunker metric stone ",StringComparison.Ordinal))
                return; // The old unfinished layout already has regular cube UVs.
            var mesh=Object.Instantiate(filter.sharedMesh);mesh.name="Bunker metric stone | route repair";
            var vv=mesh.vertices;var nn=mesh.normals;var uv=new Vector2[vv.Length];
            var scale=t.lossyScale;
            for(int i=0;i<vv.Length;i++)
            {
                var v=Vector3.Scale(vv[i],scale);var n=nn[i];
                uv[i]=.7f*(Mathf.Abs(n.y)>.5f?new Vector2(v.x,v.z):Mathf.Abs(n.x)>.5f?new Vector2(v.z,v.y):new Vector2(v.x,v.y));
            }
            mesh.uv=uv;AssetDatabase.CreateAsset(mesh,path);
            Undo.RecordObject(filter,"Preserve metric UV density on resized stone");filter.sharedMesh=mesh;
        }
        static Transform Group(Transform parent,string name)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,false);
            Undo.RegisterCreatedObjectUndo(go,"Mark scoped bunker route repair");return go.transform;
        }
    }
}
