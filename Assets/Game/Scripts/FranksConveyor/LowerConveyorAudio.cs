using System;
using System.Collections.Generic;
using DarkFantasy.Audio;
using DarkFantasy.Dialogue;
using UnityEngine;
using UnityEngine.Audio;

namespace DarkFantasy.FranksConveyor
{
    [DisallowMultipleComponent, RequireComponent(typeof(ConveyorLevel), typeof(LowerShiftEvents))]
    [DefaultExecutionOrder(100)]
    public sealed class LowerConveyorAudio : MonoBehaviour
    {
        private const string ResourcePath = "LowerConveyorAudio/";
        private const string Worker = "Old Worker";
        private const double FreshBeatSeconds = .32;
        private const int SheepSlot = 7;
        private static readonly int WalkState = Animator.StringToHash("Walk");
        private static readonly int TrotState = Animator.StringToHash("Trot");

        // Cargo order is part of the authored roster. Snapshot.Species is the editable manifest field.
        private enum Species { Owlbear, Cockatrice, RustMonster, BlinkDog, Basilisk, Sheep }
        private static readonly Species[] Roster =
        {
            Species.Owlbear, Species.Cockatrice, Species.RustMonster, Species.BlinkDog,
            Species.Basilisk, Species.Cockatrice, Species.BlinkDog, Species.Sheep
        };
        private static readonly float[] InspectionBeat = { .625f, .5f, .375f, .5f, .75f, .75f };
        private static readonly float[] PenBeat = { .8f, .68f, 1.25f, 1f, 1.04f, 1.25f };

        [Header("Lower shift diegetic anchors")]
        [SerializeField] private Transform bellPoint, carriagePoint, operatorPoint, inspectionPoint;
        [SerializeField] private Transform cataloguePoint, manifestPoint, latchPoint, signalPoint;
        [SerializeField] private Transform workerGlassPoint, liftLowerPoint;
        [SerializeField] private Transform[] penGatePoints;
        [SerializeField] private RuneFreightLift lift;
        [SerializeField] private AudioClip bellClip;
        [Header("Optional scene mixer routing")]
        [SerializeField] private AudioMixerGroup sfxMixer, voiceMixer;
        [SerializeField, Range(0f, 1f)] private float incidentAccent = .72f;

        private readonly Dictionary<string, AudioClip> clips = new();
        private readonly Dictionary<Transform, AudioSource> mechanisms = new();
        private readonly AudioSource[] creatureVoices = new AudioSource[Roster.Length];
        private readonly AudioSource[] footsteps = new AudioSource[Roster.Length];
        private readonly Animator[] rigs = new Animator[Roster.Length];
        private readonly double[] walkPhases = new double[Roster.Length];
        private readonly DialogueVoicePlayer workerVoice = new();
        private ConveyorLevel level;
        private LowerShiftEvents shift;
        private ConveyorSorting sorting;
        private readonly AudioSource[] wheelLoops = new AudioSource[2];
        private AudioSource incidentSource;
        private double guideTurnAt;
        private GameObject workerEmitter;
        private CargoSnapshot previous;
        private double previousTime, seededAt, lastWorkerAt, lastBellAt = double.NegativeInfinity;
        private bool seeded, muted, liftMoved, liftWasMoving;
        private int tapCount;
        private FarmAction lastPress, lastReject;
        private ManifestResult lastRejection;
        private double pressedAt = double.NegativeInfinity, rejectedAt = double.NegativeInfinity;
        private LowerShiftCue lastWorkerCue = LowerShiftCue.Stop, workerInstruction;

        private bool SessionAllowsAudio => level && level.HasSessionPlayer && !level.PartyFailurePlaying &&
            (level.CanTeach || level.Phase == ConveyorPhase.Escape);
        private static bool Audible => AudioListener.volume > 0f && !AudioListener.pause;

        private void Awake()
        {
            level = GetComponent<ConveyorLevel>();
            sorting = GetComponent<ConveyorSorting>();
            shift = GetComponent<LowerShiftEvents>();
            if (!sfxMixer)
            {
                // The shared mixer is optional on older farm revisions and is selected once when present.
                var mixer = Resources.Load<AudioMixer>("Audio/GameAudio");
                if (mixer)
                {
                    var groups = mixer.FindMatchingGroups("SFX");
                    if (groups.Length > 0) sfxMixer = groups[0];
                }
            }
        }

