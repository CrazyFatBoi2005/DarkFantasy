using System;
using NUnit.Framework;
using UHPA.Editor.Analysis;
using UnityEditor;
using UnityEngine;

namespace UHPA.Tests
{
    public sealed class RigFingerprintPortabilityTests
    {
        [Test]
        public void UnsavedHierarchyFingerprintIsIndependentOfSiblingTraversalOrderAndCulture()
        {
            var root = new GameObject("Fingerprint test");
            var first = new GameObject("First").transform;
            var second = new GameObject("Second").transform;
            var previousCulture = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                first.SetParent(root.transform, false);
                second.SetParent(root.transform, false);
                first.localPosition = new Vector3(.123f, 1.25f, -.625f);
                string original = RigFingerprint.Compute(root);
                second.SetAsFirstSibling();
                System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");
                Assert.That(RigFingerprint.Compute(root), Is.EqualTo(original));
                first.localPosition += Vector3.up;
                Assert.That(RigFingerprint.Compute(root), Is.Not.EqualTo(original));
            }
            finally
            {
                System.Globalization.CultureInfo.CurrentCulture = previousCulture;
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PersistentFingerprintTracksSourceAndMetaButIsStableAcrossReimport()
        {
            string path = "Assets/UHPAFingerprint-" + Guid.NewGuid().ToString("N") + ".prefab";
            var root = new GameObject("Owned fingerprint fixture");
            try
            {
                var saved = PrefabUtility.SaveAsPrefabAsset(root, path);
                string original = RigFingerprint.Compute(saved);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                Assert.That(RigFingerprint.Compute(AssetDatabase.LoadAssetAtPath<GameObject>(path)), Is.EqualTo(original));
                var importer = AssetImporter.GetAtPath(path);
                importer.userData = "Changed source import settings";
                AssetDatabase.WriteImportSettingsIfDirty(path);
                string configured = RigFingerprint.Compute(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                Assert.That(configured, Is.Not.EqualTo(original));
                root.transform.localPosition = Vector3.up;
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Assert.That(RigFingerprint.Compute(AssetDatabase.LoadAssetAtPath<GameObject>(path)), Is.Not.EqualTo(configured));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                AssetDatabase.DeleteAsset(path);
            }
        }
    }
}
