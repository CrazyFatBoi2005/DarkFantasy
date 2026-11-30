using DarkFantasy.Castle;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    public static partial class CastleTutorialBuilder
    {
        public const string RouteTorchPath = "Assets/Game/Art/LightSources/Torch/CastleRouteTorch.prefab";

        internal static void BuildRouteLighting(Transform root)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RouteTorchPath);
            if (prefab == null) throw new System.InvalidOperationException("Missing castle fixture: " + RouteTorchPath);

            for (int i = 0; i < CastleLayout.MaxCorridors; i++)
            {
                var corridor = root.Find(CastleLayout.CorridorName(i));
                var jump = corridor.Find(CastleLayout.ObstacleName(TutorialStep.Jump));
                var crouch = corridor.Find(CastleLayout.ObstacleName(TutorialStep.Crouch));
                var pick = corridor.Find(CastleLayout.ObstacleName(TutorialStep.PickupThrow));
                var skeleton = corridor.Find(CastleLayout.ObstacleName(TutorialStep.Skeleton));
                var stealth = corridor.Find(CastleLayout.ObstacleName(TutorialStep.Stealth));
                var equip = corridor.Find(CastleLayout.ObstacleName(TutorialStep.InspectEquip));
                float x = jump.Find("Start").localPosition.x;
                float near = jump.Find("Gap Edge Near").localPosition.z;
                float far = jump.Find("Gap Edge Far").localPosition.z;

                WallFlame(prefab, jump, "Torch · Practice jump", x, jump.Find("Practice Ledge").localPosition.z, 1);
                WallFlame(prefab, jump, "Torch · Takeoff", x, near - .85f, -1, 4.9f);
                WallFlame(prefab, jump, "Torch · Landing", x, far + .85f, 1, 3.1f, near + 1.65f);
                WallFlame(prefab, crouch, "Torch · Low passage", x, crouch.Find("Beam Edge Mark").localPosition.z - .8f, 1, 4.6f);
                WallFlame(prefab, crouch, "Torch · Passage exit", x, crouch.Find("Landing Volume").localPosition.z - .7f, 1, 3.6f);
                WallFlame(prefab, pick, "Torch · Stone", x, pick.Find("Stone Plinth").localPosition.z - .45f, -1, 4.3f);
                WallFlame(prefab, pick, "Torch · Pedestal", x, pick.Find("Marked Pedestal").localPosition.z, 1, 3.1f);
                float throwLine = pick.Find("Throw Line").localPosition.z;
                WallFlame(prefab, pick, "Torch · Target", x, pick.Find("Throw Target").localPosition.z - 1.2f, -1, 4f, throwLine + 2.5f);
                WallFlame(prefab, skeleton, "Torch · Device", x, skeleton.Find("Device Pad").localPosition.z - 1.7f, -1, 7f);
                WallFlame(prefab, stealth, "Torch · Watcher entrance", x, stealth.Find("Start").localPosition.z + .5f, 1, 6.2f);
                WallFlame(prefab, stealth, "Torch · Watcher exit", x, stealth.Find("End").localPosition.z - 1.9f, -1, 6.1f, stealth.Find("End").localPosition.z - 5f);
                StandFlame(prefab, equip, "Torch · Equipment", x + 1.35f, equip.Find("Start").localPosition.z + 3.5f, x, 5.2f);
            }

            var hall = root.Find("Meeting Hall");
            float centerZ = hall.Find("Hall Floor").localPosition.z;
            for (int i = 0; i < CorridorX.Length; i++)
                StandFlame(prefab, hall, "Torch · Hall approach " + (i + 1), CorridorX[i] + 1.6f, centerZ - 9.5f, CorridorX[i], 7.5f);
            StandFlame(prefab, hall, "Torch · Dialogue west", HallCenterX - 4f, centerZ - 1.2f, HallCenterX - 3.4f, 7f);
            StandFlame(prefab, hall, "Torch · Dialogue east", HallCenterX + 4f, centerZ + 2.1f, HallCenterX + 3.4f, 7f);
            StandFlame(prefab, hall, "Torch · Hall gate", HallCenterX - 1.8f, centerZ + 10f, HallCenterX, 7.5f);

            var room = root.Find("Orb Room");
            centerZ = room.Find("Room Floor").localPosition.z;
            StandFlame(prefab, room, "Torch · Orb threshold", HallCenterX + 1.9f, centerZ - 11.5f, HallCenterX, 6.6f);
            StandFlame(prefab, room, "Torch · Orb pedestal", HallCenterX - 2.8f, centerZ - 3.8f, HallCenterX, 6.5f);
            StandFlame(prefab, room, "Torch · Exit gate", HallCenterX - 1.8f, centerZ + 11.7f, HallCenterX, 7.2f);

            var exit = root.Find("Exit Lane");
            centerZ = exit.Find("Lane Floor").localPosition.z;
            WallFlame(prefab, exit, "Torch · Exit turn", HallCenterX, centerZ - 3.5f, -1, 5f, halfWidth: 3.2f);
            WallFlame(prefab, exit, "Torch · Return portal", HallCenterX, centerZ + 3f, 1, 5.8f, halfWidth: 3.2f);
        }

        private static void StandFlame(GameObject prefab, Transform parent, string name, float x, float z, float revealX, float radius)
        {
            AddRouteFlame(prefab, parent, name, new Vector3(x, 1.08f, z), 0f,
                new Vector3(revealX, 0f, z), radius, true);
        }

        private static void WallFlame(GameObject prefab, Transform parent, string name, float x, float z, int side,
            float radius = 5.5f, float? revealZ = null, float halfWidth = CorridorWidth * .5f)
        {
            AddRouteFlame(prefab, parent, name, new Vector3(x + side * (halfWidth - .25f), 1.08f, z),
                -side * 90f, new Vector3(x, 0f, revealZ ?? z), radius, false);
        }

        private static void AddRouteFlame(GameObject prefab, Transform parent, string name, Vector3 position,
            float yaw, Vector3 revealPoint, float radius, bool stand)
        {
            var fixture = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            fixture.name = name;
            fixture.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            if (stand)
            {
                fixture.transform.Find("Floor Stand").gameObject.SetActive(true);
                fixture.transform.Find("Wall Bracket").gameObject.SetActive(false);
            }

            var settings = new SerializedObject(fixture.GetComponent<CastleRouteFlame>());
            settings.FindProperty("revealRadius").floatValue = radius;
            settings.FindProperty("revealOffset").vector3Value =
                fixture.transform.InverseTransformPoint(parent.TransformPoint(revealPoint));
            settings.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
