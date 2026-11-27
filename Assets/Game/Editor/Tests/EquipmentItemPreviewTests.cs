using System.Collections;
using System.Linq;
using DarkFantasy.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Rendering;

namespace DarkFantasy.EditorTests
{
    public sealed class EquipmentItemPreviewTests
    {
        [Test] public void EveryShopOfferResolvesAnActualModelFromTheEquipmentCatalog()
        {
            var catalog=AssetDatabase.LoadAssetAtPath<DarkFantasy.Equipment.EquipmentCatalog>(DarkFantasy.EditorTools.NetworkEquipmentSetup.CatalogPath);
            Assert.That(catalog,Is.Not.Null);
            for(ushort id=1;id<=7;id++)
            {
                var definition=catalog.Item(id);Assert.That(definition,Is.Not.Null,"Offer "+id);
                var model=EquipmentItemPreviewCache.ModelFor(definition,null);
                Assert.That(model,Is.Not.Null,definition.DisplayName);
                Assert.That(model.GetComponentsInChildren<Renderer>(true).Length,Is.GreaterThan(0),definition.DisplayName);
            }
        }

        [Test] public void AllSevenApprovedMeshesRenderVisibleTransparentThumbnails()
        {
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)Assert.Ignore("Requires GPU readback.");
            var catalog=AssetDatabase.LoadAssetAtPath<DarkFantasy.Equipment.EquipmentCatalog>(DarkFantasy.EditorTools.NetworkEquipmentSetup.CatalogPath);
            using(var cache=new EquipmentItemPreviewCache())
                for(ushort id=1;id<=7;id++)
                {
                    var definition=catalog.Item(id);var sprite=cache.Get(EquipmentItemPreviewCache.ModelFor(definition,null));
                    Assert.That(sprite,Is.Not.Null,definition.DisplayName);
                    int opaque=sprite.texture.GetPixels32().Count(p=>p.a>16);
                    Assert.That(opaque,Is.GreaterThan(30),definition.DisplayName);
                    Assert.That(opaque,Is.LessThan(sprite.texture.width*sprite.texture.height*.95f),"Opaque fallback: "+definition.DisplayName);
                }
        }

        [UnityTest] public IEnumerator ScaledRealTorchThumbnailIsCenteredInItsTransparentFrame()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("Requires GPU render/readback.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Item_Torch.prefab");
            var sourceMesh = prefab.GetComponentInChildren<MeshFilter>();
            var visual = new GameObject("Scaled actual torch mesh", typeof(MeshFilter), typeof(MeshRenderer));
            var cache = new EquipmentItemPreviewCache();
            try
            {
                visual.GetComponent<MeshFilter>().sharedMesh = sourceMesh.sharedMesh;
                visual.GetComponent<MeshRenderer>().sharedMaterials = sourceMesh.GetComponent<MeshRenderer>().sharedMaterials;
                visual.transform.position = new Vector3(800, 30, 800);
                visual.transform.localScale = new Vector3(.04f, .18f, .035f);
                var texture = cache.Get(visual).texture;
                var pixels = texture.GetPixels32();
                int minX = texture.width, minY = texture.height, maxX = -1, maxY = -1;
                for (int y = 0; y < texture.height; y++)
                    for (int x = 0; x < texture.width; x++)
                        if (pixels[y * texture.width + x].a > 16)
                        { minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y); }
                Assert.That(maxX, Is.GreaterThan(minX), "The real mesh must be visible.");
                Assert.That((minX + maxX) * .5f, Is.EqualTo((texture.width - 1) * .5f).Within(2f), "Horizontal visible bounds must be centered.");
                Assert.That((minY + maxY) * .5f, Is.EqualTo((texture.height - 1) * .5f).Within(2f), "Vertical visible bounds must be centered.");
            }
            finally { cache.Dispose(); Object.DestroyImmediate(visual); }
            yield return null;
        }
        [UnityTest] public IEnumerator ActualTorchMeshIsRenderedWithoutSpawningGameplayAndTheCacheReleasesItsTextures()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("Requires GPU render/readback.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Item_Torch.prefab");
            Assert.That(prefab, Is.Not.Null);
            var position = prefab.transform.position; var scale = prefab.transform.localScale; int layer = prefab.layer;
            int items = Object.FindObjectsByType<DarkFantasy.Items.HeldItem>(FindObjectsInactive.Include).Length;
            var cache = new EquipmentItemPreviewCache();
            Sprite sprite = null;
            try
            {
                sprite = cache.Get(prefab); Assert.That(sprite, Is.Not.Null);
                Assert.That(cache.Get(prefab), Is.SameAs(sprite)); Assert.That(cache.Count, Is.EqualTo(1));
                var pixels = sprite.texture.GetPixels32();
                Assert.That(pixels.Count(pixel => pixel.a > 0), Is.GreaterThan(32), "Actual game mesh must contribute pixels.");
                Assert.That(pixels.Count(pixel => pixel.a == 0), Is.GreaterThan(32), "Thumbnail background must remain transparent.");
                Assert.That(prefab.transform.position, Is.EqualTo(position)); Assert.That(prefab.transform.localScale, Is.EqualTo(scale));
                Assert.That(prefab.layer, Is.EqualTo(layer));
                Assert.That(Object.FindObjectsByType<DarkFantasy.Items.HeldItem>(FindObjectsInactive.Include).Length, Is.EqualTo(items));
            }
            finally { cache.Dispose(); }
            yield return null;
            Assert.That(sprite == null, Is.True, "Closing the UI must release owned sprites/textures.");
            Assert.That(cache.Count, Is.Zero);
        }
    }
}