using DarkFantasy.Rendering;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class SharedRenderSettingsTests
    {
        [Test]
        public void PlayerCameraReadsNestedPrefabAndUsesItsUpdatedValues()
        {
            const string playerPath = "Assets/Game/Prefabs/Player.prefab";
            var root = PrefabUtility.LoadPrefabContents(playerPath);
            try
            {
                var canvas = root.GetComponentInChildren<ReadablePixelCanvas>(true);
                var shared = root.GetComponentInChildren<ReadableRenderSettings>(true);
                Assert.That(canvas.UsesSharedSettings, Is.True);
                Assert.That(AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromOriginalSource(shared)),
                    Is.EqualTo("Assets/Game/Prefabs/PlayerRenderSettings.prefab"));
                Assert.That(canvas.Dither, Is.EqualTo(new Vector4(1, 28, 0, 0)));
                var settings = new SerializedObject(shared);
                settings.FindProperty("lines").intValue = 240;
                settings.FindProperty("ditherSteps").intValue = 32;
                settings.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(canvas.RenderLines, Is.EqualTo(240));
                Assert.That(canvas.Dither.y, Is.EqualTo(32));
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
