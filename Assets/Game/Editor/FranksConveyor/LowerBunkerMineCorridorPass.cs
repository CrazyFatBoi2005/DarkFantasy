using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.EditorTools
{
    public static partial class LowerBunkerMineCorridorPass
    {
        public const string RootName = "11 | Mine corridor from the lift";
        const string Art = "Assets/Game/Art/LowerBunkerMineCorridor";
        const string Arch = "Assets/Game/Art/FranksFarmArchitecture/";
        const string ExistingArt = "Assets/Game/Art/LowerBunkerRebuild/";

        [MenuItem("Dark Fantasy/Franks Conveyor/Install Mine Corridor")]
        public static void Install()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != FranksConveyorBuilder.ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open the saved FranksConveyor scene in Edit Mode.");
            var bunker = scene.GetRootGameObjects().Single(g => g.name == LowerBunkerPass.RootName).transform;
            if (bunker.Find(DescentName)) return;
            var installed = bunker.Find(RootName);
            if (installed)
            {
                RefreshInstalled(installed);
                return;
            }
            var approach = bunker.Find("01 | Closed lift bypass and old barn branch");
            var junction = approach.Find("Junction light").GetComponent<Light>();
            var fixture = bunker.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Junction light | iron lantern");
            var sealedWall = bunker.GetComponentsInChildren<Collider>().Single(c => c.name == "North vault backing");
            Physics.SyncTransforms();
            if (!sealedWall.bounds.Contains(bunker.TransformPoint(new Vector3(0, 1.2f, 9.45f))))
                throw new InvalidOperationException("The service door requires the authored solid rock backing.");

            if (!AssetDatabase.IsValidFolder(Art))
                AssetDatabase.CreateFolder("Assets/Game/Art", "LowerBunkerMineCorridor");
            var stone = Need<Material>(ExistingArt + "Hewn masonry.mat");
            var rock = MakeMaterial("Ash shale", stone, Texture64("Shale 64", "Assets/Game/Art/ProductionSurfaceTextures/Weathered_Rock.png"), new Color(.48f,.51f,.57f));
            var wood = MakeMaterial("Soot-dark mine oak", Need<Material>(Arch + "Old_oak.mat"),
                Texture64("Mine oak 64", ExistingArt + "Smoke_Cured_Oak.png"), new Color(.69f,.60f,.50f));
            var iron = Need<Material>(Arch + "Black_iron.mat");
            var arch = Need<Material>("Assets/Game/Art/FarmSublevelTextureR1/Shaft masonry 64.mat");
            var seal = MakeMaterial("Cold seal", iron, null, new Color(.19f,.39f,.49f));
            seal.EnableKeyword("_EMISSION");
            seal.SetColor("_EmissionColor", new Color(.18f,.47f,.66f));
            EditorUtility.SetDirty(seal);

            var root = Child(bunker, RootName);
            Undo.RegisterCreatedObjectUndo(root.gameObject, "Install mine corridor");
            PlaceMesh(root,"Broken rock walls and low ceiling",RockShell(),rock);

            var timber = new Faces();
            timber.Beam(new Vector3(-1.44f,0,0),new Vector3(-1.30f,2.52f,0),.32f,.34f,11);
            timber.Beam(new Vector3(1.42f,0,0),new Vector3(1.27f,2.70f,0),.35f,.37f,19);
            timber.Beam(new Vector3(-1.59f,2.54f,0),new Vector3(1.53f,2.70f,0),.32f,.35f,29);
            var frame = SaveShore(timber,wood);
            PlaceShore(root,frame,new Vector3(.36f,0,5.64f),2,new Vector3(1.17f,1,1));
            PlaceShore(root,frame,new Vector3(.36f,0,6.68f),-3,new Vector3(1.17f,.96f,.91f));
            PlaceShore(root,frame,new Vector3(3.24f,0,7.60f),89,new Vector3(.73f,.95f,1));
            PlaceShore(root,frame,new Vector3(6.02f,0,7.63f),93,new Vector3(.71f,.97f,.91f));
            PlaceShore(root,frame,new Vector3(9.42f,0,7.58f),87,new Vector3(.74f,.94f,1.07f));
            PlaceShore(root,frame,new Vector3(12.58f,0,7.61f),91,new Vector3(.73f,1.02f,.88f));

            var planks = new Faces();
            for (int i=0;i<4;i++)
            {
                planks.Beam(new Vector3(-1.31f,.29f+i*.41f,5.78f),new Vector3(-1.28f,.33f+i*.395f,7.04f),.28f,.11f,42+i);
                planks.Beam(new Vector3(3.27f,.29f+i*.40f,8.62f),new Vector3(5.67f,.34f+i*.40f,8.63f),.31f,.10f,62+i);
            }
            planks.Beam(new Vector3(1.77f,2.53f,5.58f),new Vector3(1.09f,2.49f,5.98f),.11f,.11f,5);
            PlaceMesh(root,"Split timber lagging and lantern support",planks,wood);
            BuildFloor(root,rock,wood);
            // The short grade keeps the passage walkable in both directions without relying on the controller's step offset.
            var ramp = new Faces();
            var profile = LiftGrade;
            for(int i=1;i<profile.Length;i++)
            {
                var a=profile[i-1]; var b=profile[i];
                ramp.Quad(new Vector3(-1.11f,a.y,a.x), new Vector3(-1.11f,b.y,b.x),
                    new Vector3(1.49f,b.y,b.x), new Vector3(1.49f,a.y,a.x));
            }
            var solid=Child(root,"Walkable profile under three treads").gameObject;
            solid.AddComponent<MeshCollider>().sharedMesh=BuildMesh(solid.name,ramp);

            BuildSealedDoor(root,arch,wood,iron,seal);
            Undo.RecordObject(fixture, "Seat the existing iron lantern beneath the shoring");
            Undo.RecordObject(junction.transform,"Move the existing junction light");
            Undo.RecordObject(junction,"Focus warm light under the first beam");
            fixture.position=bunker.TransformPoint(new Vector3(1.05f,2.04f,5.89f));
            junction.transform.position=bunker.TransformPoint(new Vector3(.92f,1.97f,5.76f));
            junction.range=4.6f;
            junction.intensity=1.85f;
            junction.color=new Color(1,.66f,.34f);
            junction.shadows=LightShadows.Soft;
            junction.shadowBias=.04f;
            junction.shadowNormalBias=.22f;
            junction.shadowStrength=.83f;
            var lightData=junction.GetUniversalAdditionalLightData();
            var settings=new SerializedObject(lightData);
            settings.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue=UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow;
            settings.ApplyModifiedProperties();

            Save(scene,root);
        }

        static void RefreshInstalled(Transform root)
        {
            if (root.Find(FloorGroup)) return;
            var rock = Need<Material>(Art+"/Ash shale.mat");
            var wood = Need<Material>(Art+"/Soot-dark mine oak.mat");
            var shell = root.Find("Broken rock walls and low ceiling").GetComponent<MeshFilter>();
            shell.sharedMesh = BuildMesh(shell.name,RockShell(),true);
            for (int i=1;i<=3;i++)
            {
                var tread=root.Find("Stone tread "+i);
                if (tread) Undo.DestroyObjectImmediate(tread.gameObject);
            }
            BuildFloor(root,rock,wood);
            Save(root.gameObject.scene,root);
        }

        static void Save(UnityEngine.SceneManagement.Scene scene, Transform root)
        {
            var added=root.GetComponentsInChildren<Collider>(true);
            if (added.Length!=1 || added[0] is not MeshCollider ||
                root.GetComponentsInChildren<MeshFilter>().Any(f=>!f.sharedMesh || f.sharedMesh.vertexCount==0))
                throw new InvalidOperationException("Unexpected mine corridor content.");
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Mine corridor save failed.");
            int tris=root.GetComponentsInChildren<MeshFilter>().Sum(f => f.sharedMesh.triangles.Length/3);
            Debug.Log($"[DarkFantasy] Mine corridor installed: {tris} triangles, six shared shoring instances and one sloped tread collider.");
        }

        const string FloorGroup = "Hewn sleepers seated in broken shale";
        static readonly Vector2[] LiftGrade = { new(4.08f,.003f), new(4.43f,.165f), new(4.97f,.165f),
            new(5.13f,.110f), new(5.59f,.110f), new(5.75f,.055f), new(6.22f,.055f), new(6.36f,.003f) };

        static float Grade(float z)
        {
            for (int i=1;i<LiftGrade.Length;i++)
                if (z>=LiftGrade[i-1].x && z<LiftGrade[i].x)
                    return Mathf.Lerp(LiftGrade[i-1].y,LiftGrade[i].y,Mathf.InverseLerp(LiftGrade[i-1].x,LiftGrade[i].x,z));
            return 0;
        }

        static void BuildFloor(Transform root,Material rock,Material wood)
        {
            var parent=Child(root,FloorGroup);
            Undo.RegisterCreatedObjectUndo(parent.gameObject,"Dress the mine floor");
            var bed = new Faces(); var sleepers = new Faces();
            var xs = new[]{-1.46f,-.99f,-.43f,.11f,.72f,1.34f,1.91f,2.47f,3.18f,4.05f,5.13f,6.20f,7.39f,8.23f,9.61f,10.67f,11.80f,12.75f,13.50f};
            var zs = new[]{4.08f,4.40f,4.77f,5.09f,5.48f,5.87f,6.22f,6.44f,6.87f,7.24f,7.67f,8.08f,8.46f,8.83f,8.91f};
            Vector3 P(int i,int j)
            {
                float x=xs[i],z=zs[j];
                if (i!=0 && i!=xs.Length-1 && i!=7) x+=.12f*Mathf.Sin(i*4.5f+j*2.13f);
                if (j!=0 && j!=zs.Length-1 && j!=7 && j!=zs.Length-2) z+=.092f*Mathf.Cos(j*2.75f+i*3.17f);
                float y = (i<=7?Grade(z):0)+.037f+.016f*Mathf.Sin(i*2.53f+j*1.51f);
                if(j==0 || i==xs.Length-1) y=Mathf.Max(.027f,y*.62f);
                bool edge = i==0 || (i>=7 && (j==7 || j==zs.Length-2));
                if (edge && i!=xs.Length-1 && j!=0) y+=.055f+.095f*Mathf.Abs(Mathf.Sin(i*1.79f+j*2.63f));
                return new Vector3(x,y,z);
            }
            for(int i=0;i<xs.Length-1;i++)
                for(int j=0;j<zs.Length-1;j++)
                {
                    if (i>=7 && (j<7 || j>=zs.Length-2)) continue;
                    if ((i+j)%2==0) bed.Quad(P(i,j),P(i,j+1),P(i+1,j+1),P(i+1,j));
                    else bed.Quad(P(i,j+1),P(i+1,j+1),P(i+1,j),P(i,j));
                }

            void Seat(Vector3 a,Vector3 b,float wide,int seed,bool east)
            {
                float h=.098f+.025f*Mathf.Abs(Mathf.Sin(seed*2.18f));
                float groundA=(east?0:Grade(a.z)), groundB=(east?0:Grade(b.z));
                a.y=groundA+.012f; b.y=groundB+.017f;
                sleepers.Beam(a,b,east?wide:h,east?h:wide,seed);
                bed.Beam(a+new Vector3(-.03f,-.085f,0),a+Vector3.up*.07f,.24f,.22f,seed+30);
                bed.Beam(b+new Vector3(.04f,-.065f,0),b+Vector3.up*.063f,.28f,.24f,seed+37);
            }
            var near=new[]{4.48f,4.85f,5.30f,5.69f,6.15f,6.77f,7.18f};
            for(int i=0;i<near.Length;i++)
                Seat(new Vector3(-.98f+.16f*Mathf.Sin(i*2.8f),0,near[i]),
                    new Vector3(1.30f+.22f*Mathf.Cos(i*2.1f),0,near[i]+.12f*Mathf.Sin(i*2.7f+.8f)),.20f+.07f*Mathf.Abs(Mathf.Sin(i*1.52f)),87+i,false);
            var along=new[]{2.79f,3.22f,3.76f,4.25f,4.92f,5.49f,6.12f,6.59f,7.15f,8.03f,8.49f,8.92f,9.57f,10.19f,10.74f,11.47f,12.13f,12.59f};
            for(int i=0;i<along.Length;i++)
                Seat(new Vector3(along[i],0,6.64f+.12f*Mathf.Sin(i*1.7f)),
                    new Vector3(along[i]+.16f*Mathf.Cos(i*2.7f),0,8.59f+.13f*Mathf.Cos(i*2.6f)),.19f+.07f*Mathf.Abs(Mathf.Sin(i*2.42f)),117+i,true);

            var texture=Need<Texture2D>(Art+"/Shale 64.asset");
            var fill=MakeMaterial("Packed floor shale",rock,texture,new Color(.53f,.52f,.50f));
            PlaceMesh(parent,"Fractured rock and stone seats",bed,fill);
            PlaceMesh(parent,"Rough timber crosspieces",sleepers,wood);
        }

        static Faces RockShell()
        {
            var shell = new Faces();
            // The interior skin sits inside the original solid backing and leaves both the lift throat and the east turn open.
            Loft(shell, new[]{4.30f,4.93f,5.55f,6.11f,6.71f,7.28f}, false, new[]
            {
                new Vector2(-1.46f,.02f), new Vector2(-1.38f,.87f), new Vector2(-1.33f,1.78f),
                new Vector2(-1.04f,2.37f), new Vector2(-.42f,2.74f), new Vector2(.32f,2.61f),
                new Vector2(1.04f,2.78f), new Vector2(1.82f,2.53f), new Vector2(2.28f,2.12f),
                new Vector2(2.45f,1.13f), new Vector2(2.47f,.02f)
            }, (row, side) => (side < 2 && row>2) || (side>=8 && row>1));
            Loft(shell, new[]{1.32f,2.51f,3.91f,5.65f,7.72f,9.93f,11.7f,13.15f}, true, new[]
            {
                new Vector2(-1.04f,.02f), new Vector2(-1.02f,.95f), new Vector2(-1.00f,1.84f),
                new Vector2(-.87f,2.40f), new Vector2(-.43f,2.65f), new Vector2(.22f,2.63f),
                new Vector2(.69f,2.54f), new Vector2(1.05f,2.28f), new Vector2(1.03f,1.62f),
                new Vector2(1.02f,.75f), new Vector2(1.04f,.02f)
            }, (row, side) => (row == 0 && side < 3));
            // Turn jambs are rock outcrops rather than a straight band of blocks.
            shell.Beam(new Vector3(-1.46f,.01f,8.88f),new Vector3(-1.31f,3.03f,8.97f),.55f,.52f,13);
            shell.Beam(new Vector3(1.27f,.03f,8.98f),new Vector3(1.42f,2.64f,8.97f),.51f,.49f,41);
            RockFace(shell, new[]{-1.57f,-.96f,.78f,1.53f,2.07f}, new[]{.02f,.84f,1.58f,2.30f,2.77f});
            for (int i=0;i<11;i++)
            {
                float x=i%2==0?-1.20f:1.59f;
                float z=4.67f+i*.218f;
                float height=.07f+.065f*Mathf.Abs(Mathf.Sin(i*3.16f+.7f));
                shell.Beam(new Vector3(x,0,z),new Vector3(x+.034f,height,z+.09f),
                    .11f+height*.5f,.12f+height*.7f,84+i);
            }
            return shell;
        }

        static void Loft(Faces mesh, float[] stations, bool east, Vector2[] profile, Func<int,int,bool> skip)
        {
            Vector3 P(int i,int j)
            {
                var p = profile[j];
                float edge=Mathf.Abs(p.x);
                float ridge = .22f*Mathf.Sin(i*.98f+j*1.76f)+.11f*Mathf.Cos(i*2.07f-j*1.62f);
                p.x += (edge>.85f ? .16f : .09f)*Mathf.Sin(i*2.17f+j*2.88f);
                if (p.y>2.30f) p.y = Mathf.Max(2.32f, p.y+ridge);
                else if (j!=0 && j!=profile.Length-1) p.y += .20f*Mathf.Sin(i*2.43f+j*1.74f);
                float along=stations[i]+.11f*Mathf.Sin(i*3.71f+j*2.06f);
                return east ? new Vector3(along,p.y,p.x+7.63f) : new Vector3(p.x,p.y,along);
            }
            for(int i=0;i<stations.Length-1;i++)
            for(int j=0;j<profile.Length-1;j++)
            {
                if(skip(i,j)) continue;
                var a=P(i,j);var b=P(i+1,j);var c=P(i+1,j+1);var d=P(i,j+1);
                if(east) mesh.Quad(a,b,c,d); else mesh.Quad(b,a,d,c);
            }
        }

        static void RockFace(Faces shell, float[] xs, float[] ys)
        {
            Vector3 P(int i, int j)
            {
                float x=xs[i], y=ys[j];
                return new Vector3(x+.06f*Mathf.Sin(i*2.05f+j*3.27f),y+.06f*Mathf.Sin(i*1.45f+j*2.88f),
                    Mathf.Min(8.74f,8.78f+.17f*Mathf.Sin(i*2.34f+j*3.43f)));
            }
            for(int i=0;i<xs.Length-1;i++)
                for(int j=0;j<ys.Length-1;j++)
                {
                    if(i==1 && j<3) continue;
                    shell.Quad(P(i,j),P(i,j+1),P(i+1,j+1),P(i+1,j));
                }
        }

        static void BuildSealedDoor(Transform root, Material masonry, Material wood, Material iron, Material seal)
        {
            var door = Child(root,"Sealed service door | rock-backed scenery");
            door.localPosition = new Vector3(-.10f,.014f,8.92f);
            var frame = new Faces();
            const int voussoirs=9;
            for(int i=0;i<voussoirs;i++)
            {
                float a=(i+.019f)*Mathf.PI/voussoirs,b=(i+1-.019f)*Mathf.PI/voussoirs;
                Vector3 P(float angle,float radius,float z) => new Vector3(radius*Mathf.Cos(angle),1.56f+radius*Mathf.Sin(angle),z);
                float face=-.21f+.015f*Mathf.Sin(i*4f);
                var v0=P(a,.585f,face);var v1=P(b,.585f,face);var v2=P(b,.82f,face);var v3=P(a,.82f,face);
                frame.Quad(v0,v1,v2,v3);
                frame.Quad(v1,v0,v0+Vector3.forward*.22f,v1+Vector3.forward*.22f);
                frame.Quad(v3,v2,v2+Vector3.forward*.22f,v3+Vector3.forward*.22f);
            }
            for(int s=-1;s<=1;s+=2)
                for(int i=0;i<4;i++) frame.Box(new Vector3(s*.70f,.195f+i*.39f,-.095f),new Vector3(.23f,.381f,.22f));
            PlaceMesh(door,"Heavy stone arch",frame,masonry);
            var leaf = new Faces();
            for(int i=0;i<8;i++)
            {
                float x=-.6f+i*.15f, end=x+.144f;
                float H(float px) => 1.56f+Mathf.Sqrt(Mathf.Max(0,.6f*.6f-px*px));
                leaf.Quad(new Vector3(x,0,-.095f),new Vector3(x,H(x),-.095f),
                    new Vector3(end,H(end),-.095f),new Vector3(end,0,-.095f),true);
            }
            PlaceMesh(door,"Dark fitted door boards",leaf,wood);
            var fittings = new Faces();
            foreach(float y in new[]{.38f,1.03f,1.50f})
            {
                fittings.Box(new Vector3(0,y,-.126f),new Vector3(1.16f,.092f,.053f));
                foreach(float x in new[]{-.47f,-.24f,.25f,.48f})
                    fittings.Box(new Vector3(x,y,-.161f),new Vector3(.035f,.035f,.029f));
            }
            fittings.Box(new Vector3(0,1.16f,-.16f),new Vector3(.16f,.17f,.069f));
            PlaceMesh(door,"Iron straps and seal plate",fittings,iron);
            var rune=new Faces();
            rune.Box(new Vector3(0,1.171f,-.20f),new Vector3(.017f,.10f,.014f));
            rune.Box(new Vector3(0,1.171f,-.202f),new Vector3(.092f,.017f,.012f));
            PlaceMesh(door,"Small cold seal",rune,seal);
        }

        static Transform Child(Transform parent,string name)
        {
            var t=new GameObject(name).transform;
            t.SetParent(parent,false);
            return t;
        }

        static GameObject SaveShore(Faces faces, Material wood)
        {
            string path=Art+"/Hewn mine support.prefab";
            var found=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (found) return found;
            var go=new GameObject("Hewn mine support");
            try { Attach(go,faces,wood);return PrefabUtility.SaveAsPrefabAsset(go,path); }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        static void PlaceShore(Transform root,GameObject prefab,Vector3 pos,float yaw,Vector3 scale)
        {
            var inst=(GameObject)PrefabUtility.InstantiatePrefab(prefab,root);
            inst.transform.SetLocalPositionAndRotation(pos,Quaternion.Euler(0,yaw,0));
            inst.transform.localScale=scale;
            PrefabUtility.RecordPrefabInstancePropertyModifications(inst.transform);
        }

        static void PlaceMesh(Transform parent,string name,Faces faces,Material material) => Attach(Child(parent,name).gameObject,faces,material);
        static void Attach(GameObject owner,Faces faces,Material material)
        {
            owner.AddComponent<MeshFilter>().sharedMesh=BuildMesh(owner.name,faces);
            var r=owner.AddComponent<MeshRenderer>();
            r.sharedMaterial=material;
            r.shadowCastingMode=ShadowCastingMode.TwoSided;
        }

        static Mesh BuildMesh(string name,Faces faces,bool replace=false)
        {
            string path=Art+"/"+name+".asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh && !replace) return mesh;
            bool created=!mesh;
            if (created) mesh=new Mesh {name=name}; else mesh.Clear();
            mesh.SetVertices(faces.P);mesh.SetUVs(0,faces.U);mesh.SetTriangles(faces.I,0);
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            if(created) AssetDatabase.CreateAsset(mesh,path); else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static T Need<T>(string path) where T: UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing "+path);

        static Material MakeMaterial(string name, Material source, Texture2D baseMap, Color color)
        {
            string path=Art+"/"+name+".mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(material) return material;
            material=new Material(source) { name=name, color=color };
            if(baseMap)
            {
                material.SetTexture("_BaseMap",baseMap);
                material.SetTextureScale("_BaseMap",Vector2.one);
            }
            material.SetFloat("_Smoothness",.025f);
            AssetDatabase.CreateAsset(material,path);
            return material;
        }

        static Texture2D Texture64(string name,string source)
        {
            string path=Art+"/"+name+".asset";
            var existing=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(existing) return existing;
            var old=RenderTexture.active;
            var temporary=RenderTexture.GetTemporary(64,64,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            try
            {
                Graphics.Blit(Need<Texture2D>(source),temporary);
                RenderTexture.active=temporary;
                var texture=new Texture2D(64,64,TextureFormat.RGBA32,true) { name=name,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Repeat };
                texture.ReadPixels(new Rect(0,0,64,64),0,0);
                texture.Apply(true,false);
                AssetDatabase.CreateAsset(texture,path);
                return texture;
            }
            finally { RenderTexture.active=old;RenderTexture.ReleaseTemporary(temporary); }
        }

        internal sealed class Faces
        {
            public readonly List<Vector3> P=new();
            public readonly List<Vector2> U=new();
            public readonly List<int> I=new();

            void Tri(Vector3 a,Vector3 b,Vector3 c,bool grain=false, Func<Vector3,Vector2> mapping=null)
            {
                var n = Vector3.Cross(b-a,c-a).normalized;
                Vector2 Uv(Vector3 p) => grain ? new Vector2((p.x+p.z)*.83f,p.y*.64f) :
                    Mathf.Abs(n.y)>.63f ? new Vector2(p.x,p.z)*.77f :
                    Mathf.Abs(n.x)>Mathf.Abs(n.z) ? new Vector2(p.z,p.y)*.77f : new Vector2(p.x,p.y)*.77f;
                foreach(var p in new[]{a,b,c}){ I.Add(P.Count);P.Add(p);U.Add(mapping==null?Uv(p):mapping(p)); }
            }

            public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,bool grain=false)
            {
                Tri(a,b,c,grain);Tri(a,c,d,grain);
            }

            public void MappedQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Func<Vector3, Vector2> mapping)
            {
                Tri(a, b, c, mapping: mapping);
                Tri(a, c, d, mapping: mapping);
            }

            public void Box(Vector3 center,Vector3 dimensions)
            {
                var h=dimensions*.5f;
                Vector3 P(float x,float y,float z)=> center+new Vector3(h.x*x,h.y*y,h.z*z);
                var a=P(-1,-1,-1);var b=P(1,-1,-1);var c=P(1,-1,1);var d=P(-1,-1,1);
                Box(a,b,c,d,a+Vector3.up*dimensions.y,b+Vector3.up*dimensions.y,c+Vector3.up*dimensions.y,d+Vector3.up*dimensions.y);
            }

            void Box(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 e,Vector3 f,Vector3 g,Vector3 h)
            {
                Quad(a,e,f,b);Quad(b,f,g,c);Quad(c,g,h,d);Quad(d,h,e,a);Quad(e,h,g,f);Quad(d,a,b,c);
            }

            public void Beam(Vector3 from,Vector3 to,float width,float depth,int seed,Vector3? acrossHint=null)
            {
                var axis=(to-from).normalized;
                var across=acrossHint??Vector3.Cross(axis, Vector3.forward);
                if(across.sqrMagnitude<.04f)across=Vector3.Cross(axis,Vector3.up);
                across=across.normalized*width*.5f;
                var side=Vector3.Cross(across,axis).normalized*depth*.5f;
                Vector3 P(Vector3 p,float x,float z,int i) => p+across*x*(.9f+.17f*Mathf.Sin(i+seed))+side*z*(.91f+.15f*Mathf.Cos(i+seed));
                var a=P(from,-1,-1,0);var b=P(from,1,-1,1);var c=P(from,1,1,2);var d=P(from,-1,1,3);
                var e=P(to,-1,-1,4);var f=P(to,1,-1,5);var g=P(to,1,1,6);var h=P(to,-1,1,7);
                var acrossAxis=across.normalized;
                var sideAxis=side.normalized;
                void Surface(Vector3 p,Vector3 q,Vector3 r,Vector3 s, Vector3 u)
                {
                    Vector2 Map(Vector3 v) => new Vector2(Vector3.Dot(v-from,u)*.79f, Vector3.Dot(v-from,axis)*.79f);
                    Tri(p,q,r,false,Map);Tri(p,r,s,false,Map);
                }
                Surface(a,e,f,b,acrossAxis);Surface(b,f,g,c,sideAxis);
                Surface(c,g,h,d,acrossAxis);Surface(d,h,e,a,sideAxis);
                Quad(e,h,g,f);Quad(d,a,b,c);
            }
        }
    }
}
