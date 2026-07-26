using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

namespace DarkFantasy
{
    /// <summary>
    /// Throwaway harness for eyeballing animation clips: number keys 1-9 play the clip in
    /// the matching slot. Deliberately drives the Animator through a Playable graph instead
    /// of an AnimatorController, so testing a clip costs no state machine and no asset.
    /// Delete this component once the real controller exists.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class AnimationTester : MonoBehaviour
    {
        [Header("Clips")]
        [Tooltip("Slot 0 is key 1, slot 1 is key 2, and so on. Plays on start from slot 0.")]
        [SerializeField] private AnimationClip[] clips = new AnimationClip[0];

        [Header("Debug")]
        [SerializeField] private bool showOverlay = true;

        private Animator animator;
        private PlayableGraph graph;
        private AnimationClipPlayable current;
        private int currentIndex = -1;

        private void Awake()
        {
            animator = GetComponent<Animator>();
        }

        private void OnEnable()
        {
            graph = PlayableGraph.Create("AnimationTester");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            AnimationPlayableOutput.Create(graph, "Output", animator);

            if (clips.Length > 0)
            {
                Play(0);
            }
        }

        private void OnDisable()
        {
            // Fast play mode keeps statics and native graphs alive between sessions;
            // an undestroyed graph leaks and warns on the next play.
            if (graph.IsValid())
            {
                graph.Destroy();
            }
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            for (int i = 0; i < clips.Length && i < 9; i++)
            {
                var key = (Key)((int)Key.Digit1 + i);
                if (keyboard[key].wasPressedThisFrame)
                {
                    Play(i);
                }
            }

            if (keyboard.rKey.wasPressedThisFrame && currentIndex >= 0)
            {
                Play(currentIndex);
            }
        }

        private void Play(int index)
        {
            if (index < 0 || index >= clips.Length || clips[index] == null || !graph.IsValid())
            {
                return;
            }

            if (current.IsValid())
            {
                graph.DestroyPlayable(current);
            }

            current = AnimationClipPlayable.Create(graph, clips[index]);
            var output = (AnimationPlayableOutput)graph.GetOutput(0);
            output.SetSourcePlayable(current);
            currentIndex = index;
            graph.Play();
        }

        private void OnGUI()
        {
            if (!showOverlay)
            {
                return;
            }

            float height = 34f + (clips.Length * 18f);
            GUI.Box(new Rect(10f, 200f, 260f, height), "Animations (R to replay)");
            for (int i = 0; i < clips.Length && i < 9; i++)
            {
                string name = clips[i] != null ? clips[i].name : "<empty>";
                string mark = i == currentIndex ? "> " : "  ";
                GUI.Label(new Rect(20f, 222f + (i * 18f), 240f, 20f), $"{mark}{i + 1}  {name}");
            }
        }
    }
}
