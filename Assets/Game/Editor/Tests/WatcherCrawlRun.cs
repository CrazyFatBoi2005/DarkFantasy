using System.Collections;
using UHPA.Anatomy;
using UHPA.Gait;
using Unity.Mathematics;
using System.Reflection;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using DarkFantasy.Stealth;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace DarkFantasy.EditorTests
{
    // Opens ReadablePixelLab in Play mode and drives the real Watcher by the same inputs the keyboard produces:
    // the mover's autopilot for WASD and StealthTarget for the selected posture. Shared by the slice test and film tools.
    public sealed class WatcherCrawlRun
    {
        public const string ScenePath = "Assets/Game/Scenes/Tests/ReadablePixelLab.unity";
        public GameObject Player { get; private set; }
        public PlayerBodyMover Mover { get; private set; }
        public StealthTarget Stealth { get; private set; }
        public ItemHands Hands { get; private set; }
        public WatcherUhpaLocomotion Uhpa { get; private set; }
        public CrawlCapsule Capsule { get; private set; }
        public CharacterController Body { get; private set; }
        public Camera View { get; private set; }
        public WatcherLegLoss LegLoss { get; private set; }
        public PlayerRagdoll Ragdoll { get; private set; }

        // Edit mode: open the scene. The test then yields EnterPlayMode itself (the runner only handles it at the top level).
        public static void OpenScene(string path = ScenePath)
        {
            var scene = EditorSceneManager.OpenScene(path);
            foreach (var root in scene.GetRootGameObjects()) if (root.name == "VoiceChat") root.SetActive(false);
        }

        // Play mode: bind the player; emptyHands puts the starting item down first, otherwise the scene's start state stays.
        public IEnumerator Bind(bool emptyHands)
        {
            yield return null;
            // Scene patrol zombies run their own legacy gait diagnostics, which log errors at fixed-step speed and have
            // nothing to do with the player under test.
            foreach (var patrol in Object.FindObjectsByType<PlatformPatrol>(FindObjectsSortMode.None)) patrol.gameObject.SetActive(false);
            Player = GameObject.Find("Player");
            Mover = Player.GetComponent<PlayerBodyMover>();
            Stealth = Player.GetComponent<StealthTarget>();
            Hands = Player.GetComponent<ItemHands>();
            Uhpa = Player.GetComponent<WatcherUhpaLocomotion>();
            Capsule = Player.GetComponent<CrawlCapsule>();
            Body = Player.GetComponent<CharacterController>();
            View = Player.GetComponentInChildren<Camera>();
            LegLoss = Player.GetComponent<WatcherLegLoss>();
            Ragdoll = Player.GetComponent<PlayerRagdoll>();
            typeof(StealthTarget).GetField("readLocalInput", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(Stealth, false);
            Mover.Autopilot = true;
            Mover.AutoMove = Vector2.zero;
            float deadline = Time.realtimeSinceStartup + 8f;
            while (!Uhpa.UhpaOwnsPose && Time.realtimeSinceStartup < deadline) yield return null;
            if (emptyHands && Hands.Held != null)
            {
                Hands.Place();
                for (int i = 0; i < 20; i++) yield return null;
            }
            else if (!emptyHands && Hands.Held == null) GiveItem(1);
            if (!emptyHands) for (int i = 0; i < 20; i++) yield return null;
        }

        // Puts a plain item with the given hand count into the player's hands (the network adoption path of ItemHands).
        public HeldItem GiveItem(int handCount)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = "Slice test item";
            obj.transform.localScale = Vector3.one * .12f;
            obj.transform.position = Player.transform.position + Vector3.up;
            var item = obj.AddComponent<HeldItem>();
            typeof(HeldItem).GetField("handCount", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(item, handCount);
            // The Watcher cannot lift a heavy two-handed item through the normal pickup (no heavy permission and no
            // paired grips), so that state is forced; what is under test is how crawl reacts to it.
            if (handCount == 2)
            {
                item.AttachTo(Hands.RightSocket);
                typeof(ItemHands).GetField("held", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(Hands, item);
            }
            else Hands.ApplyNetworkHeldItem(item, true);
            return item;
        }

        public struct Sample
        {
            public float Time, Crawl, Speed, Cap;
            public Vector3 Camera, Root, EyeLocal, HeadLocal;
            public bool UhpaOwns, CapsuleLow;
            // Planted supports at full crawl: how many, and the largest |contact height - floor height| among them.
            public int Planted;
            public float WorstGap;
            // Per support (L knee, R knee, L palm, R palm): gap to the floor while planted at full crawl, else NaN.
            public float Gap0, Gap1, Gap2, Gap3;
        }

        private Vector3 previousRoot;
        private readonly RaycastHit[] hits = new RaycastHit[16];

        public Sample Take()
        {
            var s = new Sample
            {
                Time = Time.time, Camera = View.transform.position, Root = Player.transform.position,
                EyeLocal = Player.transform.InverseTransformPoint(View.transform.position),
                HeadLocal = Player.transform.InverseTransformPoint(Uhpa.RigBone(BoneRole.Head).position),
                Crawl = Uhpa.CrawlWeight, Cap = Uhpa.CrawlSpeedCap, UhpaOwns = Uhpa.UhpaOwnsPose, CapsuleLow = Capsule.IsLowered,
                Speed = Time.deltaTime > 0 ? Vector3.ProjectOnPlane(Player.transform.position - previousRoot, Vector3.up).magnitude / Time.deltaTime : 0f
            };
            previousRoot = Player.transform.position;
            s.Gap0 = s.Gap1 = s.Gap2 = s.Gap3 = float.NaN;
            if (s.UhpaOwns && s.Crawl >= .99f)
            {
                var output = Uhpa.GaitOutput;
                for (int i = 0; i < 4; i++)
                {
                    var support = i == 0 ? output.LeftKnee : i == 1 ? output.RightKnee : i == 2 ? output.LeftPalm : output.RightPalm;
                    if (support.Weight <= 0f || support.Planted == 0) continue;
                    var contact = Evaluated(i);
                    float floor = FloorHeight(contact);
                    if (float.IsNaN(floor)) continue;
                    s.Planted++;
                    float gap = contact.y - floor;
                    s.WorstGap = Mathf.Max(s.WorstGap, Mathf.Abs(gap));
                    if (i == 0) s.Gap0 = gap; else if (i == 1) s.Gap1 = gap; else if (i == 2) s.Gap2 = gap; else s.Gap3 = gap;
                }
            }
            return s;
        }

        // Same landmarks the package tests use: the rolling knee contact and the palm surface point, from the live bones.
        public Vector3 Evaluated(int support)
        {
            bool left = (support & 1) == 0;
            var body = Uhpa.Body;
            if (support < 2)
            {
                var knee = Uhpa.RigBone(left ? BoneRole.LeftLowerLeg : BoneRole.RightLowerLeg);
                var foot = Uhpa.RigBone(left ? BoneRole.LeftFoot : BoneRole.RightFoot);
                var leg = left ? body.LeftLeg : body.RightLeg;
                var output = Uhpa.GaitOutput;
                var anchor = (Vector3)(left ? output.LeftKnee.ContactPosition : output.RightKnee.ContactPosition);
                return (Vector3)CrawlContact.RollingKneeContact(knee.position, foot.position, anchor,
                    new float3(0, 1, 0), leg.MiddleContactDepth, CrawlContact.KneeRollFraction * leg.LowerLength);
            }
            var hand = Uhpa.RigBone(left ? BoneRole.LeftHand : BoneRole.RightHand);
            var arm = left ? body.LeftArm : body.RightArm;
            return hand.position + hand.TransformDirection((Vector3)arm.PalmNormalLocal)
                * CrawlContact.PalmDepth(arm, body, Uhpa.GaitSettings);
        }

        // Highest walkable surface just under the point that does not belong to the player.
        public float FloorHeight(Vector3 point)
        {
            int count = Physics.RaycastNonAlloc(point + Vector3.up * .3f, Vector3.down, hits, 1.5f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.NaN;
            for (int i = 0; i < count; i++)
            {
                if (hits[i].transform.IsChildOf(Player.transform)) continue;
                if (float.IsNaN(best) || hits[i].point.y > best) best = hits[i].point.y;
            }
            return best;
        }

        /// <summary>Puts the body at a world point facing a yaw (the controller is switched off for the jump) and clears its motion.</summary>
        public void Teleport(Vector3 position, float yaw)
        {
            Body.enabled = false;
            Player.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            Body.enabled = true;
            Physics.SyncTransforms();
            Mover.ResetMotionAfterRecovery();
        }

        public void Walk(bool forward) => Mover.AutoMove = forward ? Vector2.up : Vector2.zero;
        public void Crawl(bool pressed) => typeof(StealthTarget)
            .GetProperty("TraversalCrawl", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(Stealth, pressed);
        public void Crouch(bool pressed) => Stealth.SetSneakIntent(pressed);

        public static void CloseScene() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
    }
}
