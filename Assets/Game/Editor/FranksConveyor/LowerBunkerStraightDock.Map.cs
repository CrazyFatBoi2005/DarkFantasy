using System;
using System.IO;
using System.Linq;
using DarkFantasy.Map;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class LowerBunkerStraightDock
    {
        private const string MapPath = "Assets/Game/Art/Watcher/Map/FranksConveyorMap.asset";
        private const string LocalPlanPath = "Assets/Game/Art/Watcher/Map/FranksConveyorStraightDock64.png";

        [MenuItem("Dark Fantasy/Franks Conveyor/Bake Straight Dock Map")]
        public static void BakeMap()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != FranksConveyorBuilder.ScenePath || scene.isDirty ||
                !scene.GetRootGameObjects().Any(root => root.name == LowerBunkerPass.RootName && root.transform.Find(RootName)))
                throw new InvalidOperationException("Save the installed straight dock before baking the map.");

            var definition = Load<MapDefinition>(MapPath);
            MapLandmarkAuthoring.BakeConveyor();
            var localBounds = Rect.MinMaxRect(-16.4f, 20.5f, 29f, 51.56f);
            var map = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            try
            {
                var pixels = new Color32[64 * 64];
                for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    var point = new Vector2(Mathf.Lerp(localBounds.xMin, localBounds.xMax, (x + .5f) / 64),
                        Mathf.Lerp(localBounds.yMin, localBounds.yMax, (y + .5f) / 64));
                    byte grain = (byte)((x * 13 + y * 19 + (x ^ y) * 3) & 7);
                    pixels[x + y * 64] = PaintDockMap(point, grain);
                }
                map.SetPixels32(pixels);
                map.Apply(false);
                byte[] png = map.EncodeToPNG();
                if (!File.Exists(LocalPlanPath) || !File.ReadAllBytes(LocalPlanPath).SequenceEqual(png))
                {
                    File.WriteAllBytes(LocalPlanPath, png);
                    AssetDatabase.ImportAsset(LocalPlanPath, ImportAssetOptions.ForceSynchronousImport);
                }
            }
            finally { Object.DestroyImmediate(map); }

            var importer = (TextureImporter)AssetImporter.GetAtPath(LocalPlanPath);
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 64;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();

            var data = new SerializedObject(definition);
            int lowerIndex = Array.FindIndex(definition.Floors, floor => floor.Id == "lower");
            var lower = data.FindProperty("floors").GetArrayElementAtIndex(lowerIndex);
            lower.FindPropertyRelative("localPlan").objectReferenceValue = Load<Texture2D>(LocalPlanPath);
            localBounds.position += new Vector2(LowerOrigin.x, LowerOrigin.z);
            lower.FindPropertyRelative("localPlanBounds").rectValue = localBounds;
            data.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(definition);
        }

        private static Color32 PaintDockMap(Vector2 p, byte grain)
        {
            Color32 edge = new(67, 64, 60, 255);
            Color32 stone = new((byte)(134 + grain), (byte)(124 + grain), (byte)(110 + grain), 255);
            Color32 pen = new((byte)(105 + grain), (byte)(95 + grain), (byte)(85 + grain), 255);
            Color32 water = new((byte)(30 + grain), (byte)(37 + grain), (byte)(42 + grain), 205);
            bool apron = p.y >= DeckJointZ && p.x > -15.45f;
            bool pier = p.y >= DeckMinZ && p.x >= DockX(4) - 2.7f && p.x <= DeckMaxX;
            bool bridge = p.x > WestTransfer-1.1f && p.x < IntakeX+1.1f &&
                Mathf.Abs(Mathf.Abs(p.y-RailZ)-.92f)<.27f;
            bool transfer = p.y <= RailZ && p.y >= PenBackZ &&
                (Mathf.Abs(Mathf.Abs(p.x-WestTransfer)-.92f)<.27f || Mathf.Abs(Mathf.Abs(p.x-IntakeX)-.92f)<.27f);
            if (bridge || transfer) return edge;
            if (!apron && !pier) return water;
            if (p.y < PenBackZ+.25f || Mathf.Abs(p.x-DeckMaxX)<.18f && p.y<DeckJointZ) return edge;
            if (p.y < GateZ+.24f && p.x < FirstDockX+DockSpacing/2 && p.x > DockX(4)-DockSpacing/2)
            {
                if (Mathf.Abs(p.y-GateZ)<.25f)
                {
                    float opening = Mathf.Abs(Mathf.Repeat(p.x-FirstDockX+DockSpacing/2,DockSpacing)-DockSpacing/2);
                    return opening<GateWidth/2 ? stone : edge;
                }
                float dividingWall=Mathf.Abs(Mathf.Repeat(p.x-FirstDockX,DockSpacing)-DockSpacing/2);
                return dividingWall<.18f ? edge : pen;
            }
            if (p.x < 23.27f && p.y>GateZ+.43f && p.y<ApronEdge) return water;
            if (new Rect(23.37f, 37.72f, .27f, 4.4f).Contains(p) ||
                new Rect(23.31f, 42.0f, 2.24f, .25f).Contains(p) || new Rect(23.4f, 37.61f, 5.01f, .25f).Contains(p)) return edge;
            if (new Rect(CatalogueX - .73f, DispatchZ - .385f, 1.46f, .77f).Contains(p) ||
                new Rect(RegistryX - .73f, DispatchZ - .385f, 1.46f, .77f).Contains(p)) return edge;
            return stone;
        }
    }
}