        private void OnEnable()
        {
            shift.Cue += ShiftCue;
            level.LocalStationPressed += Pressed;
            level.LocalStationResult += Result;
            level.StationAccepted += Accepted;
        }

        private void OnDisable()
        {
            shift.Cue -= ShiftCue;
            level.LocalStationPressed -= Pressed;
            level.LocalStationResult -= Result;
            level.StationAccepted -= Accepted;
            ResetPlayback();
        }

        private void OnDestroy()
        {
            foreach (var source in mechanisms.Values) if (source) Destroy(source.gameObject);
            foreach (var source in creatureVoices) if (source) Destroy(source.gameObject);
            foreach (var source in footsteps) if (source) Destroy(source.gameObject);
            foreach (var source in wheelLoops) if (source) Destroy(source.gameObject);
            if (incidentSource) Destroy(incidentSource.gameObject);
            if (workerEmitter) Destroy(workerEmitter);
        }

        /// <summary>Stops audio from the abandoned state and reseeds from the next live snapshot.</summary>
        public void ResetPlayback()
        {
            seeded = false;
            muted = false;
            tapCount = 0;
            liftMoved = liftWasMoving = false;
            Array.Fill(walkPhases, double.NaN);
            lastWorkerCue = LowerShiftCue.Stop;
            pressedAt = rejectedAt = lastBellAt = double.NegativeInfinity;
            StopVoices();
        }

        private void StopVoices()
        {
            foreach (var source in mechanisms.Values) if (source) source.Stop();
            foreach (var source in creatureVoices) if (source) source.Stop();
            foreach (var source in footsteps) if (source) source.Stop();
            foreach (var source in wheelLoops) if (source) source.Stop();
            if (incidentSource) incidentSource.Stop();
            workerVoice.Stop();
        }

        private void LateUpdate()
        {
            if (!SessionAllowsAudio)
            {
                if (seeded) ResetPlayback();
                return;
            }

            var cargo = level.CargoState;
            var now = ConveyorSorting.Clock;
            bool rewound = seeded && (cargo.Generation < previous.Generation ||
                (previous.Released & ~cargo.Released) != 0 || cargo.Index < previous.Index || now < previousTime - .1);
            if (rewound) ResetPlayback();
            if (seeded)
            {
                bool shouldMute = !Audible;
                if (shouldMute && !muted) StopVoices();
                muted = shouldMute;
                StopOutdatedWorkerLine(cargo);
                CargoAudio(cargo, now);
                GuideAudio(now);
                PenAudio(cargo, now);
                LiftAudio();
            }
            else
            {
                // NGO applies the current shift during spawn. Joined players should hear future transitions.
                seeded = true;
                seededAt = now;
                guideTurnAt = shift.State.GuideTurnAt;
                Array.Fill(walkPhases, double.NaN);
                liftWasMoving = lift && lift.IsMoving;
            }
            previous = cargo;
            previousTime = now;
        }

