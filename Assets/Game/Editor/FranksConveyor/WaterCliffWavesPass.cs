using System;
using System.Collections.Generic;
using System.Linq;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
namespace DarkFantasy.EditorTools
{
    public static class WaterCliffWavesPass
    {
        const string Root="Water | cliff breaking waves";
        const string Art="Assets/Game/Art/WaterCliffWaves";
        // Mirrors terrain author's continuous toe contract. All waves remain outside the rock foot.
        public static float CoastFootX(float z)
        {var profile=AssetDatabase.LoadAssetAtPath<DarkFantasy.Rendering.CoastalCliffProfile>("Assets/Game/Art/CoastalCliffFinish/CoastFootProfile.asset");
            if(profile&&profile.SampleCount>1){if(Mathf.Abs(profile.WaterY+29.70f)>.01f)throw new InvalidOperationException("Coast profile water height mismatch");return profile.EvaluateFootX(z);}
            return (z<=-67?EnvironmentReferenceOnePass.Coast(z):z< -4?ForestCliffReveal.EdgeX(z):z<0?Mathf.Lerp(39,38,Mathf.SmoothStep(0,1,(z+4)/4)):38)+3;}
        public static Mesh BuildShoreMesh()
        {
            var v=new List<Vector3>();var uv=new List<Vector2>();var t=new List<int>();const int cols=15,rows=241;
            for(int row=0;row<rows;row++)
            {
                float z=-150+row*1f;float toe=CoastFootX(z);
                for(int col=0;col<cols;col++){float d=col*1f;v.Add(new Vector3(toe+d,-29.68f,z));uv.Add(new Vector2(d,z));
                    if(row>0&&col>0){int a=row*cols+col;t.AddRange(new[]{a,a-cols,a-1,a-1,a-cols,a-cols-1});}}
            }
            var mesh=new Mesh{name="Continuous cyclic coastal swells"};mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(t,0);mesh.RecalculateNormals();mesh.RecalculateBounds();var bounds=mesh.bounds;bounds.Expand(new Vector3(0,5,0));mesh.bounds=bounds;return mesh;
        }
        public static Mesh BuildSprayMesh()
        {
            var v=new List<Vector3>();var uv=new List<Vector2>();var data=new List<Vector2>();var t=new List<int>();
            for(int n=0;n<60;n++)
            {
                float z=-148+n*4, x=CoastFootX(z)+.18f;int a=v.Count;
                // Vertical YZ cards face the cliff overlook, never point lights or particle colliders.
                v.AddRange(new[]{new Vector3(x,-29.6f,z-1.55f),new Vector3(x,-29.6f,z+1.55f),new Vector3(x+.55f,-26.6f,z-1.55f),new Vector3(x+.55f,-26.6f,z+1.55f)});
                uv.AddRange(new[]{new Vector2(0,0),new Vector2(1,0),new Vector2(0,1),new Vector2(1,1)});
                for(int i=0;i<4;i++)data.Add(new Vector2(z,(n*37%61)/61f));t.AddRange(new[]{a,a+2,a+1,a+1,a+2,a+3});
            }
            var mesh=new Mesh{name="Batched intermittent cliff spray"};mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetUVs(1,data);mesh.SetTriangles(t,0);mesh.RecalculateBounds();return mesh;
        }
        public static Mesh BuildShipCards()
        {
            var vertices=new List<Vector3>(8);
            var uv=new List<Vector2>(8);
            var schedules=new List<Vector2>(8);
            var triangles=new List<int>(12);
            for(int card=0;card<2;card++)
            {
                // Keep the first cutter in the readable mid-distance under the approved coastal haze.
                float x=card==0?86:142, z=card==0?-66:13, width=card==0?14:18, height=card==0?7:9;
                int a=vertices.Count;
                vertices.AddRange(new[]{new Vector3(x,-29.65f,z),new Vector3(x,-29.65f,z+width),
                    new Vector3(x,-29.65f+height,z),new Vector3(x,-29.65f+height,z+width)});
                bool forward=card==0;
                uv.AddRange(new[]{new Vector2(forward?0:1,0),new Vector2(forward?1:0,0),
                    new Vector2(forward?0:1,1),new Vector2(forward?1:0,1)});
                for(int i=0;i<4;i++)schedules.Add(new Vector2(forward?.20f:.71f,forward?1:-1));
                triangles.AddRange(new[]{a,a+2,a+1,a+1,a+2,a+3});
            }
            var mesh=new Mesh{name="Two timed distant ship cards"};
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetUVs(1,schedules);mesh.SetTriangles(triangles,0);
            mesh.RecalculateBounds();var bounds=mesh.bounds;bounds.Expand(new Vector3(0,.3f,54));mesh.bounds=bounds;
            return mesh;
        }

