using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static class PresentationLowerReadabilityPass
    {
        const string BridgeFillName = "Presentation | south bridge entrance fill";
        const string UndoLabel = "Lower bunker presentation lights";

        [MenuItem("Dark Fantasy/Franks Conveyor/Preview Lower Presentation Lights")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != FranksConveyorBuilder.ScenePath || scene.isDirty ||
                EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
                throw new InvalidOperationException("Open the saved FranksConveyor scene in Edit mode first.");

            var root = scene.GetRootGameObjects().Single(g => g.name == LowerBunkerPass.RootName).transform;
            var work = root.Find("05 | South work deck and bridge");
            if (!work)
                throw new InvalidOperationException("Expected installed south work deck.");
            var bridge = Require<Renderer>(work, "Narrow cistern bridge").bounds;
            var deck = Require<Renderer>(work, "South task platform").bounds;
            var dispatch = Require<Light>(work, "South dispatch lamp");
            var observer = Require<Transform>(root, "Supervisor | static A-pose behind glass");
            var face = Require<Light>(root, "Observer | local warm face light");
            var glass = Require<Renderer>(root, "Continuous sealed observer glass").bounds;
            if (Mathf.Abs(bridge.max.z - deck.min.z) > .25f || bridge.size.x < 2.5f ||
                Mathf.Abs(bridge.max.y - deck.max.y) > .15f || observer.position.z < glass.max.z + 3f ||
                !dispatch.enabled || !face.enabled || face.type != LightType.Point)
                throw new InvalidOperationException("Installed bridge or observer bay differs from the audited layout.");

            var join = new Vector3(bridge.center.x, bridge.max.y, bridge.max.z);
            var bridgeOrigin = join + new Vector3(-.60f, 2.3f, .75f);
            var bridgeTarget = join + new Vector3(0f, 0f, -.35f);
            var faceOrigin = observer.position + new Vector3(.20f, 2.08f, -1.38f);
            var existing = work.Find(BridgeFillName);
            if (existing && (existing.childCount != 0 || !existing.GetComponent<Light>()))
                throw new InvalidOperationException("Unexpected object at the presentation light path.");

            Undo.IncrementCurrentGroup();
            var group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(UndoLabel);
            try
            {
                Light fill;
                if (existing)
                {
                    fill = existing.GetComponent<Light>();
                    Undo.RecordObjects(new UnityEngine.Object[] { existing, fill }, UndoLabel);
                }
                else
                {
                    var lightObject = new GameObject(BridgeFillName);
                    Undo.RegisterCreatedObjectUndo(lightObject, UndoLabel);
                    Undo.SetTransformParent(lightObject.transform, work, UndoLabel);
                    fill = Undo.AddComponent<Light>(lightObject);
                }

                // Light the stone-to-timber seam from the work deck, keeping the cistern and pens dark.
                fill.transform.SetPositionAndRotation(bridgeOrigin,
                    Quaternion.LookRotation(bridgeTarget - bridgeOrigin, Vector3.up));
                fill.type = LightType.Spot;
                fill.color = dispatch.color;
                fill.range = 4.2f;
                fill.intensity = 2.1f;
                fill.spotAngle = 62f;
                fill.innerSpotAngle = 26f;
                fill.shadows = LightShadows.None;

                // Reuse the existing fill, moving it closer to the upper body and away from the glass.
                Undo.RecordObjects(new UnityEngine.Object[] { face.transform, face }, UndoLabel);
                face.transform.position = faceOrigin;
                face.range = 2.85f;
                face.intensity = 3.8f;

                EditorSceneManager.MarkSceneDirty(scene);
                Undo.CollapseUndoOperations(group);
                Debug.Log($"[DarkFantasy] Lower presentation: one bridge spot at {bridgeOrigin:F2}, " +
                          $"one existing observer fill at {faceOrigin:F2}. Preview before saving.");
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }

        static T Require<T>(Transform root, string name) where T : Component
        {
            var target = root.GetComponentsInChildren<Transform>(true).Single(t => t.name == name);
            if (!target.TryGetComponent<T>(out var component))
                throw new InvalidOperationException($"Expected {typeof(T).Name} on {name}.");
            return component;
        }
    }
}
