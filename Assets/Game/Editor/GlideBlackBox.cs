using System.Reflection;
using DarkFantasy.Locomotion;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Flight recorder for the one bug that keeps coming back wearing new causes: a zombie whose
    /// BODY moves while its FEET stop — "зомби просто едут".
    ///
    /// It has now been chased three times to three different mechanisms (mid-play domain reload,
    /// dead Update callbacks, and at least one still-unidentified path that pierces the reload
    /// lock), and every hunt burned a play session on guessing. This box ends the guessing: it
    /// runs on <see cref="EditorApplication.update"/> — the editor's own pump, which no scene
    /// state, dead MonoBehaviour callback or half-broken domain can silence — samples every rig
    /// twice a second, and the moment a body has travelled while its feet have not, it prints a
    /// VERDICT naming the failure class, with the full state dump attached:
    ///
    /// <list type="bullet">
    /// <item>callbacks dead (LateUpdate not entered for many frames) — the reload class;</item>
    /// <item>guard early-return (entered but never passed the guards) — source/metrics/bones died;</item>
    /// <item>pipeline running yet feet frozen — planner-state class: the dump's Hanging/grounded
    /// flags say whether the planter hung the feet (ground contact lost) or stalled.</item>
    /// </list>
    ///
    /// One verdict per episode per rig, re-armed when the rig walks again, so a long session
    /// cannot flood the console.
    /// </summary>
    [InitializeOnLoad]
    public static class GlideBlackBox
    {
        private const float SampleInterval = 0.5f;

        /// <summary>Body travel within one window that counts as "moving". At walk speed one
        /// window covers ~0.6 m; 0.25 also catches slow drifts.</summary>
        private const float BodyMoved = 0.25f;

        /// <summary>Feet travel below this while the body moved is "frozen": planted feet move
        /// in steps of at least a step interval (~0.14 m scaled), so 0.05 separates a genuinely
        /// dead foot from a slow gait.</summary>
        private const float FeetFroze = 0.05f;

        private struct Track
        {
            public Vector3 Body;
            public Vector3 LeftFoot;
            public Vector3 RightFoot;
            public bool Reported;

            /// <summary>Consecutive gliding windows. One window (half a second) is what a single
            /// honest debounced replant at a level change looks like from this coarse sampling;
            /// a real glide holds for seconds. Two in a row before shouting.</summary>
            public int GlidingWindows;
        }

        private static readonly System.Collections.Generic.Dictionary<int, Track> tracks = new();
        private static double nextSample;
        private static FieldInfo sourceField;
        private static FieldInfo plannerField;
        private static FieldInfo legWeightField;

        static GlideBlackBox()
        {
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isPaused)
            {
                if (tracks.Count > 0)
                {
                    tracks.Clear();
                }

                return;
            }

            if (EditorApplication.timeSinceStartup < nextSample)
            {
                return;
            }

            nextSample = EditorApplication.timeSinceStartup + SampleInterval;

            foreach (ProceduralRig rig in Object.FindObjectsByType<ProceduralRig>(FindObjectsSortMode.None))
            {
                Sample(rig);
            }
        }

        private static void Sample(ProceduralRig rig)
        {
            Animator animator = rig.GetComponentInChildren<Animator>();
            // UHPA temporarily detaches the humanoid avatar while owning the generic stream.
            if (!rig.enabled || animator == null || !animator.isHuman) return;
            Transform left = animator != null ? DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.LeftFoot) : null;
            Transform right = animator != null ? DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightFoot) : null;
            if (left == null || right == null)
            {
                return;
            }

            int id = rig.GetEntityId().GetHashCode();
            sourceField ??= typeof(ProceduralRig).GetField("source", BindingFlags.NonPublic | BindingFlags.Instance);
            var source = sourceField?.GetValue(rig) as ILocomotionSource ?? rig.GetComponent<ILocomotionSource>();
            if (source != null && !source.IsGrounded)
            {
                tracks.Remove(id);
                return;
            }
            Vector3 body = rig.transform.position;

            if (!tracks.TryGetValue(id, out Track last))
            {
                tracks[id] = new Track { Body = body, LeftFoot = left.position, RightFoot = right.position };
                return;
            }

            float bodyTravel = Vector3.Distance(body, last.Body);
            float feetTravel = Mathf.Max(
                Vector3.Distance(left.position, last.LeftFoot),
                Vector3.Distance(right.position, last.RightFoot));

            // Feet ride the body when frozen, so compare RELATIVE travel: a foot glued to the
            // skeleton moves exactly as far as the body does; a stepping foot moves differently
            // (a planted one holds still in world, a swinging one overtakes).
            float relativeFeet = Mathf.Abs(feetTravel - bodyTravel);

            bool gliding = bodyTravel > BodyMoved && relativeFeet < FeetFroze;
            last.GlidingWindows = gliding ? last.GlidingWindows + 1 : 0;

            if (last.GlidingWindows >= 2 && !last.Reported)
            {
                Report(rig, bodyTravel, relativeFeet);
                last.Reported = true;
            }
            else if (!gliding && last.Reported)
            {
                last.Reported = false;
                Debug.LogWarning($"[GlideBlackBox] {rig.gameObject.name}: ноги снова живые.");
            }

            last.Body = body;
            last.LeftFoot = left.position;
            last.RightFoot = right.position;
            tracks[id] = last;
        }

        private static void Report(ProceduralRig rig, float bodyTravel, float relativeFeet)
        {
            sourceField ??= typeof(ProceduralRig).GetField("source", BindingFlags.NonPublic | BindingFlags.Instance);
            plannerField ??= typeof(ProceduralRig).GetField("planner", BindingFlags.NonPublic | BindingFlags.Instance);
            legWeightField ??= typeof(ProceduralRig).GetField("legWeight", BindingFlags.NonPublic | BindingFlags.Instance);

            object source = sourceField?.GetValue(rig);
            var planner = plannerField?.GetValue(rig) as FootPlanner;
            object legWeight = legWeightField?.GetValue(rig);

            int frame = Time.frameCount;
            int callbackAge = frame - rig.LastCallbackFrame;
            int activeAge = frame - rig.LastActiveFrame;

            string verdict;
            if (rig.LastCallbackFrame < 0 || callbackAge > 5)
            {
                verdict = "КЛАСС A — Unity не зовёт LateUpdate у рига (возраст "
                          + callbackAge + " кадров): reload или убитые колбэки. Сессия не лечится, выходи из play.";
            }
            else if (rig.LastActiveFrame < 0 || activeAge > 5)
            {
                verdict = "КЛАСС B — LateUpdate заходит, но гарды не пускают (возраст "
                          + activeAge + " кадров): умер source/metrics/hipsBone. Смотри дамп.";
            }
            else
            {
                verdict = "КЛАСС C — риг работает, а ноги стоят: планировщик. Смотри Hanging/grounded в дампе.";
            }

            ILocomotionSource src = source as ILocomotionSource ?? rig.GetComponent<ILocomotionSource>();
            string grounded = src != null ? src.IsGrounded.ToString() : "?";

            Debug.LogError(
                $"[GlideBlackBox] {rig.gameObject.name} ЕДЕТ: тело прошло {bodyTravel:F2} м за пол-секунды, "
                + $"ноги относительно тела — {relativeFeet:F3} м.\n{verdict}\n"
                + $"  frame={frame} callback={rig.LastCallbackFrame} active={rig.LastActiveFrame}\n"
                + $"  source={(source == null ? "NULL" : source.GetType().Name)}  legWeight={legWeight}\n"
                + $"  planner: {(planner == null ? "NULL" : $"Hanging={planner.Hanging} L={planner.Left.Position:F2} sw={planner.Left.Swinging} R={planner.Right.Position:F2} sw={planner.Right.Swinging} phase={planner.GaitPhase:F2}")}\n"
                + $"  grounded={grounded}  enabled={rig.enabled}  activeInHierarchy={rig.gameObject.activeInHierarchy}",
                rig);
        }
    }
}
