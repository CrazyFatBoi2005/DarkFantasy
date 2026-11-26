using System;
using System.Reflection;
using System.Collections.Generic;
using DarkFantasy.Inspection;
using DarkFantasy.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    public sealed class InspectionRenderingTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [Test] public void InspectionPreviewKeepsTransparentMarginAndVisibleGeometry()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("Requires GPU readback.");
            var host = new GameObject("Inspection render regression");
            var source = GameObject.CreatePrimitive(PrimitiveType.Cube);
            source.transform.localScale = Vector3.one * .22f;
            var viewer = host.AddComponent<QuestSheetViewer>();
            Texture2D readback = null;IDisposable presentation=null;
            try
            {
                typeof(QuestSheetViewer).GetMethod("EnsurePreview", Private).Invoke(viewer, new object[] { source.transform });
                viewer.ResetView();
                var camera = (Camera)typeof(QuestSheetViewer).GetField("previewCamera", Private).GetValue(viewer);
                var target = (RenderTexture)typeof(QuestSheetViewer).GetField("target", Private).GetValue(viewer);
                if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset)
                    UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                else camera.Render();
                var presentationType=typeof(QuestSheetViewer).Assembly.GetType("DarkFantasy.Inspection.InspectionPresentation");
                presentation=(IDisposable)Activator.CreateInstance(presentationType,true);
                target=(RenderTexture)presentationType.GetMethod("RenderItem",Private).Invoke(presentation,new object[]{target});
                var previous = RenderTexture.active;
                try
                {
                    RenderTexture.active = target; readback = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
                    readback.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); readback.Apply();
                }
                finally { RenderTexture.active = previous; }
                int opaque = 0;
                foreach (var pixel in readback.GetPixels32()) if (pixel.a > 16) opaque++;
                Assert.That(opaque, Is.GreaterThan(100), "The real mesh must render.");
                Assert.That(opaque, Is.LessThan(target.width * target.height * .95f), "The viewport must not become an opaque rectangle.");
            }
            finally { presentation?.Dispose(); if (readback) Object.DestroyImmediate(readback); Object.DestroyImmediate(host); Object.DestroyImmediate(source); }
        }

        [Test] public void ReadingPanelFitsInsideTheScreen()
        {
            var host = new GameObject("Inspection layout regression");
            var type = typeof(QuestSheetViewer).Assembly.GetType("DarkFantasy.Inspection.InspectionWindowView");
            object view = Activator.CreateInstance(type, Private, null,
                new object[] { host.transform, (UnityEngine.Events.UnityAction)(() => { }), (UnityEngine.Events.UnityAction)(() => { }), (UnityEngine.Events.UnityAction)(() => { }) }, null);
            var overrides=typeof(ControlBindings).GetField("overrides",BindingFlags.Static|BindingFlags.NonPublic);
            object previousOverrides=overrides.GetValue(null);
            try
            {
                overrides.SetValue(null,new Dictionary<ControlBindings.Action,string>{{ControlBindings.Action.InspectRotate,"RightMouse"},{ControlBindings.Action.MenuConfirm,"F9"},{ControlBindings.Action.Back,"Q"}});
                type.GetMethod("Show", Private).Invoke(view, new object[] { true });
                type.GetMethod("SetReading",Private).Invoke(view,new object[]{"Iron Seal",string.Empty,"A carved mark."});
                float width = Mathf.Min(560, Screen.width * .42f);
                type.GetMethod("Present", Private).Invoke(view, new object[] { Texture2D.blackTexture, Texture2D.whiteTexture,
                    new Rect(12, 55, Screen.width - width - 24, Screen.height - 106), width, true });
                Canvas.ForceUpdateCanvases();
                var captions=new List<string>();foreach(var text in host.GetComponentsInChildren<Text>(true))captions.Add(text.text);
                Assert.That(captions,Does.Contain("RMB"));Assert.That(captions,Does.Contain("F9"));Assert.That(captions,Does.Contain("Q"));
                var reading = (ScrollRect)type.GetField("reading", Private).GetValue(view);
                var note=(Text)type.GetField("note",Private).GetValue(view);
                var title=(Text)type.GetField("title",Private).GetValue(view);
                Assert.That(note.transform.parent.parent.gameObject.activeSelf,Is.False,"Hide the complete empty section, including its heading.");
                Assert.That(((RectTransform)title.transform.parent.parent).rect.width,Is.GreaterThan(100),"Size the title panel, not the nested text wrapper.");
                Assert.That(title.rectTransform.rect.height,Is.GreaterThanOrEqualTo(title.preferredHeight),"The nested title must fill its panel.");
                var corners = new Vector3[4]; reading.GetComponent<RectTransform>().GetWorldCorners(corners);
                foreach (var corner in corners)
                {
                    var screen = RectTransformUtility.WorldToScreenPoint(null, corner);
                    Assert.That(screen.x, Is.InRange(-.1f, Screen.width + .1f));
                    Assert.That(screen.y, Is.InRange(-.1f, Screen.height + .1f));
                }
            }
            finally { overrides.SetValue(null,previousOverrides);Object.DestroyImmediate(host); }
        }
    }
}