        private void CargoAudio(CargoSnapshot cargo, double now)
        {
            bool changed = cargo.Generation != previous.Generation || cargo.Motion != previous.Motion ||
                cargo.Started != previous.Started || cargo.Dock != previous.Dock;
            if (changed) CargoTransition(cargo, now);
            if (sorting)
            {
                for (int i = 0; i < wheelLoops.Length; i++) RollWheels(i, now);

                // Easing into a berth needs only the quiet docking catch. The harsh real brake is
                // reserved for a loaded operator-driven reversal or a close, last-second retarget.
                bool justStarted = Crossed(now, cargo.Started) || changed && cargo.Started <= now &&
                    now - cargo.Started <= FreshBeatSeconds && cargo.Started != previous.Started;
                if (justStarted && cargo.Motion is CargoMotion.Feeding or CargoMotion.Moving or CargoMotion.Departing or CargoMotion.Carried)
                {
                    var point = sorting.FreightSoundAnchor(cargo.Index & 1);
                    float threshold = sorting.FreightNominalSpeed * .45f;
                    if (cargo.Motion == CargoMotion.Moving && (cargo.EntryRailSpeed < -threshold ||
                        cargo.EntryRailSpeed > threshold && cargo.Ends - cargo.Started < .34))
                        Mechanism(point, "RailBrake", .94f, 23f);
                    else if (cargo.Motion != CargoMotion.Moving || Mathf.Abs(cargo.EntryRailSpeed) < .1f)
                        Mechanism(point, "CageStart", .43f, 15f);
                }
                else if (justStarted && cargo.Motion == CargoMotion.Docked && cargo.EntryRailSpeed < -sorting.FreightNominalSpeed * .45f)
                    Mechanism(sorting.FreightSoundAnchor(cargo.Index & 1), "RailBrake", .94f, 23f);
            }

            if (cargo.Index < 0 || cargo.Index >= Roster.Length) return;
            if (cargo.Motion == CargoMotion.Docked && cargo.AtInspection && cargo.InspectedAt > 0d)
            {
                Inspection(cargo, now);
                BarChallenge(cargo, now);
            }
            if (cargo.Motion == CargoMotion.Unloading)
            {
                if (Roster[cargo.Index] == Species.Cockatrice && Crossed(now, cargo.Started + .31))
                    AnimalShot(cargo.Index, "_Contact", .42f, true);
                if (Crossed(now, cargo.Started + (Roster[cargo.Index] == Species.Cockatrice ? .57 : .50)))
                    AnimalShot(cargo.Index, "_Contact", .49f, true);
                if (now >= cargo.Started + ConveyorCreaturePresentation.ReleaseReadySeconds)
                    WalkAudio(cargo.Index, .66f);
            }
            if (cargo.Motion == CargoMotion.Carried && cargo.Index == SheepSlot && cargo.Started > 0)
                Carrying(cargo, now);
        }

        private void CargoTransition(CargoSnapshot cargo, double now)
        {
            bool moving = IsMoving(cargo);
            bool moved = IsMoving(previous);
            if (cargo.Index >= 0 && cargo.Index < Roster.Length) walkPhases[cargo.Index] = double.NaN;
            if (previous.Index >= 0 && previous.Index < Roster.Length && previous.Motion == CargoMotion.Docked &&
                (moving || cargo.Motion == CargoMotion.Unloading || cargo.Index != previous.Index))
            {
                var voice = creatureVoices[previous.Index];
                if (voice) voice.Stop();
            }

            bool validStart = cargo.Started > 0d && now - cargo.Started <= FreshBeatSeconds;
            if (moving && cargo.Motion == CargoMotion.Moving && cargo.Dock != previous.Dock)
                Mechanism(operatorPoint, "LeverSeat", .75f, 8f);
            bool newPlacement = cargo.Generation != previous.Generation;
            if (cargo.Motion == CargoMotion.Docked && moved && !newPlacement && now - cargo.Ends <= FreshBeatSeconds)
                Mechanism(sorting ? sorting.FreightSoundAnchor(cargo.Index & 1) : carriagePoint, "CageStop", .27f, 11f);

            if (cargo.Motion == CargoMotion.Unloading && now < cargo.Ends && (!newPlacement || validStart))
            {
                var gate = penGatePoints != null && cargo.Dock >= 0 && cargo.Dock < penGatePoints.Length ?
                    penGatePoints[cargo.Dock] : null;
                Mechanism(gate ? gate : carriagePoint, "PenGate", .70f, 9f);
            }
            if (cargo.Motion == CargoMotion.Carried && cargo.Index == SheepSlot &&
                (validStart || previous.Index == SheepSlot && previous.Motion == CargoMotion.Docked))
            {
                Mechanism(latchPoint, "LatchOpen", .83f, 8f);
                Shot(AnimalSource(SheepSlot, false), Clip("SheepLiftCloth"), .72f);
            }
        }

        private static bool IsMoving(CargoSnapshot cargo) => cargo.Motion is CargoMotion.Feeding or CargoMotion.Moving or CargoMotion.Departing ||
            cargo.Motion == CargoMotion.Carried && cargo.DedicatedIntake;

