using System;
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
            EditorSceneManager.MarkSceneDirty(scene);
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
