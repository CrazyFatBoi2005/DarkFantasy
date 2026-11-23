using System;
using DarkFantasy.EventFocus;
using DarkFantasy.Rendering;
using DarkFantasy.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.FranksConveyor
{
    internal sealed class PartyFailureCutscene : MonoBehaviour
    {
        internal const float Blackout = .5f;
        private const float FadeToBlackSeconds = .36f;
        internal const float Return = 9f;
        internal const float Duration = 12f;

        private double start;
        private bool networked, playing;
        private IDisposable input, actions;
        private Material picture;
        private RavenPortrait raven;
        private readonly Vector4[] eyes = new Vector4[3];
        private AudioSource sound;
        private float volume;
        private GUIStyle caption;
        private float Elapsed => (float)(Clock(networked) - start);
        internal bool Playing => playing;

        internal static double Clock(bool networked) => networked && NetworkManager.Singleton
            ? NetworkManager.Singleton.ServerTime.Time : Time.unscaledTimeAsDouble;

        internal void Prepare()
        {
            var shader = Resources.Load<Shader>("PartyFailure/Montage");
            if (shader) picture = new Material(shader);
            sound = gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.ignoreListenerVolume = true;
            sound.clip = Resources.Load<AudioClip>("PartyFailure/Sound");
        }

        internal void Play(double at, bool online, Transform player)
        {
            if (playing || Clock(online) - at >= Duration) return;
            start = at;
            networked = online;
            volume = AudioListener.volume;
            input = GameplayInputGate.Acquire();
            if (player)
            {
                var gate = player.GetComponent<PlayerActionLocks>() ?? player.gameObject.AddComponent<PlayerActionLocks>();
                actions = gate.Acquire();
            }
            playing = true;
            var portalRaven = RavenArrivalLook.VisibleRaven;
            if (picture && portalRaven && portalRaven.VisualRoot && portalRaven.Head)
                raven = new RavenPortrait(portalRaven);
        }

        private void Update()
        {
            if (!playing) return;
            if (networked && (!NetworkManager.Singleton || !NetworkManager.Singleton.IsConnectedClient) || Elapsed >= Duration)
            {
                Stop();
                return;
            }
            float t = Elapsed;
            AudioListener.volume = volume * (t < Blackout ? 1 - 1 - Mathf.Pow(1 - Mathf.Clamp01(t / FadeToBlackSeconds), 2) :
                Mathf.SmoothStep(0, 1, (t - Return) / (Duration - Return)));
            if (t >= 0 && sound.clip && t < sound.clip.length && !sound.isPlaying)
            {
                sound.volume = volume;
                sound.time = t;
                sound.Play();
            }
        }

        private void LateUpdate()
        {
            float t = Elapsed;
            if (!playing || raven == null || t < .25f || t >= Return) return;
            raven.Render(t, eyes);
            picture.SetVectorArray("_Eyes", eyes);
        }

        private void OnGUI()
        {
            float t = Elapsed;
            if (!playing || t < 0 || t >= Duration || Event.current.type != EventType.Repaint) return;
            int oldDepth = GUI.depth;
            GUI.depth = -10000;
            var rect = new Rect(0, 0, Screen.width, Screen.height);
            var oldColor = GUI.color;
            if (t >= Blackout && picture && raven != null)
            {
                picture.SetFloat("_Elapsed", t);
                picture.SetFloat("_Aspect", rect.width / rect.height);
                Graphics.DrawTexture(rect, raven.Surface, picture);
            }
            else
            {
                float alpha = t < Blackout ? 1 - Mathf.Pow(1 - Mathf.Clamp01(t / FadeToBlackSeconds), 2) :
                    1 - Mathf.SmoothStep(0, 1, (t - Return) / (Duration - Return));
                GUI.color = new Color(0, 0, 0, alpha);
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
            }
            if (t >= 2 && t < 7)
            {
                caption ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                caption.fontSize = Mathf.Max(18, Screen.height / 34);
                GUI.color = new Color(.945f, .902f, .8f);
                GUI.Label(new Rect(0, rect.height * .83f, rect.width, rect.height * .12f),
                    t < 4.45f ? "All threads have snapped." : "Return to the last anchor.", caption);
            }
            GUI.color = oldColor;
            GUI.depth = oldDepth;
        }

        internal void Stop()
        {
            if (!playing) return;
            playing = false;
            sound.Stop();
            raven?.Dispose();
            raven = null;
            AudioListener.volume = volume;
            actions?.Dispose();
            actions = null;
            input?.Dispose();
            input = null;
            GameplayInputGate.SuppressCurrentFrame();
        }

        private void OnDisable() => Stop();
        private void OnDestroy() { if (picture) Destroy(picture); }

        private sealed class RavenPortrait : IDisposable
        {
            // Use the equipment preview layer; this stage is active only inside its isolated render.
            private const int Layer = 30;
            private readonly GameObject stage;
            private readonly Transform visual, head;
            private readonly Renderer[] feathers;
            private readonly Animation pose;
            private readonly Camera view;
            private readonly Light key;
            internal RenderTexture Surface { get; }

            internal RavenPortrait(RavenArrivalLook source)
            {
                stage = new GameObject("Party failure portrait") { hideFlags = HideFlags.HideAndDontSave };
                stage.transform.position = Vector3.down * 500;
                stage.SetActive(false);
                var model = Instantiate(source.VisualRoot.gameObject, stage.transform, false);
                visual = model.transform;
                model.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                foreach (var node in model.GetComponentsInChildren<Transform>(true))
                    node.gameObject.layer = Layer;
                foreach (var particles in model.GetComponentsInChildren<ParticleSystemRenderer>(true))
                    particles.enabled = false;
                foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    skin.updateWhenOffscreen = true;
                feathers = Array.FindAll(model.GetComponentsInChildren<Renderer>(true),
                    renderer => renderer is MeshRenderer or SkinnedMeshRenderer);
                head = Array.Find(model.GetComponentsInChildren<Transform>(true), node => node.name == source.Head.name);
                pose = model.GetComponentInChildren<Animation>(true);

                var cameraObject = new GameObject("Raven portrait camera");
                cameraObject.transform.SetParent(stage.transform, false);
                view = cameraObject.AddComponent<Camera>();
                view.enabled = false;
                view.cameraType = CameraType.Preview;
                view.clearFlags = CameraClearFlags.SolidColor;
                view.backgroundColor = new Color32(5, 6, 9, 255);
                view.cullingMask = 1 << Layer;
                view.useOcclusionCulling = false;
                view.orthographic = true;
                view.allowHDR = false;
                view.allowMSAA = false;
                view.nearClipPlane = .01f;
                view.farClipPlane = 5f;
                var settings = view.GetUniversalAdditionalCameraData();
                // The Readable renderer owns the original inversion pass; grading is disabled for this preview.
                settings.SetRenderer(1);
                settings.renderPostProcessing = false;
                settings.renderShadows = false;

                var light = new GameObject("Raven portrait light");
                light.transform.SetParent(stage.transform, false);
                light.transform.rotation = Quaternion.Euler(22, 157, 0);
                key = light.AddComponent<Light>();
                key.type = LightType.Directional;
                key.intensity = 2.4f;
                key.color = new Color(.93f, .94f, 1f);
                key.cullingMask = 1 << Layer;
                key.shadows = LightShadows.None;
                Surface = new RenderTexture(1024, 576, 24) { wrapMode = TextureWrapMode.Clamp };
                Surface.Create();
                view.aspect = Surface.width / (float)Surface.height;
            }

            internal void Render(float t, Vector4[] screenEyes)
            {
                if (!head) return;
                stage.SetActive(true);
                var sun = RenderSettings.sun;
                try
                {
                    if (pose && pose.clip)
                    {
                        float frame = Mathf.Floor(t * 8f) / 8f;
                        pose.clip.SampleAnimation(pose.gameObject, frame % pose.clip.length);
                    }
                    head.parent.localRotation = Quaternion.identity;
                    float lean = 1 - Mathf.SmoothStep(0, 1, (t - 6.6f) / .55f);
                    head.localRotation = RavenArrivalLook.Rotation(new Vector3(0, 5 * Mathf.Sin(t * 2) * lean, 3 * Mathf.Sin(t * 3) * lean));
                    var eyeCenter = head.TransformPoint(new Vector3(0, .137f, .147f));
                    float zoom = Mathf.SmoothStep(0, 1, (t - 7f) / 1.45f);
                    var center = Vector3.Lerp(eyeCenter - Vector3.up * .20f, eyeCenter, zoom);
                    view.orthographicSize = Mathf.Lerp(.65f, .081f, zoom);
                    view.transform.SetPositionAndRotation(center + Vector3.forward, Quaternion.LookRotation(Vector3.back));
                    for (int i = 0; i < screenEyes.Length; i++)
                    {
                        var uv = view.WorldToViewportPoint(head.TransformPoint(RavenArrivalLook.EyePositions[i]));
                        screenEyes[i] = new Vector4((uv.x - .5f) * view.aspect, .5f - uv.y, 0, 0);
                    }
                    RenderSettings.sun = key;
                    if (t < 8f)
                        RavenAuraFeature.Portrait = (view, visual, head, feathers, 1 - Mathf.SmoothStep(0, 1, (t - 7f) / 1f));
                    if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset)
                        UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(view, new UniversalRenderPipeline.SingleCameraRequest { destination = Surface });
                    else { view.targetTexture = Surface; view.Render(); }
                }
                finally
                {
                    RavenAuraFeature.Portrait = default;
                    RenderSettings.sun = sun;
                    stage.SetActive(false);
                }
            }

            public void Dispose()
            {
                view.targetTexture = null;
                Surface.Release();
                Destroy(Surface);
                Destroy(stage);
            }
        }
    }
}
