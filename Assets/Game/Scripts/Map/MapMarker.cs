using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Map
{
    [DisallowMultipleComponent]
    public sealed class MapMarker : MonoBehaviour
    {
        public enum Kind { Npc, Interaction }
        [SerializeField] private Kind kind;
        [SerializeField] private string label;
        internal static readonly List<MapMarker> Active = new List<MapMarker>();
        public Kind Category => kind;
        public string Label => string.IsNullOrWhiteSpace(label) ? gameObject.name : label;
        public void Configure(Kind category) => kind = category;
        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);
    }
}
