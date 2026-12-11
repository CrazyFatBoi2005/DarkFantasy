using System;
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
    public static partial class LowerBunkerStraightDock
    {
        private const string MetalAtlas = "Assets/AssetReview/q_fantasy-props-megakit/Textures_q_fantasy-props-megakit/T_Trim_Metal_BaseColor.png";
        private const string VentSource = "Assets/AssetReview/retro-textures-fantasy/PNG/window_square_metal_fortified.png";

        // All three materials point to 64 px, Point-filtered shipping images. Read the original pack PNG
        // rather than its platform-compressed Unity import. The iron rectangle lies on the hammered trim band.
        private sealed class InspectionSteel
        {
            public readonly Material Edge, Plate, Vent;

            public InspectionSteel()
            {
                var iron = PackTile("Quaternius worn iron", MetalAtlas, new RectInt(760, 540, 256, 256));
                var vent = PackTile("Fortified steel vent", VentSource, new RectInt(0, 0, 64, 64));
                Edge = MetalMaterial("Worn steel edges", iron, new Color(.84f,.88f,.93f), .58f, .52f);
                Plate = MetalMaterial("Cold rolled freight plate", iron, new Color(.54f,.60f,.64f), .42f, .35f);
                Vent = MetalMaterial("Fortified vent face", vent, Color.white, .42f, .34f);
            }
        }

        private static Texture2D PackTile(string name, string source, RectInt topLeft)
        {
            string path = $"{PrefabFolder}/{name} 64.png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(path)) return Load<Texture2D>(path);
            if (topLeft.width != topLeft.height || topLeft.width % 64 != 0) throw new ArgumentOutOfRangeException(nameof(topLeft));
            var original = new Texture2D(2, 2);
            var tile = new Texture2D(64, 64, TextureFormat.RGB24, false);
            try
            {
                if (!ImageConversion.LoadImage(original, File.ReadAllBytes(source))) throw new IOException(source);
                var sourcePixels = original.GetPixels(topLeft.x, original.height - topLeft.yMax, topLeft.width, topLeft.height);
                int step = topLeft.width / 64;
                var pixels = new Color[64 * 64];
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++)
                    {
                        var sum = Color.clear;
                        for (int sy = 0; sy < step; sy++)
                            for (int sx = 0; sx < step; sx++)
                                sum += sourcePixels[(y * step + sy) * topLeft.width + x * step + sx];
                        pixels[y * 64 + x] = sum / (step * step);
                    }
                tile.SetPixels(pixels);
                tile.Apply();
                File.WriteAllBytes(path, tile.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(tile); Object.DestroyImmediate(original); }
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.maxTextureSize = 64;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.userData = $"Pack source: {source}. Pixel rectangle from top left: {topLeft}.";
            importer.SaveAndReimport();
            return Load<Texture2D>(path);
        }

        private static Material MetalMaterial(string name, Texture2D texture, Color tint, float metal, float polish)
        {
            string path = $"{PrefabFolder}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing) return existing;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) {name = name};
            mat.SetTexture("_BaseMap", texture);
            mat.SetTexture("_MainTex", texture);
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Metallic", metal);
            mat.SetFloat("_Smoothness", polish);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        public static void InstallInspectionIron(Scene scene)
        {
            if (scene.path != FranksConveyorBuilder.ScenePath || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("The straight dock inspection cage belongs to FranksConveyor in edit mode.");
            var lower = scene.GetRootGameObjects().Single(o => o.name == LowerBunkerPass.RootName).transform;
            var booth = Require(lower, RootName + "/Inspection booth");
            var sorting = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<ConveyorSorting>(true)).Single();
            var data = new SerializedObject(sorting);
            var platform = (Transform)data.FindProperty("platform").objectReferenceValue;
            var cage = Require(platform, "Straight Dock Carriage");
            var exit = (Transform)data.FindProperty("cargoShutter").objectReferenceValue;
            var flap = (Transform)data.FindProperty("inspectionShutter").objectReferenceValue;
            var screen = Require(booth,"Inspection safety bars");
            var steel = new InspectionSteel();

            // Keep both animated shutter pivots, Cargo Seat, the lamp and every interaction reference.
            foreach (var child in cage.Cast<Transform>().ToArray())
                if (child.name is "Cargo deck" or "Iron cap" or "Solid rear board" or "Blind end" or "Inspection side sill"
                    or "Inspection side header" or "Iron corner upright" or "Flanged roller" or "Suspension plate"
                    or "Rear lower strap" or "Rear upper strap" or "Worn inner inspection comb")
                    Undo.DestroyObjectImmediate(child.gameObject);
            foreach (var child in exit.Cast<Transform>().ToArray())
                if (child.name is "Shutter board" or "Shutter strap") Undo.DestroyObjectImmediate(child.gameObject);
            foreach (var child in screen.Cast<Transform>().ToArray())
                if (child.name is "Centre window guard" or "Forged bar") Undo.DestroyObjectImmediate(child.gameObject);
            foreach (var child in booth.Cast<Transform>().Where(t => t.name == "Window mullion").ToArray())
                Undo.DestroyObjectImmediate(child.gameObject);
            if (flap.TryGetComponent<MeshRenderer>(out var oldFace)) Undo.DestroyObjectImmediate(oldFace);
            if (flap.TryGetComponent<MeshFilter>(out var oldMesh)) Undo.DestroyObjectImmediate(oldMesh);
            flap.localScale = Vector3.one;
            flap.gameObject.SetActive(true);

            foreach (string part in new[]{"Window sill", "Window header"})
                Require(booth, part).GetComponent<Renderer>().sharedMaterial = steel.Plate;
            var sill = Require(booth, "Window sill");
            sill.localPosition = new Vector3(23.5f,.20f,39.91f);
            sill.localScale = new Vector3(.26f,.40f,4.15f);

            CloseInspectionBooth(booth, steel);
            Weldment(cage, "Riveted freight cage", root => CageShell(root, steel));
            Weldment(exit, "Freight guillotine", root => DoorPlate(root, steel));
            Weldment(flap, "Rolling inspection shield", root => InspectionShieldPlate(root, steel));
            var grille = Weldment(screen, "Cast inspection grille", root => BoothGrille(root, steel));
            // Bars are narrow, but still stop a standing/crouched Watcher. They retain their open sightlines.
            if (!grille.GetComponent<BoxCollider>())
            {
                foreach (float z in BoothRods)
                    IronCollider(grille,new Vector3(0,1.44f,z),new Vector3(.047f,2.16f,.047f));
                foreach (float z in new[]{-2.01f,2.01f})
                    IronCollider(grille,new Vector3(0,1.44f,z),new Vector3(.12f,2.18f,.10f));
            }
            Assign(data, "inspectionBars", grille);
            data.ApplyModifiedPropertiesWithoutUndo();
            OpenPenFronts(steel);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static void CloseInspectionBooth(Transform booth, InspectionSteel steel)
        {
            // The south wall faces dispatch. Keep a 1.68 × 2.35 m clear entrance on the established
            // approach (27.25, 42.10), and enclose the formerly open passage behind the inspector.
            var wing = Require(booth,"South timber screen");
            wing.localPosition = new Vector3(24.83f,1.47f,42.10f);
            wing.localScale = new Vector3(3.16f,2.94f,.28f);
            var boothWall = EnclosureStone("Split ashlar", "wall_brick_small_stone.png", 32, new Color(.66f,.70f,.72f));
            Require(booth,"Blind pen-side return").GetComponent<Renderer>().sharedMaterial = boothWall;
            var returnWall = Weldment(booth,"Enclosed booth and entry portal", wall =>
            {
                Panel(wall,new Vector3(28.32f,1.47f,39.90f),new Vector3(.24f,2.94f,4.65f),boothWall);
                Panel(wall,new Vector3(28.266f,1.47f,42.10f),new Vector3(.35f,2.94f,.28f),boothWall);
                Panel(wall,new Vector3(27.25f,2.645f,42.10f),new Vector3(1.72f,.59f,.28f),boothWall);
                foreach (float x in new[]{26.41f,28.09f})
                    Panel(wall,new Vector3(x,1.18f,42.13f),new Vector3(.05f,2.38f,.34f),steel.Edge);
                Panel(wall,new Vector3(27.25f,2.37f,42.13f),new Vector3(1.73f,.07f,.34f),steel.Edge);
            });
            if (!returnWall.GetComponent<BoxCollider>())
            {
                IronCollider(returnWall,new Vector3(28.32f,1.47f,39.9f),new Vector3(.24f,2.94f,4.65f));
                IronCollider(returnWall,new Vector3(28.266f,1.47f,42.10f),new Vector3(.35f,2.94f,.28f));
                IronCollider(returnWall,new Vector3(27.25f,2.645f,42.10f),new Vector3(1.72f,.59f,.28f));
            }

            // The carriage door docks at x=23.19. A deep sleeve mates its 2.70 m window with the
            // wider booth opening; the return lips overlap the travelling shield in projection from
            // every reachable eye height. The moving steel always has mechanical running clearance.
            var collar = Weldment(booth,"Inspection docking collar", r =>
            {
                foreach (float side in new[]{-1f,1f})
                {
                    float z=RailZ + side*1.714f;
                    Panel(r,new Vector3(23.463f,1.425f,z),new Vector3(.374f,2.85f,.768f),steel.Plate);
                    Panel(r,new Vector3(23.47f,1.37f,RailZ+side*1.346f),new Vector3(.383f,2.30f,.057f),steel.Edge);
                    foreach (float y in new[]{.29f,1.34f,2.39f})
                        Pin(r,new Vector3(23.652f,y,z),.033f,steel.Edge);
                }
                Panel(r,new Vector3(23.463f,.195f,RailZ),new Vector3(.374f,.39f,4.19f),steel.Plate);
                Panel(r,new Vector3(23.463f,2.525f,RailZ),new Vector3(.374f,.64f,4.19f),steel.Plate);
                foreach (float y in new[]{.385f,2.218f})
                    Panel(r,new Vector3(23.47f,y,RailZ),new Vector3(.383f,.043f,2.76f),steel.Edge);
            });
            if (!collar.GetComponent<BoxCollider>())
            {
                foreach (float side in new[]{-1f,1f})
                    IronCollider(collar,new Vector3(23.463f,1.425f,RailZ+side*1.714f),new Vector3(.374f,2.85f,.768f));
                IronCollider(collar,new Vector3(23.463f,.195f,RailZ),new Vector3(.374f,.39f,4.19f));
                IronCollider(collar,new Vector3(23.463f,2.525f,RailZ),new Vector3(.374f,.64f,4.19f));
            }
        }

        private static void OpenPenFronts(InspectionSteel steel)
        {
            // All five numbered bays and all five gates reference these shared prefab sources.
            // Preserve the original gate's blocking volume, hinge, number plate and lantern.
            EditPenModule("Pen gate panel", panel =>
            {
                foreach (var child in panel.Cast<Transform>().Where(t => t.name is "Oak board" or "Forged cross strap").ToArray())
                    Object.DestroyImmediate(child.gameObject);
                Weldment(panel,"Barred pen gate", r =>
                {
                    foreach (float y in new[]{.13f,2.29f})
                        Panel(r,new Vector3(-1.35f,y,0),new Vector3(2.70f,.10f,.13f),steel.Edge);
                    foreach (float x in new[]{-.057f,-2.645f})
                        Panel(r,new Vector3(x,1.21f,0),new Vector3(.10f,2.21f,.13f),steel.Plate);
                    for (int i=1;i<=7;i++)
                    {
                        float x=-i*.3375f;
                        Rod(r,"Gate round bar",new Vector3(x,.16f,0),new Vector3(x,2.25f,0),.028f,steel.Edge);
                    }
                    foreach (float y in new[]{.38f,1.93f})
                        Rod(r,"Hinge barrel",new Vector3(-.054f,y-.11f,.03f),new Vector3(-.054f,y+.11f,.03f),.082f,steel.Edge);
                });
            });
            EditPenModule("Receiving pen bay", bay =>
            {
                foreach (var child in bay.Cast<Transform>().Where(t => t.name is "Side wall half-width" or "Cut stone jamb"
                             or "Lintel" or "Upper masonry spandrel"))
                {
                    var original = child.GetComponent<Renderer>();
                    if (original) original.enabled = false;
                }
                Weldment(bay,"Open pen bars", r =>
                {
                    foreach (float y in new[]{2.44f,3.73f})
                        Panel(r,new Vector3(0,y,0),new Vector3(DockSpacing,.11f,.14f),steel.Plate);
                    foreach (float side in new[]{-1f,1f})
                    {
                        foreach (float x in new[]{1.41f,2.61f})
                            Panel(r,new Vector3(x*side,1.90f,0),new Vector3(.11f,3.72f,.15f),steel.Edge);
                        foreach (float x in new[]{1.72f,2.02f,2.32f})
                            Rod(r,"Grille",new Vector3(x*side,.14f,0),new Vector3(x*side,2.41f,0),.027f,steel.Edge);
                        foreach (float y in new[]{.15f,2.41f,3.43f})
                            Panel(r,new Vector3(2.61f*side,y,-3.47f),new Vector3(.13f,.10f,6.94f),steel.Plate);
                        for (int i=1;i<=18;i++)
                        {
                            float z=-i*.377f;
                            Rod(r,"Side grille",new Vector3(2.61f*side,.17f,z),new Vector3(2.61f*side,3.40f,z),.024f,steel.Edge);
                        }
                        foreach (float z in new[]{-3.46f,-6.88f})
                            Panel(r,new Vector3(2.61f*side,1.79f,z),new Vector3(.11f,3.38f,.13f),steel.Plate);
                    }
                    // The number and animal glyph remain mounted on their original plaque, above the viewing slot.
                    foreach (float x in new[]{-.94f,.53f})
                        Panel(r,new Vector3(x,3.08f,.12f),new Vector3(.055f,1.29f,.075f),steel.Edge);
                });
            });
        }

        private static void EditPenModule(string name, Action<Transform> edit)
        {
            string path = $"{PrefabFolder}/{name}.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try { edit(root.transform); PrefabUtility.SaveAsPrefabAsset(root,path); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static readonly float[] BoothRods = { -1.72f,-1.26f,-.78f,-.32f,.32f,.78f,1.26f,1.72f };

        private static void IronCollider(Transform part, Vector3 position, Vector3 size)
        {
            var collider = part.gameObject.AddComponent<BoxCollider>();
            collider.center = position;
            collider.size = size;
        }

        private static void Panel(Transform root, Vector3 position, Vector3 size, Material material)
            => Block(root,"Plate",position,size,material,false);

        private static void Pin(Transform root, Vector3 centre, float radius, Material material)
            => Rod(root,"Rivet",centre - Vector3.right*.012f,centre+Vector3.right*.012f,radius,material);

        private static void BoothGrille(Transform root, InspectionSteel s)
        {
            foreach (float y in new[]{.39f,2.45f})
                Panel(root,new Vector3(.031f,y,0),new Vector3(.118f,.070f,4.09f),s.Edge);
            foreach (float z in new[]{-2.01f,2.01f})
                Panel(root,new Vector3(0,1.43f,z),new Vector3(.12f,2.14f,.10f),s.Edge);
            foreach (float z in BoothRods)
            {
                Rod(root,"Drawn round bar",new Vector3(0,.395f,z),new Vector3(0,2.455f,z),.0235f,s.Edge);
                foreach (float y in new[]{.443f,2.396f})
                    Rod(root,"Forged socket",new Vector3(0,y-.044f,z),new Vector3(0,y+.044f,z),.043f,s.Plate);
            }
            foreach (float z in new[]{-1.94f,-.81f,.81f,1.94f})
                foreach (float y in new[]{.39f,2.45f}) Pin(root,new Vector3(.097f,y,z),.025f,s.Edge);
        }

        private static void CageShell(Transform r, InspectionSteel s)
        {
            Panel(r,new Vector3(0,.12f,0),new Vector3(2.98f,.14f,2.99f),s.Plate);
            Panel(r,new Vector3(0,2.30f,0),new Vector3(2.98f,.13f,2.98f),s.Plate);
            // Riveted solid sheets mask the contents from the outer dock and dispatch.
            Panel(r,new Vector3(0,1.21f,-1.47f),new Vector3(2.97f,2.06f,.075f),s.Plate);
            Panel(r,new Vector3(1.46f,1.21f,0),new Vector3(.075f,2.06f,2.97f),s.Plate);
            foreach (float x in new[]{-1.43f,1.43f})
                foreach (float z in new[]{-1.43f,1.43f})
                {
                    Panel(r,new Vector3(x,1.20f,z),new Vector3(.10f,2.18f,.10f),s.Edge);
                    Rod(r,"Carriage roller",new Vector3(x*.70f-.10f,.11f,z*.64f),
                        new Vector3(x*.70f+.10f,.11f,z*.64f),.14f,s.Edge);
                }
            foreach (float z in new[]{-1.46f,1.46f})
                foreach (float y in new[]{.235f,2.20f})
                    Panel(r,new Vector3(0,y,z),new Vector3(2.97f,.09f,.11f),s.Edge);
            foreach (float y in new[]{.235f,2.20f})
                Panel(r,new Vector3(-1.46f,y,0),new Vector3(.11f,.09f,2.96f),s.Edge);
            foreach (float z in new[]{-1.38f,-.86f,-.35f,.35f,.86f,1.38f})
            {
                // Recessed rods align with the booth grille from the dock and leave the face clear at eye level.
                Rod(r,"Cage rod",new Vector3(-1.44f,.26f,z),new Vector3(-1.44f,2.18f,z),.020f,s.Edge);
                foreach (float y in new[]{.32f,2.12f})
                    Rod(r,"Ferrule",new Vector3(-1.44f,y-.04f,z),new Vector3(-1.44f,y+.04f,z),.032f,s.Plate);
            }
            foreach (float z in new[]{-.86f,.86f})
            {
                Panel(r,new Vector3(1.411f,1.21f,z),new Vector3(.032f,2.05f,.036f),s.Edge);
                foreach (float y in new[]{.34f,.83f,1.47f,2.06f}) Pin(r,new Vector3(1.38f,y,z),.023f,s.Edge);
            }
            // The real pack's reinforced grille appears on the inner faces of the air returns.
            foreach (float z in new[]{-.96f,.96f})
                Panel(r,new Vector3(1.405f,1.77f,z),new Vector3(.040f,.39f,.39f),s.Vent);
            foreach (float x in new[]{-.88f,0,.88f})
                Panel(r,new Vector3(x,1.20f,-1.42f),new Vector3(.045f,2.03f,.035f),s.Edge);
            foreach (float z in new[]{-1.24f,-.63f,0,.63f,1.24f})
                Panel(r,new Vector3(0,.187f,z),new Vector3(2.8f,.009f,.025f),s.Edge);
            Panel(r,new Vector3(0,2.69f,0),new Vector3(.38f,.66f,.30f),s.Edge);
            ShutterGuides(r, s);
        }

        private static void ShutterGuides(Transform r, InspectionSteel s)
        {
            // Outboard of the clear openings. The rails end above the lintel where the panels rise.
            foreach (float x in new[]{-1.46f,1.46f})
            {
                Panel(r,new Vector3(x,1.42f,1.473f),new Vector3(.105f,2.60f,.068f),s.Plate);
                Panel(r,new Vector3(x,1.44f,1.512f),new Vector3(.045f,2.57f,.024f),s.Edge);
                Panel(r,new Vector3(x,2.64f,1.470f),new Vector3(.104f,.15f,.082f),s.Edge);
                Panel(r,new Vector3(x,.30f,1.472f),new Vector3(.104f,.12f,.075f),s.Edge);
            }

            foreach (float z in new[]{-1.488f,1.488f})
            {
                Panel(r,new Vector3(-1.478f,1.42f,z),new Vector3(.058f,2.54f,.092f),s.Plate);
                Panel(r,new Vector3(-1.510f,1.44f,z),new Vector3(.025f,2.51f,.035f),s.Edge);
                Panel(r,new Vector3(-1.470f,2.62f,z),new Vector3(.067f,.162f,.116f),s.Edge);
                Panel(r,new Vector3(-1.474f,.31f,z),new Vector3(.069f,.12f,.106f),s.Edge);
            }
        }

        private static void InspectionShieldPlate(Transform r, InspectionSteel s)
        {
            // Keep the full opaque panel and the original depth envelope at the docking collar.
            Panel(r,new Vector3(0,-.07f,0),new Vector3(.076f,2.23f,3.04f),s.Plate);
            foreach (float z in new[]{-1.438f,1.438f})
            {
                Panel(r,new Vector3(-.047f,-.065f,z),new Vector3(.025f,2.10f,.094f),s.Edge);
                foreach (float y in new[]{-.96f,.89f})
                {
                    Panel(r,new Vector3(-.052f,y,z),new Vector3(.035f,.175f,.135f),s.Edge);
                    Pin(r,new Vector3(-.061f,y,z),.027f,s.Plate);
                }
            }
            Panel(r,new Vector3(-.048f,.982f,0),new Vector3(.024f,.065f,2.82f),s.Edge);
            Panel(r,new Vector3(-.051f,-.995f,0),new Vector3(.032f,.145f,2.82f),s.Edge);
            Panel(r,new Vector3(-.066f,-.989f,0),new Vector3(.014f,.047f,2.66f),s.Plate);
        }

        private static void DoorPlate(Transform r, InspectionSteel s)
        {
            Panel(r,new Vector3(0,1.035f,0),new Vector3(2.99f,2.10f,.09f),s.Plate);
            foreach (float x in new[]{-1.38f,1.38f})
            {
                Panel(r,new Vector3(x,1.035f,.046f),new Vector3(.092f,2.04f,.048f),s.Edge);
                foreach (float y in new[]{.21f,1.88f})
                    Panel(r,new Vector3(x,y,.047f),new Vector3(.155f,.15f,.046f),s.Edge);
            }
            foreach (float x in new[]{-.76f,.76f})
                Panel(r,new Vector3(x,1.035f,.045f),new Vector3(.075f,1.72f,.035f),s.Edge);
            Panel(r,new Vector3(0,1.965f,.043f),new Vector3(2.72f,.086f,.044f),s.Edge);
            Panel(r,new Vector3(0,.125f,.046f),new Vector3(2.72f,.178f,.048f),s.Edge);
            Panel(r,new Vector3(0,.125f,.065f),new Vector3(2.55f,.051f,.010f),s.Plate);
        }

        // One renderer per moving assembly, shared materials by submesh. Small welds and rivets do not
        // become separate renderers or colliders. The saved mesh is also available to other scene copies.
        private static Transform Weldment(Transform mount, string name, Action<Transform> model)
        {
            var part = mount.Find(name);
            if (!part) part = Group(mount,name);
            if (!part.TryGetComponent<MeshFilter>(out var holder)) holder = part.gameObject.AddComponent<MeshFilter>();
            if (!part.TryGetComponent<MeshRenderer>(out var skin)) skin = part.gameObject.AddComponent<MeshRenderer>();
            var scratch = new GameObject(name + " authoring");
            try
            {
                model(scratch.transform);
                var groups = scratch.GetComponentsInChildren<MeshFilter>().GroupBy(f => f.GetComponent<Renderer>().sharedMaterial).ToArray();
                var surfaces = groups.Select(group =>
                {
                    var sheet = new Mesh();
                    sheet.CombineMeshes(group.Select(f => new CombineInstance {mesh = f.sharedMesh,
                        transform = f.transform.localToWorldMatrix}).ToArray(),true,true);
                    return sheet;
                }).ToArray();
                var mesh = new Mesh {name = name};
                mesh.CombineMeshes(surfaces.Select(s => new CombineInstance {mesh = s}).ToArray(),false,false);
                foreach (var surface in surfaces) Object.DestroyImmediate(surface);
                string path = $"{PrefabFolder}/{name}.asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (existing)
                {
                    EditorUtility.CopySerialized(mesh,existing);
                    Object.DestroyImmediate(mesh);
                }
                else { AssetDatabase.CreateAsset(mesh,path); existing = mesh; }
                holder.sharedMesh = existing;
                skin.sharedMaterials = groups.Select(group => group.Key).ToArray();
            }
            finally { Object.DestroyImmediate(scratch); }
            return part;
        }
    }
}
