using System.Linq;
using DarkFantasy.Locomotion;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    public static class MeshyLocomotionSetup
    {
        public static AnimationClip LoadClip(string name) => AssetDatabase.LoadAllAssetsAtPath(
            "Assets/Game/Art/Animations/MeshyZombie/Separated/" + name + ".fbx")
            .OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));

        [MenuItem("Dark Fantasy/Meshy Zombie/Assign Walk And Run To Selected Rigs")]
        public static void AssignSelected()
        {
            var walking = LoadClip("Walking");
            var running = LoadClip("Running");
            if (walking == null || running == null || !walking.isHumanMotion || !running.isHumanMotion)
                throw new System.InvalidOperationException("Meshy Walking/Running humanoid clips required.");
            foreach (var selected in Selection.gameObjects)
                foreach (var rig in selected.GetComponentsInChildren<ProceduralRig>(true))
                {
                    Undo.RecordObject(rig, "Assign Meshy locomotion");
                    var serialized = new SerializedObject(rig);
                    serialized.FindProperty("walkingClip").objectReferenceValue = walking;
                    serialized.FindProperty("runningClip").objectReferenceValue = running;
                    serialized.ApplyModifiedProperties();
                    PrefabUtility.RecordPrefabInstancePropertyModifications(rig);
                }
        }
    }
}
