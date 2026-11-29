using System;
using System.Collections.Generic;
using DarkFantasy.Frank;
using DarkFantasy.Noise;
using DarkFantasy.Stealth;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace DarkFantasy.FranksConveyor
{
    public enum FrankHuntStage : byte { Asleep, Waking, Patrol, Investigating, Pursuing, Searching, Strike = 7, Recovery, Holding }

    public sealed class FrankHunt : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField, Min(.1f)] private float walkSpeed = 1.6f;
        [SerializeField, Min(.1f)] private float chaseSpeed = 3.4f;
        [SerializeField, Min(.1f)] private float agentRadius = .30f;
        [SerializeField, Min(.1f)] private float agentHeight = 1.8f;
        [Header("Senses")]
        [SerializeField, Min(.1f)] private float hearingRange = 34f;
        [SerializeField] private NavMeshData navigation;
        [SerializeField, Min(.1f)] private float wakeSeconds = 1.6f;
        [SerializeField, Min(.1f)] private float searchSeconds = 7f;
        [Header("Night house patrol")]
        [SerializeField] private FrankHuntRoom[] houseRooms = Array.Empty<FrankHuntRoom>();
        [SerializeField] private Transform[] housePatrol = Array.Empty<Transform>();
        [SerializeField, Range(2f, 3f), Tooltip("Seconds Frank listens before responding to a loud voice in the house.")]
        private float voiceDecisionDelay = 2.5f;
        [Header("Attacks")]
        [SerializeField, Min(.1f)] private float grabReach = 1.04f;
        [SerializeField, Min(.1f)] private float recoverySeconds = 1.4f;

        private Transform actor, house, target;
        private FrankCharacter character;
        private FrankContactAudio contactAudio;
        private FrankGrabPose grabPose;
        private bool missedGrab, impactPoseQueued;
        private NpcVision vision;
        private NavMeshData mesh;
        private NavMeshDataInstance meshInstance;
        private NavMeshPath path;
        private readonly List<NavMeshBuildSource> sources = new();
        private readonly RaycastHit[] doorHits = new RaycastHit[12];
        private DoorInteract[] doors = Array.Empty<DoorInteract>();
        private DoorInteract entrance;
        private Vector3[] patrol = Array.Empty<Vector3>();
        private Vector3 start, destination, lastSeen, lastDirection;
        private Quaternion lastRotation;
        private int patrolIndex, searchIndex, cornerIndex;
        private Vector3[] corners = Array.Empty<Vector3>();
        private float until, pathAt, listenAt, lastNoise;
        private RoomNoiseDecision? voiceDecision;
        private bool followingVoiceClue;
        private bool hasDestination;
        private bool forcedExit;
        private bool followedNightTrail;
        private const float EyeHeight = 1.4f;
        internal const float FootOffset = .5f;
        private const float ArrivalDistance = .26f;

        public FrankHuntStage Stage { get; private set; }
        public bool AwakeForHunt => Stage != FrankHuntStage.Asleep;
        public Vector3 Position => actor.position;
        public Quaternion Rotation => actor.rotation;
        public bool Ready => meshInstance.valid;
        public FrankAttack Attack { get; private set; }
        public double AttackStarted { get; private set; }
        public Transform Victim => Stage == FrankHuntStage.Holding ? target : null;
        public bool MissedGrab => missedGrab;
        public bool HasHouseRooms => houseRooms.Length != 0;

        private static double PresentationClock => NetworkManager.Singleton && NetworkManager.Singleton.IsListening
            ? NetworkManager.Singleton.ServerTime.Time : Time.timeAsDouble;

        public void Configure(Transform root, Transform home, DoorInteract front, Vector3 bedroom, float run)
        {
            path ??= new NavMeshPath();
            actor = root;
            house = home;
            entrance = front;
            start = bedroom;
            chaseSpeed = Mathf.Max(walkSpeed, run);
            if (!Application.isPlaying) return;
            character = actor.GetComponentInChildren<FrankCharacter>(true);
            vision = actor.GetComponent<NpcVision>() ?? actor.gameObject.AddComponent<NpcVision>();
            if (character && character.TryGetComponent<Animator>(out var animator) && animator.isHuman)
                vision.ConfigureNeutralHead(animator.GetBoneTransform(HumanBodyBones.Head));
            vision.enabled = false;
            if (character)
            {
                character.UseExternalHunt = true;
                contactAudio = character.GetComponent<FrankContactAudio>();
                grabPose = character.GetComponent<FrankGrabPose>() ?? character.gameObject.AddComponent<FrankGrabPose>();
            }
            doors = home.GetComponentsInChildren<DoorInteract>(true);
        }

        internal FrankHuntRoom RoomAt(Vector3 position)
        {
            foreach (var room in houseRooms)
                if (room && room.Contains(position)) return room;
            return null;
        }

        public void SetRooms(FrankHuntRoom[] rooms, Transform[] patrolPoints)
        {
            houseRooms = rooms;
            housePatrol = patrolPoints;
        }

        public bool BuildNavigation(Bounds bounds)
        {
            if (meshInstance.valid) return true;
            if (!navigation)
            {
                if (!Application.isEditor) return false;
                mesh = BakeNavigation(bounds);
            }
            var data = navigation ? navigation : mesh;
            if (!data) return false;
            meshInstance = NavMesh.AddNavMeshData(data);
            patrol = new[] { start, house.TransformPoint(new Vector3(2.9f, 2.72f, -3.3f)),
                house.TransformPoint(new Vector3(3.92f, 0f, 0f)), house.TransformPoint(new Vector3(3.92f, 0f, 4.35f)) };
            return meshInstance.valid;
        }

        public NavMeshData BakeNavigation(Bounds bounds)
        {
            Physics.SyncTransforms();
            NavMeshBuilder.CollectSources(bounds, ~0, NavMeshCollectGeometry.PhysicsColliders, 0,
                new List<NavMeshBuildMarkup>(), sources);
            sources.RemoveAll(source => source.component &&
                (source.component.transform.IsChildOf(actor) || source.component.GetComponentInParent<DoorInteract>() ||
                 source.component.GetComponentInParent<HouseWindowLadder>() || source.component.GetComponentInParent<CharacterController>() ||
                 source.component.GetComponentInParent<Rigidbody>()));
            var settings = NavMesh.GetSettingsByIndex(0);
            settings.agentRadius = agentRadius;
            settings.agentHeight = agentHeight;
            settings.agentClimb = .30f;
            settings.agentSlope = 48f;
            settings.overrideVoxelSize = true;
            settings.voxelSize = .09f;
            settings.minRegionArea = .1f;
            var baked = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            sources.Clear();
            return baked;
        }

        public static bool InStrikeRange(Vector3 delta, float reach) =>
            Mathf.Abs(delta.y) <= .85f && delta.x * delta.x + delta.z * delta.z <= reach * reach;

        public static bool CanWake(bool escape, bool grace, float strength, float threshold, bool onTrail) =>
            escape && !grace && (onTrail || strength >= threshold);

        public bool Wake(Vector3 clue, bool trail)
        {
            if (AwakeForHunt || !Ready || !NavMesh.SamplePosition(start, out var floor, 1.7f, NavMesh.AllAreas) ||
                Mathf.Abs(floor.position.y - start.y) > .6f) return false;
            actor.SetPositionAndRotation(floor.position + Vector3.up * FootOffset, actor.rotation);
            actor.gameObject.SetActive(true);
            vision.enabled = true;
            Stage = FrankHuntStage.Waking;
            until = Time.time + wakeSeconds;
            forcedExit = trail;
            SetDestination(clue);
            return true;
        }

        public bool BeginAwakePatrol()
        {
            if (!Ready) return false;
            Vector3 feet = actor.position - Vector3.up * FootOffset;
            if (!TryPatrolFloor(feet, out var floor))
            {
                if (housePatrol.Length == 0 || !housePatrol[0] ||
                    !TryPatrolFloor(housePatrol[0].position, out floor))
                    return false;
            }

            ResetHunt();
            actor.position = floor + Vector3.up * FootOffset;
            actor.gameObject.SetActive(true);
            vision.enabled = true;
            Stage = FrankHuntStage.Patrol;
            if (housePatrol.Length != 0)
            {
                var points = new List<Vector3>(housePatrol.Length);
                foreach (var point in housePatrol)
                    if (point && TryPatrolFloor(point.position, out var step)) points.Add(step);
                if (points.Count != 0) patrol = points.ToArray();
            }
            AdvancePatrol();
            return true;
        }

        public void FollowNightEscapeTrail(Vector3 clue)
        {
            if (followedNightTrail) return;
            if (Stage == FrankHuntStage.Pursuing)
            {
                followedNightTrail = true;
                return;
            }
            if (Stage != FrankHuntStage.Patrol && Stage != FrankHuntStage.Investigating &&
                Stage != FrankHuntStage.Searching) return;
            followedNightTrail = true;
            voiceDecision = null;
            followingVoiceClue = false;
            forcedExit = true;
            Stage = FrankHuntStage.Investigating;
            SetDestination(clue);
        }

        private static bool TryPatrolFloor(Vector3 feet, out Vector3 floor)
        {
            const float snapRange = 1.7f;
            const float maxHeightDifference = .6f;
            if (NavMesh.SamplePosition(feet, out var hit, snapRange, NavMesh.AllAreas) &&
                Mathf.Abs(feet.y - hit.position.y) < maxHeightDifference)
            {
                floor = hit.position;
                return true;
            }
            floor = default;
            return false;
        }

        public float Audible(NoiseEvent noise)
        {
            Vector3 origin = AwakeForHunt ? actor.position : start + Vector3.up;
            if (Mathf.Abs(origin.y - noise.Position.y) > 8f) return 0f;
            float distance = Vector3.Distance(origin, noise.Position);
            if (distance >= hearingRange) return 0f;
            if (Ready)
            {
                var a = AwakeForHunt ? origin - Vector3.up * FootOffset : start;
                if (NavMesh.SamplePosition(a, out var begin, 1f, NavMesh.AllAreas) &&
                    NavMesh.SamplePosition(noise.Position, out var end, 1.3f, NavMesh.AllAreas))
                {
                    var acousticPath = new NavMeshPath();
                    if (!NavMesh.CalculatePath(begin.position, end.position, NavMesh.AllAreas, acousticPath) ||
                        acousticPath.status != NavMeshPathStatus.PathComplete) return 0f;
                    var points = acousticPath.corners;
                    float travel = 0f;
                    float attenuation = 1f;
                    var heardThrough = new HashSet<DoorInteract>();
                    for (int i = 1; i < points.Length; i++)
                    {
                        travel += Vector3.Distance(points[i - 1], points[i]);
                        var door = DoorInSegment(points[i - 1], points[i], true);
                        if (door && heardThrough.Add(door)) attenuation *= .8f;
                    }
                    // Sound cuts corners inside a room; use the walkable detour to penalize indirect routes.
                    float soundDistance = Mathf.Lerp(distance, Mathf.Max(distance, travel), .35f);
                    return noise.Intensity * attenuation * Mathf.Clamp01(1f - soundDistance / hearingRange);
                }
            }
            return noise.Intensity * Mathf.Clamp01(1f - distance / hearingRange) *
                (vision.Blocked(origin, noise.Position + Vector3.up * .5f) ? .35f : 1f);
        }

        public void Hear(Vector3 position, float strength)
        {
            if (!AwakeForHunt || forcedExit || voiceDecision.HasValue || followingVoiceClue || Stage == FrankHuntStage.Pursuing ||
                Stage == FrankHuntStage.Strike || Stage == FrankHuntStage.Holding || Stage == FrankHuntStage.Recovery) return;
            if (Time.time < listenAt && strength < lastNoise) return;
            listenAt = Time.time + 1.5f;
            lastNoise = strength;
            if (Stage != FrankHuntStage.Waking) Stage = FrankHuntStage.Investigating;
            SetDestination(position);
        }

        internal void HearHouseVoice(Vector3 position, double heardAt)
        {
            if (voiceDecision.HasValue || forcedExit ||
                Stage != FrankHuntStage.Patrol && Stage != FrankHuntStage.Investigating &&
                Stage != FrankHuntStage.Searching) return;

            var room = RoomAt(position);
            if (!room || !room.InvestigationPoint) return;
            voiceDecision = new RoomNoiseDecision(room, position, heardAt, voiceDecisionDelay);
        }

        public static double RoomVoiceDecisionTime(double heardAt, float delay) =>
            heardAt + Mathf.Clamp(delay, 2f, 3f);

        public static Vector3 RoomVoiceDestination(bool alreadyInRoom, Vector3 roomArrival, Vector3 source) =>
            alreadyInRoom ? source : roomArrival;

        internal readonly struct RoomNoiseDecision
        {
            private readonly FrankHuntRoom room;
            private readonly Vector3 source, roomArrival;
            private readonly double decideAt;

            internal RoomNoiseDecision(FrankHuntRoom room, Vector3 source, double heardAt, float delay)
            {
                this.room = room;
                this.source = source;
                roomArrival = room.InvestigationPoint.position;
                decideAt = RoomVoiceDecisionTime(heardAt, delay);
            }

            internal bool TryDecide(double now, FrankHuntRoom frankRoom, out Vector3 destination)
            {
                if (now < decideAt)
                {
                    destination = default;
                    return false;
                }
                destination = RoomVoiceDestination(frankRoom == room, roomArrival, source);
                return true;
            }
        }

        public void Tick(IReadOnlyList<Transform> members, Predicate<Transform> eligible,
            Predicate<Transform> victimAvailable, Action<Transform> begin, Action<Transform> finish) =>
            TickAt(Time.timeAsDouble, members, eligible, victimAvailable, begin, finish);

        private void TickAt(double time, IReadOnlyList<Transform> members, Predicate<Transform> eligible,
            Predicate<Transform> victimAvailable, Action<Transform> begin, Action<Transform> finish)
        {
            float now = (float)time;
            if (Stage == FrankHuntStage.Asleep) return;
            if (Stage == FrankHuntStage.Waking)
            {
                if (now < until) return;
                Stage = FrankHuntStage.Investigating;
            }
            if (Stage == FrankHuntStage.Strike)
            {
                if (FrankCharacter.StrikeTick(PresentationClock - AttackStarted) < FrankCharacter.GrabFrame) return;
                if (target && eligible(target) && Reaches(target, true) && grabPose && grabPose.CanHold(target))
                {
                    Stage = FrankHuntStage.Holding;
                    begin(target);
                    return;
                }
                missedGrab = true;
                Stage = FrankHuntStage.Recovery;
                until = now + recoverySeconds;
                return;
            }
            if (Stage == FrankHuntStage.Holding)
            {
                bool valid = target && victimAvailable(target);
                if (valid)
                {
                    if (FrankCharacter.StrikeTick(PresentationClock - AttackStarted) < FrankCharacter.ImpactTick) return;
                    // Let LateUpdate solve the paired contact pose before the server freezes and launches the skull.
                    if (!impactPoseQueued) { impactPoseQueued = true; return; }
                    finish(target);
                }
                else missedGrab = true;
                Stage = FrankHuntStage.Recovery;
                until = now + recoverySeconds * 1.5f;
                return;
            }
            if (Stage == FrankHuntStage.Recovery && now < until) return;
            Attack = FrankAttack.None;

            var previous = target;
            target = SeenTarget(members, eligible, DetectionStage.Detected);
            if (target)
            {
                voiceDecision = null;
                followingVoiceClue = false;
                bool continuing = (Stage == FrankHuntStage.Pursuing || Stage == FrankHuntStage.Recovery) && target == previous;
                forcedExit = false;
                Stage = FrankHuntStage.Pursuing;
                lastDirection = continuing ? target.position - lastSeen : target.position - actor.position;
                var planarDirection = Vector3.ProjectOnPlane(lastDirection, Vector3.up);
                if (planarDirection.sqrMagnitude > .02f) lastRotation = Quaternion.LookRotation(planarDirection);
                lastSeen = target.position;
                SetDestination(lastSeen);
                if (Reaches(target, false))
                {
                    Face(target.position, 720f);
                    Stage = FrankHuntStage.Strike;
                    Attack = FrankAttack.Strike;
                    AttackStarted = PresentationClock;
                    missedGrab = impactPoseQueued = false;
                    return;
                }
            }
            else if (voiceDecision is { } decision)
            {
                if (!decision.TryDecide(time, RoomAt(actor.position - Vector3.up * FootOffset),
                    out var voiceTarget)) return;
                voiceDecision = null;
                followingVoiceClue = true;
                Stage = FrankHuntStage.Investigating;
                SetDestination(voiceTarget);
            }
            else if (Stage == FrankHuntStage.Pursuing || Stage == FrankHuntStage.Recovery)
            {
                Stage = FrankHuntStage.Investigating;
                SetDestination(lastSeen);
            }
            // An unconfirmed sighting should not steer Frank straight to a source he only heard as a room.
            else if (!followingVoiceClue && !forcedExit && (Stage == FrankHuntStage.Patrol || Stage == FrankHuntStage.Investigating ||
                Stage == FrankHuntStage.Searching) &&
                SeenTarget(members, eligible, DetectionStage.Suspicious) is Transform clue && clue)
            {
                Stage = FrankHuntStage.Investigating;
                lastSeen = vision.Memories[clue.GetComponent<StealthTarget>()].LastKnown;
                SetDestination(lastSeen);
                if ((lastSeen - actor.position).sqrMagnitude < 2.2f * 2.2f)
                {
                    Face(lastSeen, 540f);
                    return;
                }
            }

            if (hasDestination && WalkToDestination(Stage == FrankHuntStage.Pursuing || forcedExit ? chaseSpeed : walkSpeed)) return;
            followingVoiceClue = false;
            if (Stage == FrankHuntStage.Pursuing)
            {
                Stage = FrankHuntStage.Investigating;
                target = null;
            }
            if (Stage == FrankHuntStage.Investigating)
            {
                Stage = FrankHuntStage.Searching;
                forcedExit = false;
                searchIndex = 0;
                until = now + searchSeconds;
                lastSeen = actor.position - Vector3.up * FootOffset;
                lastRotation = actor.rotation;
            }
            if (Stage == FrankHuntStage.Searching && now < until)
            {
                Face(lastSeen + lastRotation * Quaternion.Euler(0, searchIndex % 2 == 0 ? -55f : 55f, 0) * Vector3.forward * 5f, 140f);
                if (searchIndex < 2 && now >= until - searchSeconds + (searchIndex + 1) * 1.25f)
                {
                    var direction = lastRotation * Quaternion.Euler(0, searchIndex++ == 0 ? -55f : 55f, 0) * Vector3.forward;
                    SetDestination(lastSeen + direction * 2.2f);
                }
                return;
            }
            Stage = FrankHuntStage.Patrol;
            AdvancePatrol();
        }

        private void AdvancePatrol()
        {
            if (patrol.Length != 0) SetDestination(patrol[patrolIndex++ % patrol.Length]);
        }

        private Transform SeenTarget(IReadOnlyList<Transform> members, Predicate<Transform> eligible, DetectionStage required)
        {
            Transform best = null;
            float distance = float.PositiveInfinity;
            foreach (var member in members)
            {
                if (!member || !eligible(member)) continue;
                var stealth = member.GetComponent<StealthTarget>();
                if (stealth && (!vision.Memories.TryGetValue(stealth, out var memory) || memory.Stage != required || !vision.CanSee(stealth))) continue;
                if (!stealth && (required != DetectionStage.Detected || !VisibleFallback(member))) continue;
                if (member == target) return member;
                float candidate = (member.position - actor.position).sqrMagnitude;
                if (candidate < distance) { distance = candidate; best = member; }
            }
            return best;
        }

        private bool VisibleFallback(Transform member)
        {
            var aim = member.position + Vector3.up * EyeHeight;
            return NpcVision.Contains(vision.Eye, actor.rotation, aim, 12f, 90f, 70f) &&
                !vision.Blocked(vision.Eye, aim, member);
        }

        private bool Reaches(Transform member, bool committed)
        {
            var delta = member.position - (actor.position - Vector3.up * FootOffset);
            var planar = Vector3.ProjectOnPlane(delta, Vector3.up);
            return InStrikeRange(delta, grabReach) && (!committed || planar.sqrMagnitude < .02f ||
                Vector3.Dot(actor.forward, planar.normalized) >= .45f) &&
                !vision.Blocked(actor.position + Vector3.up * .75f, member.position + Vector3.up, member);
        }

        private void SetDestination(Vector3 point)
        {
            if (hasDestination && (destination - point).sqrMagnitude < .12f) return;
            destination = point;
            hasDestination = true;
            pathAt = 0f;
        }

        private bool WalkToDestination(float speed)
        {
            var foot = actor.position - Vector3.up * FootOffset;
            if (Time.time >= pathAt)
            {
                pathAt = Time.time + .25f;
                cornerIndex = 1;
                if (!NavMesh.SamplePosition(destination, out var end, 1.25f, NavMesh.AllAreas) ||
                    !NavMesh.CalculatePath(foot, end.position, NavMesh.AllAreas, path))
                    corners = Array.Empty<Vector3>();
                else corners = path.corners;
            }
            while (cornerIndex < corners.Length && (corners[cornerIndex] - foot).sqrMagnitude < ArrivalDistance * ArrivalDistance)
                cornerIndex++;
            if (cornerIndex >= corners.Length) { hasDestination = false; return false; }
            var next = corners[cornerIndex];
            var towards = Vector3.MoveTowards(foot, next, speed * Time.deltaTime);
            if (DoorInSegment(foot, Vector3.MoveTowards(foot, next, 1f), false) is DoorInteract door && door)
            {
                if (door == entrance && !door.Open) { hasDestination = false; return false; }
                if (!door.Open) door.SetOpen(true);
                Face(next, 540f);
                return true;
            }
            Face(next, 540f);
            actor.position = towards + Vector3.up * FootOffset;
            return true;
        }

        private DoorInteract DoorInSegment(Vector3 from, Vector3 to, bool acoustic)
        {
            var delta = to - from;
            if (delta.sqrMagnitude < .001f) return null;
            int count = Physics.SphereCastNonAlloc(from + Vector3.up * .75f, acoustic ? .01f : agentRadius * .75f,
                delta.normalized, doorHits, delta.magnitude, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var door = doorHits[i].collider.GetComponentInParent<DoorInteract>();
                if (door && Array.IndexOf(doors, door) >= 0 && (!door.Open || !acoustic && !door.ClearForFrank)) return door;
            }
            return null;
        }

        private void Face(Vector3 point, float degrees)
        {
            var delta = Vector3.ProjectOnPlane(point - actor.position, Vector3.up);
            if (delta.sqrMagnitude > .0025f)
                actor.rotation = Quaternion.RotateTowards(actor.rotation, Quaternion.LookRotation(delta), degrees * Time.deltaTime);
        }

        public Vector3 SkullLaunch() => grabPose
            ? grabPose.SkullLaunch(actor.forward)
            : FrankGrabPose.StrikeLaunch(actor.forward, actor.forward);

        public void PlayContact(Vector3 feet, Vector3 impact, Camera victimView)
        {
            if (contactAudio) contactAudio.PlayContact(feet, impact);
            DarkFantasy.Feedback.CameraShake.Impulse(impact, .85f, victimView);
        }

        public void ApplyPresentation(FrankHuntStage stage, FrankAttack attack, double began,
            Transform victim = null, bool missed = false)
        {
            if (!character) return;
            character.ForceHunt = stage == FrankHuntStage.Pursuing ||
                stage == FrankHuntStage.Strike || stage == FrankHuntStage.Holding || forcedExit;
            character.Attack = attack;
            if (attack == FrankAttack.Strike)
            {
                int tick = FrankCharacter.StrikeTick(PresentationClock - began);
                int frame = FrankCharacter.StrikePoseFrame(tick);
                int shownFrame = missed ? Mathf.Max(0, FrankCharacter.GrabFrame * 2 - frame)
                    : stage == FrankHuntStage.Holding ? Mathf.Min(frame, FrankCharacter.FaceHitFrame) : frame;
                character.AttackFrame = shownFrame;
                float heldProgress = Mathf.InverseLerp(FrankCharacter.GrabFrame, FrankCharacter.FaceHitFrame, frame);
                if (grabPose) grabPose.Present(victim, actor, heldProgress, tick, stage == FrankHuntStage.Recovery && !missed);
            }
            else ReleaseGrab();
        }

        public void ReleaseGrab()
        {
            if (grabPose) grabPose.Release();
        }

        public void ResetHunt()
        {
            Stage = FrankHuntStage.Asleep;
            target = null;
            voiceDecision = null;
            followingVoiceClue = false;
            until = pathAt = listenAt = lastNoise = 0;
            hasDestination = forcedExit = false;
            followedNightTrail = false;
            patrolIndex = searchIndex = cornerIndex = 0;
            if (vision) vision.enabled = false;
            Attack = FrankAttack.None;
            missedGrab = impactPoseQueued = false;
            ApplyPresentation(Stage, Attack, 0d);
        }

        private void OnDestroy()
        {
            ReleaseGrab();
            if (meshInstance.valid) meshInstance.Remove();
            if (mesh)
            {
                if (Application.isPlaying) Destroy(mesh);
                else DestroyImmediate(mesh);
            }
        }
    }
}
