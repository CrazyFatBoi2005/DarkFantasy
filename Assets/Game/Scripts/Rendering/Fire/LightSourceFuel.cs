using DarkFantasy.Items;
using UnityEngine;

namespace DarkFantasy.Rendering
{
    [DisallowMultipleComponent]
    public sealed class LightSourceFuel : MonoBehaviour
    {
        [SerializeField] private Fire fire;
        [SerializeField, Tooltip("Candle: a real unheld collision extinguishes it. Lantern/torch leave this off.")] private bool extinguishOnImpact;
        [SerializeField, Min(0f), Tooltip("Ignore resting contact noise; provisional physics threshold in metres per second.")] private float impactSpeed = .35f;
        [SerializeField] private bool consumeFuel;
        [SerializeField, Min(.01f), Tooltip("Provisional playtest duration, NOT approved balance. Burns only while lit.")] private float fuelSeconds = 180;
        private HeldItem held;
        private float remaining;
        public float RemainingSeconds => remaining;
        public bool Exhausted => consumeFuel && remaining<=0;
        private void Awake(){held=GetComponent<HeldItem>();remaining=Mathf.Max(.01f,fuelSeconds);}
        private void Update()
        {
            if(fire==null || !consumeFuel)return;
            if(fire.IsLit)remaining=Consume(remaining,Time.deltaTime);
            if(remaining<=0 && fire.IsLit)fire.Extinguish();
        }
        private void OnCollisionEnter(Collision collision)
        {
            if(fire!=null && ShouldExtinguish(extinguishOnImpact,held!=null&&held.IsHeld,collision.relativeVelocity.magnitude,impactSpeed))fire.Extinguish();
        }
        public bool TryIgnite() { if(fire==null || Exhausted)return false;fire.Ignite();return true; }
        public static float Consume(float remaining,float dt)=>Mathf.Max(0,remaining-Mathf.Max(0,dt));
        public static bool ShouldExtinguish(bool enabled,bool held,float speed,float threshold)=>enabled&&!held&&speed>=Mathf.Max(0,threshold);
    }
}
