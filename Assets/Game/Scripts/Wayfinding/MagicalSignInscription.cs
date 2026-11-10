using TMPro;
using UnityEngine;
namespace DarkFantasy
{
    // Optional art treatment; destination and generic label behavior remain in the shared component.
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class MagicalSignInscription : MonoBehaviour
    {
        [SerializeField] private MagicalWayfindingSign sign;
        [SerializeField] private TMP_Text[] labels;
        [SerializeField] private TMP_FontAsset genericFont, farmFont;
        [SerializeField] private Material genericMaterial, farmMaterial;
        private string applied;
        public void Configure(MagicalWayfindingSign source, TMP_Text[] texts, TMP_FontAsset normal, Material normalMat, TMP_FontAsset special, Material specialMat)
        { sign=source; labels=texts; genericFont=normal; genericMaterial=normalMat; farmFont=special; farmMaterial=specialMat; Refresh(); }
        public static bool IsFarmLabel(string value) => string.Equals(value?.Replace('’', '\''), "Frank's Farm", System.StringComparison.OrdinalIgnoreCase);
        private void OnEnable(){applied=null;Refresh();}
        private void LateUpdate()=>Refresh();
        public void Refresh()
        {
            if(sign==null || labels==null || applied==sign.Label)return;
            bool special=IsFarmLabel(sign.Label) && farmFont!=null;
            foreach(var text in labels) if(text!=null){text.font=special?farmFont:genericFont;text.fontSharedMaterial=special?farmMaterial:genericMaterial;text.UpdateMeshPadding();}
            applied=sign.Label;
        }
    }
}
