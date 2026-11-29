using DarkFantasy.UI;
using UnityEngine;

namespace DarkFantasy.Items
{
    /// <summary>Conditional interaction dot from the common library, independent of world postprocessing.</summary>
    internal sealed class ItemHandCursor : System.IDisposable
    {
        private readonly UiOverlaySurface surface=new UiOverlaySurface("Interaction reticle",35);
        public void Draw(Rect viewport)
        {
            float size=Mathf.Clamp(7f*viewport.height/1080f,5f,10f);
            surface.Begin(1);
            surface.Icon("Dot",new Rect(viewport.center.x-size*.5f,Screen.height-viewport.center.y-size*.5f,size,size),"ReticleDot");
            surface.End();
        }
        public void Hide()=>surface.Hide();
        public void Dispose()=>surface.Dispose();
    }
}
