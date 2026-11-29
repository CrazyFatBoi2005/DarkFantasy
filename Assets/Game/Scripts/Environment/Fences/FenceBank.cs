using System;
using UnityEngine;
namespace DarkFantasy
{
    [CreateAssetMenu(menuName = "Dark Fantasy/Environment/Fence Bank")]
    public sealed class FenceBank : ScriptableObject
    {
        [Tooltip("Section prefabs start at the left joint and run along local +X. Junction posts are separate.")]
        [SerializeField] private GameObject[] sections = Array.Empty<GameObject>();
        [SerializeField] private GameObject post;
        [SerializeField, Min(.1f)] private float nativeLength = 2.4f;
        public GameObject[] Sections => sections;
        public GameObject Post => post;
        public float NativeLength => nativeLength;
        [SerializeField, Min(.2f)] private float nativeHeight = 1.2f;
        public float NativeHeight => nativeHeight;
        [SerializeField, Tooltip("Fit solid sections as upright steps on sloped ground. Leave off for rails.")]
        private bool keepSectionsUpright;
        public bool KeepSectionsUpright => keepSectionsUpright;
    }

}
