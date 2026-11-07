using UHPA.Anatomy;
using UHPA.Editor.Calibration;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Watcher as the main UHPA body: crawl contact calibration on the game anatomy profile and a
    /// showcase prefab for the UHPA gait showcase (lab stations use plain prefabs, so the floating
    /// skull is parented to the head bone there instead of the game's spring component).
    /// </summary>
    public static class WatcherUHPASetup
    {
        public const string ModelPath = "Assets/Game/Art/Watcher/WatcherPlayer.fbx";
        public const string AnatomyPath = "Assets/Game/Art/Watcher/WatcherAnatomy.asset";
        public const string MaterialPath = "Assets/Game/Art/Watcher/Watcher_Matte.mat";
        public const string ShowcasePrefabPath = "Assets/Game/Art/Watcher/WatcherShowcase.prefab";

        [MenuItem("Dark Fantasy/Watcher/Calibrate UHPA Crawl Contacts")]
        public static void CalibrateCrawlContacts()
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var anatomy = AssetDatabase.LoadAssetAtPath<RigDefinition>(AnatomyPath);
            var instance = Object.Instantiate(source);
            instance.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var report = CrawlContactCalibrator.Calibrate(instance, anatomy);
                foreach (var warning in report.Warnings) Debug.LogWarning("[Watcher] " + warning);
                if (!report.Success)
                    throw new System.InvalidOperationException("Watcher crawl contacts could not be calibrated.");
                anatomy.SetCrawlContactDepths(report.Depths, report.AnkleHeights);
                EditorUtility.SetDirty(anatomy);
                AssetDatabase.SaveAssetIfDirty(anatomy);
                Debug.Log("[Watcher] Crawl contacts: palms/knees " + report.Depths + ", kneeling ankles " + report.AnkleHeights);
            }
            finally { Object.DestroyImmediate(instance); }
        }

        [MenuItem("Dark Fantasy/Watcher/Build UHPA Showcase Prefab")]
        public static GameObject BuildShowcasePrefab()
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var anatomy = AssetDatabase.LoadAssetAtPath<RigDefinition>(AnatomyPath);
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            // Lab fixture layout: an actor root with the model as child "Visual" (bound by the
            // showcase). A plain copy, because children of a model-prefab instance cannot be re-parented.
            var root = new GameObject("Watcher");
            var instance = Object.Instantiate(source, root.transform);
            try
            {
                instance.name = "Visual";
                if (material != null)
                    foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true)) renderer.sharedMaterial = material;
                if (RigBinder.TryBind(instance.transform, anatomy, out var binding, out _))
                {
                    var skull = instance.transform.Find("Watcher_Floating_Skull");
                    if (skull != null) skull.SetParent(binding[BoneRole.Head], true);
                }
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, ShowcasePrefabPath);
                Debug.Log("[Watcher] UHPA showcase prefab: " + ShowcasePrefabPath);
                return prefab;
            }
            finally { Object.DestroyImmediate(root); }
        }

        /// <summary>Batch entry: calibrate, then build the showcase prefab.</summary>
        public static void PrepareForShowcase()
        {
            CalibrateCrawlContacts();
            BuildShowcasePrefab();
        }
    }
}
