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
                var route = HintRavenRoute.Create(CastleHintIds.Route(k, step),
                    new[] { perch + new Vector3(0f, -.2f, -3.2f), perch + new Vector3(0f, -.1f, -1.4f) }, perch, 180f,
                    new[] { perch + new Vector3(0f, 0f, -2.5f), perch + new Vector3(0f, .3f, -5.5f) }, group);
                var encounter = HintEncounter.Create(CastleHintIds.Encounter(k, step), HintAudience.Personal,
                    new[] { CastleHintLines.RavenIntro(step, keys) }, route, HintArrivalMode.Flight, HintFocusMode.Free, group);
                HintWorldText.Create(CastleHintIds.Text(k, step), CastleHintLines.Control(step, keys), obstacle.HintText.position, Quaternion.identity,
                    HintTextAnchor.Floating, 3.4f, group);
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

            // Meeting hall: team raven, gathered text, team barrier.
            var hallRoot = new GameObject("Hall Hints").transform;
            hallRoot.SetParent(root, false);
            Vector3 hc = hall.WorldCenter, hs = hall.Size;
            Vector3 hallPerch = hc + new Vector3(0f, 2.2f, -hs.z * .2f);
            var hallRoute = HintRavenRoute.Create(CastleHintIds.HallRoute,
                new[] { hallPerch + new Vector3(-7f, .3f, -6f), hallPerch + new Vector3(-2.5f, .1f, -2.5f) }, hallPerch, 180f,
                new[] { hallPerch + new Vector3(3f, .4f, -3f), hallPerch + new Vector3(8f, .8f, -7f) }, hallRoot);
            var hallEncounter = HintEncounter.Create(CastleHintIds.Hall, HintAudience.Team, new[] { CastleHintLines.RavenHall(keys) }, hallRoute,
                HintArrivalMode.Flight, HintFocusMode.Free, hallRoot);
            hallEncounter.Configure(false, 0, HintRecipientRule.AllConnected);
            HintWorldText.Create(CastleHintIds.HallCount, CastleHintLines.HallCount(0, 0), hc + new Vector3(0f, 1.7f, -hs.z * .5f + 1.2f), Quaternion.identity,
                HintTextAnchor.Floating, 3.2f, hallRoot);
            TeamBarrier(c, hallRoot, CastleHintIds.HallGate, c.HallGate);

            // Orb: a personal lesson per corridor sharing one route and one text, and the exit.
            var orbRoot = new GameObject("Orb Hints").transform;
            orbRoot.SetParent(root, false);
            Vector3 orbPos = c.OrbObject.position;
            var orbRoute = HintRavenRoute.Create(CastleHintIds.OrbRoute,
                new[] { orbPos + new Vector3(5f, 1.4f, -7f), orbPos + new Vector3(2.4f, .5f, -3.4f) }, orbPos + new Vector3(2.2f, .3f, -3f), 160f,
                new[] { orbPos + new Vector3(4f, 1f, -5f), orbPos + new Vector3(8f, 1.6f, -9f) }, orbRoot);
            for (int k = 0; k < CastleLayout.MaxCorridors; k++)
                HintEncounter.Create(CastleHintIds.OrbEncounter(k), HintAudience.Personal, new[] { CastleHintLines.RavenOrb(keys) }, orbRoute,
                    HintArrivalMode.Flight, HintFocusMode.Free, orbRoot);
            HintWorldText.Create(CastleHintIds.OrbText, CastleHintLines.OrbControl(keys), orbPos + new Vector3(0f, 1.5f, -2.2f), Quaternion.identity,
                HintTextAnchor.Floating, 3.2f, orbRoot);
            HintSignal.Create(CastleHintIds.OrbSignal, "castle.target.orb", new Vector3(orbPos.x, c.Root.position.y, orbPos.z), default, orbRoot);
            var exitRoot = new GameObject("Exit Hints").transform;
            exitRoot.SetParent(root, false);
            TeamBarrier(c, exitRoot, CastleHintIds.ExitGate, c.ExitGate);
            HintWorldText.Create(CastleHintIds.ExitText, CastleHintLines.ExitText(null, false), c.ExitGate.transform.position + new Vector3(0f, 2.4f, -1.8f),
                Quaternion.identity, HintTextAnchor.Floating, 3.6f, exitRoot);

            var glue = root.gameObject.AddComponent<CastleTutorialHints>();
            SetRef(glue, "meetingHall", hall);
            SetRef(glue, "orbRoom", c.OrbRoomVolume);
            HintSceneValidator.ValidateAndLog("castle tutorial");   // routes, lines, perch reach: a bad hint is reported here, not by a player who sees nothing
        }

        private static void TeamBarrier(Ctx c, Transform parent, string id, TutorialGate gate)
        {
            float h = gate.Blocker.transform.localScale.y;
            HintBarrier.Create(id, HintBarrierKind.Physical, HintAdmissionMode.Team, gate.transform.position, Quaternion.identity, new Vector3(6f, h, .3f), parent);
        }
    }
}
