using UnityEngine;
namespace DarkFantasy.FranksConveyor
{
    public sealed class FarmAmbientMotion : MonoBehaviour
    {
        [SerializeField] Transform[] reeds;
        [SerializeField] Transform[] birds;
        Quaternion[] rest;
        public void Configure(Transform[] vegetation,Transform[] flock){reeds=vegetation;birds=flock;}
        void Awake(){rest=new Quaternion[reeds.Length];for(int i=0;i<reeds.Length;i++)rest[i]=reeds[i].localRotation;}
        void Update()
        {
            float t=Time.time;
            for(int i=0;i<reeds.Length;i++)if(reeds[i]!=null)reeds[i].localRotation=rest[i]*Quaternion.Euler(Mathf.Sin(t*.7f+i)*2,0,Mathf.Sin(t*.5f+i*.8f)*3);
            for(int i=0;i<birds.Length;i++)if(birds[i]!=null)
            {
                float a=t*.045f+i*1.25f;
                birds[i].position=new Vector3(5+Mathf.Sin(a)*(24+i*2),18+i*.8f+Mathf.Sin(t*.25f+i),48+Mathf.Cos(a)*33);
                birds[i].rotation=Quaternion.Euler(0,a*Mathf.Rad2Deg+90,Mathf.Sin(t*.4f+i)*9);
            }
        }
    }
}