        [MenuItem("Dark Fantasy/Franks Conveyor/Update Painted Water and Ships")]
        public static void UpdatePaintedWater()
        {
            var scene=SceneManager.GetActiveScene();
            if(EditorApplication.isPlaying||EditorApplication.isPlayingOrWillChangePlaymode||scene.name!="FranksConveyor")
                throw new InvalidOperationException("Requires FranksConveyor in Edit Mode.");
            var root=scene.GetRootGameObjects().SingleOrDefault(go=>go.name==Root);
            if(!root||!root.TryGetComponent<WaterCliffWaves>(out var waves))
                throw new InvalidOperationException("Existing cliff waves required. This update does not install or replace the river.");
            var shore=root.transform.Find("Layered incoming waves and receding foam");
            var spray=root.transform.Find("Sparse brief cliff spray");
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"/PaintedCliffAtlas.png");
            var shader=Shader.Find("DarkFantasy/Painted Cliff Water");
            if(!shore||!spray||!texture||!shader)throw new InvalidOperationException("Missing shoreline renderer or painted-water art.");
            var shoreRenderer=shore.GetComponent<MeshRenderer>();
            var sprayRenderer=spray.GetComponent<MeshRenderer>();
            if(!shoreRenderer||!sprayRenderer||!spray.TryGetComponent<MeshFilter>(out var sprayFilter))
                throw new InvalidOperationException("Missing shoreline MeshRenderer or spray MeshFilter.");
            const string shipName="Distant ships | two painted cards";
            var ship=root.transform.Find(shipName);
            if(!ship)
            {
                var go=new GameObject(shipName,typeof(MeshFilter),typeof(MeshRenderer));
                Undo.RegisterCreatedObjectUndo(go,"Add painted ship cards");
                Undo.SetTransformParent(go.transform,root.transform,"Parent painted ship cards");
                go.transform.localPosition=Vector3.zero;
                ship=go.transform;
            }
            var shipRenderer=ship.GetComponent<MeshRenderer>();
            var shipFilter=ship.GetComponent<MeshFilter>();
            if(!shipRenderer||!shipFilter)throw new InvalidOperationException("Existing ship object has an unexpected structure.");
            Undo.RecordObjects(new UnityEngine.Object[]{shoreRenderer,sprayRenderer,sprayFilter,shipRenderer,shipFilter,waves},"Update painted water");
            sprayFilter.sharedMesh=SaveMesh(Art+"/Spray.asset",BuildSprayMesh());
            shipFilter.sharedMesh=SaveMesh(Art+"/DistantShips.asset",BuildShipCards());
            shoreRenderer.sharedMaterial=PaintMaterial("Shore",shader,texture,0);
            sprayRenderer.sharedMaterial=PaintMaterial("Spray",shader,texture,1);
            shipRenderer.sharedMaterial=PaintMaterial("DistantShips",shader,texture,2);
            shipRenderer.shadowCastingMode=ShadowCastingMode.Off;
            shipRenderer.receiveShadows=false;
            shipRenderer.lightProbeUsage=LightProbeUsage.Off;
            shipRenderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            waves.Configure(new Renderer[]{shoreRenderer,sprayRenderer,shipRenderer});
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[DarkFantasy] Painted water updated in place: two existing shoreline renderers and one distant ship renderer. Inspect and save the scene when ready.");
        }