        private void RollWheels(int parity, double now)
        {
            var anchor = sorting.FreightSoundAnchor(parity);
            var source = wheelLoops[parity];
            float motion = Audible && anchor && anchor.gameObject.activeInHierarchy ? sorting.WheelSpeed(parity, now) : 0f;
            if (motion < .035f)
            {
                if (source && source.isPlaying) source.Stop();
                return;
            }
            if (!source)
            {
                var wheel = Clip("CageWheel");
                if (!wheel) return;
                source = wheelLoops[parity] = Emitter(parity == 0 ? "Cage A wheels" : "Cage B wheels", anchor, 24f, 103);
                source.transform.localPosition = Vector3.up * .24f;
                source.minDistance = 2.4f;
                source.clip = wheel;
                source.loop = true;
            }
            else if (source.transform.parent != anchor) source.transform.SetParent(anchor, false);
            float rate = Mathf.Clamp01(motion / (sorting.FreightNominalSpeed * 1.16f));
            source.volume = .85f * Mathf.Sqrt(rate);
            source.pitch = Mathf.Lerp(.70f,1.09f,rate);
            if (!source.isPlaying)
            {
                // Different axle sets start at different points in the field recording. Late joins
                // hear the ongoing loop without a fresh attack on arrival.
                source.time = (float)((now + parity * 2.31) % source.clip.length);
                source.Play();
            }
        }

        private void GuideAudio(double now)
        {
            var story = shift.State;
            if (story.GuideTurnAt == guideTurnAt) return;
            guideTurnAt = story.GuideTurnAt;
            if (!Audible || !cataloguePoint || guideTurnAt <= seededAt || story.GuideFrom == story.GuideSpread ||
                now - guideTurnAt > .8) return;
            var source = MechanismSource(cataloguePoint, 9f);
            // Hash the authoritative turn, so both players hear the same small paper-speed variation.
            uint key = unchecked((uint)(long)(guideTurnAt * 1000) + (uint)(story.GuideFrom * 31 + story.GuideSpread));
            key = unchecked((key ^ (key >> 16)) * 0x7feb352du);
            source.pitch = Mathf.Lerp(.987f, 1.013f, (key & 0xffffu) / 65535f);
            Shot(source, Clip("Page"), .79f);
        }

        private bool Crossed(double now, double beat) => previousTime < beat && beat <= now && now - beat <= FreshBeatSeconds;

        private void Inspection(CargoSnapshot cargo, double now)
        {
            if (cargo.InspectedAt < seededAt) return;
            int slot = cargo.Index;
            var incident = shift.State;
            if (Crossed(now, cargo.InspectedAt) ||
                cargo.InspectedAt != previous.InspectedAt && now >= cargo.InspectedAt && now - cargo.InspectedAt <= FreshBeatSeconds)
                Mechanism(inspectionPoint, "Shutter", .69f, 9f);
            bool incidentInspection = Math.Abs(cargo.InspectedAt - incident.Started) < .4;
            if (slot == 2 && incidentInspection && (incident.Seen & ShiftIncident.Rust) != 0 ||
                // Only a later inspection plays the ordinary dog cue. A sniff would give away the empty cage.
                slot == 6 && (incidentInspection || (incident.Seen & ShiftIncident.Dog) == 0))
                return;

            float delay = InspectionBeat[(int)Roster[slot]];
            if (Crossed(now, cargo.InspectedAt + delay))
            {
                bool variant = slot switch
                {
                    1 => false,
                    5 => true,
                    6 => true,
                    SheepSlot => cargo.Generation % 3 == 0,
                    _ => (cargo.Generation & 1) == 0,
                };
                AnimalShot(slot, variant ? "_CallB" : "_CallA", slot == SheepSlot ? .46f : .77f);
            }
            if (Roster[slot] == Species.BlinkDog && Crossed(now, cargo.InspectedAt + 1d))
                AnimalShot(slot, "_Shimmer", .53f);
        }

        private void BarChallenge(CargoSnapshot cargo, double now)
        {
            if (cargo.BarChallengeAt <= 0 || cargo.BarChallengeAt < seededAt) return;
            if (Crossed(now, cargo.BarChallengeAt + .14))
                AnimalShot(cargo.Index, "_CallB", cargo.Index == SheepSlot ? .58f : .84f);
            bool first = Crossed(now, cargo.BarChallengeAt + ConveyorCreaturePresentation.FirstBarImpact);
            bool second = ConveyorCreaturePresentation.StrikesTwice(cargo.Index) &&
                Crossed(now, cargo.BarChallengeAt + ConveyorCreaturePresentation.SecondBarImpact);
            if (!first && !second) return;
            float weight = Roster[cargo.Index] is Species.RustMonster or Species.Sheep ? .55f : .83f;
            Mechanism(inspectionPoint, first ? "RustTapA" : "RustTapB", weight, 12f);
            if (weight > .6f) Mechanism(inspectionPoint, "LatchBlocked", .50f, 10f);
        }

