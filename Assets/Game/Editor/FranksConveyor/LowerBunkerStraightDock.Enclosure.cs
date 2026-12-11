using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Faces = DarkFantasy.EditorTools.LowerBunkerMineCorridorPass.Faces;

namespace DarkFantasy.EditorTools
{
    public static partial class LowerBunkerStraightDock
    {
        internal const string EnclosureName = "Receiving hall masonry and mine envelope";
        private const string StonePack = "Assets/AssetReview/retro-textures-fantasy/PNG/";
        private const float West = -16.90f, East = 40.30f, North = -3.2f, South = 58.35f;
        private const float CutHeight = 8.15f, ShaftClear = 3.34f;
        private const float SpringZ = 42.19f;

        // Each pair is (longitudinal position, underside elevation), in bunker-local metres.
        private static readonly Vector2[] DispatchVault =
        {
            new(SpringZ,4.37f), new(44.15f,5.10f), new(46.48f,5.55f), new(48.77f,5.80f),
            new(51.67f,5.80f), new(54.08f,5.54f), new(56.38f,5.04f), new(South+.16f,4.36f)
        };

        public static void InstallEnclosure(Scene scene)
        {
            if (scene.path != FranksConveyorBuilder.ScenePath || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("The mine envelope belongs to the lower FranksConveyor scene.");
            var lower = scene.GetRootGameObjects().Single(o => o.name == LowerBunkerPass.RootName).transform;
            var dock = Require(lower, RootName);
            var root = dock.Find(EnclosureName);
            if (!root) root = Group(dock, EnclosureName);
            var ashlar = EnclosureStone("Split ashlar", "wall_brick_small_stone.png", 32, new Color(.66f,.70f,.72f));
            var rock = EnclosureStone("Mine rock stratum", "wall_rock.png", 28, new Color(.49f,.54f,.60f));

            var boundary = new Faces();
            OuterEnvelope(boundary);
            var lining = new Faces();
            for (int i = 1; i < DispatchVault.Length; i++)
                VaultSegment(lining,West-.18f,East+.18f,DispatchVault[i-1],DispatchVault[i],.44f);
            // One bearing course runs through the old low saloon roof and the spring of the new vault.
            Extents(lining,West,East,4.32f,4.60f,SpringZ-.17f,SpringZ+.17f);
            Extents(lining,West,East,4.30f,4.62f,South-.19f,South+.13f);

            var ribs = new Faces();
            var pens = Require(dock,"Receiving pens");
            foreach (Transform pen in pens)
            {
                float x = dock.InverseTransformPoint(pen.position).x - DockSpacing * .5f;
                Arcade(ribs,x);
            }
            // The end bays bear on the perimeter walls; these complete the rhythm beyond the visible pen fronts.
            Arcade(ribs,West+.55f);
            Arcade(ribs,27.85f);
            RoofMesh(root, "Joined working-deck barrel vault", lining, ashlar);
            RoofMesh(root, "Load-bearing piers and transverse arches", ribs, ashlar);
            RoofMesh(root, "Sealed mine rock and wall returns", boundary, rock);
            FitIntakeBellPassageCeiling(root, ashlar);
            FitInspectionBackWall(root, ashlar);
            FitWestCisternWall(root, ashlar);
            FitDispatchWallHeads(root, ashlar);
            FitWorkingDeckFinish(dock,root,ashlar);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static void FitIntakeBellPassageCeiling(Transform enclosure, Material ashlar)
        {
            var ceiling = new Faces();
            // The soffit overlaps the shale roof. The face above the timber frame reaches into the hall vault.
            Extents(ceiling, 28.24f, 31.58f, 2.83f, 3.24f, 40.72f, 42.67f);
            Extents(ceiling, 27.96f, 31.59f, 2.61f, 4.85f, 42.62f, 42.86f);
            // Take up the side seam toward the low vault and the step over the inspection canopy.
            Extents(ceiling, 28.16f, 28.40f, 3.17f, 4.59f, 40.72f, 42.62f);
            Extents(ceiling, 26.36f, 28.04f, 3.08f, 4.78f, 42.19f, 42.86f);
            RoofMesh(enclosure, "Intake bell passage ceiling", ceiling, ashlar);
        }

        private static void FitInspectionBackWall(Transform enclosure, Material ashlar)
        {
            const float front = 27.73f;
            const float back = 28.46f;
            const float top = 4.72f;
            const float boothEdge = 37.60f;
            var masonry = new Faces();
            // Set the lintel into the existing frame between the freight shoulder and the booth.
            Extents(masonry, front, back, 2.98f, top, 31.14f, boothEdge);
            // Continue the wall over the canopy and into the masonry fitted at the bell passage.
            Extents(masonry, front, back, 2.90f, top, boothEdge, 41.01f);
            RoofMesh(enclosure, "Inspection back wall infill", masonry, ashlar);
        }

        private static void FitWestCisternWall(Transform enclosure, Material ashlar)
        {
            const float vaultStart = 30.88f;
            float vaultEnd = SpringZ + .06f;
            var vaultReturn = new Faces();
            // Spring off the old wall and overlap the low roof and the barrel vault at their edges.
            CisternCourse(vaultReturn, new(-16.49f, 4.17f), new(-15.85f, 4.41f),
                new(-15.85f, 4.83f), new(-16.49f, 4.83f), vaultStart, vaultEnd);
            Extents(vaultReturn, -15.85f, -13.24f, 4.41f, 4.83f, vaultStart, vaultEnd);
            RoofMesh(enclosure, "West cistern vault return", vaultReturn, ashlar);

            var footing = new Faces();
            // The sloped face submerges into the basin and meets the existing wall above the waterline.
            CisternCourse(footing, new(-16.52f, -2.84f), new(-15.37f, -2.84f),
                new(-15.37f, -2.62f), new(-16.52f, -1.20f), 15.70f, 45.77f);
            var wetStone = Load<Material>(PrefabFolder + "/Cistern wet foundation stone.mat");
            RoofMesh(enclosure, "West cistern wet footing", footing, wetStone);
        }

        private static void FitDispatchWallHeads(Transform enclosure, Material ashlar)
        {
            const float bottom = 4.54f;
            const float top = 6.04f;
            const float front = 51.29f;
            var masonry = new Faces();
            // A continuous head course joins the two side walls across the observer glazing and bulkheads.
            Extents(masonry, -15.77f, 31.75f, bottom, top, front, 51.82f);
            Extents(masonry, -15.77f, -15.25f, bottom, top, 42.49f, front);
            Extents(masonry, 31.23f, 31.75f, bottom, top, 43.09f, front);
            RoofMesh(enclosure, "Dispatch wall to vault masonry", masonry, ashlar);
        }

        private static void CisternCourse(Faces faces, Vector2 bottomLeft, Vector2 bottomRight,
            Vector2 topRight, Vector2 topLeft, float start, float end)
        {
            Vector3 a = new(bottomLeft.x, bottomLeft.y, start), b = new(bottomRight.x, bottomRight.y, start);
            Vector3 c = new(topRight.x, topRight.y, start), d = new(topLeft.x, topLeft.y, start);
            var span = Vector3.forward * (end - start);
            faces.Quad(a, d, c, b);
            faces.Quad(a + span, b + span, c + span, d + span);
            faces.Quad(a, b, b + span, a + span);
            faces.Quad(b, c, c + span, b + span);
            faces.Quad(c, d, d + span, c + span);
            faces.Quad(d, a, a + span, d + span);
        }

        private static void FitWorkingDeckFinish(Transform dock, Transform enclosure, Material ashlar)
        {
            var bearing = Load<Material>(PrefabFolder+"/Freight platform stone.mat");
            var pens = Require(dock,"Receiving pens");
            Weldment(enclosure,"Working deck vault bearing blocks",mesh =>
            {
                foreach(Transform pen in pens)
                    VaultBearing(mesh,dock.InverseTransformPoint(pen.position).x-DockSpacing*.5f,bearing,ashlar);
                VaultBearing(mesh,West+.55f,bearing,ashlar);
                VaultBearing(mesh,27.85f,bearing,ashlar);
            });

            var flagstones = dock.parent.GetComponentsInChildren<MeshFilter>()
                .Where(filter=>filter.name=="Flagstones").ToArray();
            var landing = Require(dock,"Straight freight track/Freight bridges/Inspection landing");
            var stations = new (Vector2 centre, Vector2 radius, MeshFilter[] surfaces)[]
            {
                (new(14.21f,45.89f),new(1.85f,1.22f),flagstones),
                (new(19.50f,50.44f),new(1.20f,.83f),flagstones),
                (new(28.48f,44.48f),new(.91f,.84f),flagstones),
                (new(24.74f,39.86f),new(.86f,1.71f),landing.GetComponentsInChildren<MeshFilter>())
            };
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            foreach(var (centre,radius,surfaces) in stations)
                foreach(var surface in surfaces)
                {
                    var source = surface.sharedMesh;
                    if (!source) continue;
                    var intoDeck = dock.worldToLocalMatrix*surface.transform.localToWorldMatrix;
                    var points = source.vertices.Select(p=>intoDeck.MultiplyPoint3x4(p)).ToArray();
                    var indices = source.triangles;
                    for(int i=0;i<indices.Length;i+=3)
                    {
                        var a=points[indices[i]];
                        var b=points[indices[i+1]];
                        var c=points[indices[i+2]];
                        var normal=Vector3.Cross(b-a,c-a).normalized;
                        if(normal.y<.85f || Mathf.Abs(a.y)>.04f) continue;
                        if(Mathf.Max(a.x,b.x,c.x)<centre.x-radius.x || Mathf.Min(a.x,b.x,c.x)>centre.x+radius.x ||
                           Mathf.Max(a.z,b.z,c.z)<centre.y-radius.y || Mathf.Min(a.z,b.z,c.z)>centre.y+radius.y) continue;
                        foreach(var point in new[]{a,b,c})
                        {
                            triangles.Add(vertices.Count);
                            vertices.Add(point+normal*.0015f);
                            uvs.Add(new Vector2(.5f+(point.x-centre.x)/(2*radius.x),.5f+(point.z-centre.y)/(2*radius.y)));
                        }
                    }
                }
            if(triangles.Count==0) return;
            const string name = "Working deck contact wear";
            var meshPath = $"{PrefabFolder}/{name}.asset";
            var wear = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if(wear) wear.Clear();
            else
            {
                wear = new Mesh {name=name};
                AssetDatabase.CreateAsset(wear,meshPath);
            }
            wear.SetVertices(vertices);
            wear.SetUVs(0,uvs);
            wear.SetTriangles(triangles,0);
            wear.RecalculateNormals();
            wear.RecalculateBounds();
            EditorUtility.SetDirty(wear);
            var dressing = enclosure.Find(name);
            if(!dressing) dressing = Group(enclosure,name);
            if(!dressing.TryGetComponent<MeshFilter>(out var meshFilter)) meshFilter = dressing.gameObject.AddComponent<MeshFilter>();
            meshFilter.sharedMesh = wear;
            if(!dressing.TryGetComponent<MeshRenderer>(out var renderer)) renderer = dressing.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = ContactWearMaterial(name);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static void VaultBearing(Transform mesh,float x,Material stone,Material ashlar)
        {
            foreach(float z in new[]{SpringZ,South-.21f})
            {
                Panel(mesh,new Vector3(x,3.936f,z),new Vector3(.405f,.136f,.43f),stone);
                Panel(mesh,new Vector3(x,4.044f,z),new Vector3(.535f,.14f,.55f),stone);
                Panel(mesh,new Vector3(x,4.156f,z),new Vector3(.657f,.113f,.68f),ashlar);
            }
            var seat = Block(mesh,"Sloped springer",new Vector3(x,4.307f,SpringZ+.28f),
                new Vector3(.455f,.193f,.76f),ashlar,false);
            seat.localRotation = Quaternion.Euler(-19,0,0);
            Panel(mesh,new Vector3(x,4.20f,SpringZ-.28f),new Vector3(.455f,.13f,.63f),ashlar);
        }

        private static Material ContactWearMaterial(string name)
        {
            string path=$"{PrefabFolder}/{name}.mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material)
            {
                material=new Material(Shader.Find("Universal Render Pipeline/Lit")) {name=name};
                material.SetFloat("_Surface",1);
                material.SetFloat("_ZWrite",0);
                material.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_Smoothness",.19f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetOverrideTag("RenderType","Transparent");
                material.SetShaderPassEnabled("ShadowCaster",false);
                material.renderQueue=(int)UnityEngine.Rendering.RenderQueue.Transparent;
                AssetDatabase.CreateAsset(material,path);
            }
            const int resolution=64;
            var mask=material.GetTexture("_BaseMap") as Texture2D;
            if(!mask || AssetDatabase.GetAssetPath(mask)!=path)
            {
                mask=new Texture2D(resolution,resolution,TextureFormat.RGBA32,true)
                {
                    name="Wear on limestone 64",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Point
                };
                AssetDatabase.AddObjectToAsset(mask,material);
            }
            var pixels=new Color32[resolution*resolution];
            for(int y=0;y<resolution;y++)
                for(int x=0;x<resolution;x++)
                {
                    float u=(x+.5f)/resolution*2-1,v=(y+.5f)/resolution*2-1;
                    float grain=Mathf.PerlinNoise(x*.37f+y*.08f,y*.12f);
                    float scuff=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.45f,.77f,grain));
                    float rim=Mathf.Sqrt(u*u+v*v)+.13f*Mathf.Sin(u*7+v*4)+.14f*(grain-.5f);
                    float fade=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.16f,.95f,rim));
                    float border=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.76f,.97f,Mathf.Max(Mathf.Abs(u),Mathf.Abs(v))));
                    float alpha=fade*border*(.23f+.16f*scuff);
                    pixels[y*resolution+x]=new Color32(150,146,136,(byte)Mathf.RoundToInt(alpha*255));
                }
            mask.SetPixels32(pixels);
            mask.Apply();
            EditorUtility.SetDirty(mask);
            material.SetTexture("_BaseMap",mask);
            material.SetTexture("_MainTex",mask);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material EnclosureStone(string name, string source, int cropY, Color tint)
        {
            var tile = PackTile(name,StonePack+source,new RectInt(0,cropY,64,64));
            string path = $"{PrefabFolder}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing) return existing;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) {name=name};
            material.SetTexture("_BaseMap",tile);
            material.SetTexture("_MainTex",tile);
            material.SetColor("_BaseColor",tint);
            material.SetFloat("_Metallic",0);
            material.SetFloat("_Smoothness",.16f);
            AssetDatabase.CreateAsset(material,path);
            return material;
        }

        private static void OuterEnvelope(Faces masonry)
        {
            // Bedrock backing joins the existing shaped S-passage and annex roofs. The threshold stays open
            // into the shaft. The raised collar lies past the swept volume of the moving lift and passengers.
            const float lip = .22f, baseY = -2.72f, roofY = CutHeight-.18f;
            Extents(masonry,West-lip,East+lip,roofY,CutHeight+.25f,ShaftClear,SpringZ+.43f);
            Extents(masonry,West-lip,-ShaftClear,roofY,CutHeight+.25f,North-lip,ShaftClear+.21f);
            Extents(masonry,ShaftClear,East+lip,roofY,CutHeight+.25f,North-lip,ShaftClear+.21f);
            // End the roof and side walls together so oblique views cannot look between independent slabs.
            Extents(masonry,West-lip,West+lip,baseY,CutHeight+.29f,North-lip,South+lip);
            Extents(masonry,East-lip,East+lip,baseY,CutHeight+.29f,North-lip,South+lip);
            Extents(masonry,West,East,baseY,6.12f,South-lip,South+lip);
            Extents(masonry,West,-ShaftClear,baseY,CutHeight+.29f,North-lip,North+lip);
            Extents(masonry,ShaftClear,East,baseY,CutHeight+.29f,North-lip,North+lip);
            Extents(masonry,-ShaftClear-.28f,-ShaftClear,baseY,CutHeight+.29f,North,ShaftClear+.26f);
            Extents(masonry,ShaftClear,ShaftClear+.28f,baseY,CutHeight+.29f,North,ShaftClear+.26f);
            Extents(masonry,-ShaftClear,ShaftClear,5.58f,CutHeight+.26f,ShaftClear,ShaftClear+.34f);
            // This is a high rock curtain above the hall, clear of the winding corridor, entrance, booth and running gear.
            Extents(masonry,West,East,4.58f,CutHeight+.27f,SpringZ-.03f,SpringZ+.20f);
        }

        private static void Arcade(Faces ribs, float x)
        {
            // The near pier sits at the railway edge behind the dispatch barrier. The back pier joins the
            // rear masonry beyond the observation room. Neither intrudes into the carriage's swept envelope.
            foreach (float z in new[]{SpringZ,South-.21f})
            {
                Extents(ribs,x-.24f,x+.24f,-.08f,.27f,z-.20f,z+.20f);
                Extents(ribs,x-.16f,x+.16f,.24f,4.15f,z-.145f,z+.145f);
                Extents(ribs,x-.26f,x+.26f,4.04f,4.36f,z-.205f,z+.205f);
            }
            for (int i = 1; i < DispatchVault.Length; i++)
                VaultSegment(ribs,x-.19f,x+.19f,DispatchVault[i-1]-Vector2.up*.21f,
                    DispatchVault[i]-Vector2.up*.21f,.245f);

            // The flat pen vault rests on a rear pilaster and the same inner pier. A deep central course
            // touches its soffit along the full span. All bearing elements are grounded.
            const float back = 31.18f;
            Extents(ribs,x-.20f,x+.20f,-.08f,4.41f,back-.17f,back+.17f);
            Extents(ribs,x-.19f,x+.19f,4.20f,4.48f,back,SpringZ);
        }

        private static void Extents(Faces face, float x0, float x1, float y0, float y1, float z0, float z1)
        {
            Vector3 a = new(x0,y0,z0), b = new(x1,y1,z1);
            face.Box((a+b)*.5f,b-a);
        }

        private static void VaultSegment(Faces mesh, float x0, float x1, Vector2 start, Vector2 end, float thickness)
        {
            Vector3 a = new(x0,start.y,start.x), b = new(x1,start.y,start.x);
            Vector3 c = new(x1,end.y,end.x), d = new(x0,end.y,end.x);
            var t = Vector3.up * thickness;
            mesh.Quad(a,b,c,d);
            mesh.Quad(a+t,d+t,c+t,b+t);
            mesh.Quad(a,a+t,b+t,b);
            mesh.Quad(b,b+t,c+t,c);
            mesh.Quad(c,c+t,d+t,d);
            mesh.Quad(d,d+t,a+t,a);
        }

        private static void RoofMesh(Transform root, string name, Faces geometry, Material material)
        {
            var part = root.Find(name);
            if (!part) part = Group(root,name);
            var shape = new Mesh {name=name};
            shape.SetVertices(geometry.P);
            shape.SetUVs(0,geometry.U);
            shape.SetTriangles(geometry.I,0);
            shape.RecalculateNormals();
            shape.RecalculateBounds();
            string path = $"{PrefabFolder}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (asset)
            {
                EditorUtility.CopySerialized(shape,asset);
                UnityEngine.Object.DestroyImmediate(shape);
            }
            else { AssetDatabase.CreateAsset(shape,path); asset=shape; }
            if (!part.TryGetComponent<MeshFilter>(out var filter)) filter = part.gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh = asset;
            if (!part.TryGetComponent<MeshRenderer>(out var renderer)) renderer = part.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (!part.TryGetComponent<MeshCollider>(out var collider)) collider = part.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = asset;
        }
    }
}
