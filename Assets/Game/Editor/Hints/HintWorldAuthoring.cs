using System;
using DarkFantasy.Hints;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    internal static class HintWorldAuthoring
    {
        [MenuItem("GameObject/Dark Fantasy/Hints/World Text", false, 10)]
        private static void CreateText(MenuCommand command)
        {
            var parent = command.context as GameObject;
            var text = HintWorldText.Create(NewId("text"), "Jump: [key:Space]", Vector3.zero, Quaternion.identity,
                HintTextAnchor.Floating);
            SelectCreated(text.gameObject, parent, "World Hint Text");
        }

        [MenuItem("GameObject/Dark Fantasy/Hints/Objective Marker", false, 11)]
        private static void CreateMarker(MenuCommand command)
        {
            var parent = command.context as GameObject;
            var signal = HintSignal.Create(NewId("marker"), "", Vector3.zero);
            SelectCreated(signal.gameObject, parent, "World Hint Objective Marker");
        }

        private static string NewId(string kind) => $"world-hint.{kind}.{Guid.NewGuid():N}";

        private static void SelectCreated(GameObject item, GameObject parent, string name)
        {
            item.name = name;
            GameObjectUtility.SetParentAndAlign(item, parent);
            Undo.RegisterCreatedObjectUndo(item, "Create " + name);
            Selection.activeGameObject = item;
        }
    }
}
