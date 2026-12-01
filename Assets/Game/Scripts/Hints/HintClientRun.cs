using System;
using DarkFantasy.Dialogue;
using DarkFantasy.EventFocus;
using UnityEngine;

namespace DarkFantasy.Hints
{
    /// <summary>
    /// What ONE machine shows of ONE run: the raven body, its flight, the subtitles, the optional voice, the staged focus and the skip vote
    /// state. It exists only on machines whose player is a listener of the run, so a personal hint has no raven, no subtitle and no sound anywhere
    /// else. Phases come from the server; the motion inside a phase is local and deterministic.
    /// </summary>
    public sealed class HintClientRun
    {
        private const float FocusDegreesPerSecond = 540f;
        private readonly HintDirector director;
        private readonly HintRunStartMsg msg;
        private readonly string[] texts, audioKeys;
        private readonly HintRavenRoute route;
        private readonly HintArrivalMode arrival;
        private readonly HintPath arrivePath, leavePath;
        private readonly Vector3 perchPosition;
        private readonly Quaternion perchRotation;
        private readonly DialogueVoiceProfile voice;
        private HintRavenView view;
        private AudioSource audio;
        private IDisposable subtitle;
        private EventFocusPlayer focus;
        private string focusId;
        private int lineIndex = -1;
        private float lineEndsAt;
        private bool landTriggered, takeOffTriggered, disposed, pushTriggered;
        private float phaseTime;
        private float lastHitAt = -10f;

        public uint RunId => msg.RunId;
        public string EncounterId => msg.EncounterId.ToString();
        public HintRunState Phase { get; private set; } = HintRunState.Arriving;
        public HintEndReason? EndReason { get; private set; }
        public int Votes { get; private set; }
        public int Listeners { get; private set; }
        public bool LocalVoted { get; internal set; }
        public bool CanVote => !disposed && (Phase == HintRunState.Perched || Phase == HintRunState.Speaking) && !EndReason.HasValue;
        public HintRavenView View => view;
        public bool IsTeam => msg.Audience == (byte)HintAudience.Team;
        public bool HasFocus => focusId != null && focus != null && focus.ActiveEventId == focusId;
        public string CurrentSubtitle => lineIndex >= 0 && lineIndex < texts.Length ? texts[lineIndex] : null;
        public int SubtitleLineIndex => lineIndex;
        public bool Disposed => disposed;
        /// <summary>Why this run cannot be presented properly on this machine, or null. Set once in the constructor; the director reports it loudly.</summary>
        public string Problem { get; private set; }

        public HintClientRun(HintDirector owner, HintRunStartMsg start, GameObject ravenPrefab, Transform visualsRoot)
        {
            director = owner; msg = start;
            texts = SplitOrSingle(start.Texts); audioKeys = Split(start.AudioKeys, texts.Length);
            arrival = (HintArrivalMode)start.Arrival;
            route = HintRavenRoute.Find(start.RouteId.ToString());
            Listeners = start.Listeners;
            bool anyText = false;
            foreach (var t in texts) if (!string.IsNullOrWhiteSpace(t)) { anyText = true; break; }
            if (!anyText) Problem = "the encounter has no line of text";
            if (route == null) Problem = (Problem != null ? Problem + "; " : "") + "no raven route with id '" + start.RouteId + "' is registered on this machine (the route object is missing, inactive or has another id), so the raven would appear at the director";
            if (route != null)
            {
                arrivePath = route.ApproachPath(arrival); leavePath = route.DeparturePath(arrival);
                perchPosition = route.PerchPosition(arrival); perchRotation = route.PerchRotation(arrival);
                if (arrival == HintArrivalMode.Flight && arrivePath.Length < .05f) Problem = (Problem != null ? Problem + "; " : "") + "route '" + start.RouteId + "' has no approach waypoint (the raven would not fly in)";
                if (arrival == HintArrivalMode.VentHatch && route.Hatch == null) Problem = (Problem != null ? Problem + "; " : "") + "route '" + start.RouteId + "' has no vent hatch";
            }
            else
            {
                // No authored route: appear calmly at the director. The director reports the problem (see HintDirector.ClientOnRunStart).
                perchPosition = owner.transform.position + Vector3.up * .2f; perchRotation = owner.transform.rotation;
                arrivePath = HintPath.FromWaypoints(new[] { perchPosition + Vector3.up * 3f, perchPosition }, .25f, false);
                leavePath = HintPath.FromWaypoints(new[] { perchPosition, perchPosition + Vector3.up * 4f }, .25f, false);
            }
            if (ravenPrefabUsable(ravenPrefab))
            {
                var instance = UnityEngine.Object.Instantiate(ravenPrefab, visualsRoot);
                view = HintRavenView.Adopt(instance);
                if (instance.TryGetComponent<DialogueNpc>(out var npc)) voice = npc.VoiceFor(start.Speaker.ToString());
            }
            else view = HintRavenView.CreatePlaceholder(visualsRoot);
            view.name = "Raven run " + start.RunId;
            view.Hit += OnViewHit;
            // In a hatch the wings stay folded: there is no room to spread them inside the duct.
            view.SetAnim(arrival == HintArrivalMode.VentHatch ? HintRavenAnim.Idle : HintRavenAnim.Fly);
            Place(0f, Time.unscaledDeltaTime);
            if (start.Focus == (byte)HintFocusMode.Staged) BeginFocus();
        }