        private void WalkAudio(int slot, float volume)
        {
            if (!rigs[slot])
            {
                var animal = level.ShiftAnimal(slot);
                if (animal) rigs[slot] = animal.GetComponentInChildren<Animator>(true);
            }
            var rig = rigs[slot];
            if (!rig || !rig.isActiveAndEnabled || !rig.runtimeAnimatorController) return;
            var state = rig.IsInTransition(0) ? rig.GetNextAnimatorStateInfo(0) : rig.GetCurrentAnimatorStateInfo(0);
            if (state.shortNameHash != WalkState && state.shortNameHash != TrotState)
            {
                walkPhases[slot] = double.NaN;
                return;
            }

            double phase = state.normalizedTime;
            double prior = walkPhases[slot];
            var species = Roster[slot];
            double first = species == Species.RustMonster ? .08 : 0;
            bool walkingDog = species == Species.BlinkDog && state.shortNameHash == WalkState;
            if (!double.IsNaN(prior) && phase >= prior && phase - prior <= .52 &&
                (PassedPhase(phase, prior, first) || PassedPhase(phase, prior, first + .5) ||
                walkingDog && (PassedPhase(phase, prior, 1d/7) || PassedPhase(phase, prior, .5+1d/7))))
                AnimalShot(slot, "_Contact", volume, true);
            walkPhases[slot] = phase;
        }

        private static bool PassedPhase(double next, double prior, double offset) =>
            Math.Floor(next - offset) > Math.Floor(prior - offset);

        private void PenAudio(CargoSnapshot cargo, double now)
        {
            int settled = cargo.Released & previous.Released;
            for (int slot = 0; slot < SheepSlot; slot++)
            {
                if ((settled & (1 << slot)) == 0 || now - previousTime > FreshBeatSeconds) continue;
                WalkAudio(slot, .28f);
                if (ConveyorCreaturePresentation.PenActionCrossed(slot, cargo.PenAge(slot, now),
                    now - previousTime, PenBeat[(int)Roster[slot]]))
                    AnimalShot(slot, "_Pen", .54f);
            }
        }

        private void Carrying(CargoSnapshot cargo, double now)
        {
            const double firstBreath = 2.25, interval = 5.75;
            double age = now - cargo.Started;
            if (age < firstBreath) return;
            int pass = (int)((age - firstBreath) / interval);
            if (Crossed(now, cargo.Started + firstBreath + pass * interval))
                AnimalShot(SheepSlot, pass % 2 == 0 ? "_CallA" : "_BreathB", .52f);
        }

        private void LiftAudio()
        {
            if (!lift) return;
            bool moving = lift.IsMoving;
            if (moving == liftWasMoving) return;
            liftWasMoving = moving;
            if (moving)
            {
                liftMoved = true;
                Mechanism(liftLowerPoint, "LiftStart", .76f, 11f);
            }
            else if (liftMoved)
            {
                liftMoved = false;
                if (!lift.AtUpper) Mechanism(liftLowerPoint, "LiftArrival", .75f, 12f);
            }
        }

        // Existing bell routing invokes this once locally on the host and once via NotServer on each guest.
        public void PlayBell()
        {
            if (!SessionAllowsAudio || !bellPoint || ConveyorSorting.Clock - lastBellAt < .3) return;
            lastBellAt = ConveyorSorting.Clock;
            Shot(MechanismSource(bellPoint, 16f), FarmAudio.Clip("Bell") ?? bellClip, .72f);
        }

