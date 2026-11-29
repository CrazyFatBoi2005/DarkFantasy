using System.Collections.Generic;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    public static class FrankHuntRoomAuthoring
    {
        private const string GroupName = "Frank | night hearing rooms";
        private const float Basement = -2.55f;
        private const float Ground = 0f;
        private const float Upper = 2.72f;
        private const float Ceiling = 5.44f;

        public static void Bind(FrankHunt hunt, Transform house)
        {
            var previous = hunt.transform.Find(GroupName);
            if (previous) Object.DestroyImmediate(previous.gameObject);
            var group = Create(hunt.transform, GroupName);
            group.SetPositionAndRotation(house.position, house.rotation);
            Vector3 parentScale = hunt.transform.lossyScale;
            Vector3 houseScale = house.lossyScale;
            group.localScale = new Vector3(houseScale.x / parentScale.x, houseScale.y / parentScale.y,
                houseScale.z / parentScale.z);

            var rooms = new List<FrankHuntRoom>();
            var passage = Add("Basement passage", new Vector3(4.9f, Basement, -3.9f),
                Area(3.83f, 5.82f, -4.88f, 1.86f, Basement, Ground),
                Area(5.82f, 9f, -4.88f, -2.41f, Basement, Ground));
            Add("Basement workshop", new Vector3(6.9f, Basement, -.25f),
                Area(5.82f, 9f, -2.41f, 1.86f, Basement, Ground));
            Add("Basement cage room", new Vector3(2.5f, Basement, -.15f),
                Area(-1.85f, 3.83f, -2.37f, 1.86f, Basement, Ground));
            Add("Basement meat store", new Vector3(2.7f, Basement, -4.02f),
                Area(-1.85f, 3.83f, -4.88f, -2.37f, Basement, Ground));

            Add("Main stair flight", new Vector3(1f, 1.82f, -4.01f),
                Area(-1.86f, 2.39f, -4.88f, -3.23f, Ground, Upper));
            var hall = Add("Ground hall", new Vector3(3.76f, Ground, .04f),
                Area(2.46f, 5.2f, -4.88f, 2.82f, Ground, Upper),
                Area(-3.4f, 5.2f, 2.82f, 4.88f, Ground, Upper));
            var stairEntrance = Add("Basement stair entrance", new Vector3(7.6f, Ground, -1.35f),
                Area(5.2f, 9f, -2.41f, .52f, Ground, Upper));
            Add("Ground east room", new Vector3(6.64f, Ground, 1.95f),
                Area(5.2f, 9f, .52f, 4.88f, Ground, Upper));
            Add("Kitchen", new Vector3(-.76f, Ground, -.25f),
                Area(-3.4f, 2.46f, -3.19f, 2.82f, Ground, Upper));
            Add("Living room", new Vector3(-4.8f, Ground, -1.95f),
                Area(-9f, -3.4f, -4.88f, 4.88f, Ground, Upper),
                Area(-3.4f, 2.46f, -4.88f, -3.19f, Ground, Upper));

            var landing = Add("Upper landing", new Vector3(3.65f, Upper, -1.15f),
                Area(2.39f, 5.2f, -4.88f, .35f, Upper, Ceiling),
                Area(-3.4f, 5.2f, .35f, 2.7f, Upper, Ceiling));
            var anteroom = Add("Bedroom vestibule", new Vector3(-2.02f, Upper, 3.62f),
                Area(-3.4f, -.8f, 2.7f, 4.88f, Upper, Ceiling));
            var bedroom = Add("Frank’s bedroom", new Vector3(-5.9f, Upper, 3.8f),
                Area(-9f, -3.4f, .35f, 4.88f, Upper, Ceiling),
                Area(-9f, -5.75f, -4.88f, .35f, Upper, Ceiling));
            Add("Upper spare room", new Vector3(2.65f, Upper, 3.9f),
                Area(-.8f, 5.2f, 2.7f, 4.88f, Upper, Ceiling));
            Add("Letter room", new Vector3(-.8f, Upper, -1.3f),
                Area(-5.75f, 2.39f, -3.23f, .35f, Upper, Ceiling),
                Area(-5.75f, -1.86f, -4.88f, -3.23f, Upper, Ceiling));
            Add("Office", new Vector3(6.16f, Upper, -1.62f),
                Area(5.2f, 9f, -4.88f, -.8f, Upper, Ceiling));
            Add("Nursery", new Vector3(6.38f, Upper, 1.23f),
                Area(5.2f, 9f, -.8f, 4.88f, Upper, Ceiling));

            hunt.SetRooms(rooms.ToArray(), new[] { passage, stairEntrance, hall, landing, anteroom, bedroom, hall });
            EditorUtility.SetDirty(hunt);
            Debug.Log($"[DarkFantasy] Bound {rooms.Count} rooms to Frank's night house patrol.");

            Transform Add(string title, Vector3 target, params Bounds[] areas)
            {
                var roomObject = Create(group, title);
                var point = Create(roomObject, "Investigation point");
                point.localPosition = target;
                var volumes = new BoxCollider[areas.Length];
                for (int i = 0; i < areas.Length; i++)
                {
                    var volume = roomObject.gameObject.AddComponent<BoxCollider>();
                    volume.center = areas[i].center;
                    volume.size = areas[i].size;
                    volume.isTrigger = true;
                    volume.enabled = false;
                    volumes[i] = volume;
                }
                var room = roomObject.gameObject.AddComponent<FrankHuntRoom>();
                room.Configure(volumes, point);
                rooms.Add(room);
                return point;
            }
        }

        private static Transform Create(Transform parent, string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        private static Bounds Area(float left, float right, float front, float back, float floor, float ceiling)
        {
            var result = new Bounds();
            result.SetMinMax(new Vector3(left, floor, front), new Vector3(right, ceiling, back));
            return result;
        }

    }
}