        // Refit only existing shoreline/spray geometry. Never reset water art or ship placement.
        public static void RebuildCoastalBoundary()
        {
            var scene=SceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.name!="FranksConveyor")
                throw new InvalidOperationException("Requires idle FranksConveyor");
            var root=scene.GetRootGameObjects().Single(g=>g.name==Root);
            var shore=root.transform.Find("Layered incoming waves and receding foam").GetComponent<MeshFilter>();
            var spray=root.transform.Find("Sparse brief cliff spray").GetComponent<MeshFilter>();
            Undo.RecordObjects(new UnityEngine.Object[]{shore,spray},"Fit coastal foam geometry");
            shore.sharedMesh=SaveMesh(Art+"/Shore.asset",BuildShoreMesh());
            spray.sharedMesh=SaveMesh(Art+"/Spray.asset",BuildSprayMesh());
            EditorUtility.SetDirty(shore);EditorUtility.SetDirty(spray);
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);
        }

        static Mesh SaveMesh(string path,Mesh generated)
        {
            var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!existing){AssetDatabase.CreateAsset(generated,path);return generated;}
            Undo.RecordObject(existing,"Update painted water mesh");
            EditorUtility.CopySerialized(generated,existing);
            UnityEngine.Object.DestroyImmediate(generated);
            EditorUtility.SetDirty(existing);
            return existing;
        }
        static Material PaintMaterial(string name,Shader shader,Texture2D texture,int layer)
        {
            string path=Art+"/"+name+".mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material){material=new Material(shader);AssetDatabase.CreateAsset(material,path);}
            Undo.RecordObject(material,"Assign painted water atlas");
            material.shader=shader;
            material.SetTexture("_Paint",texture);
            material.SetFloat("_Spray",layer);
            EditorUtility.SetDirty(material);
            return material;
        }

        // Keep the outer edges beyond the 450 m gameplay far plane from the island.
        internal static Vector3[] OpenWaterBaseCorners() => new[]
        {
            new Vector3(-2000, -29.7f, -2000), new Vector3(2000, -29.7f, -2000),
            new Vector3(-2000, -29.7f, 2000), new Vector3(2000, -29.7f, 2000)
        };

        [MenuItem("Dark Fantasy/Franks Conveyor/Apply Cliff Waves")]
        public static void Apply()
        {
            var scene=SceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.name!="FranksConveyor")throw new InvalidOperationException("Requires idle FranksConveyor");
            var river=UnityEngine.Object.FindObjectsByType<MeshRenderer>().FirstOrDefault(r=>r.gameObject.scene==scene&&r.name=="River beneath spawn"&&r.enabled);
            if(!river)throw new InvalidOperationException("Existing active river required; do not create a duplicate water plane");
            var shader=Shader.Find("DarkFantasy/Water Cliff Waves");if(!shader)throw new InvalidOperationException("Wave shader missing");
            // Extend the same river renderer beneath the distant valley/card; never stack water planes.
            var baseMesh=new Mesh{name="River extended under distant valley"};
            var corners=OpenWaterBaseCorners();
            for(int c=0;c<corners.Length;c++)corners[c]=river.transform.InverseTransformPoint(corners[c]);
            baseMesh.vertices=corners;baseMesh.triangles=new[]{0,2,1,1,2,3};baseMesh.RecalculateNormals();baseMesh.RecalculateBounds();
            string basePath=Art+"/ExtendedRiver.asset";var savedBase=AssetDatabase.LoadAssetAtPath<Mesh>(basePath);
            if(savedBase){EditorUtility.CopySerialized(baseMesh,savedBase);UnityEngine.Object.DestroyImmediate(baseMesh);EditorUtility.SetDirty(savedBase);}else{savedBase=baseMesh;AssetDatabase.CreateAsset(savedBase,basePath);}
            Undo.RecordObject(river.GetComponent<MeshFilter>(),"Extend existing river visual");river.GetComponent<MeshFilter>().sharedMesh=savedBase;
            var old=scene.GetRootGameObjects().FirstOrDefault(g=>g.name==Root);if(old)Undo.DestroyObjectImmediate(old);
            var root=new GameObject(Root);Undo.RegisterCreatedObjectUndo(root,"Cliff waves");
            var renderers=new Renderer[2];
            for(int n=0;n<2;n++)
            {
                string meshPath=Art+(n==0?"/Shore.asset":"/Spray.asset");var generated=n==0?BuildShoreMesh():BuildSprayMesh();var existing=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if(existing){EditorUtility.CopySerialized(generated,existing);UnityEngine.Object.DestroyImmediate(generated);EditorUtility.SetDirty(existing);}else{existing=generated;AssetDatabase.CreateAsset(existing,meshPath);}
                string materialPath=Art+(n==0?"/Shore.mat":"/Spray.mat");var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if(!material){material=new Material(shader);AssetDatabase.CreateAsset(material,materialPath);}material.SetFloat("_Spray",n);EditorUtility.SetDirty(material);
                var go=new GameObject(n==0?"Layered incoming waves and receding foam":"Sparse brief cliff spray");go.transform.SetParent(root.transform,false);go.AddComponent<MeshFilter>().sharedMesh=existing;
                var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=true;renderers[n]=r;
            }
            root.AddComponent<WaterCliffWaves>().Configure(renderers);
            UpdatePaintedWater();
            EditorSceneManager.SaveScene(scene);
        }
    }
}
