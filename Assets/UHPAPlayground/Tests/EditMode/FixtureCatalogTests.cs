using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEditor;
namespace UHPA.Playground.Tests
{
    public sealed class FixtureCatalogTests
    {
        private const string Folder = "Assets/UHPAPlayground/Tests/Generated";
        private static Type Require(string name)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("UHPA.Playground.Editor." + name)).FirstOrDefault(t => t != null);
            Assert.That(type, Is.Not.Null, name + " must be implemented.");
            return type;
        }
        private static object Call(Type t, string method, params object[] args) => t.GetMethod(method).Invoke(null, args);
        [Test]
        public void FixtureRequiresSkinnedRig()
        {
            var type = Require("RigFixtureCatalog");
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/UHPAPlayground/Tests", "Generated");
            var go = new GameObject("No skin");
            var path = Folder + "/NoSkin.prefab";
            try
            {
                PrefabUtility.SaveAsPrefabAsset(go, path);
                var ex = Assert.Throws<TargetInvocationException>(() => Call(type, "Capture", path));
                Assert.That(ex.InnerException, Is.TypeOf<System.IO.InvalidDataException>());
            }
            finally { UnityEngine.Object.DestroyImmediate(go); AssetDatabase.DeleteAsset(path); }
        }
        [Test]
        public void RenamedCopyDoesNotCountAsIndependentSkeleton()
        {
            var type = Require("RigFixtureCatalog");
            var path = "Assets/Game/Art/Models/GloomSprout/GloomSprout.prefab";
            var first = Call(type, "Capture", path);
            var second = Call(type, "Capture", path);
            Assert.That(first.GetType().GetProperty("SkeletonSignature").GetValue(first), Is.EqualTo(second.GetType().GetProperty("SkeletonSignature").GetValue(second)));
            var catalog = ScriptableObject.CreateInstance(type);
            try
            {
                var add = type.GetMethod("AddUnique");
                Assert.That((bool)add.Invoke(catalog, new[] { first }), Is.True);
                Assert.That((bool)add.Invoke(catalog, new[] { second }), Is.False, "Same source under another label cannot prove independence.");
            }
            finally { UnityEngine.Object.DestroyImmediate(catalog); }
        }
        [Test]
        public void SnapshotDetectsSourceAndImporterChanges()
        {
            var type = Require("SourceAssetSnapshot");
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/UHPAPlayground/Tests", "Generated");
            var path = Folder + "/Snapshot.asset";
            var mesh = new Mesh { name = "Before" };
            try
            {
                AssetDatabase.CreateAsset(mesh, path);
                AssetDatabase.SaveAssetIfDirty(mesh);
                var before = Call(type, "Capture", path);
                mesh.name = "After";
                EditorUtility.SetDirty(mesh);
                AssetDatabase.SaveAssetIfDirty(mesh);
                var after = Call(type, "Capture", path);
                var changed = (Array)type.GetMethod("Compare").Invoke(before, new[] { after });
                Assert.That(changed.Length, Is.GreaterThan(0));
            }
            finally { AssetDatabase.DeleteAsset(path); }
        }
    }
}
