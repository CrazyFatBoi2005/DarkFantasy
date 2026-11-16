using System;
using System.IO;
using System.Linq;
using DarkFantasy.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class FrankHearthVfxReview
    {
        const string Proof = "Assets/Game/Scenes/Tests/FrankHearthReviewTemporary.unity";
        const string Output = "output/frank-hearth-vfx/frames";
        const int Fps = 12, Frames = 60;

        [MenuItem("Dark Fantasy/Review/Capture Frank Hearth VFX A-B")]
        public static void Capture()
        {
            var original = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || !original.IsValid() || File.Exists(Proof))
                throw new InvalidOperationException("Stop Play Mode and check for an existing temporary hearth review.");
            Scene scene = default;
            GameObject[] visible = Array.Empty<GameObject>();
            Material sheet = null, meshMaterial = null;
            Texture2D mask = null, frame = null;
            RenderTexture target = null;
            Mesh cloud = null;
            var previous = RenderTexture.active;
            try
            {
                if (!AssetDatabase.CopyAsset(FrankHouseFirstFloorSetup.ScenePath,Proof))
                    throw new InvalidOperationException("Could not duplicate the saved house.");
                scene = EditorSceneManager.OpenScene(Proof,OpenSceneMode.Additive);
                SceneManager.SetActiveScene(scene);
                visible = original.GetRootGameObjects().Where(g => g.activeSelf).ToArray();
                foreach (var g in visible) g.SetActive(false);

                var root = scene.GetRootGameObjects().Single(g => g.name=="Frank's house | three-floor greybox").transform;
                var hearth = root.Find("Stair corner | stone stove and chimney");
                var cap = hearth.Find("Chimney cap");
                var door = hearth.Find("Soot-dark firebox door");
                var latch = hearth.Find("Firebox latch");
                if (!cap || !door || !latch) throw new InvalidOperationException("The saved hearth is missing its expected pieces.");

                var camera = new GameObject("Matched hearth camera").AddComponent<Camera>();
                camera.nearClipPlane = .025f;
                camera.farClipPlane = 65f;
                target = new RenderTexture(480,270,24);
                frame = new Texture2D(480,270,TextureFormat.RGB24,false);
                camera.targetTexture = target;

                Directory.CreateDirectory(Output);
                Pose(new Vector3(7.92f,1.33f,-.08f),new Vector3(6.20f,.63f,-2.05f),54);
                Snap("fire-before");
                foreach (var piece in new[] {door,latch}) piece.GetComponent<MeshRenderer>().enabled = false;
                var flames = BuildFire(hearth,door.GetComponent<MeshRenderer>().sharedMaterial);
                if (flames.Any(f => !f.HasMaterial || !f.IsLit))
                    throw new InvalidOperationException("The shared torch visual is missing or unlit.");

                for (int i=0;i<Frames;i++)
                {
                    for (int j=0;j<flames.Length;j++)
                        flames[j].DrawMaterial.SetFloat("_StartedAt",Time.realtimeSinceStartup-i/(float)Fps-j*.23f);
                    Snap($"fire-{i:000}");
                }

                Pose(new Vector3(12.10f,6.0f,-11.55f),new Vector3(6.05f,8.15f,-2.25f),49);
                Snap("roof-before");
                mask = SmokeMask();
                sheet = SmokeMaterial(mask);
                meshMaterial = SmokeMaterial(Texture2D.whiteTexture);
                cloud = CloudMesh();
                var origin = cap.GetComponent<BoxCollider>().bounds.center + Vector3.up*(cap.GetComponent<BoxCollider>().bounds.extents.y+.025f);
                foreach (bool blocks in new[] {false,true})
                {
                    var particles = BuildSmoke(origin,blocks,blocks ? meshMaterial : sheet,cloud);
                    particles.Simulate(5,false,true,true);
                    if (particles.particleCount<2) throw new InvalidOperationException("The smoke did not emit at the chimney.");
                    for (int i=0;i<Frames;i++)
                    {
                        Snap($"{(blocks ? "cloud" : "trail")}-{i:000}");
                        particles.Simulate(1f/Fps,false,false,true);
                    }
                    Object.DestroyImmediate(particles.gameObject);
                }
                Debug.Log($"[DarkFantasy] Hearth VFX comparison: {Frames} frames each for shared torch fire, billboard trail and mesh puffs. The house scene was not saved.");

                void Pose(Vector3 eye,Vector3 look,float fov)
                {
                    camera.transform.position = root.TransformPoint(eye);
                    camera.transform.rotation = Quaternion.LookRotation(root.TransformPoint(look)-camera.transform.position);
                    camera.fieldOfView = fov;
                }
                void Snap(string name)
                {
                    camera.Render();
                    RenderTexture.active = target;
                    frame.ReadPixels(new Rect(0,0,frame.width,frame.height),0,0);
                    frame.Apply(false);
                    File.WriteAllBytes(Path.Combine(Output,name+".png"),frame.EncodeToPNG());
                }
            }
            finally
            {
                RenderTexture.active = previous;
                if (original.IsValid()) SceneManager.SetActiveScene(original);
                if (scene.IsValid()) EditorSceneManager.CloseScene(scene,true);
                foreach (var g in visible) if (g) g.SetActive(true);
                foreach (var asset in new Object[] {sheet,meshMaterial,mask,frame,target,cloud})
                    if (asset) Object.DestroyImmediate(asset);
                if (scene.IsValid() || File.Exists(Proof)) AssetDatabase.DeleteAsset(Proof);
            }
        }

        static Fire[] BuildFire(Transform hearth, Material iron)
        {
            var profile = AssetDatabase.LoadAssetAtPath<AnimatedBillboardProfile>(
                "Assets/Game/Art/LightSources/Fire/TorchFireProfile.asset");
            if (!profile) throw new InvalidOperationException("TorchFireProfile is missing.");
            for (int i=0;i<5;i++)
            {
                var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bar.name = "Iron stove grate";
                Object.DestroyImmediate(bar.GetComponent<BoxCollider>());
                bar.transform.SetParent(hearth,false);
                bar.transform.localPosition = new Vector3(5.985f+i*.107f,.53f,-1.916f);
                bar.transform.localScale = new Vector3(.021f,.43f,.028f);
                bar.GetComponent<MeshRenderer>().sharedMaterial = iron;
            }
            var result = new Fire[3];
            for (int i=0;i<result.Length;i++)
            {
                var g = new GameObject("Torch-profile flame");
                g.transform.SetParent(hearth,false);
                g.transform.localPosition = new Vector3(6.073f+i*.125f,.335f,-2.066f+(i==1 ? -.016f : 0));
                g.transform.localScale = new Vector3(1.65f,i==1 ? 1.82f : 1.46f,1);
                var fire = result[i] = g.AddComponent<Fire>();
                var data = new SerializedObject(fire);
                data.FindProperty("profile").objectReferenceValue = profile;
                data.FindProperty("timeOffset").floatValue = .23f*i;
                if (i==1)
                {
                    var glow = new GameObject("Hearth light").AddComponent<Light>();
                    glow.transform.SetParent(hearth,false);
                    glow.transform.localPosition = new Vector3(6.20f,.43f,-1.82f);
                    glow.type = LightType.Point;
                    glow.shadows = LightShadows.None;
                    data.FindProperty("sourceLight").objectReferenceValue = glow;
                    data.FindProperty("lightIntensity").floatValue = .95f;
                    data.FindProperty("lightRange").floatValue = 1.95f;
                }
                data.ApplyModifiedPropertiesWithoutUndo();
                fire.RefreshVisual();
            }
            return result;
        }

        static ParticleSystem BuildSmoke(Vector3 origin,bool blocks, Material material, Mesh cloud)
        {
            var g = new GameObject(blocks ? "B — faceted mesh puffs" : "A — billboard trail");
            g.transform.position = origin;
            g.transform.rotation = Quaternion.Euler(-90,0,0);
            var ps = g.AddComponent<ParticleSystem>();
            ps.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.useAutoRandomSeed = false;
            ps.randomSeed = blocks ? 693u : 247u;
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = blocks ? new ParticleSystem.MinMaxCurve(2.5f,3.4f) : new ParticleSystem.MinMaxCurve(3.4f,4.3f);
            main.startSpeed = blocks ? new ParticleSystem.MinMaxCurve(.56f,.82f) : new ParticleSystem.MinMaxCurve(.48f,.64f);
            main.startSize = blocks ? new ParticleSystem.MinMaxCurve(.29f,.44f) : new ParticleSystem.MinMaxCurve(.22f,.36f);
            main.startRotation = new ParticleSystem.MinMaxCurve(-3.14f,3.14f);
            main.maxParticles = 56;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = blocks ? 10f : 7f;
            shape.radius = .080f;
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,-.025f,1,blocks ? -.35f : -.58f));
            velocity.y = new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.27f,1,-.20f));
            velocity.z = new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.08f,1,.17f));
            var emission = ps.emission;
            emission.rateOverTime = blocks ? 1.8f : 10f;
            if (blocks) emission.SetBursts(new[] {new ParticleSystem.Burst(.3f,4,4,5,.83f)});
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] {
                new GradientColorKey(new Color(.29f,.28f,.27f),0),
                new GradientColorKey(new Color(.42f,.42f,.44f),.48f),
                new GradientColorKey(new Color(.53f,.54f,.57f),1)
            }, new[] {
                new GradientAlphaKey(0,0),new GradientAlphaKey(blocks ? .60f : .52f,.09f),
                new GradientAlphaKey(blocks ? .32f : .36f,.55f),new GradientAlphaKey(0,1)
            });
            color.color = gradient;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,.55f,1,3.1f));
            var renderer = g.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortMode = ParticleSystemSortMode.OldestInFront;
            renderer.renderMode = blocks ? ParticleSystemRenderMode.Mesh : ParticleSystemRenderMode.Billboard;
            if (blocks) renderer.mesh = cloud;
            return ps;
        }

        static Material SmokeMaterial(Texture texture)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!shader) throw new InvalidOperationException("URP particle shader is unavailable.");
            var material = new Material(shader) { renderQueue = 3000 };
            material.SetTexture("_BaseMap",texture);
            material.SetColor("_BaseColor",Color.white);
            material.SetFloat("_Surface",1);
            material.SetFloat("_ZWrite",0);
            material.SetFloat("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            return material;
        }

        static Texture2D SmokeMask()
        {
            const int n = 32;
            var tex = new Texture2D(n,n,TextureFormat.RGBA32,false) {filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            for(int y=0;y<n;y++)
            for(int x=0;x<n;x++)
            {
                var p = new Vector2((x+.5f)/n-.5f,(y+.5f)/n-.5f);
                float d = new Vector2(p.x*1.08f,p.y*.94f).magnitude;
                float rough = Mathf.PerlinNoise(x*.22f,y*.24f)*.18f;
                float alpha = Mathf.Clamp01((.35f-d+rough)*3.8f);
                tex.SetPixel(x,y,new Color(1,1,1,Mathf.Floor(alpha*7)/7));
            }
            tex.Apply();
            return tex;
        }

        static Mesh CloudMesh()
        {
            const float t = 1.618f;
            var vertices = new[] {
                new Vector3(-1,t,0),new Vector3(1,t,0),new Vector3(-1,-t,0),new Vector3(1,-t,0),
                new Vector3(0,-1,t),new Vector3(0,1,t),new Vector3(0,-1,-t),new Vector3(0,1,-t),
                new Vector3(t,0,-1),new Vector3(t,0,1),new Vector3(-t,0,-1),new Vector3(-t,0,1)
            };
            var mesh = new Mesh {
                name="Twenty-face smoke puff",
                vertices=vertices.Select(v => Vector3.Scale(v.normalized,new Vector3(.56f,.42f,.53f))).ToArray(),
                uv=new Vector2[vertices.Length],
                triangles=new[] {0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2,
                    10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1}
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