        private static bool ravenPrefabUsable(GameObject prefab) => prefab != null;

        private static string[] SplitOrSingle(string joined)
        {
            if (string.IsNullOrEmpty(joined)) return new[] { string.Empty };
            return joined.Split(HintRunStartMsg.Separator);
        }

        private static string[] Split(string joined, int count)
        {
            var parts = string.IsNullOrEmpty(joined) ? new string[0] : joined.Split(HintRunStartMsg.Separator);
            var result = new string[count];
            for (int i = 0; i < count; i++) result[i] = i < parts.Length ? parts[i] : string.Empty;
            return result;
        }

        // ------------------------------------------------------------------ focus

        private void BeginFocus()
        {
            // Staged focus uses the existing Event Focus on the owner's player: it owns only the final camera rotation and takes an independent
            // action lock lease. We release exactly the id we began, so a focus of another source is never released by us.
            var body = director.LocalPlayerObject;
            if (body == null) return;
            // Same as NetPlayer's own focus RPC: the component is added on demand (it brings PlayerActionLocks with it).
            focus = body.GetComponent<EventFocusPlayer>();
            if (focus == null) focus = body.gameObject.AddComponent<EventFocusPlayer>();
            focusId = "hint:" + msg.RunId + ":" + msg.EncounterId;
            float timeout = msg.Arrive + msg.Perch + msg.Speak + 4f;
            if (!focus.Begin(focusId, view.transform, view.transform.position, FocusDegreesPerSecond, timeout)) { focusId = null; focus = null; }
        }

        private void ReleaseFocus()
        {
            if (focus != null && focusId != null) focus.Complete(focusId);
            focusId = null; focus = null;
        }

        // ------------------------------------------------------------------ phases from the server

        public void SetPhase(HintRunState phase, HintEndReason? reason)
        {
            if (disposed || phase == Phase) return;
            Phase = phase; phaseTime = 0f;
            if (reason.HasValue) EndReason = reason;
            switch (phase)
            {
                case HintRunState.Perched:
                    view.SetAnim(HintRavenAnim.Idle);
                    break;
                case HintRunState.Speaking:
                    view.SetAnim(HintRavenAnim.Talk, true);
                    StartLine(0);
                    break;
                case HintRunState.Leaving:
                    // The speech and the staged focus are over; subtitles stop here even if a line is still unfinished (skip).
                    StopSpeech(); ReleaseFocus();
                    if (arrival != HintArrivalMode.VentHatch) view.SetAnim(HintRavenAnim.TakeOff);
                    takeOffTriggered = true;
                    break;
            }
        }

        public void SetVotes(int votes, int total) { Votes = votes; Listeners = total; }

        // ------------------------------------------------------------------ speech

        private void StartLine(int index)
        {
            subtitle?.Dispose(); subtitle = null;
            if (audio != null) audio.Stop();
            lineIndex = index;
            if (index >= texts.Length) return;
            float seconds = msg.LineSeconds != null && index < msg.LineSeconds.Length ? msg.LineSeconds[index] : 3f;
            lineEndsAt = Time.unscaledTime + seconds + .25f;
            var clip = HintAudio.Resolve(audioKeys[index]);
            float tempo = msg.LineVoiceTempos != null && index < msg.LineVoiceTempos.Length ? msg.LineVoiceTempos[index] : 0f;
            if (!string.IsNullOrEmpty(texts[index]))
                subtitle = HintSpeechPresenter.ShowSubtitle(msg.Speaker.ToString(), texts[index], seconds,
                    synthesize: clip == null, voiceTempo: tempo, profile: voice);
            if (clip != null)
            {
                if (audio == null)
                {
                    audio = view.gameObject.AddComponent<AudioSource>();
                    DarkFantasy.Audio.GameAudioSettings.RouteSfx(audio);
                    audio.playOnAwake = false; audio.spatialBlend = .55f; audio.minDistance = 2f; audio.maxDistance = 25f;
                }
                audio.clip = clip; audio.Play();
            }
        }

        private void StopSpeech()
        {
            subtitle?.Dispose(); subtitle = null; lineIndex = -2;
            if (audio != null) audio.Stop();
        }

        // ------------------------------------------------------------------ per frame

        public void Tick(float dt)
        {
            if (disposed) return;
            phaseTime += dt;
            if (Phase == HintRunState.Speaking && lineIndex >= 0 && Time.unscaledTime >= lineEndsAt)
            {
                if (lineIndex + 1 < texts.Length) StartLine(lineIndex + 1);
                else { subtitle?.Dispose(); subtitle = null; lineIndex = texts.Length; }
            }
            Place(phaseTime, dt);
        }

        private static float Ease(float u) => 1f - (1f - u) * (1f - u);
        private static float Smooth(float u) { u = Mathf.Clamp01(u); return u * u * (3f - 2f * u); }

