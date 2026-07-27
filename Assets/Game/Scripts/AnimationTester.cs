using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

namespace DarkFantasy
{
    /// <summary>
    /// Throwaway harness for eyeballing animation clips and picking a pose frequency.
    /// Number keys 1-9 play the clip in the matching slot of the current page, Q/E turn the
    /// page, arrows change the pose fps. Deliberately drives the Animator through a Playable
    /// graph instead of an AnimatorController, so testing a clip costs no state machine and
    /// no asset. Delete this component once the real controller exists.
    ///
    /// The fps stepping here is a *chooser*, not the shipping path: it quantises the pose at
    /// runtime, which would break OnAnimatorIK once foot IK lands. Once a value is picked,
    /// bake it into the clips in Blender (design/11-animations.md, decision 1).
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class AnimationTester : MonoBehaviour
    {
        private const int PageSize = 9;

        [Header("Clips")]
        [Tooltip("Slot 0 is key 1, slot 1 is key 2, and so on. Plays on start from slot 0.")]
        [SerializeField] private AnimationClip[] clips = new AnimationClip[0];

        [Header("Pose frequency")]
        [Tooltip("Pose sampling rates to cycle with left/right arrows. 0 means unquantised.")]
        [SerializeField] private int[] fpsPresets = { 0, 8, 10, 12, 15, 24 };
        [SerializeField] private int fpsPresetIndex = 3;

        [Header("Debug")]
        [SerializeField] private bool showOverlay = true;

        private Animator animator;
        private PlayableGraph graph;
        private AnimationClipPlayable current;
        private int currentIndex = -1;
        private int page;
        private double elapsed;
        private bool paused;

        private int PoseFps => fpsPresets.Length == 0 ? 0 : fpsPresets[Mathf.Clamp(fpsPresetIndex, 0, fpsPresets.Length - 1)];

        private int PageCount => clips.Length == 0 ? 1 : ((clips.Length - 1) / PageSize) + 1;

        private void Awake()
        {
            animator = GetComponent<Animator>();
        }

        private void OnEnable()
        {
            graph = PlayableGraph.Create("AnimationTester");
            // Manual: the graph never advances itself, Update below decides which pose time to
            // evaluate. That is what makes the fps stepping possible without touching speed.
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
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
            ReadInput();
            Evaluate();
        }

        private void ReadInput()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            for (int slot = 0; slot < PageSize; slot++)
            {
                var key = (Key)((int)Key.Digit1 + slot);
                if (keyboard[key].wasPressedThisFrame)
                {
                    Play((page * PageSize) + slot);
                }
            }

            if (keyboard.eKey.wasPressedThisFrame)
            {
                page = (page + 1) % PageCount;
            }

            if (keyboard.qKey.wasPressedThisFrame)
            {
                page = (page + PageCount - 1) % PageCount;
            }

            if (keyboard.rightArrowKey.wasPressedThisFrame)
            {
                fpsPresetIndex = (fpsPresetIndex + 1) % fpsPresets.Length;
            }

            if (keyboard.leftArrowKey.wasPressedThisFrame)
            {
                fpsPresetIndex = (fpsPresetIndex + fpsPresets.Length - 1) % fpsPresets.Length;
            }

            if (keyboard.downArrowKey.wasPressedThisFrame)
            {
                Play(currentIndex + 1);
            }

            if (keyboard.upArrowKey.wasPressedThisFrame)
            {
                Play(currentIndex - 1);
            }

            if (keyboard.rKey.wasPressedThisFrame)
            {
                elapsed = 0d;
            }

            if (keyboard.spaceKey.wasPressedThisFrame)
            {
                paused = !paused;
            }
        }

        private void Evaluate()
        {
            if (!current.IsValid() || !graph.IsValid())
            {
                return;
            }

            if (!paused)
            {
                elapsed += Time.deltaTime;
            }

            AnimationClip clip = clips[currentIndex];
            double time = elapsed;
            if (clip.isLooping && clip.length > 0f)
            {
                time %= clip.length;
            }

            int fps = PoseFps;
            if (fps > 0)
            {
                // Floor, not round: the pose must hold for the whole step, otherwise the
                // stepping reads as jitter instead of a lower frame rate.
                time = Mathf.Floor((float)(time * fps)) / fps;
            }

            current.SetTime(time);
            graph.Evaluate();
        }

        private void Play(int index)
        {
            if (clips.Length == 0 || !graph.IsValid())
            {
                return;
            }

            index = ((index % clips.Length) + clips.Length) % clips.Length;
            if (clips[index] == null)
            {
                return;
            }

            if (current.IsValid())
            {
                graph.DestroyPlayable(current);
            }

            current = AnimationClipPlayable.Create(graph, clips[index]);
            current.SetSpeed(0d); // time comes from Evaluate, never from the graph clock
            var output = (AnimationPlayableOutput)graph.GetOutput(0);
            output.SetSourcePlayable(current);
            currentIndex = index;
            page = index / PageSize;
            elapsed = 0d;
        }

        private void OnGUI()
        {
            if (!showOverlay)
            {
                return;
            }

            int first = page * PageSize;
            int shown = Mathf.Min(PageSize, clips.Length - first);
            float height = 76f + (shown * 18f);
            GUI.Box(new Rect(10f, 200f, 300f, height), $"Animations  ({page + 1}/{PageCount})");

            int fps = PoseFps;
            GUI.Label(new Rect(20f, 222f, 280f, 20f), $"pose fps: {(fps == 0 ? "off (per frame)" : fps.ToString())}   {(paused ? "[paused]" : string.Empty)}");
            GUI.Label(new Rect(20f, 240f, 280f, 20f), "←→ fps   ↑↓ clip   Q/E page   R restart   Space");

            for (int slot = 0; slot < shown; slot++)
            {
                int index = first + slot;
                string name = clips[index] != null ? clips[index].name : "<empty>";
                string mark = index == currentIndex ? "> " : "  ";
                GUI.Label(new Rect(20f, 266f + (slot * 18f), 280f, 20f), $"{mark}{slot + 1}  {name}");
            }
        }
    }
}
