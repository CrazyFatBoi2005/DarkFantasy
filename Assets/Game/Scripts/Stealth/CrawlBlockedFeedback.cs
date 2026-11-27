using DarkFantasy.UI;
using UnityEngine;
namespace DarkFantasy.Stealth
{
    public sealed class CrawlBlockedFeedback : MonoBehaviour
    {
        [SerializeField, Min(.5f)] private float messageSeconds = 2.5f;
        [SerializeField, Range(0f,1f)] private float volume = .12f;
        private float until, nextSound;
        public void Show()
        {
            until=Time.unscaledTime+messageSeconds;
            if(Time.unscaledTime<nextSound)return;
            nextSound=Time.unscaledTime+.75f;
            UiAudio.Play(UiCue.Denied, volume);
        }
        private DarkFantasy.UI.UiOverlaySurface feedback;
        private void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint)return;
            if(Time.unscaledTime>=until){feedback?.Hide();return;}
            feedback ??= new DarkFantasy.UI.UiOverlaySurface("Crawl feedback",45);
            float scale=DarkFantasy.UI.GameplayHudView.ResolveScale(Screen.safeArea);
            float x=Screen.width/scale*.5f-220,y=Screen.height/scale*.72f;
            feedback.Begin(scale);
            feedback.Label("reason",new Rect(x,y,440,76),DarkFantasy.UI.UiLanguage.Text("Положите предмет, чтобы ползти.\nНужна хотя бы одна свободная рука.","Put the item down to crawl.\nYou need at least one free hand."),"Body18");
            feedback.End();
        }
        private void OnDisable()=>feedback?.Hide();
        private void OnDestroy() => feedback?.Dispose();
    }
}
