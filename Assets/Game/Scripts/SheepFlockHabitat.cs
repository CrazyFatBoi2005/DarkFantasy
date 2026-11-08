using UnityEngine;
using DarkFantasy.Tests;

namespace DarkFantasy
{
    /// <summary>Scene-owned habitat; keeps test-lab hotkeys and pipeline overrides out of gameplay.</summary>
    public sealed class SheepFlockHabitat : MonoBehaviour
    {
        [SerializeField] private SheepWanderAgent[] flock;
        [SerializeField] private Vector2 halfSize = new Vector2(18, 5);
        [SerializeField, Min(.01f)] private float walkingSpeed = .13145f;
        public SheepWanderAgent[] Flock => flock;
        private void Start()
        {
            if(flock == null) return;
            foreach(var sheep in flock) if(sheep != null)
                sheep.SetHabitat(flock, transform.position, halfSize, walkingSpeed);
        }
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(transform.position, new Vector3(halfSize.x*2, .2f, halfSize.y*2));
        }
    }
}
