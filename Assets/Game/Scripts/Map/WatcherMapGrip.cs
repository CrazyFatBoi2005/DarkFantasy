using System;
using UnityEngine;

namespace DarkFantasy.Map
{
    public sealed class WatcherMapGrip : ScriptableObject
    {
        [Serializable]
        public struct Hand
        {
            [Tooltip("Contact point in the opened sheet's coordinates, in metres.")]
            public Vector3 contact;
            [Tooltip("Wrist rotation relative to the surface of the sheet.")]
            public Vector3 rotation;
            [Range(0f, 1f)] public float squeeze;
        }

        public const float DefaultOpeningSeconds = 1f;
        [SerializeField, Min(.1f), Tooltip("Seconds from draw input to the map screen.")]
        private float openingSeconds = DefaultOpeningSeconds;
        public float OpeningSeconds => openingSeconds;

        public Vector3 readingPosition = new Vector3(.007f, 1.14f, .35f);
        public Hand left = new Hand { contact = new Vector3(-.188f, 0, -.08f), rotation = new Vector3(0, 24, 0), squeeze = .38f };
        public Hand right = new Hand { contact = new Vector3(.188f, 0, -.08f), rotation = new Vector3(0, -24, 0), squeeze = .38f };
    }
}
