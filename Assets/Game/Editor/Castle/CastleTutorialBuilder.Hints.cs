using DarkFantasy.Castle;
using DarkFantasy.Hints;
using Unity.Netcode;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class CastleTutorialBuilder
    {
        /// <summary>
        /// The teaching layer, built from the same geometry through the hints system's own Create helpers: one personal raven route, encounter,
        /// physical barrier (the corridor owner passes when the step is done), world text and signal per obstacle and corridor; a team raven, a
        /// gathered-players text and a team barrier in the hall; a personal orb lesson; a team exit barrier with its explanatory text; one
        /// HintDirector (if the scene has none); and the glue component. The lines come from <see cref="CastleHintLines"/> and are also
        /// re-applied at runtime from that table. The whole thing sits under the tutorial root, so it is built once with it (idempotent with Add).
        /// </summary>
        private static void BuildHints(Ctx c, TutorialVolume hall)
        {
            var keys = CastleKeyNames.Default;
            var worldKeys = CastleKeyNames.WorldText;
            var root = new GameObject("Hints").transform;
            root.SetParent(c.Root, false);
            if (Object.FindFirstObjectByType<HintDirector>(FindObjectsInactive.Include) == null)
            {
                var director = new GameObject("Hint Director");
                director.transform.SetParent(root, false);
                director.AddComponent<NetworkObject>();
                director.AddComponent<HintDirector>();
            }
            float ceil = c.Ceiling;

            foreach (var obstacle in c.Obstacles)
            {
                var step = obstacle.Step;
                bool linear = CastleLayout.IsCorridorObstacle(step);
                if (!linear && step != TutorialStep.InspectEquip) continue;      // the secret is never announced
                int k = obstacle.Corridor;
                var group = new GameObject("Corridor " + (k + 1) + " Hints " + CastleHintIds.Slug(step)).transform;
                group.SetParent(root, false);
                Vector3 perch = obstacle.HintPerch.position, start = obstacle.Start.position;
                // The raven comes from ahead of the player (flying towards the player), lands facing back down the corridor, leaves the same way.
                float fly = FlyIn(step);
                // Crouch and equip: solid geometry (the beam wall 5 m ahead of the start, the room's back wall) is right behind the perch, so the raven
                // flies in from behind the player, over the head, and leaves the same way. The sphere sweep of the hint validator is 0.3 m.
                bool fromBehind = step == TutorialStep.Jump || step == TutorialStep.Crouch || step == TutorialStep.InspectEquip; // the path ahead ends in a closed barrier
                var approach = fromBehind
                    ? new[] { perch + new Vector3(-.4f, .8f, -2.2f), perch + new Vector3(.1f, .3f, -.7f) }
                    : new[] { perch + new Vector3(.3f, .7f, fly), perch + new Vector3(.1f, .25f, fly * .4f) };
                var departure = fromBehind
                    ? new[] { perch + new Vector3(0f, .6f, -.6f), perch + new Vector3(-.3f, 1.0f, -2.4f) }
                    : new[] { perch + new Vector3(0f, .6f, fly * .5f), perch + new Vector3(-.2f, 1.1f, fly * 1.3f) };
                var route = HintRavenRoute.Create(CastleHintIds.Route(k, step), approach, perch, 180f, departure, group);
                var encounter = HintEncounter.Create(CastleHintIds.Encounter(k, step), HintAudience.Personal,
                    CastleHintLines.RavenLinesFor(CastleHintIds.Encounter(k, step), keys), route, HintArrivalMode.Flight, HintFocusMode.Free, group);
                Text(CastleHintIds.Text(k, step), CastleHintLines.Control(step, worldKeys), obstacle.HintText.position, group);
                var second = obstacle.transform.Find("HintText2");
                if (second != null) Text(CastleHintIds.Text2(k, step), CastleHintLines.Control2(step, worldKeys), second.position, group);
                var third = obstacle.transform.Find("HintText3");
                if (third != null) Text(CastleHintIds.Text3(k, step), CastleHintLines.Control3(step, worldKeys), third.position, group);
                // The second raven lines of a lesson share the lesson's route: the skeleton lesson (skull off, and skipped) and the closing line after the equip lesson.
                if (step == TutorialStep.Skeleton)
                {
                    HintEncounter.Create(CastleHintIds.Stage2(k, step), HintAudience.Personal, new[] { CastleHintLines.RavenSkullOff(keys) }, route, HintArrivalMode.Flight, HintFocusMode.Free, group);
                    HintEncounter.Create(CastleHintIds.Skip(k), HintAudience.Personal, new[] { CastleHintLines.RavenSkipped }, route, HintArrivalMode.Flight, HintFocusMode.Free, group);
                }
                if (step == TutorialStep.InspectEquip)
                    HintEncounter.Create(CastleHintIds.Done(k), HintAudience.Personal, new[] { CastleHintLines.RavenDone }, route, HintArrivalMode.Flight, HintFocusMode.Free, group);
                Vector3 target = obstacle.End.position;
                if (step == TutorialStep.Skeleton) { var pad = obstacle.transform.Find("Device Pad"); if (pad != null) target = pad.position; }
                if (step == TutorialStep.InspectEquip) target = start + new Vector3(0f, 0f, 2f);
                target.y = c.Root.position.y;
                HintSignal.Create(CastleHintIds.Signal(k, step), "castle.target." + CastleHintIds.Slug(step) + (k + 1), target,
                    HintSignalCondition.TaskDone(encounter.Id), group);
                HintBarrier barrier = null;
                if (linear)
                {
                    Vector3 b = obstacle.Barrier.transform.position;
                    barrier = HintBarrier.Create(CastleHintIds.Gate(k, step), HintBarrierKind.Physical, HintAdmissionMode.Personal,
                        new Vector3(b.x, c.Root.position.y, b.z), Quaternion.identity, new Vector3(CorridorWidth, ceil, .3f), group);
                }
                encounter.Link(new HintTextLink[0], barrier != null ? new[] { barrier } : new HintBarrier[0], new HintSignalLink[0]);
            }

            // Meeting hall: team raven, the gathered count above the table, a beam at the table, team barrier.
            var hallRoot = new GameObject("Hall Hints").transform;
            hallRoot.SetParent(root, false);
            float floorY = c.Root.position.y;
            Vector3 table = c.Root.TransformPoint(c.HallAnchor.localPosition);
            Vector3 hallPerch = HallPerch(hall, floorY);
            var hallRoute = HintRavenRoute.Create(CastleHintIds.HallRoute,
                new[] { hallPerch + new Vector3(1f, .8f, 6f), hallPerch + new Vector3(.3f, .25f, 2.2f) }, hallPerch, 180f,
                new[] { hallPerch + new Vector3(0f, .6f, 3f), hallPerch + new Vector3(-1f, 1.2f, 7f) }, hallRoot);
            var hallEncounter = HintEncounter.Create(CastleHintIds.Hall, HintAudience.Team, CastleHintLines.RavenLinesFor(CastleHintIds.Hall, keys), hallRoute,
                HintArrivalMode.Flight, HintFocusMode.Free, hallRoot);
            hallEncounter.Configure(false, 0, HintRecipientRule.AllConnected);
            Text(CastleHintIds.HallCount, CastleHintLines.HallCount(0, 0), table + new Vector3(0f, 3.5f, 0f), hallRoot);          // above the table and the figure
            HintSignal.Create(CastleHintIds.HallSignal, "castle.target.hall", new Vector3(table.x, floorY, table.z - 1.8f), default, hallRoot);   // on the floor in front of the table
            TeamBarrier(c, hallRoot, CastleHintIds.HallGate, c.HallGate);

            // Orb: a personal lesson per corridor sharing one route and one text, and the exit.
            var orbRoot = new GameObject("Orb Hints").transform;
            orbRoot.SetParent(root, false);
            Vector3 orbPos = c.OrbObject.position;
            Vector3 orbPerch = OrbPerch(orbPos, floorY);
            var orbRoute = HintRavenRoute.Create(CastleHintIds.OrbRoute,
                new[] { orbPerch + new Vector3(1f, .8f, 5f), orbPerch + new Vector3(.3f, .25f, 2f) }, orbPerch, 180f,
                new[] { orbPerch + new Vector3(0f, .6f, 2.5f), orbPerch + new Vector3(-1f, 1.1f, 6f) }, orbRoot);
            for (int k = 0; k < CastleLayout.MaxCorridors; k++)
                HintEncounter.Create(CastleHintIds.OrbEncounter(k), HintAudience.Personal, new[] { CastleHintLines.RavenOrb(keys) }, orbRoute,
                    HintArrivalMode.Flight, HintFocusMode.Free, orbRoot);
            Text(CastleHintIds.OrbText, CastleHintLines.OrbControl(worldKeys), orbPos + new Vector3(0f, 1.5f, -2.2f), orbRoot);
            HintSignal.Create(CastleHintIds.OrbSignal, "castle.target.orb", new Vector3(orbPos.x, c.Root.position.y, orbPos.z), default, orbRoot);
            var exitRoot = new GameObject("Exit Hints").transform;
            exitRoot.SetParent(root, false);
            TeamBarrier(c, exitRoot, CastleHintIds.ExitGate, c.ExitGate);
            Text(CastleHintIds.ExitText, CastleHintLines.ExitText(null, false), c.ExitGate.transform.position + new Vector3(0f, 2.4f, -1.8f), exitRoot);

            var problems = ValidatePerchViews(c.Obstacles, hall, c.OrbRoomVolume, c.OrbObject, c.Root.position.y);
            foreach (string problem in problems) Debug.LogError("[Castle] Raven perch check: " + problem);
            var glue = root.gameObject.AddComponent<CastleTutorialHints>();
            SetRef(glue, "meetingHall", hall);
            SetRef(glue, "orbRoom", c.OrbRoomVolume);
            HintSceneValidator.ValidateAndLog("castle tutorial");   // routes, lines, perch reach: a bad hint is reported here, not by a player who sees nothing
        }

        private static void Text(string id, string phrase, Vector3 position, Transform parent)
        {
            var text = HintWorldText.Create(id, phrase, position, Quaternion.identity, HintTextAnchor.Floating, 3.6f, parent);
            text.Configure(phrase, 3.6f, 1.1f, .3f);   // larger letters than the default: readable from the obstacle start
        }

        /// <summary>
        /// The hall raven sits far enough inside the hall and near its centre line that it is in view from the entrance of EVERY corridor (the four
        /// corridors enter along the south wall, 10 m apart; the outer ones look at it from 17 m to the side, so it has to be about 18 m ahead of
        /// the entrance line). Behind the table, head high.
        /// </summary>
        public static Vector3 HallPerch(TutorialVolume hall, float floorY)
        {
            Vector3 c = hall.WorldCenter; var s = hall.Size;
            return new Vector3(c.x + .3f, floorY + PerchHeight, c.z - s.z * .5f + 19f);
        }

        public static Vector3 OrbPerch(Vector3 orb, float floorY) => new Vector3(orb.x + 3f, floorY + PerchHeight, orb.z - 2f);

        private const float ViewFov = 60f, ViewAspect = 16f / 9f;

        /// <summary>Whether a point is inside the view frustum of a camera at <paramref name="eye"/> looking along <paramref name="forward"/> (vertical FOV, aspect).</summary>
        public static bool PointInView(Vector3 eye, Vector3 forward, Vector3 point, float verticalFov = ViewFov, float aspect = ViewAspect)
        {
            var f = forward.normalized;
            var right = Vector3.Cross(Vector3.up, f).normalized;
            var up = Vector3.Cross(f, right);
            Vector3 d = point - eye;
            float depth = Vector3.Dot(d, f);
            if (depth < .3f) return false;
            float tan = Mathf.Tan(verticalFov * .5f * Mathf.Deg2Rad);
            return Mathf.Abs(Vector3.Dot(d, up)) <= depth * tan && Mathf.Abs(Vector3.Dot(d, right)) <= depth * tan * aspect;
        }

        /// <summary>
        /// From each obstacle start pose (eye 1.5 m, looking down the corridor, 60 degrees vertical, 16:9) the raven's perch must be inside the
        /// frustum and not behind geometry. The same for the hall (from its entrance), the orb room (from its entrance) and the equip pedestals.
        /// Returns a list of problems (empty when everything is in view).
        /// </summary>
        public static System.Collections.Generic.List<string> ValidatePerchViews(System.Collections.Generic.IEnumerable<TutorialObstacle> obstacles, TutorialVolume hall, TutorialVolume orbRoom, Transform orb, float floorY)
        {
            var problems = new System.Collections.Generic.List<string>();
            Physics.SyncTransforms();
            void Check(string what, Vector3 eye, Vector3 perch)
            {
                if (!PointInView(eye, Vector3.forward, perch)) { problems.Add(what + ": the perch is outside the view frustum"); return; }
                if (Physics.Linecast(eye, perch, out var hit, ~0, QueryTriggerInteraction.Ignore)) problems.Add(what + ": the perch is hidden behind " + hit.collider.name);
            }
            foreach (var o in obstacles)
            {
                if (!CastleLayout.IsCorridorObstacle(o.Step) && o.Step != TutorialStep.InspectEquip) continue;
                Check($"corridor {o.Corridor + 1} {o.Step}", o.Start.position + Vector3.up * 1.4f, o.HintPerch.position);
            }
            // The hall is entered from each corridor's end: look at the perch from there, straight ahead like the corridor.
            Vector3 hc = hall.WorldCenter; var hs = hall.Size;
            for (int corridor = 0; corridor < CorridorX.Length; corridor++)
                Check($"hall, from the entrance of corridor {corridor + 1}", new Vector3(hall.transform.parent.position.x + CorridorX[corridor], floorY + 1.5f, hc.z - hs.z * .5f + 1f), HallPerch(hall, floorY));
            Vector3 rc = orbRoom.WorldCenter; var rs = orbRoom.Size;
            Check("orb room", new Vector3(rc.x, floorY + 1.5f, rc.z - rs.z * .5f + 1.5f), OrbPerch(orb.position, floorY));
            return problems;
        }

        /// <summary>The same check on an already built tutorial root (tests).</summary>
        public static System.Collections.Generic.List<string> ValidateBuiltPerchViews(GameObject root) =>
            ValidatePerchViews(root.GetComponentsInChildren<TutorialObstacle>(true), root.transform.Find("Meeting Hall/Meeting Hall Volume").GetComponent<TutorialVolume>(),
                root.transform.Find("Orb Room/Orb Room Volume").GetComponent<TutorialVolume>(), root.transform.Find("Orb Room/Necromancer Orb"), root.transform.position.y);

        private static void TeamBarrier(Ctx c, Transform parent, string id, TutorialGate gate)
        {
            float h = gate.Blocker.transform.localScale.y;
            HintBarrier.Create(id, HintBarrierKind.Physical, HintAdmissionMode.Team, gate.transform.position, Quaternion.identity, new Vector3(6f, h, .3f), parent);
        }
    }
}
