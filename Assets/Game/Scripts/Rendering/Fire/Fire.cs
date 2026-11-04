using UnityEngine;

namespace DarkFantasy.Rendering
{
    [AddComponentMenu("Dark Fantasy/Fire")]
    public sealed class Fire : AnimatedBillboard
    {
        [Header("Fire state")]
        [SerializeField] private bool litOnStart = true;
        [SerializeField] private Light sourceLight;
        [Header("Short local light — tuning values, not balance")]
        [SerializeField, Min(0f)] private float lightIntensity = 4;
        [SerializeField, Min(.01f)] private float lightRange = 3;
        [SerializeField] private bool syncLightColor = true;
        [SerializeField, ColorUsage(false)] private Color lightColor = new Color(1f,.72f,.45f);
        [Header("Restrained flicker")]
        [SerializeField, Range(0f,.3f)] private float flickerAmount = .06f;
        [SerializeField, Min(.01f)] private float flickerSpeed = 4;
        private bool initialized;
        private bool lit;
        private float flickerPhase;
        public bool IsLit => initialized ? lit : litOnStart;
        protected override void OnEnable()
        {
            if(!initialized){lit=litOnStart;initialized=true;flickerPhase=Random.value*100;}
            Visibility=lit?1:0;base.OnEnable();ApplyFire();
        }
        protected override void OnValidate() { base.OnValidate();if(!Application.isPlaying){lit=litOnStart;initialized=true;flickerPhase=Random.value*100;}ApplyFire(); }
        protected override void Update() { ApplyFire();base.Update(); }
        public void Ignite() { lit=true;initialized=true;RestartAnimation();ApplyFire();ApplyProperties(); }
        public void Extinguish() { lit=false;initialized=true;ApplyFire();ApplyProperties(); }
        private void ApplyFire()
        {
            Visibility=IsLit?1:0;
            float flicker=1+(Mathf.PerlinNoise(Time.time*flickerSpeed,flickerPhase)*2-1)*flickerAmount;
            IntensityMultiplier=flicker;
            if(sourceLight==null)return;
            sourceLight.enabled=IsLit && isActiveAndEnabled;sourceLight.intensity=lightIntensity*flicker;sourceLight.range=lightRange;
            Color tint=Profile!=null?Profile.Tint:Color.white;
            sourceLight.color=syncLightColor && Profile!=null?Color.Lerp(lightColor,tint,Profile.Colorization):lightColor;
        }
        protected override void OnDisable() { if(sourceLight!=null)sourceLight.enabled=false;base.OnDisable(); }
    }
}
