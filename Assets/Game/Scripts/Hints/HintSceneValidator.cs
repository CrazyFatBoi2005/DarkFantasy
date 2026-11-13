using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Hints
{
    /// <summary>
    /// Checks the hint content of the loaded scene(s) so a bad route or empty line is found when the scene is built, not by a player who sees nothing.
    /// Scene builders call <see cref="ValidateAndLog"/>. Works in edit mode (uses scene objects and physics queries only).
    /// Checks per encounter: valid id, at least one non-empty line, a route that is active, a perch that is not inside geometry and has ground
    /// below it within reach of the eye, at least one approach waypoint, flight paths free of walls, a hatch with a free flap volume.
    /// Also: glyph coverage and barrier overlap of world texts, and empty links.
    /// </summary>
    public static class HintSceneValidator
    {
        public const float MaxPerchHeightAboveGround = 12f;

        public static bool Validate(List<string> problems, int layerMask = ~0)
        {
            Physics.SyncTransforms();
            int before = problems.Count;
            foreach (var enc in Object.FindObjectsByType<HintEncounter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (enc == null) continue;
                string who = "Encounter '" + enc.Id + "': ";
                var def = enc.ToDef();
                if (!HintIds.IsValid(def.Id)) problems.Add(who + "id is empty or longer than " + HintIds.MaxBytes + " bytes.");
                bool anyText = false;
                foreach (var line in def.Lines) if (!string.IsNullOrWhiteSpace(line.Text)) anyText = true;
                if (!anyText) problems.Add(who + "has no line of text; the subtitle would be empty.");
                var route = enc.Route;
                if (route == null) { problems.Add(who + "has no raven route."); }
                else ValidateRoute(who, route, def.Arrival, problems, layerMask);
                foreach (var link in enc.WorldTexts) if (link.text == null) problems.Add(who + "a world text link is empty.");
                foreach (var b in enc.BarriersOpenedOnTaskDone) if (b == null) problems.Add(who + "a linked barrier is missing.");
                foreach (var l in enc.Signals) if (l.signal == null) problems.Add(who + "a linked signal is missing.");
            }
            foreach (var text in Object.FindObjectsByType<HintWorldText>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (text == null) continue;
                if (!text.ValidateGlyphs(out var glyphs)) problems.Add(glyphs);
                if (!text.ValidateReadability(out var readable)) problems.Add(readable);
            }
            return problems.Count == before;
        }

        private static void ValidateRoute(string who, HintRavenRoute route, HintArrivalMode mode, List<string> problems, int layerMask)
        {
            who += "route '" + route.Id + "': ";
            if (!route.isActiveAndEnabled) problems.Add(who + "the route object is inactive, so its id is not registered and clients cannot find it.");
            if (mode == HintArrivalMode.VentHatch)
            {
                if (route.Hatch == null) { problems.Add(who + "arrival is VentHatch but the route has no hatch."); return; }
                if (!route.Hatch.ValidateClearance(out var clearance, layerMask)) problems.Add(who + clearance);
                return;
            }
            if (route.Perch == null) { problems.Add(who + "has no perch."); return; }
            if (route.ApproachCount < 1) problems.Add(who + "has no approach waypoint: the raven would not fly in.");
            Vector3 perch = route.Perch.position;
            if (Physics.CheckSphere(perch, .2f, layerMask, QueryTriggerInteraction.Ignore)) problems.Add(who + "the perch is inside geometry.");
            if (!Physics.Raycast(perch, Vector3.down, out var ground, 40f, layerMask, QueryTriggerInteraction.Ignore))
                problems.Add(who + "no ground below the perch within 40 m: the raven would hover over nothing.");
            else if (ground.distance > MaxPerchHeightAboveGround)
                problems.Add(who + "the perch is " + ground.distance.ToString("0.0") + " m above the ground, higher than a player can reasonably see (" + MaxPerchHeightAboveGround + " m).");
            if (!route.Validate(mode, out var path, layerMask)) problems.Add(path);
        }

        /// <summary>Validates and writes one line per problem (warnings) or one summary line. Returns true when there is no problem.</summary>
        public static bool ValidateAndLog(string label = "scene")
        {
            var problems = new List<string>();
            bool ok = Validate(problems);
            if (ok) Debug.Log("[Hints] " + label + ": hint content is valid.");
            else foreach (var p in problems) Debug.LogWarning("[Hints] " + label + ": " + p);
            return ok;
        }
    }
}
