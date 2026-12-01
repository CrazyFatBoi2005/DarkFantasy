#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using DarkFantasy.Dialogue;
using DarkFantasy.EventFocus;
using DarkFantasy.Hints;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed partial class FarmSheepNetworkProof
    {
        // Fast two-process proof for the yard only. Skip the separately tested briefing and approach.
        private IEnumerator VerifyYardCoaching()
        {
            var flags = BindingFlags.NonPublic | BindingFlags.Instance;
            if (host)
            {
                yield return Until(() => manager.ConnectedClientsList.Count == 2, "second live client", 30f);
                if (done) yield break;
                var ids = manager.ConnectedClientsList.Select(c => c.ClientId).ToArray();
                typeof(FarmSheepRound).GetField("party", flags).SetValue(round, ids);
                ((NetworkVariable<byte>)typeof(FarmSheepRound).GetField("stage", flags).GetValue(round)).Value = 3;
            }
            yield return Until(() => round.CanInspect && round.Animals.All(s => s.GetComponent<NetworkObject>().IsSpawned), "authored yard network objects");
            if (done) yield break;

            bool swap = Environment.GetCommandLineArgs().Contains("-farm-yard-guest-healthy");
            bool healthy = host != swap;
            int i = healthy ? 0 : 1, other = healthy ? 1 : 0;
            var verdict = healthy ? FarmSheepRound.Command.Normal : FarmSheepRound.Command.Anomaly;
            if (!host)
            {
                yield return Until(() =>
                {
                    var state = round.Sheep(other);
                    return state.Coaching || state.Status == FarmSheepRound.Step.Leading;
                }, "host receives the first lesson");
                if (done) yield break;
                if (DialogueSpeech.ActiveSubtitleText != null || player.GetComponent<EventFocusPlayer>().IsFocusing)
                { Fail("host lesson reached the remote player"); yield break; }
            }
            yield return ClaimYardSheep(i, healthy ? Vector3.forward : Vector3.right);
            if (done) yield break;

            var localAngle = typeof(FarmSheepRound).GetField("angle", flags);
            localAngle.SetValue(round, new Vector2(24, 8));
            round.Aim(i, new Vector2(24, 8));
            yield return Until(() => round.Sheep(i).Angles.x == 24f, "local aim replicated");
            if (done) yield break;
            if (!host)
            {
                localAngle.SetValue(round, new Vector2(21, 5));
                round.Aim(i, new Vector2(21, 5));
                yield return Until(() => round.Sheep(i).Angles.x == 21f, "remote player can act before their own lesson");
                if (done) yield break;
            }
            var priorAngles = round.Sheep(i).Angles;
            yield return Until(() => round.Sheep(i).Coaching, "only this player's tutorial begins");
            if (done) yield break;
            round.Act(verdict, i);
            round.Aim(i, new Vector2(-35, -10));
            string line = healthy ? "No human eyes. It's healthy. Lead it into the pen." : "That one's not right. Take it to quarantine.";
            yield return Until(() => DialogueSpeech.ActiveSubtitleText == line, "own Frank line");
            if (done) yield break;
            if (round.Sheep(i).Angles != priorAngles || round.Sheep(i).Status != FarmSheepRound.Step.Inspecting ||
                !player.GetComponent<EventFocusPlayer>().IsFocusing)
            { Fail("coaching did not lock decision, aim or camera"); yield break; }
            Note("PASS: " + (healthy ? "healthy" : "anomalous") + " sheep lesson was private");
            yield return new WaitForSeconds(.65f);
            CaptureYardPhase("frank");
            yield return Until(() => DialogueSpeech.ActiveSubtitleText == "Over there!", "own direction line");
            if (done) yield break;
            yield return new WaitForSeconds(.35f);
            CaptureYardPhase("direction");
            yield return Until(() => !round.Sheep(i).Coaching && !player.GetComponent<EventFocusPlayer>().IsFocusing, "lesson ends");
            if (done) yield break;
            localAngle.SetValue(round, new Vector2(11, 4));
            round.Aim(i, new Vector2(11, 4));
            yield return Until(() => round.Sheep(i).Angles.x == 11f, "input resumes on the same sheep");
            if (done) yield break;
            string ownId = healthy ? "farm-sheep-healthy" : "farm-sheep-quarantine-1";
            string otherId = healthy ? "farm-sheep-quarantine-1" : "farm-sheep-healthy";
            yield return Until(() => HintSignal.Find(ownId)?.LocalState == HintSignalState.Active, "private destination marker");
            if (done) yield break;
            if (HintSignal.Find(otherId)?.LocalState == HintSignalState.Active)
            { Fail("the other player's hint was visible"); yield break; }
            CaptureYardPhase("resumed");
            Note("PASS: only the matching destination was marked locally");
            float nextVerdict = 0f;
            yield return Until(() =>
            {
                if (round.Sheep(i).Status == FarmSheepRound.Step.Leading) return true;
                if (Time.unscaledTime < nextVerdict) return false;
                nextVerdict = Time.unscaledTime + .4f;
                round.Act(verdict, i);
                return false;
            }, "valid verdict accepted after coaching");
            if (done) yield break;
            Note("PASS: player was allowed to lead after coaching");
            yield return Until(() => round.Sheep(other).Status is FarmSheepRound.Step.Leading or FarmSheepRound.Step.Delivered,
                "both players finished independently", 35f);
            if (done) yield break;
            Note("PASS: two separate clients received independent coaching and private markers, then resumed their original inspection.");
            if (swap)
            {
                if (healthy)
                {
                    yield return VerifyGuestDelivery(i, verdict);
                    if (done) yield break;
                }
                else
                {
                    yield return Until(() => round.Sheep(other).Status == FarmSheepRound.Step.Delivered, "guest's healthy delivery replicated", 75f);
                    if (done) yield break;
                    Note("PASS: host received the guest's healthy delivery");
                }
            }
            done = true;
            yield return new WaitForSeconds(1.2f);
            Application.Quit(0);
        }

        private IEnumerator VerifyGuestDelivery(int i, FarmSheepRound.Command verdict)
        {
            yield return new WaitForSeconds(.4f);
            bool heardRelease = false;
            float retryAt = 0f;
            yield return Until(() =>
            {
                heardRelease |= GameObject.Find("Farm sound: RopeRelease") != null;
                if (round.Sheep(i).Status == FarmSheepRound.Step.Waiting) return heardRelease;
                if (Time.unscaledTime >= retryAt)
                {
                    retryAt = Time.unscaledTime + .4f;
                    round.Act(FarmSheepRound.Command.Release, i);
                }
                return false;
            }, "guest releases healthy sheep and receives a spatial sound", 5f);
            if (done) yield break;
            Note("PASS: the guest released a sheep and received the rope-release audio source");
            yield return ClaimYardSheep(i, Vector3.forward);
            if (done) yield break;
            round.Act(verdict, i);
            yield return Until(() => round.Sheep(i).Status == FarmSheepRound.Step.Leading, "guest can attach the same lead again", 8f);
            if (done) yield break;

            mover.Autopilot = true;
            yield return LeadIntoHealthyPen(i);
            if (done) yield break;
            var view = player.GetComponentInChildren<Camera>();
            if (view)
            {
                mover.SetEventFocusLook(Quaternion.LookRotation(round.Animals[i].HeadPosition - view.transform.position));
                yield return null;
            }
            CaptureYardPhase("delivered");
            Note("PASS: the guest led the healthy sheep into the pen and tied it to a post");
        }

        private IEnumerator LeadIntoHealthyPen(int index)
        {
            var sheep = round.Animals[index];
            foreach (var step in new[] { new Vector2(-22.8f,76.3f), new Vector2(-22.8f,78.6f), new Vector2(-22.8f,84.95f), new Vector2(-23.15f,88) })
            {
                yield return Walk(step,.4f,.32f);
                if (done) yield break;
                Note("Sheep at " + sheep.transform.position + " step=" + round.Sheep(index).Status + " obstacle=" + sheep.LastObstruction);
                yield return new WaitForSeconds(.7f);
            }
            int post = NorthTiePost(-23.15f);
            if (post < 0) { Fail("healthy-pen tie post missing"); yield break; }
            float retryAt = 0f;
            yield return Until(() =>
            {
                if (round.Sheep(index).Status == FarmSheepRound.Step.Delivered) return true;
                if (Time.unscaledTime >= retryAt)
                {
                    retryAt = Time.unscaledTime + .4f;
                    round.Act(FarmSheepRound.Command.Tie, index, post);
                }
                return false;
            }, "leader can tie a trailing healthy sheep to the post", 6f);
        }

        private IEnumerator ClaimYardSheep(int index, Vector3 approach)
        {
            yield return Until(() =>
            {
                var state = round.Sheep(index);
                if (state.Status == FarmSheepRound.Step.Inspecting && state.Owner == manager.LocalClientId) return true;
                var animal = round.Animals[index].transform.position;
                var point = animal + approach * 1.1f;
                if (ground.Raycast(new Ray(point + Vector3.up * 2f, Vector3.down), out var hit, 4f))
                {
                    PlaceOwner(hit.point + Vector3.up * .05f);
                    round.Act(FarmSheepRound.Command.Inspect, index);
                }
                return false;
            }, "local player owns sheep " + index);
        }

        private IEnumerator FinishAdditionalYardSheep(FarmPushGate gate)
        {
            // The two primary deliveries exercise actual rope travel and cage placement. Seed the
            // remaining sheep beside valid healthy-pen posts after their verdict to continue the freight regression.
            gate.CloseForProof();
            for (int i = 2; i < round.Animals.Count; i++)
            {
                yield return ClaimYardSheep(i, Vector3.forward);
                if (done) yield break;
                round.Act(FarmSheepRound.Command.Normal, i);
                yield return Until(() => round.Sheep(i).Status == FarmSheepRound.Step.Leading, "extra sheep is led");
                if (done) yield break;
                int post = NorthTiePost(new[]{ -27.05f, -25.1f, -21.2f, -19.25f }[(i - 2) % 4]);
                if (post < 0) { Fail("healthy-pen tie post missing"); yield break; }
                var point = round.TiePosts[post].bounds.center - Vector3.forward * 1.7f;
                if (!ground.Raycast(new Ray(point + Vector3.up * 2f, Vector3.down), out var hit, 4f))
                { Fail("No terrain at tie post."); yield break; }
                PlaceOwner(hit.point + Vector3.forward*.48f+Vector3.up*.04f);
                var transform = round.Animals[i].transform;
                transform.GetComponent<NetworkTransform>().Teleport(hit.point + Vector3.up * .03f, transform.rotation, transform.localScale);
                yield return null;
                round.Act(FarmSheepRound.Command.Tie, i, post);
                yield return Until(() => round.Sheep(i).Status == FarmSheepRound.Step.Delivered, "extra sheep tied to healthy post");
                if (done) yield break;
            }
        }

        private int NorthTiePost(float x) => Enumerable.Range(0, round.TiePosts.Count)
            .OrderBy(i => (round.TiePosts[i].bounds.center - new Vector3(x, -5.4f, 89f)).sqrMagnitude)
            .DefaultIfEmpty(-1).First();

        private void CaptureYardPhase(string phase)
        {
            string directory = Environment.GetEnvironmentVariable("DF_SHEEP_YARD_EVIDENCE");
            if (!string.IsNullOrEmpty(directory))
                ScreenCapture.CaptureScreenshot(Path.Combine(directory, (host ? "host-" : "client-") + phase + ".png"));
        }
    }
}
#endif
