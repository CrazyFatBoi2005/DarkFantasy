using System;
using UnityEngine;

namespace DarkFantasy.UI
{
    /// <summary>The authored source of screen widgets, shared by gameplay and laboratories.</summary>
    public static class UiPrefabLibrary
    {
        private const string ResourceRoot = "UI/Library/";

        public static T Source<T>(string element) where T : Component
        {
            var prefab = Resources.Load<GameObject>(ResourceRoot + element);
            var component = prefab != null ? prefab.GetComponent<T>() : null;
            if (component == null) throw new InvalidOperationException("Shared UI source is missing " + typeof(T).Name + ": " + element);
            return component;
        }

        public static RectTransform Instantiate(string element, Transform parent)
            => InstantiateObject(element, parent).GetComponent<RectTransform>();

        public static GameObject InstantiateObject(string element, Transform parent)
        {
            var prefab = Resources.Load<GameObject>(ResourceRoot + element);
            if (prefab == null)
                throw new InvalidOperationException("Missing shared UI prefab: " + ResourceRoot + element);
#if UNITY_EDITOR
            var instance = !Application.isPlaying
                ? (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab, parent)
                : UnityEngine.Object.Instantiate(prefab, parent, false);
#else
            var instance = UnityEngine.Object.Instantiate(prefab, parent, false);
#endif
            instance.name = prefab.name;
            return instance;
        }

        public static T Require<T>(Transform root, string path) where T : Component
        {
            var target = root.Find(path);
            var component = target != null ? target.GetComponent<T>() : null;
            if (component == null)
                throw new InvalidOperationException("UI binding missing " + typeof(T).Name + ": " + root.name + "/" + path);
            return component;
        }
    }
}
