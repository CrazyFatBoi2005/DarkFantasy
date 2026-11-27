using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>Short lists fit their content; long lists scroll without pushing the caption off screen.</summary>
    [RequireComponent(typeof(ScrollRect))]
    public sealed class UiChoiceViewport : MonoBehaviour, ILayoutElement
    {
        [SerializeField,Min(120)] private float maximumHeight=360;
        private ScrollRect scroll;
        private float previousHeight=-1;
        private RectTransform pending;
        private ScrollRect Scroll=>scroll!=null?scroll:scroll=GetComponent<ScrollRect>();
        public void Show(RectTransform row)=>pending=row;
        private void LateUpdate()
        {
            float height=preferredHeight;
            if(!Mathf.Approximately(height,previousHeight))
            {previousHeight=height;LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);}
            if(pending==null)return;
            Canvas.ForceUpdateCanvases();
            var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(Scroll.viewport,pending);
            var area=Scroll.viewport.rect;var position=Scroll.content.anchoredPosition;
            if(bounds.min.y<area.yMin)position.y+=area.yMin-bounds.min.y;
            else if(bounds.max.y>area.yMax)position.y-=bounds.max.y-area.yMax;
            Scroll.content.anchoredPosition=position;pending=null;
        }
        public void CalculateLayoutInputHorizontal(){}
        public void CalculateLayoutInputVertical(){}
        public float minWidth=>0;
        public float preferredWidth=>-1;
        public float flexibleWidth=>-1;
        public float minHeight=>0;
        public float preferredHeight=>Scroll.content!=null?Mathf.Min(maximumHeight,LayoutUtility.GetPreferredHeight(Scroll.content)):0;
        public float flexibleHeight=>0;
        public int layoutPriority=>1;
    }
}
