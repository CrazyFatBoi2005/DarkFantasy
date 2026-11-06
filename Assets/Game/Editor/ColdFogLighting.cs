using UnityEngine;
using UnityEngine.Rendering;
namespace DarkFantasy.EditorTools
{
    /// <summary>Editor lighting recipe shared by scene rebuilds and the approved lighting pass.</summary>
    public static class ColdFogLighting
    {
        public static void Apply(bool portal)
        {
            if(!portal) { DarkTorchLighting.ApplyToScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene()); return; }
            RenderSettings.fog=false; // Camera depth fog belongs to the common ASCII pass.
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.16f,.18f,.24f);
            RenderSettings.ambientEquatorColor=new Color(.13f,.14f,.185f);
            RenderSettings.ambientGroundColor=new Color(.055f,.045f,.055f);
            foreach(var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if(light.name==(portal?"Moon":"Moonlight"))
                {
                    light.color=new Color(.62f,.69f,.88f);
                    light.intensity=portal?.45f:1.8f;
                }
                if(!portal && (light.name=="Torch_00" || light.name=="Torch_01" || light.name=="Torch_02" || light.name=="Torch_03"))
                {
                    light.color=new Color(1f,.64f,.34f);light.intensity=9.5f;light.range=20f;
                }
                if(portal && light.name=="Light Hearth") {light.intensity=5f;light.range=22;}
                if(portal && light.name=="Light Portal") {light.intensity=3.2f;light.range=10;}
            }
        }
    }
}
