using DarkFantasy.UI;
using Bindings = DarkFantasy.UI.ControlBindings;
using System;
using DarkFantasy.Equipment;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Checks
{
    public enum DicePresentationPhase { Idle, ClosingEyes, Rolling, Result, OpeningEyes }

    [DisallowMultipleComponent]
    public sealed class ImmersiveDiceCheck : MonoBehaviour
    {
        [Header("Timing")]
        [SerializeField, Min(.05f)] private float closeSeconds = .45f;
        [SerializeField, Min(.1f)] private float rollSeconds = 1.7f;
        [SerializeField, Min(.1f)] private float resultSeconds = 2.1f;
        [SerializeField, Min(.05f)] private float openSeconds = .55f;
        [Header("Local input")]
        [Tooltip("Only local input readers. Never disable networking, physics, or this presenter. Existing enabled states are restored on every exit.")]
        [SerializeField] private Behaviour[] inputReaders = Array.Empty<Behaviour>();
        [Header("Presentation")]
        [SerializeField] private Color ink = new Color(.85f, .77f, .60f);
        [SerializeField] private Color successColor = new Color(.55f, .78f, .58f);
        [SerializeField] private Color failureColor = new Color(.85f, .42f, .37f);
        private bool[] readerStates;
        private CursorLockMode oldLock;
        private bool oldVisible;
        private bool ownsInput;
        private float elapsed;
        private Characteristic characteristic;
        private DiceCheckResult result;
        private Action<DiceCheckResult> completed;
        private UiOverlaySurface view;
        private int lineIndex;
        private Vector2 dieCenter;
        private float dieRotation;
        public bool IsPresenting { get; private set; }
        public DiceCheckResult LastResult => result;
        public DicePresentationPhase Phase => IsPresenting ? PhaseAt(elapsed, closeSeconds, rollSeconds, resultSeconds, openSeconds) : DicePresentationPhase.Idle;
        public event Action<bool> StrainChanged;

        public static DicePresentationPhase PhaseAt(float time, float close, float roll, float hold, float open)
        {
            if (time < 0) return DicePresentationPhase.Idle;
            if (time < close) return DicePresentationPhase.ClosingEyes;
            if (time < close + roll) return DicePresentationPhase.Rolling;
            if (time < close + roll + hold) return DicePresentationPhase.Result;
            if (time < close + roll + hold + open) return DicePresentationPhase.OpeningEyes;
            return DicePresentationPhase.Idle;
        }

        public static float LidClosure(float time, float close, float roll, float hold, float open)
        {
            if (time <= 0) return 0;
            if (time < close) return Mathf.SmoothStep(0, 1, time / Mathf.Max(.01f, close));
            if (time < close + roll + hold) return 1;
            return 1 - Mathf.SmoothStep(0, 1, (time - close - roll - hold) / Mathf.Max(.01f, open));
        }

        // A result arrives before animation. Animation and cancellation can never reroll or mutate gameplay.
        public bool TryPresent(Characteristic stat, DiceCheckResult resolved, Action<DiceCheckResult> onFinished = null)
        {
            if (DarkFantasy.EventFocus.PlayerActionLocks.Blocks(this) || !isActiveAndEnabled || IsPresenting || (int)stat < 0 || (int)stat > 5 || resolved.Natural < 1 || resolved.Natural > 20) return false;
            characteristic = stat; result = resolved; completed = onFinished; elapsed = 0;
            CaptureInput(); IsPresenting = true;
            try { StrainChanged?.Invoke(true); }
            catch { Cancel(); throw; }
            UiAudio.Play(UiCue.Open, .25f);
            return true;
        }

        public void SetInputReaders(params Behaviour[] readers)
        {
            if (IsPresenting) throw new InvalidOperationException("Input readers cannot change during a check.");
            inputReaders = readers == null ? Array.Empty<Behaviour>() : (Behaviour[])readers.Clone();
        }

        private void CaptureInput()
        {
            oldLock = Cursor.lockState; oldVisible = Cursor.visible; ownsInput = true;
            readerStates = new bool[inputReaders.Length];
            for (int i = 0; i < inputReaders.Length; i++)
            {
                var reader = inputReaders[i];
                if (reader == null || reader == this) continue;
                // Duplicate readers must not overwrite their original state with the disabled state.
                bool duplicate = false;
                for (int j = 0; j < i; j++) if (inputReaders[j] == reader) { duplicate = true; break; }
                if (duplicate) continue;
                readerStates[i] = reader.enabled; reader.enabled = false;
            }
            Cursor.lockState = CursorLockMode.None; Cursor.visible = false;
        }

        private void RestoreInput()
        {
            if (!ownsInput) return;
            ownsInput = false;
            for (int i = 0; i < inputReaders.Length; i++)
            {
                var reader = inputReaders[i];
                if (reader == null || reader == this) continue;
                bool duplicate = false;
                for (int j = 0; j < i; j++) if (inputReaders[j] == reader) { duplicate = true; break; }
                if (!duplicate) reader.enabled = readerStates[i];
            }
            Cursor.lockState = oldLock; Cursor.visible = oldVisible;
        }

        private void Update()
        {
            if (!IsPresenting) return;
            if (Keyboard.current != null && Keyboard.current[Bindings.Back].wasPressedThisFrame) { OpenEyesEarly(); return; }
            var previous = Phase;
            elapsed += Time.unscaledDeltaTime;
            if (Phase == DicePresentationPhase.Rolling && previous != DicePresentationPhase.Rolling)
                UiAudio.Play(UiCue.RevealSector, .22f);
            if (Phase == DicePresentationPhase.Result && previous != DicePresentationPhase.Result)
                UiAudio.Play(result.Success ? UiCue.Result : UiCue.Denied, .26f);
            if (Phase == DicePresentationPhase.Idle) Finish(true);
        }

        // Accepted outcomes are never discarded: even teardown restores input before delivery.
        public void Cancel() => Finish(true);
        public void OpenEyesEarly()
        {
            if (IsPresenting && Phase != DicePresentationPhase.OpeningEyes)
            {
                elapsed = closeSeconds + rollSeconds + resultSeconds;
                UiAudio.Play(UiCue.Back, .2f);
            }
        }
        private void Finish(bool notifyCompletion)
        {
            if (!IsPresenting) { RestoreInput(); return; }
            IsPresenting = false;
            view?.Hide();
            var callback = completed; var finishedResult = result; completed = null;
            RestoreInput();
            try { StrainChanged?.Invoke(false); }
            finally { if (notifyCompletion) callback?.Invoke(finishedResult); }
        }
        private void OnDisable() => Cancel();
        private void OnDestroy() { RestoreInput(); view?.Dispose(); }
        private void OnApplicationFocus(bool focus) { if (!focus) Cancel(); }
        private void OnValidate()
        {
            closeSeconds = SafeDuration(closeSeconds, .45f); rollSeconds = SafeDuration(rollSeconds, 1.7f);
            resultSeconds = SafeDuration(resultSeconds, 2.1f); openSeconds = SafeDuration(openSeconds, .55f);
        }
        private static float SafeDuration(float value, float fallback) => float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Max(.05f, value);

        private void LateUpdate()
        {
            if (!IsPresenting) { view?.Hide(); return; }
            view ??= new UiOverlaySurface("Characteristic check", 2200);
            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            var origin = new Vector2((Screen.width - 1280 * scale) / 2, (Screen.height - 720 * scale) / 2);
            view.Begin(scale, origin);
            float closure = LidClosure(elapsed, closeSeconds, rollSeconds, resultSeconds, openSeconds);
            float lidHeight = Screen.height / scale * .5f * closure;
            view.Graphic("Upper lid", new Rect(-origin.x/scale, -origin.y/scale, Screen.width/scale, lidHeight+1), Color.black);
            view.Graphic("Lower lid", new Rect(-origin.x/scale, (Screen.height-origin.y)/scale-lidHeight-1, Screen.width/scale, lidHeight+1), Color.black);
            if (Phase == DicePresentationPhase.Rolling || Phase == DicePresentationPhase.Result)
            {
                bool rolling = Phase == DicePresentationPhase.Rolling;
                view.Label("Characteristic", new Rect(200,65,880,45), StatName(characteristic), "Body27", false, TextAnchor.MiddleCenter, ink);
                lineIndex=0; dieRotation=0;
                DrawStatIcon(new Vector2(640,150), characteristic);
                view.Label("Prompt", new Rect(200,193,880,35), rolling ? "Соберись… Вспомни, как это делается." : "Мысль обрела форму.", "Body20", false, TextAnchor.MiddleCenter, ink);
                float progress=Mathf.Clamp01((elapsed-closeSeconds)/rollSeconds);
                dieRotation=rolling ? (1-progress)*(1-progress)*580 : 0;
                dieCenter=new Vector2(640+(rolling ? Mathf.Sin(progress*24)*(1-progress)*20 : 0),350);
                DrawDie(dieCenter,92);
                dieRotation=0;
                int face=rolling ? 1+((int)((elapsed-closeSeconds)*18)%20) : result.Natural;
                view.Label("Face", new Rect(dieCenter.x-90,dieCenter.y-59,180,118), face.ToString(), "Body72", false, TextAnchor.MiddleCenter, ink);
                view.Label("Difficulty", new Rect(200,465,880,35), "Сложность "+result.Difficulty, "Body20", false, TextAnchor.MiddleCenter, ink);
                if (!rolling)
                {
                    view.Label("Calculation", new Rect(200,510,880,40), result.Natural+" "+(result.Modifier>=0 ? "+ " : "− ")+Math.Abs((long)result.Modifier)+" = "+result.Total, "Body27", false, TextAnchor.MiddleCenter, ink);
                    view.Label("Result", new Rect(200,563,880,45), result.Success ? "УСПЕХ" : "НЕУДАЧА", "Body27", false, TextAnchor.MiddleCenter, result.Success ? successColor : failureColor);
                }
                view.Hint("Open eyes", new Rect(510,658,300,30), Bindings.Name(Bindings.Back), "Открыть глаза");
            }
            view.End();
        }

        public static string StatName(Characteristic stat)
        {
            switch (stat)
            {
                case Characteristic.Strength: return "СИЛА";
                case Characteristic.Dexterity: return "ЛОВКОСТЬ";
                case Characteristic.Constitution: return "ТЕЛОСЛОЖЕНИЕ";
                case Characteristic.Intelligence: return "ИНТЕЛЛЕКТ";
                case Characteristic.Wisdom: return "МУДРОСТЬ";
                case Characteristic.Charisma: return "ХАРИЗМА";
                default: return "";
            }
        }
        private void Line(Vector2 a, Vector2 b, float thickness = 2)
        {
            if (dieRotation != 0)
            {
                var turn=Quaternion.Euler(0,0,dieRotation);
                a=dieCenter+(Vector2)(turn*(Vector3)(a-dieCenter));
                b=dieCenter+(Vector2)(turn*(Vector3)(b-dieCenter));
            }
            var delta=b-a;
            // Overlay coordinates run downward; the RectTransform's local angle runs upward.
            view.Graphic("Line "+lineIndex++, new Rect(a.x,a.y,delta.magnitude,thickness), ink,
                -Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
        }
        private void DrawDie(Vector2 c, float r)
        {
            var top = c + new Vector2(0, -r); var bottom = c + new Vector2(0, r);
            var a = c + new Vector2(-r * .87f, -r * .5f); var b = c + new Vector2(r * .87f, -r * .5f);
            var d = c + new Vector2(-r * .87f, r * .5f); var e = c + new Vector2(r * .87f, r * .5f);
            Line(top, a); Line(top, b); Line(a, d); Line(b, e); Line(d, bottom); Line(e, bottom);
            Line(a, b); Line(a, bottom); Line(b, bottom); Line(top, d); Line(top, e); Line(d, e);
        }
        private void DrawStatIcon(Vector2 c, Characteristic stat)
        {
            // Six original line symbols: arm, arrow, shield, branching mind, eye, speaking face.
            if (stat == Characteristic.Charisma)
            {
                Line(c + new Vector2(-17,-18), c + new Vector2(8,-18)); Line(c + new Vector2(8,-18), c + new Vector2(15,3));
                Line(c + new Vector2(15,3), c + new Vector2(5,3)); Line(c + new Vector2(5,3), c + new Vector2(5,20));
                Line(c + new Vector2(5,20), c + new Vector2(-17,20)); Line(c + new Vector2(-17,20), c + new Vector2(-17,-18));
                Line(c + new Vector2(22,-5), c + new Vector2(34,-11)); Line(c + new Vector2(23,6), c + new Vector2(38,6));
            }
            else if (stat == Characteristic.Wisdom)
            {
                Line(c + Vector2.left*32,c + Vector2.up*18); Line(c + Vector2.up*18,c + Vector2.right*32);
                Line(c + Vector2.right*32,c + Vector2.down*18); Line(c + Vector2.down*18,c + Vector2.left*32);
                view.Graphic("Eye pupil", new Rect(c.x-5,c.y-5,10,10), ink);
            }
            else if (stat == Characteristic.Intelligence)
            {
                Line(c+Vector2.down*23,c); Line(c,c+new Vector2(-23,-17)); Line(c,c+new Vector2(23,-17));
                Line(c,c+Vector2.up*24); Line(c+new Vector2(-23,-17),c+new Vector2(-23,0)); Line(c+new Vector2(23,-17),c+new Vector2(23,0));
            }
            else if (stat == Characteristic.Constitution)
            {
                Line(c+new Vector2(-22,-22),c+new Vector2(22,-22)); Line(c+new Vector2(-22,-22),c+new Vector2(-18,10));
                Line(c+new Vector2(22,-22),c+new Vector2(18,10)); Line(c+new Vector2(-18,10),c+new Vector2(0,25)); Line(c+new Vector2(18,10),c+new Vector2(0,25));
            }
            else if (stat == Characteristic.Dexterity)
            {
                Line(c+new Vector2(-28,20),c+new Vector2(26,-20)); Line(c+new Vector2(26,-20),c+new Vector2(7,-18)); Line(c+new Vector2(26,-20),c+new Vector2(20,0));
            }
            else
            {
                Line(c+new Vector2(-25,20),c+new Vector2(24,20),4); Line(c+new Vector2(24,20),c+new Vector2(19,-17),4);
                Line(c+new Vector2(19,-17),c+new Vector2(1,-17),4); Line(c+new Vector2(1,-17),c+new Vector2(1,2),4); Line(c+new Vector2(1,2),c+new Vector2(-25,20),4);
            }
        }
    }
}
