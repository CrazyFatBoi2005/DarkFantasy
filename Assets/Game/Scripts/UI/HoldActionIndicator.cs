using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    [DefaultExecutionOrder(600), DisallowMultipleComponent]
    public sealed class HoldActionIndicator : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float radius = 19f;
        [SerializeField, Min(.5f)] private float thickness = 1.5f;
        [SerializeField, Min(0f), Tooltip("Briefly show confirmed completion before hiding, seconds.")]
        private float successSeconds = .18f;
        private readonly List<MonoBehaviour> sources = new();
        private readonly HoldActionPresentation presentation = new();
        private HoldActionRingGraphic ring;
        private GameObject canvasObject;
        public HoldActionState State => presentation.State;

        public static HoldActionIndicator Register(MonoBehaviour source)
        {
            var indicator = source.GetComponent<HoldActionIndicator>();
            if (!indicator) indicator = source.gameObject.AddComponent<HoldActionIndicator>();
            if (!indicator.sources.Contains(source)) indicator.sources.Add(source);
            return indicator;
        }

        private void LateUpdate()
        {
            if (Time.timeScale <= 0f || DarkFantasy.EventFocus.PlayerActionLocks.Blocks(this))
            {
                presentation.Reset();
                if (canvasObject) canvasObject.SetActive(false);
                return;
            }
            var sample = default(HoldActionState);
            for (int i = sources.Count - 1; i >= 0; i--)
            {
                var source = sources[i];
                if (!source) { sources.RemoveAt(i); continue; }
                if (source.isActiveAndEnabled && source is IHoldActionSource action)
                    sample = HoldActionPresentation.Prefer(sample, action.SampleHoldAction());
            }
            presentation.Tick(sample, Time.unscaledDeltaTime, successSeconds);
            var state = presentation.State;
            if (state.Visible && !ring) CreateView();
            if (!ring) return;
            canvasObject.SetActive(state.Visible);
            if (state.Visible) ring.Present(state, radius, thickness);
        }

        private void CreateView()
        {
            canvasObject = new GameObject("Hold action HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasObject.hideFlags = HideFlags.DontSave;
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;
            var scale = canvasObject.GetComponent<CanvasScaler>();
            scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution = new Vector2(1920f, 1080f);
            scale.matchWidthOrHeight = .5f;
            var go = new GameObject("Hold ring", typeof(RectTransform), typeof(CanvasRenderer), typeof(HoldActionRingGraphic));
            go.transform.SetParent(canvasObject.transform, false);
            ring = go.GetComponent<HoldActionRingGraphic>();
            ring.raycastTarget = false;
            var rect = ring.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.one * (radius + thickness + 2f) * 2f;
        }

        private void OnDestroy()
        {
            if (canvasObject) Destroy(canvasObject);
        }

        private void OnDisable()
        {
            presentation.Reset();
            if (canvasObject) canvasObject.SetActive(false);
        }
    }
}
