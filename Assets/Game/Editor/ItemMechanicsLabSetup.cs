using System;
using System.IO;
using DarkFantasy.Equipment;
using DarkFantasy.Wardrobe;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static class ItemMechanicsLabSetup
    {
        public const string Folder = "Assets/Game/Data/ItemMechanicsLab";
        public const string ScenePath = "Assets/Game/Scenes/Tests/ItemMechanicsLab.unity";

        [MenuItem("Dark Fantasy/Build Item Mechanics Lab")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before building the lab.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            { Debug.Log("[DarkFantasy] ItemMechanicsLab already exists; kept authored scene and data."); return; }
            Directory.CreateDirectory(Folder);
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            AssetDatabase.Refresh();
            ClassDefinition[] classes = {
                Class("Strongman", "Силач", new[]{3,1,2,0,0,0}),
                Class("Mage", "Маг", new[]{0,0,1,3,1,1}),
                Class("Rogue", "Ловкач", new[]{0,3,0,1,0,2}),
                Class("Kostoprav", "Костоправ", new[]{1,0,3,0,2,0}) };
            EquipmentEffect reading = Effect("ReadingBonus", "Чтение +2", CheckEffectKind.Bonus, 2);
            EquipmentEffect advantage = Effect("ReadingAdvantage", "Преимущество при чтении", CheckEffectKind.Advantage, 0);
            EquipmentEffect disadvantage = Effect("ReadingDisadvantage", "Помеха при чтении", CheckEffectKind.Disadvantage, 0);
            WardrobeItem[] items = {
                Item("ScholarHat", "Колпак учёного: интеллект +1, чтение +2", "head", EquipmentType.Headwear, new[]{0,0,0,1,0,0}, reading),
                Item("FoolsHat", "Шутовской колпак: харизма +2", "head", EquipmentType.Headwear, new[]{0,0,0,0,0,2}),
                Item("StrongGlove", "Левая перчатка: сила +1", "left-hand", EquipmentType.Gloves, new[]{1,0,0,0,0,0}),
                Item("ScribeGlove", "Правая перчатка: преимущество чтения", "right-hand", EquipmentType.Gloves, new int[6], advantage),
                Item("HeavyBoot", "Левый ботинок: телосложение +1, ловкость −1", "left-foot", EquipmentType.Footwear, new[]{0,-1,1,0,0,0}),
                Item("QuietBoot", "Правый ботинок: ловкость +1", "right-foot", EquipmentType.Footwear, new[]{0,1,0,0,0,0}),
                Item("CursedBelt", "Проклятый пояс: интеллект +2, помеха чтения", "waist", EquipmentType.Belt, new[]{0,0,0,2,0,0}, disadvantage),
                Item("SturdyCoat", "Куртка: телосложение +1", "torso", EquipmentType.Garment, new[]{0,0,1,0,0,0}) };
            Scene previous = SceneManager.GetActiveScene();
            Scene lab = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(lab);
                var players = new PlayerCharacteristics[2];
                players[0] = Player("Player 1", new Vector3(-.65f,0,0), classes[0]);
                players[1] = Player("Player 2", new Vector3(.85f,0,0), classes[1]);
                var controller = new GameObject("Item Mechanics Lab").AddComponent<ItemMechanicsLab>();
                var serialized = new SerializedObject(controller);
                References(serialized.FindProperty("players"), players);
                References(serialized.FindProperty("classes"), classes);
                References(serialized.FindProperty("items"), items);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                Part("Floor", null, PrimitiveType.Cube, new Vector3(0,-.1f,0), new Vector3(8,.15f,5));
                var light = new GameObject("Lab Light").AddComponent<Light>();
                light.type = LightType.Directional; light.intensity = 1.5f;
                light.transform.rotation = Quaternion.Euler(35,-25,0);
                var backdrop = new GameObject("UI Backdrop Camera").AddComponent<Camera>();
                backdrop.depth = -100; backdrop.cullingMask = 0;
                backdrop.clearFlags = CameraClearFlags.SolidColor;
                backdrop.backgroundColor = new Color(.045f,.05f,.06f);
                var camera = new GameObject("Lab Camera").AddComponent<Camera>();
                camera.tag = "MainCamera";
                camera.transform.position = new Vector3(0,1.3f,-5);
                camera.transform.LookAt(new Vector3(0,1,0));
                camera.orthographic = true; camera.orthographicSize = 1.8f;
                camera.rect = new Rect(.43f,0,.57f,1);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.07f,.09f,.1f);
                camera.gameObject.AddComponent<AudioListener>();
                if (!EditorSceneManager.SaveScene(lab, ScenePath)) throw new IOException("Failed to save lab scene.");
                AssetDatabase.SaveAssets();
                Debug.Log("[DarkFantasy] ItemMechanicsLab built: 2 players, 4 classes, 8 items, 3 effects, 7 fixed slots per player.");
            }
            finally
            {
                EditorSceneManager.CloseScene(lab, true);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
        }

        private static PlayerCharacteristics Player(string name, Vector3 position, ClassDefinition definition)
        {
            var root = new GameObject(name); root.transform.position = position;
            Part("Body", root.transform, PrimitiveType.Capsule, new Vector3(0,.8f,0), new Vector3(.45f,.65f,.32f));
            Part("Head", root.transform, PrimitiveType.Sphere, new Vector3(0,1.5f,0), Vector3.one * .4f);
            string[] slots = { "head", "torso", "left-hand", "right-hand", "left-foot", "right-foot", "waist" };
            Vector3[] points = { new Vector3(0,1.75f,0), new Vector3(0,.9f,0), new Vector3(-.4f,.7f,0),
                new Vector3(.4f,.7f,0), new Vector3(-.15f,.12f,0), new Vector3(.15f,.12f,0), new Vector3(0,.6f,0) };
            for (int i = 0; i < slots.Length; i++)
            { var socket = new GameObject(slots[i]); socket.transform.SetParent(root.transform, false); socket.transform.localPosition = points[i]; socket.AddComponent<WardrobeSocket>().SlotId = slots[i]; }
            var wardrobe = root.AddComponent<CharacterWardrobe>(); wardrobe.ModelRoot = root.transform;
            var stats = root.AddComponent<PlayerCharacteristics>(); stats.BindWardrobe(wardrobe); stats.SetClass(definition);
            return stats;
        }

        private static ClassDefinition Class(string id, string label, int[] stats)
        {
            string path = $"{Folder}/{id}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<ClassDefinition>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<ClassDefinition>();
            var so = new SerializedObject(asset); so.FindProperty("displayName").stringValue = label;
            Values(so.FindProperty("modifiers"), stats); so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(asset, path); return asset;
        }

        private static EquipmentEffect Effect(string id, string label, CheckEffectKind kind, int amount)
        {
            string path = $"{Folder}/{id}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<EquipmentEffect>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<EquipmentEffect>();
            var so = new SerializedObject(asset); so.FindProperty("description").stringValue = label;
            so.FindProperty("kind").enumValueIndex = (int)kind; so.FindProperty("amount").intValue = amount;
            so.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.CreateAsset(asset, path); return asset;
        }

        private static WardrobeItem Item(string id, string label, string slot, EquipmentType type, int[] stats, params EquipmentEffect[] effects)
        {
            string path = $"{Folder}/{id}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<WardrobeItem>(path);
            if (asset != null) return asset;
            string prefabPath = $"{Folder}/{id}.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                // Use a preview scene so generating assets never dirties the user's current scene.
                Scene preview = EditorSceneManager.NewPreviewScene();
                var part = GameObject.CreatePrimitive(type == EquipmentType.Headwear ? PrimitiveType.Cylinder : PrimitiveType.Cube);
                SceneManager.MoveGameObjectToScene(part, preview);
                part.name = id;
                try { prefab = PrefabUtility.SaveAsPrefabAsset(part, prefabPath); }
                finally { EditorSceneManager.ClosePreviewScene(preview); }
            }
            asset = ScriptableObject.CreateInstance<WardrobeItem>();
            asset.SlotId = slot; asset.Prefab = prefab;
            asset.LocalScale = type == EquipmentType.Headwear ? new Vector3(.45f,.09f,.45f) :
                type == EquipmentType.Garment ? new Vector3(.5f,.5f,.36f) :
                type == EquipmentType.Belt ? new Vector3(.5f,.09f,.36f) : new Vector3(.18f,.18f,.25f);
            var so = new SerializedObject(asset); so.FindProperty("displayName").stringValue = label;
            so.FindProperty("itemType").enumValueIndex = (int)type;
            Values(so.FindProperty("modifiers"), stats); References(so.FindProperty("effects"), effects);
            so.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.CreateAsset(asset, path); return asset;
        }

        private static void Values(SerializedProperty property, int[] values)
        {
            string[] fields = { "strength", "dexterity", "constitution", "intelligence", "wisdom", "charisma" };
            for (int i = 0; i < fields.Length; i++) property.FindPropertyRelative(fields[i]).intValue = values[i];
        }
        private static void References<T>(SerializedProperty property, T[] values) where T : UnityEngine.Object
        { property.arraySize = values.Length; for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i]; }
        private static void Part(string name, Transform parent, PrimitiveType type, Vector3 position, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type); go.name = name;
            go.transform.SetParent(parent, false); go.transform.localPosition = position; go.transform.localScale = scale;
        }
    }
}
