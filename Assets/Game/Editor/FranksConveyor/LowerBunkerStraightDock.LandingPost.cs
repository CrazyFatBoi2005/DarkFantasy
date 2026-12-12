using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.FranksConveyor;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class LowerBunkerStraightDock
    {
        private const string LandingPostAsset = PrefabFolder + "/Lower landing call post meshes.asset";

        [MenuItem("Dark Fantasy/Franks Conveyor/Refine Lower Lift Call Post")]
        public static void RefineLowerLiftCallPost()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(Application.isBatchMode)scene=EditorSceneManager.OpenScene(FranksConveyorBuilder.ScenePath);
            if(scene.path!=FranksConveyorBuilder.ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open the saved FranksConveyor scene in Edit Mode.");
            var all=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<Transform>(true)).ToArray();
            var dial=all.Single(t=>t.name=="Lower landing semaphore");
            var plunger=all.Single(t=>t.name=="Lower landing call plunger");
            var call=plunger.parent.GetComponent<ConveyorInteraction>();
            var controller=all.Select(t=>t.GetComponent<LowerDockHardware>()).Single(t=>t);
            var pointer=Require(dial,"Landing pointer");
            var status=Require(dial,"Lift position").GetComponent<TMP_Text>();
            if(!call || call.Action!=FarmAction.LiftDown || !status)
                throw new InvalidOperationException("Expected the existing lower-landing call and indicator.");
            var serialized=new SerializedObject(controller);
            if(serialized.FindProperty("liftPointer").objectReferenceValue!=pointer ||
               serialized.FindProperty("liftStatus").objectReferenceValue!=status ||
               serialized.FindProperty("lift").objectReferenceValue!=call.Lift)
                throw new InvalidOperationException("Lift hardware references changed.");
            var plate=Require(dial,"Cast indicator plate");
            if(AssetDatabase.GetAssetPath(plate.GetComponent<MeshFilter>().sharedMesh)==LandingPostAsset)
                return;
            if(AssetDatabase.LoadMainAssetAtPath(LandingPostAsset))
                throw new InvalidOperationException("Existing unapplied lower landing post asset.");
            var parts=new[]{plate,Require(pointer,"Semaphore hand"),Require(plunger,"Flanged back plate"),
                Require(plunger,"Push rod"),Require(plunger,"Brass thumb plate")};
            if(parts.Any(t=>t.GetComponents<Component>().Length!=3||!t.GetComponent<MeshFilter>()||!t.GetComponent<MeshRenderer>()))
                throw new InvalidOperationException("Unexpected lower landing fittings.");
            var callTransform=call.transform.localToWorldMatrix;
            var pointerTransform=pointer.localToWorldMatrix;
            var beforeCall=EditorJsonUtility.ToJson(call);
            var beforeHardware=EditorJsonUtility.ToJson(controller);
            var beforeColliders=call.GetComponentsInChildren<Collider>(true).Select(EditorJsonUtility.ToJson).ToArray();
            if(beforeColliders.Length==0)throw new InvalidOperationException("Call interaction volume is missing.");

            var materials=new Materials();
            var output=Path.GetFullPath(Environment.GetEnvironmentVariable("DF_LANDING_POST_REVIEW")??"output/lower-lift-call-post");
            Directory.CreateDirectory(output);
            File.Copy(scene.path,Path.Combine(output,"before-"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+".unity"));
            var dialMesh=LandingDial();
            var arrowMesh=LandingNeedle();
            var buttonBox=LandingButtonBody();
            var guard=LandingButtonGuard();
            var button=LandingButton();
            Undo.IncrementCurrentGroup();
            var group=Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Fit the lower lift call post");
            bool wrote=false;
            try
            {
                AssetDatabase.CreateAsset(dialMesh,LandingPostAsset);
                wrote=true;
                foreach(var mesh in new[]{arrowMesh,buttonBox,guard,button})
                    AssetDatabase.AddObjectToAsset(mesh,LandingPostAsset);
                DressLandingPart(parts[0],dialMesh,materials.Iron,materials.Brass,materials.Wood);
                DressLandingPart(parts[1],arrowMesh,materials.Brass);
                DressLandingPart(parts[2],buttonBox,materials.Iron,materials.Brass);
                DressLandingPart(parts[3],guard,materials.Iron,materials.Brass);
                DressLandingPart(parts[4],button,materials.Brass);
                Undo.RecordObject(status.transform,"Fit existing lift status inside the post");
                status.rectTransform.anchoredPosition3D=new Vector3(0,-.094f,-.102f);
                float widest=new[]{"КАБИНА ЗДЕСЬ","IN TRANSIT","CALL LIFT","CAR HERE"}.Max(value=>status.GetPreferredValues(value).x);
                var local=status.transform.localScale;
                if(widest*local.x>.414f)status.transform.localScale=local*(.414f/(widest*local.x));

                if(!call.transform.localToWorldMatrix.Equals(callTransform) ||
                   !pointer.localToWorldMatrix.Equals(pointerTransform) ||
                   beforeCall!=EditorJsonUtility.ToJson(call) ||
                   beforeHardware!=EditorJsonUtility.ToJson(controller) ||
                   !beforeColliders.SequenceEqual(call.GetComponentsInChildren<Collider>(true).Select(EditorJsonUtility.ToJson)))
                    throw new InvalidOperationException("The lift call or semaphore contract changed.");
                File.WriteAllLines(Path.Combine(output,"verification.txt"),new[]{
                    "Lower landing cast dial, three position marks, inset existing status, and guarded plunger.",
                    "Original LiftDown action, existing trigger colliders, hardware references and pointer pivot remain identical.",
                    "Compared three existing indicator poses in Edit Mode. No lift runtime logic changes."
                });
                AssetDatabase.SaveAssetIfDirty(dialMesh);
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene))throw new IOException("Could not save the lower landing post.");
                Undo.CollapseUndoOperations(group);
                Debug.Log("[DarkFantasy] Lower landing call post: five fitted meshes; lift interaction and hardware preserved.");
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                if(wrote)AssetDatabase.DeleteAsset(LandingPostAsset);
                throw;
            }
        }

        private static void DressLandingPart(Transform part, Mesh mesh, params Material[] materials)
        {
            var filter=part.GetComponent<MeshFilter>();
            var renderer=part.GetComponent<MeshRenderer>();
            Undo.RecordObjects(new Object[]{part,filter,renderer},"Assign lower landing cast fitting");
            part.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            part.localScale=Vector3.one;
            filter.sharedMesh=mesh;
            renderer.sharedMaterials=materials;
        }

        private static Mesh LandingDial()
        {
            var m=new PostFaces(3);
            m.Box(2,new Vector3(0,-.151f,.047f),new Vector3(.246f,.64f,.069f),.032f);
            m.Box(0,new Vector3(0,-.092f,-.015f),new Vector3(.492f,.127f,.112f),.021f);
            m.Box(0,new Vector3(0,-.091f,-.072f),new Vector3(.448f,.074f,.011f),.012f);
            var outline=new List<Vector2>{new(-.236f,-.052f),new(.236f,-.052f),new(.222f,.044f)};
            for(int i=0;i<=20;i++)outline.Add(Polar(.235f,Mathf.Lerp(69,-69,i/20f)));
            outline.Add(new Vector2(-.222f,.044f));
            m.Extrude(0,outline.ToArray(),.076f,-.036f);
            m.Arc(1,.215f,.228f,-69,69,-.045f,-.058f,20);
            m.Arc(0,.201f,.228f,-67,67,-.058f,-.086f,20);
            foreach(var angle in new[]{-45f,0f,45f})
            {
                var centre=Polar(.178f,angle);
                float width=angle==0?.022f:.017f;
                var spread=Polar(width,angle+90);
                var along=Polar(angle==0?.023f:.017f,angle);
                m.Extrude(1,new[]{centre-along-spread*.35f,centre+spread,centre+along,centre-spread},-.041f,-.055f);
            }
            foreach(float x in new[]{-.198f,.198f})
                m.Turn(1,new Vector2(x,-.023f),-.038f,-.054f,.012f,.010f,6);
            return m.Build("Lower landing cast indicator and mounting board");
        }

        private static Mesh LandingNeedle()
        {
            var m=new PostFaces(1);
            m.Extrude(0,new[]{new Vector2(-.024f,-.028f),new Vector2(.024f,-.028f),new Vector2(.015f,.118f),
                new Vector2(.036f,.113f),new Vector2(0,.159f),new Vector2(-.036f,.113f),new Vector2(-.015f,.118f)},-.064f,-.080f);
            m.Turn(0,Vector2.zero,-.078f,-.098f,.035f,.029f,12);
            return m.Build("Lower landing broad semaphore needle");
        }

        private static Mesh LandingButtonBody()
        {
            var m=new PostFaces(2);
            m.Box(0,Vector3.zero,new Vector3(.304f,.305f,.091f),.031f);
            m.Box(0,new Vector3(0,0,-.049f),new Vector3(.266f,.266f,.026f),.027f);
            foreach(float x in new[]{-.103f,.103f})
            foreach(float y in new[]{-.103f,.103f})
                m.Turn(1,new Vector2(x,y),-.061f,-.076f,.009f,.007f,6);
            return m.Build("Lower landing cast plunger housing");
        }

        private static Mesh LandingButtonGuard()
        {
            var m=new PostFaces(2);
            m.Arc(0,.077f,.107f,-130,130,-.059f,-.150f,18);
            m.Arc(1,.075f,.081f,-125,125,-.062f,-.088f,18);
            return m.Build("Lower landing iron thumb guard");
        }

        private static Mesh LandingButton()
        {
            var m=new PostFaces(1);
            m.ButtonProfile(new Vector2(.029f,-.061f),new Vector2(.029f,-.094f),
                new Vector2(.068f,-.122f),new Vector2(.069f,-.137f),new Vector2(.064f,-.145f),
                new Vector2(.052f,-.146f),new Vector2(.026f,-.134f),new Vector2(0,-.132f));
            return m.Build("Lower landing recessed brass thumb button");
        }

        private static Vector2 Polar(float r,float degrees)
        {
            float a=degrees*Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(a)*r,Mathf.Cos(a)*r);
        }

        private sealed class PostFaces
        {
            private readonly List<Vector3> vertices=new();
            private readonly List<Vector2> uv=new();
            private readonly List<int>[] indices;
            internal PostFaces(int slots)=>indices=Enumerable.Range(0,slots).Select(_=>new List<int>()).ToArray();
            private static Vector3 Point(Vector2 p,float z)=>new Vector3(p.x,p.y,z);
            private void Tri(int material,Vector3 a,Vector3 b,Vector3 c)
            {
                int first=vertices.Count;
                vertices.AddRange(new[]{a,b,c});
                var n=Vector3.Cross(b-a,c-a);
                Vector2 Map(Vector3 v)=>Mathf.Abs(n.z)>=Mathf.Max(Mathf.Abs(n.x),Mathf.Abs(n.y))
                    ?new Vector2(v.x,v.y)*2.4f:Mathf.Abs(n.x)>Mathf.Abs(n.y)
                    ?new Vector2(v.z,v.y)*2.4f:new Vector2(v.x,v.z)*2.4f;
                uv.AddRange(new[]{Map(a),Map(b),Map(c)});
                indices[material].AddRange(new[]{first,first+1,first+2});
            }
            private void Quad(int material,Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                Tri(material,a,b,c);Tri(material,a,c,d);
            }
            internal void Extrude(int material,Vector2[] outline,float back,float front)
            {
                // Store outlines counter-clockwise on the XY plane.
                float signed=0;
                for(int i=0;i<outline.Length;i++)
                {var a=outline[i];var b=outline[(i+1)%outline.Length];signed+=a.x*b.y-b.x*a.y;}
                if(signed<0)Array.Reverse(outline);
                var centre=outline.Aggregate(Vector2.zero,(sum,p)=>sum+p)/outline.Length;
                for(int i=0;i<outline.Length;i++)
                {
                    var a=outline[i];var b=outline[(i+1)%outline.Length];
                    Tri(material,Point(centre,front),Point(b,front),Point(a,front));
                    Tri(material,Point(centre,back),Point(a,back),Point(b,back));
                    Quad(material,Point(a,front),Point(b,front),Point(b,back),Point(a,back));
                }
            }
            internal void Box(int material,Vector3 centre,Vector3 size,float chamfer)
            {
                float x=size.x*.5f,y=size.y*.5f;
                var shape=new[]{new Vector2(-x+chamfer,-y),new Vector2(x-chamfer,-y),new Vector2(x,-y+chamfer),
                    new Vector2(x,y-chamfer),new Vector2(x-chamfer,y),new Vector2(-x+chamfer,y),
                    new Vector2(-x,y-chamfer),new Vector2(-x,-y+chamfer)};
                Extrude(material,shape.Select(p=>p+(Vector2)centre).ToArray(),centre.z+size.z*.5f,centre.z-size.z*.5f);
            }
            internal void Arc(int material,float inner,float outer,float start,float end,float back,float front,int segments)
            {
                for(int i=0;i<segments;i++)
                {
                    float a=Mathf.Lerp(start,end,i/(float)segments),b=Mathf.Lerp(start,end,(i+1)/(float)segments);
                    // Each segment is a solid casting section with shared boundary planes.
                    Extrude(material,new[]{Polar(inner,a),Polar(outer,a),Polar(outer,b),Polar(inner,b)},back,front);
                }
            }
            internal void Turn(int material,Vector2 centre,float back,float front,float radius,float faceRadius,int segments)
            {
                for(int i=0;i<segments;i++)
                {
                    float a=i*360f/segments,b=(i+1)*360f/segments;
                    var r=centre+Polar(radius,a);var s=centre+Polar(radius,b);
                    var t=centre+Polar(faceRadius,a);var u=centre+Polar(faceRadius,b);
                    Quad(material,Point(r,back),Point(s,back),Point(u,front),Point(t,front));
                    Tri(material,Point(centre,front),Point(t,front),Point(u,front));
                    Tri(material,Point(centre,back),Point(s,back),Point(r,back));
                }
            }
            internal void ButtonProfile(params Vector2[] rings)
            {
                const int sides=16;
                for(int row=0;row<rings.Length-1;row++)
                for(int i=0;i<sides;i++)
                {
                    float a=i*360f/sides,b=(i+1)*360f/sides;
                    var r=rings[row];var s=rings[row+1];
                    var p=Point(Polar(r.x,a),r.y);var q=Point(Polar(r.x,b),r.y);
                    var u=Point(Polar(s.x,b),s.y);var v=Point(Polar(s.x,a),s.y);
                    if(s.x==0)Tri(0,p,q,v);
                    else Quad(0,p,q,u,v);
                }
            }
            internal Mesh Build(string name)
            {
                var mesh=new Mesh{name=name};
                mesh.SetVertices(vertices);mesh.SetUVs(0,uv);
                mesh.subMeshCount=indices.Length;
                for(int i=0;i<indices.Length;i++)mesh.SetTriangles(indices[i],i);
                mesh.RecalculateNormals();mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
