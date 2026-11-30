using System;
using System.Linq;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Items;
using TMPro;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class LowerBunkerStraightDock
    {
        public static void InstallGlowStones(Scene scene)
        {
            if (scene.path != FranksConveyorBuilder.ScenePath || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Install inspection glowstones in the authored FranksConveyor scene.");
            var bunker = scene.GetRootGameObjects().Single(o => o.name == LowerBunkerPass.RootName).transform;
            var booth = Require(bunker, RootName + "/Inspection booth");
            var sorting = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<ConveyorSorting>(true)).Single();
            var data = new SerializedObject(sorting);
            var platform = (Transform)data.FindProperty("platform").objectReferenceValue;
            var cage = Require(platform, "Straight Dock Carriage");
            var previousLamp = cage.Find("Inspection cage lamp");
            if (previousLamp) Undo.DestroyObjectImmediate(previousLamp.gameObject);
            FitStoneStops(cage);
            // Extend the blind wall and the guillotine away from the booth. The moving shutter still meets the fixed collar.
            foreach (var shell in new[] { Require(cage, "Riveted freight cage"), Require(cage, "Cargo Shutter/Freight guillotine") })
            {
                const float depthScale = 1.33f;
                shell.localScale = new Vector3(depthScale, 1, 1);
                shell.localPosition = new Vector3(1.44f * (depthScale - 1), 0, 0);
            }

            UpgradeCagedLantern();
            var lampAsset = Load<GameObject>(PrefabFolder + "/Caged lantern.prefab");
            var oldLamp = booth.Find("Caged lantern");
            if (oldLamp) Undo.DestroyObjectImmediate(oldLamp.gameObject);
            CounterLamp(booth, lampAsset, "Latch downlight", 38.95f);
            CounterLamp(booth, lampAsset, "Selector downlight", 41.04f);

            var rack = booth.Find("Inspection glowstone shelf");
            var mat = new Materials(true);
            if (!rack)
            {
                rack = Group(booth, "Inspection glowstone shelf", new Vector3(26.04f, .93f, 38.12f));
                Block(rack, "Steel shelf", Vector3.zero, new Vector3(1.40f,.075f,.47f), mat.Iron);
                Block(rack, "Front rim", new Vector3(0,.055f,.222f), new Vector3(1.40f,.05f,.025f), mat.Iron);
                foreach (float x in new[]{-.68f,.68f})
                {
                    Block(rack, "Side rim", new Vector3(x,.055f,0), new Vector3(.035f,.05f,.46f), mat.Iron);
                    Block(rack, "Wall bracket", new Vector3(x,-.16f,-.15f), new Vector3(.07f,.28f,.15f), mat.Iron);
                }
                Block(rack,"Legend plate",new Vector3(0,.32f,-.23f),new Vector3(1.58f,.24f,.055f),mat.Iron,false);
                Label(rack, "Stone legend", "СВЕТОКАМНИ · БРОСЬ В КЛЕТКУ", new Vector3(0,.32f,-.196f),180,.53f,mat);
            }
            var legend = Require(rack,"Stone legend").GetComponent<TMP_Text>();
            var stock = rack.GetComponent<InspectionStoneRack>();
            if (!stock) stock = rack.gameObject.AddComponent<InspectionStoneRack>();
            stock.Configure(sorting, legend);

            var prefab = GlowStonePrefab();
            for (int i = 0; i < 4; i++)
            {
                string slotName = "Stone socket " + (i + 1);
                var slot = rack.Find(slotName);
                if (!slot) slot = Group(rack,slotName,new Vector3((i - 1.5f) * .30f,.135f,.045f),i * 59);
                var stone = slot.GetComponentInChildren<InspectionGlowStone>(true);
                if (!stone) stone = PlacePrefab(prefab,slot,Vector3.zero).GetComponent<InspectionGlowStone>();
                stone.Configure(slot,sorting);
                PrefabUtility.RecordPrefabInstancePropertyModifications(stone);
            }
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static void FitStoneStops(Transform cage)
        {
            var shell = Require(cage, "Riveted freight cage");
            if (!shell.TryGetComponent<BoxCollider>(out _))
            {
                IronCollider(shell, new Vector3(0,.12f,0),new Vector3(2.98f,.14f,2.99f));
                IronCollider(shell, new Vector3(0,2.30f,0),new Vector3(2.98f,.13f,2.98f));
                IronCollider(shell, new Vector3(0,1.21f,-1.47f),new Vector3(2.97f,2.06f,.075f));
                IronCollider(shell, new Vector3(1.46f,1.21f,0),new Vector3(.075f,2.06f,2.97f));
                foreach (float z in new[]{-1.38f,-.86f,-.35f,.35f,.86f,1.38f})
                    IronCollider(shell,new Vector3(-1.44f,1.22f,z),new Vector3(.040f,1.92f,.040f));
                foreach (float y in new[]{.235f,2.20f})
                    IronCollider(shell,new Vector3(-1.46f,y,0),new Vector3(.11f,.09f,2.96f));
            }
            var intake = Require(cage, "Inspection Shutter/Rolling inspection shield");
            if (!intake.TryGetComponent<BoxCollider>(out _))
                IronCollider(intake,new Vector3(0,-.07f,0),new Vector3(.076f,2.23f,3.04f));
            var exit = Require(cage, "Cargo Shutter/Freight guillotine");
            if (!exit.TryGetComponent<BoxCollider>(out _))
                IronCollider(exit,new Vector3(0,1.035f,0),new Vector3(2.99f,2.10f,.09f));
        }

        private static void CounterLamp(Transform booth, GameObject prefab, string name, float z)
        {
            var lamp = booth.Find(name);
            if (!lamp)
            {
                lamp = PlacePrefab(prefab,booth,new Vector3(23.91f,1.94f,z));
                lamp.name = name;
                lamp.localScale = Vector3.one * .58f;
            }
            // Keep both controls legible. A short cone ends at the ledge on the operator's side.
            var original = lamp.GetComponent<Light>();
            original.enabled = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(original);
            var beam = lamp.Find("Recessed downlight");
            if (!beam)
            {
                beam = Group(lamp,"Recessed downlight", Vector3.down * .22f);
                beam.localRotation = Quaternion.LookRotation(new Vector3(.18f,-1f,0),Vector3.forward);
            }
            var light = beam.GetComponent<Light>();
            if (!light) light = beam.gameObject.AddComponent<Light>();
            light.type = LightType.Spot;
            light.spotAngle = 52f;
            light.innerSpotAngle = 30f;
            light.intensity = 2.7f;
            light.range = 1.35f;
            light.color = original.color;
        }

        private static void UpgradeCagedLantern()
        {
            string path = PrefabFolder + "/Caged lantern.prefab";
            var template = Load<GameObject>(path);
            if (template.GetComponentInChildren<DarkFantasy.Rendering.Fire>(true)) return;
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var old = root.transform.Find("Lantern glass and flame");
                if (old) Object.DestroyImmediate(old.gameObject);
                AddLanternFire(root.transform);
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void OffsetDeckFlames(Scene scene)
        {
            var bunker = scene.GetRootGameObjects().Single(root => root.name == LowerBunkerPass.RootName);
            // The descent and bunks carry hand-built iron fittings from earlier environment passes.
            // Their glass blocks are the same visual placeholder that the shared lantern used.
            var oldCores = bunker.GetComponentsInChildren<MeshRenderer>(false)
                .Where(core => core.enabled && core.name is "Mine lantern amber flame" or "Amber core").ToArray();
            foreach (var core in oldCores)
            {
                AddLanternFire(core.transform.parent);
                Undo.DestroyObjectImmediate(core.gameObject);
            }
            var profile = Load<DarkFantasy.Rendering.AnimatedBillboardProfile>(PrefabFolder + "/Caged lantern fire profile.asset");
            foreach (var root in scene.GetRootGameObjects())
            foreach (var fire in root.GetComponentsInChildren<DarkFantasy.Rendering.Fire>(true))
            {
                if (fire.Profile != profile) continue;
                var data = new SerializedObject(fire);
                var p = fire.transform.position;
                float seconds = Mathf.Repeat(p.x * .173f + p.y * .131f + p.z * .353f, 1.6f);
                var offset = data.FindProperty("timeOffset");
                if (Mathf.Abs(offset.floatValue - seconds) >= .001f)
                {
                    offset.floatValue = seconds;
                    data.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.RecordPrefabInstancePropertyModifications(fire);
                }
                fire.SuspendGeneratedVisual();
            }
        }

        private static void AddLanternFire(Transform fitting)
        {
            // This is the project's photographic RingLantern flame. Its visual has no Light binding:
            // the desk spot, disabled factory point and every existing range/intensity override remain independent.
            var materials = new Materials(true);
            Block(fitting, "Oil cup", new Vector3(0,-.137f,0), new Vector3(.124f,.038f,.12f), materials.Iron, false);
            Block(fitting, "Wick", new Vector3(0,-.108f,0), new Vector3(.020f,.029f,.020f), materials.Wood, false);
            var flame = Group(fitting, "Photographic wick flame", new Vector3(0,-.097f,0));
            var fire = flame.gameObject.AddComponent<DarkFantasy.Rendering.Fire>();
            var data = new SerializedObject(fire);
            Assign(data, "profile", Load<DarkFantasy.Rendering.AnimatedBillboardProfile>(PrefabFolder + "/Caged lantern fire profile.asset"));
            data.ApplyModifiedPropertiesWithoutUndo();
            fire.SuspendGeneratedVisual();
        }

        private static GameObject GlowStonePrefab()
        {
            string path = PrefabFolder + "/Inspection glowstone.prefab";
            var mineral = GlowStoneMaterial(); // Also migrate the material already referenced by the shipping prefab and its scene instances.
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing) return existing;
            var source = Load<GameObject>("Assets/Game/Prefabs/Item_Stone.prefab");
            var stone = (GameObject)PrefabUtility.InstantiatePrefab(source);
            try
            {
                stone.name = "Inspection glowstone";
                stone.AddComponent<NetworkObject>().AutoObjectParentSync = false;
                stone.AddComponent<NetworkArtifactCarry>();
                stone.AddComponent<InspectionGlowStone>();
                var light = stone.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 3.5f;
                light.intensity = 2.8f;
                light.color = new Color(1f,.86f,.66f);
                light.shadows = LightShadows.Hard;
                light.enabled = false;
                var filter = stone.GetComponent<MeshFilter>();
                filter.sharedMesh = GlowStoneSurface(filter.sharedMesh);
                var renderer = stone.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = mineral;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                return PrefabUtility.SaveAsPrefabAsset(stone,path);
            }
            finally { Object.DestroyImmediate(stone); }
        }

        private static Material GlowStoneMaterial()
        {
            string path = PrefabFolder + "/Glowstone mineral.mat";
            var ground = Load<Texture2D>(PrefabFolder + "/Glowstone matrix 64.png");
            var veins = Load<Texture2D>(PrefabFolder + "/Glowstone mineral veins 64.png");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool create = !mat;
            if (create) mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) {name = "Glowstone mineral"};
            mat.SetTexture("_BaseMap", ground);
            mat.SetTexture("_MainTex", ground);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", .24f);
            mat.SetTexture("_EmissionMap", veins);
            mat.SetColor("_EmissionColor", new Color(2.75f, 1.84f, .84f));
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            mat.EnableKeyword("_EMISSION");
            if (create) AssetDatabase.CreateAsset(mat,path);
            else { EditorUtility.SetDirty(mat); AssetDatabase.SaveAssetIfDirty(mat); }
            return mat;
        }

        private static Mesh GlowStoneSurface(Mesh source)
        {
            string path = PrefabFolder + "/Faceted glowstone.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) return existing;
            // The stock throw stone is flat-shaded and has no UVs. Project the pack texture onto its existing facets.
            var mesh = Object.Instantiate(source);
            mesh.name = "Faceted glowstone";
            var p = mesh.vertices;
            var n = mesh.normals;
            var uv = new Vector2[p.Length];
            float scale = 1f / Mathf.Max(mesh.bounds.size.x,mesh.bounds.size.y,mesh.bounds.size.z);
            for (int i = 0; i < p.Length; i++)
            {
                Vector3 v = (p[i] - mesh.bounds.center) * scale;
                Vector3 a = new Vector3(Mathf.Abs(n[i].x),Mathf.Abs(n[i].y),Mathf.Abs(n[i].z));
                var plane = a.y >= a.x && a.y >= a.z ? new Vector2(v.x,v.z) :
                    a.x >= a.z ? new Vector2(v.z,v.y) : new Vector2(v.x,v.y);
                uv[i] = Vector2.one * .5f + plane;
            }
            mesh.uv = uv;
            AssetDatabase.CreateAsset(mesh,path);
            return mesh;
        }
    }
}