        private void Pressed(FarmAction action, int delta)
        {
            if (!SessionAllowsAudio) return;
            double now = Time.unscaledTimeAsDouble;
            if (lastPress == action && now - pressedAt < .15) return;
            lastPress = action;
            pressedAt = now;
            switch (action)
            {
                case FarmAction.Operator: Mechanism(operatorPoint, "LeverPress", .67f, 8f); break;
                case FarmAction.Release: Mechanism(latchPoint, "LatchPress", .64f, 8f); break;
                case FarmAction.StartDelivery: Mechanism(bellPoint, "BellPull", .63f, 16f); break;
            }
        }

        private void Result(FarmAction action, int delta, ManifestResult result)
        {
            if (!SessionAllowsAudio) return;
            if (result == ManifestResult.Accepted)
            {
                if (lastReject == action) rejectedAt = double.NegativeInfinity;
                return;
            }
            double now = Time.unscaledTimeAsDouble;
            if (lastReject == action && lastRejection == result && now - rejectedAt < .75) return;
            // Stale and out-of-reach requests did not engage a mechanism.
            if (result is ManifestResult.Stale or ManifestResult.OutOfReach) return;
            lastReject = action;
            lastRejection = result;
            rejectedAt = now;
            switch (action)
            {
                case FarmAction.Operator: Mechanism(operatorPoint, "Blocked", .72f, 8f); break;
                case FarmAction.Release: Mechanism(latchPoint, "LatchBlocked", .73f, 8f); break;
                case FarmAction.Inspect: Mechanism(inspectionPoint, "Blocked", .52f, 9f); break;
                case FarmAction.Clerk: Mechanism(manifestPoint, "Blocked", .65f, 7f); break;
            }
        }

        private void Accepted(FarmAction action, int delta)
        {
            if (!SessionAllowsAudio) return;
            switch (action)
            {
                case FarmAction.Clerk: Mechanism(manifestPoint, "Stamp", .79f, 7f); break;
                case FarmAction.ManifestSpecies:
                case FarmAction.ManifestPen: Mechanism(manifestPoint, "Field", .63f, 7f); break;
                case FarmAction.Signal: Mechanism(signalPoint, "Signal", .72f, 11f); break;
            }
        }

        private void ShiftCue(LowerShiftCue cue)
        {
            if (cue == LowerShiftCue.Stop)
            {
                if (incidentSource) incidentSource.Stop();
                tapCount = 0;
                return;
            }
            if (!SessionAllowsAudio || !Audible) return;
            var anchor = shift.CuePoint(cue);
            switch (cue)
            {
                case LowerShiftCue.RustBrush:
                    tapCount = 0;
                    Incident(anchor, "RustBrush", .68f, 14f, -.24f);
                    return;
                case LowerShiftCue.RustTap:
                    Incident(anchor, tapCount++ == 0 ? "RustTapA" : "RustTapB", .62f, 14f, .24f);
                    return;
                case LowerShiftCue.Reflection:
                    Incident(anchor, "Reflection", .60f, 6.5f);
                    return;
                case LowerShiftCue.Apparition:
                    Incident(anchor, "Apparition", incidentAccent, 18f);
                    Mechanism(anchor, "RustTapB", .76f, 13f);
                    return;
            }

            if (!anchor) return;
            double now = ConveyorSorting.Clock;
            if (cue == lastWorkerCue && now - lastWorkerAt < .45) return;
            lastWorkerCue = cue;
            lastWorkerAt = now;
            if (cue == LowerShiftCue.Welcome) Mechanism(workerGlassPoint, "GlassTaps", .70f, 9f);
            if (level.ShiftPlayer.TryGetComponent<WorkerDialogueInteractor>(out var talk) && talk.IsTalking ||
                DialogueDirector.Instance && DialogueDirector.Instance.GetComponent<DialoguePresenter>() is { IsBusy: true })
                return;
            workerInstruction = shift.State.Instruction(level.Phase, level.CargoState, level.RequiredPen);
            WorkerLine(anchor, LowerShiftEvents.Line(cue));
        }

        private void StopOutdatedWorkerLine(CargoSnapshot cargo)
        {
            if (lastWorkerCue is LowerShiftCue.Stop or LowerShiftCue.Accepted) return;
            var current = shift.State.Instruction(level.Phase, cargo, level.RequiredPen);
            if (current != workerInstruction && current != lastWorkerCue)
            {
                workerVoice.Stop();
                lastWorkerCue = LowerShiftCue.Stop;
            }
            workerInstruction = current;
        }

