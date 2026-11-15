using DarkFantasy.Rendering;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace DarkFantasy
{
    public sealed class CreaturePenControls : MonoBehaviour
    {
        [SerializeField] private Camera view;
        [SerializeField] private TextMesh label;
        [SerializeField] private Animator animator;
        [SerializeField] private Animation legacy;
        [SerializeField] private RavenFlightLabPreview raven;
        [SerializeField] private AnimationClip[] clips;

        private PlayableGraph graph;
        private AnimationClipPlayable playable;
        private int selection;
        private bool playing = true;
        private float elapsed, sampledAt = -1;
        private Vector3 ravenStart;
        private Quaternion ravenRotation;
        private int Count => clips.Length + (raven ? 1 : 0);
        private bool Flight => raven && selection == 0;

        public void Configure(Camera camera, TextMesh namePlate, GameObject model, AnimationClip[] available)
        {
            view = camera;
            label = namePlate;
            animator = model.GetComponentInChildren<Animator>(true);
            legacy = model.GetComponentInChildren<Animation>(true);
            raven = model.GetComponent<RavenFlightLabPreview>();
            clips = available;
        }

        private void Start()
        {
            label.GetComponent<Renderer>().enabled = false;
            if (raven)
            {
                ravenStart = raven.transform.position;
                ravenRotation = raven.transform.rotation;
                raven.enabled = false;
                raven.ApplyTime(0);
            }
            Select(0);
        }

        public void Select(int delta)
        {
            if (Count == 0) return;
            if (graph.IsValid()) graph.Destroy();
            selection = (selection + Count + delta) % Count;
            elapsed = 0;
            sampledAt = -1;
            if (Flight)
            {
                raven.ApplyTime(0);
                return;
            }
            if (raven) raven.transform.SetPositionAndRotation(ravenStart, ravenRotation);
            var clip = clips[selection - (raven ? 1 : 0)];
            if (clip.legacy && legacy)
            {
                legacy.Stop();
            }
            else if (animator)
            {
                graph = PlayableGraph.Create("Creature pen: " + label.text);
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                playable = AnimationClipPlayable.Create(graph, clip);
                playable.SetApplyFootIK(false);
                var output = AnimationPlayableOutput.Create(graph, "Review", animator);
                output.SetSourcePlayable(playable);
                graph.Play();
            }
            Sample();
        }

        public void Toggle()
        {
            if (Count != 0) playing = !playing;
        }

        private void Update()
        {
            if (!playing || Count == 0) return;
            elapsed += Time.deltaTime;
            if (Flight) raven.ApplyTime(elapsed);
            else Sample();
        }

        private void Sample()
        {
            var clip = clips[selection - (raven ? 1 : 0)];
            float time = RavenFlightLabPreview.QuantizedPoseTime(elapsed, clip.length, true);
            if (time == sampledAt) return;
            sampledAt = time;
            if (graph.IsValid())
            {
                playable.SetTime(time);
                graph.Evaluate(0);
            }
            else if (legacy) clip.SampleAnimation(legacy.gameObject, time);
        }

        private void OnGUI()
        {
            var viewport = view.WorldToViewportPoint(label.transform.position);
            if (viewport.z <= 0 || viewport.x < .04f || viewport.x > .96f || viewport.y < .035f || viewport.y > .96f)
                return;
            if (view.TryGetComponent<CreaturePensCamera>(out var navigation) && !navigation.IsOverview)
            {
                var nearest = view.transform.position;
                nearest.y = label.transform.position.y;
                if ((nearest - label.transform.position).sqrMagnitude > 42 || Cursor.lockState == CursorLockMode.Locked) return;
            }
            var rect = new Rect(0, 0, Screen.width, Screen.height);
            if (view.TryGetComponent<ReadablePixelCanvas>(out var pixels) && pixels.TryGetDisplayRect(out var display))
                rect = display;
            float width = Mathf.Min(190, rect.width * .24f);
            float x = rect.x + viewport.x * rect.width - width / 2;
            float y = Screen.height - rect.y - viewport.y * rect.height - 25;
            var caption = Count == 0 ? "No clips" : Flight ? "Flight route" :
                label.text == "Horse" ? "Walk" : label.text == "Frank" ? "Walk" : clips[selection - (raven ? 1 : 0)].name.Replace("_", " ");
            if (caption.Length > 18) caption = caption.Substring(0, 17) + "…";
            GUI.Box(new Rect(x, y, width, 49), $"{label.text}  ·  {caption}");
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && Count > 1;
            if (GUI.Button(new Rect(x + 4, y + 23, 28, 22), "◀")) Select(-1);
            if (GUI.Button(new Rect(x + width - 32, y + 23, 28, 22), "▶")) Select(1);
            GUI.enabled = enabled && Count > 0;
            if (GUI.Button(new Rect(x + 35, y + 23, width - 70, 22), playing && Count > 0 ? "Stop" : "Play")) Toggle();
            GUI.enabled = enabled;
        }

        private void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }
    }
}
