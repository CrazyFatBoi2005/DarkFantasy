using DarkFantasy.Noise;
using DarkFantasy.Rendering;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed class FrankSleepDisturbance : MonoBehaviour
    {
        [SerializeField] private NoiseChannel channel;
        [SerializeField] private Light bedroomLight;
        [SerializeField] private Fire bedroomFire;
        private float wakeUntil;
        public float WakeChance { get; private set; }
        public bool IsAwake { get; private set; }

        public void Configure(NoiseChannel noise, Light lamp)
        {
            if (channel) channel.Confirmed -= Hear;
            channel = noise;
            bedroomLight = lamp;
            if (isActiveAndEnabled && channel) channel.Confirmed += Hear;
        }

        private void OnEnable() { if (channel) channel.Confirmed += Hear; }
        private void OnDisable() {prefabUi?.Hide(); if (channel) channel.Confirmed -= Hear; }

        private void Hear(NoiseEvent sound)
        {
            if (IsAwake || sound.Kind != NoiseKind.Creature) return;
            float audible = sound.Intensity * Mathf.Clamp01(1 - Vector3.Distance(transform.position, sound.Position) / 30);
            if (audible <= 0) return;
            WakeChance = Mathf.Min(.90f, WakeChance + audible * .42f);
            if (Random.value >= WakeChance) return;
            IsAwake = true;
            if (bedroomFire) bedroomFire.Ignite();
            else if (bedroomLight) bedroomLight.enabled = true;
            wakeUntil = Time.time + 5f;
        }

        private DarkFantasy.UI.UiOverlaySurface prefabUi;
        private void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint)return;
            prefabUi ??= new DarkFantasy.UI.UiOverlaySurface("FrankSleepDisturbance",45);
            float uiScale=DarkFantasy.UI.GameplayHudView.ResolveScale(Screen.safeArea);
            float uiWidth=Screen.width/uiScale,uiHeight=Screen.height/uiScale;
            prefabUi.Begin(uiScale);
            try
            {
            if (IsAwake && Time.time < wakeUntil)
                prefabUi.Label("line-1",new Rect((uiWidth-280)*.5f, 25, 280, 42),"Frank is awake","Prompt",true);

            }
            finally{prefabUi.End();}
        }
        private void OnDestroy(){prefabUi?.Dispose();}

    }
}
