using UnityEngine;
namespace DarkFantasy.Stealth
{
    public sealed class CrawlBlockedFeedback : MonoBehaviour
    {
        [SerializeField, Min(.5f)] private float messageSeconds = 2.5f;
        [SerializeField, Range(0f,1f)] private float volume = .12f;
        private float until, nextSound;
        private AudioSource source;
        private AudioClip cue;
        public void Show()
        {
            until=Time.unscaledTime+messageSeconds;
            if(Time.unscaledTime<nextSound)return;
            nextSound=Time.unscaledTime+.75f;
            if(source==null) {source=gameObject.AddComponent<AudioSource>();source.playOnAwake=false;source.spatialBlend=0;source.ignoreListenerPause=true;}
            if(cue==null)
            {
                const int rate=22050,count=3969;
                var samples=new float[count];
                for(int i=0;i<count;i++)
                {
                    float t=(float)i/rate, envelope=Mathf.Sin(Mathf.PI*i/(count-1));
                    samples[i]=Mathf.Sin(2*Mathf.PI*(t<.09f?620:440)*t)*envelope*.35f;
                }
                cue=AudioClip.Create("Cannot crawl carrying heavy object",count,1,rate,false);cue.SetData(samples,0);
            }
            source.PlayOneShot(cue,volume);
        }
        private void OnGUI()
        {
            if(Time.unscaledTime>=until)return;
            float x=Screen.width*.5f-180,y=Screen.height*.72f;
            GUI.Box(new Rect(x,y,360,64),"");
            Color old=GUI.color;GUI.color=new Color(1f,.72f,.25f);
            // Two palms and a carried block remain readable without a font-specific symbol.
            for(int side=0;side<2;side++)
            {
                float px=x+14+side*28;
                GUI.DrawTexture(new Rect(px,y+27,18,20),Texture2D.whiteTexture);
                for(int finger=0;finger<4;finger++)
                    GUI.DrawTexture(new Rect(px+finger*5,y+15,3,16),Texture2D.whiteTexture);
            }
            GUI.DrawTexture(new Rect(x+32,y+40,26,5),Texture2D.whiteTexture);
            GUI.color=old;
            GUI.Label(new Rect(x+80,y+12,275,24),"Положи предмет, чтобы ползти");
            GUI.Label(new Rect(x+80,y+34,275,22),"Нужна хотя бы одна свободная рука");
        }
        private void OnDestroy()
        {
            if(cue!=null) {if(Application.isPlaying)Destroy(cue);else DestroyImmediate(cue);}
            if(source!=null) {if(Application.isPlaying)Destroy(source);else DestroyImmediate(source);}
        }
    }
}
