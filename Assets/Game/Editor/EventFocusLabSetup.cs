using System.IO;
using DarkFantasy.EventFocus;
using DarkFantasy.Locomotion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static class EventFocusLabSetup
    {
        public const string ScenePath = "Assets/Game/Scenes/Tests/EventFocusLab.unity";
        [MenuItem("Dark Fantasy/Event Focus/Open Lab")]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build(); EditorSceneManager.OpenScene(ScenePath);
        }
        public static void Build()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null) return;
            // SaveScene(saveAsCopy) gives the laboratory its own GUID without touching the original.
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.OpenScene("Assets/Game/Scenes/Tests/DarkFantasy_Test.unity", OpenSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                PlayerZombieMover mover = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    mover = root.GetComponentInChildren<PlayerZombieMover>(true);
                    if (mover != null) break;
                }
                if (mover == null) throw new System.InvalidOperationException("Test scene has no player mover.");
                var focus = mover.GetComponent<EventFocusPlayer>();
                if (focus == null) focus = mover.gameObject.AddComponent<EventFocusPlayer>();
                var eye = mover.GetComponentInChildren<Camera>(true);
                Set(focus, "view", eye);
                var a = Target("Focus — left", mover.transform.position + new Vector3(-4, 2, 3));
                var b = Target("Focus — right", mover.transform.position + new Vector3(4, 2, 3));
                var lab = new GameObject("Event focus lab controls").AddComponent<EventFocusLab>();
                Set(lab, "first", a); Set(lab, "second", b); Set(lab, "player", focus);
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                EditorSceneManager.SaveScene(scene, ScenePath, true);
                Debug.Log("[DarkFantasy] Event focus lab: 1 player, 2 targets, 1 independent-lock toggle.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid()) SceneManager.SetActiveScene(previous);
            }
        }
        private static EventFocusSource Target(string name, Vector3 position)
        {
            var target = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            target.name = name; target.transform.position = position; target.transform.localScale = Vector3.one * .4f;
            var light = target.AddComponent<Light>(); light.range = 5; light.intensity = 4;
            var source = target.AddComponent<EventFocusSource>(); Set(source, "lookTarget", target.transform);
            return source;
        }
        private static void Set(Object obj, string field, Object value)
        {
            var data = new SerializedObject(obj); data.FindProperty(field).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
