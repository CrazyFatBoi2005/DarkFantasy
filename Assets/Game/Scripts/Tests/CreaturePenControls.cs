using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace DarkFantasy
{
    public sealed class CreaturePenControls : MonoBehaviour
    {
        [SerializeField] private TextMesh label;
        [SerializeField] private TextMesh clipLabel;
        [SerializeField] private Collider[] buttons;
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

        public void Configure(TextMesh namePlate, TextMesh currentClip, Collider[] worldButtons, GameObject model, AnimationClip[] available)
        {
            label = namePlate;
            clipLabel = currentClip;
            buttons = worldButtons;
            animator = model.GetComponentInChildren<Animator>(true);
            legacy = model.GetComponentInChildren<Animation>(true);
            raven = model.GetComponent<RavenFlightLabPreview>();
            clips = available;
        }

        private void Start()
        {
            if (raven)
            {
                ravenStart = raven.transform.position;
                ravenRotation = raven.transform.rotation;
                raven.enabled = false;
                raven.ApplyTime(0);
            }
            Select(0);
            RefreshPanel();
        }

        public void Select(int delta)
        {
            if (Count == 0) return;
            if (graph.IsValid()) graph.Destroy();
            selection = (selection + Count + delta) % Count;
            elapsed = 0;
            sampledAt = -1;
            RefreshPanel();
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
            if (Count == 0) return;
            playing = !playing;
            RefreshPanel();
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

        public bool Press(Collider hit)
        {
            int index = System.Array.IndexOf(buttons, hit);
            if (index < 0) return false;
            if (index == 1) Toggle();
            else if (Count > 1) Select(index == 0 ? -1 : 1);
            return true;
        }

        private void RefreshPanel()
        {
            clipLabel.text = Count == 0 ? "No clips" : Flight ? "Flight route" :
                label.text == "Horse" || label.text == "Frank" ? "Walk" :
                    clips[selection - (raven ? 1 : 0)].name.Replace("_", " ");
            if (clipLabel.text.Length > 22) clipLabel.text = clipLabel.text.Substring(0, 21) + "…";
            for (int i = 0; i < buttons.Length; i++)
            {
                var glyph = buttons[i].GetComponentInChildren<TextMesh>();
                glyph.color = (i == 1 ? Count > 0 : Count > 1)
                    ? new Color32(241, 230, 204, 255) : new Color32(133, 134, 126, 255);
                if (i == 1) glyph.text = playing && Count > 0 ? "STOP" : "PLAY";
            }
        }

        private void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }
    }
}