        private void Incident(Transform anchor, string clip, float volume, float range, float lateral = 0f)
        {
            if (!anchor) return;
            if (!incidentSource) incidentSource = Emitter("Inspection incident", anchor, range, 106);
            else incidentSource.transform.SetParent(anchor, false);
            incidentSource.transform.localPosition = Vector3.right * lateral;
            incidentSource.maxDistance = range;
            Shot(incidentSource, Clip(clip), volume);
        }

        private void WorkerLine(Transform anchor, string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            if (!workerEmitter)
            {
                workerEmitter = new GameObject("Old worker voice");
                workerEmitter.transform.SetParent(anchor, false);
            }

            // The dialogue player lazily owns the one AudioSource. Unity's filters require that source to exist first.
            workerVoice.Play(workerEmitter, Worker, line, .79f, DialogueSpeech.ReadingSeconds(line));
            if (!workerEmitter.TryGetComponent<AudioSource>(out var source)) return;
            var group = voiceMixer ? voiceMixer : source.outputAudioMixerGroup ? source.outputAudioMixerGroup : sfxMixer;
            ConfigureSource(source, group, 12f, 77);
            if (workerEmitter.TryGetComponent<AudioLowPassFilter>(out _)) return;

            var filter = workerEmitter.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = 1750f;
            filter.lowpassResonanceQ = 1f;
            var echo = workerEmitter.AddComponent<AudioEchoFilter>();
            echo.delay = 67f;
            echo.decayRatio = .18f;
            echo.dryMix = 1f;
            echo.wetMix = .11f;
        }

        private void AnimalShot(int slot, string suffix, float volume, bool feet = false)
        {
            if (!Audible) return;
            Shot(AnimalSource(slot, feet), Clip(Roster[slot] + suffix), feet ? volume * GameAudioSettings.FootstepGain : volume);
        }

        private AudioSource AnimalSource(int slot, bool feet)
        {
            var sources = feet ? footsteps : creatureVoices;
            if (sources[slot]) return sources[slot];
            var animal = level.ShiftAnimal(slot);
            if (!animal) return null;
            var marker = feet ? null : animal.transform.Find("InspectionPoint");
            var source = Emitter(feet ? "Cargo contact" : "Cargo voice", marker ? marker : animal.transform,
                feet ? 5.5f : 6.5f, feet ? 161 : 148);
            if (!marker) source.transform.localPosition = Vector3.up * (feet ? .08f : .58f);
            return sources[slot] = source;
        }

        private void Mechanism(Transform point, string clip, float volume, float range)
        {
            if (!Audible || !point) return;
            Shot(MechanismSource(point, range), Clip(clip), volume);
        }

        private AudioSource MechanismSource(Transform point, float range)
        {
            if (mechanisms.TryGetValue(point, out var source) && source) return source;
            return mechanisms[point] = Emitter("Lower shift sound", point, range, 119);
        }

        private AudioSource Emitter(string name, Transform point, float range, int priority)
        {
            var go = new GameObject(name);
            go.transform.SetParent(point, false);
            var source = go.AddComponent<AudioSource>();
            ConfigureSource(source, sfxMixer, range, priority);
            return source;
        }

        private static void ConfigureSource(AudioSource source, AudioMixerGroup mixer, float range, int priority)
        {
            source.playOnAwake = false;
            if (mixer) source.outputAudioMixerGroup = mixer;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = .85f;
            source.maxDistance = range;
            source.priority = priority;
        }

        private static void Shot(AudioSource source, AudioClip clip, float volume)
        {
            if (Audible && clip && source && source.isActiveAndEnabled) source.PlayOneShot(clip, volume);
        }

        private AudioClip Clip(string name)
        {
            if (clips.TryGetValue(name, out var clip)) return clip;
            // Keep a single spatial source per action. These cues were selected in the farm sound review.
            var chosen = name switch
            {
                "CageStop" => FarmAudio.Clip("Dock"),
                "LatchOpen" => FarmAudio.Clip("Latch"),
                "Stamp" => FarmAudio.Clip("Stamp"),
                _ => null
            };
            return clips[name] = chosen ? chosen : Resources.Load<AudioClip>(ResourcePath + name);
        }
    }
}