        private void Place(float t, float dt)
        {
            Vector3 position = perchPosition; Quaternion rotation = perchRotation;
            float flapRate = 0f; float talk = Phase == HintRunState.Speaking ? 1f : 0f;
            var hatch = arrival == HintArrivalMode.VentHatch && route != null ? route.Hatch : null;
            switch (Phase)
            {
                case HintRunState.Arriving:
                {
                    float u = Mathf.Clamp01(t / Mathf.Max(.05f, msg.Arrive));
                    if (hatch != null)
                    {
                        float m = Smooth(u);
                        position = arrivePath.Sample(arrivePath.Length * m, out var tangent);
                        rotation = hatch.BirdSpot.rotation;
                        // The body slides up behind the flap, then the neck reaches out through it: the head pushes the flap as it passes.
                        view.SetNeck(hatch.NeckReach * Smooth((u - .25f) / .5f));
                        hatch.SetTarget(Smooth((u - .3f) / .35f));
                        if (!pushTriggered && u > .1f) { pushTriggered = true; view.PushFlap(); }
                        view.SetVisible(u > .04f);
                    }
                    else
                    {
                        position = arrivePath.Sample(arrivePath.Length * Ease(u), out var tangent);
                        Quaternion along = Quaternion.LookRotation(Flatten(tangent), Vector3.up);
                        rotation = Quaternion.Slerp(along, perchRotation, Smooth((u - .78f) / .22f));
                        flapRate = Mathf.Lerp(9f, 3.5f, u * u);
                        // Pitch the body up during the flare, nose down while cruising.
                        if (!landTriggered && u > .72f) { landTriggered = true; view.SetAnim(HintRavenAnim.Land); }
                    }
                    break;
                }
                case HintRunState.Perched:
                case HintRunState.Speaking:
                    if (hatch != null) { hatch.SetTarget(1f); view.SetNeck(hatch.NeckReach); }
                    break;
                case HintRunState.Leaving:
                {
                    if (hatch != null)
                    {
                        float withdraw = Mathf.Clamp01(t / Mathf.Max(.05f, hatch.WithdrawSeconds));
                        position = leavePath.Sample(Vector3.Distance(hatch.BirdSpot.position, hatch.InsidePoint.position) * Smooth(withdraw) + Mathf.Max(0f, (t - hatch.WithdrawSeconds)) * route.FlightSpeed, out _);
                        rotation = hatch.BirdSpot.rotation;
                        view.SetNeck(hatch.NeckReach * (1f - Smooth(withdraw * 2f)));
                        hatch.SetTarget(withdraw > .5f ? 0f : 1f);
                        view.SetVisible(withdraw < .98f);
                    }
                    else
                    {
                        float hop = route != null ? route.TakeOffSeconds : .5f;
                        if (t < hop)
                        {
                            float h = Mathf.Sin(Mathf.PI * .5f * (t / Mathf.Max(.05f, hop)));
                            position = perchPosition + Vector3.up * (.3f * h); flapRate = 7f;
                        }
                        else
                        {
                            float span = Mathf.Max(.2f, msg.Leave - hop);
                            float v = Mathf.Clamp01((t - hop) / span);
                            position = leavePath.Sample(leavePath.Length * v * v, out var tangent);
                            rotation = Quaternion.LookRotation(Flatten(tangent), Vector3.up);
                            flapRate = 9f;
                            view.SetVisible(v < .995f);
                        }
                        if (!takeOffTriggered) { takeOffTriggered = true; view.SetAnim(HintRavenAnim.TakeOff); }
                    }
                    talk = 0f;
                    break;
                }
            }
            view.transform.SetPositionAndRotation(position, rotation);
            view.Tick(dt, flapRate, talk, HintView.LocalEyePosition);
        }

        private static Vector3 Flatten(Vector3 direction)
        {
            direction.y *= .35f;
            return direction.sqrMagnitude < 1e-6f ? Vector3.forward : direction;
        }

        // ------------------------------------------------------------------ hits

        private void OnViewHit(Vector3 point, Vector3 normal, Collider other)
        {
            if (disposed || Time.unscaledTime - lastHitAt < .12f) return;
            lastHitAt = Time.unscaledTime;
            // Local picture at once; the server tells the other listeners. Nothing here damages, reflects or pushes anything.
            director.PlayShield(point, normal);
            director.ReportRavenHit(msg.RunId, point, normal);
        }

        // ------------------------------------------------------------------ teardown

        /// <summary>Removes everything this machine shows of the run and releases only the focus this run took.</summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            try { StopSpeech(); } catch (Exception e) { Debug.LogException(e); }
            try { ReleaseFocus(); } catch (Exception e) { Debug.LogException(e); }
            if (route != null && route.Hatch != null && arrival == HintArrivalMode.VentHatch) route.Hatch.SnapClosed();
            if (view != null)
            {
                view.Hit -= OnViewHit;
                if (Application.isPlaying) UnityEngine.Object.Destroy(view.gameObject); else UnityEngine.Object.DestroyImmediate(view.gameObject);
            }
            view = null;
        }
    }
}
