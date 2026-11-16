using System.Collections.Generic;
using UnityEngine;

namespace UHPA.Playground.Showcase
{
    /// <summary>
    /// Station 11's closed, kinematic drop course. The three ledge heights are the requested .5/1/1.5 L;
    /// the host owns gravity, while UHPA receives the same grounded/velocity/ETA samples as a jump.
    /// </summary>
    public sealed class JumpDropCourse
    {
        public struct Sample
        {
            public Vector3 Position;
            public float Yaw, VerticalVelocity, LandingSeconds;
            public bool Grounded;
            public int DropIndex;
        }

        private struct Ledge
        {
            public float Start, RampEnd, Edge, Height;
            public TerrainCourse Ramp;
        }

        private const float SamplesPerSecond = 240f;
        private readonly List<Sample> samples = new List<Sample>();
        private readonly Ledge[] ledges = new Ledge[3];
        private readonly float leg, height, walk, gravity, anchorZ, responseSeconds, turnSeconds;
        private Vector3 cursor;
        private float cursorYaw, verticalSpeed;
        private bool grounded = true;
        private readonly float returnX;
        private float farZ;

        public float Duration => (samples.Count - 1) / SamplesPerSecond;
        public float[] TakeoffSeconds { get; } = new float[3];
        public float[] TouchdownSeconds { get; } = new float[3];
        public float MinimumZ => anchorZ - farZ - leg;
        public float MaximumZ => anchorZ + leg;
        public float MidpointZ => (MinimumZ + MaximumZ) * .5f;
        public float Extent => (MaximumZ - MinimumZ) * .5f + height;

        public JumpDropCourse(float leg, float height, float walkSpeed, float gravity, float anchorZ,
            float originalSpan, float responseSeconds, float turnSeconds)
        {
            this.leg = leg; this.height = height; walk = walkSpeed; this.gravity = gravity;
            this.anchorZ = anchorZ; this.responseSeconds = responseSeconds; this.turnSeconds = turnSeconds;
            returnX = height; // A body-height lateral lane clears the half-height-wide ramp and both feet.
            float next = originalSpan + 2f * leg;
            for (int i = 0; i < ledges.Length; i++)
            {
                float rise = (i + 1) * .5f * leg;
                // Access reuses the showcase's established 10-degree slope (station 1). The
                // acceptance target here is the walk-off, not a separate stair-climbing exercise.
                var ramp = TerrainCourse.Slope(10f, rise / Mathf.Tan(10f * Mathf.Deg2Rad));
                float speed = i == 1 ? walk : 2f * walk;
                // Walk the access slope and one leg length onto the flat top, then accelerate without
                // stopping. The smooth speed ramp travels (walk+v)*T/2; two further leg lengths give
                // a full stride at the requested drop speed before the edge.
                float plateau = 3f * leg + (walk + speed) * responseSeconds * .5f;
                ledges[i] = new Ledge { Start = next, RampEnd = next + ramp.Run,
                    Edge = next + ramp.Run + plateau, Height = rise, Ramp = ramp };
                float flightDistance = speed * Mathf.Sqrt(2f * rise / gravity);
                // Two leg lengths to stride out, plus the stopping distance of the existing speed ramp.
                next = ledges[i].Edge + flightDistance + 2f * leg + speed * responseSeconds * .5f;
                if (i < ledges.Length - 1) next += leg;
            }
            farZ = next;
            samples.Add(new Sample { Grounded = true });
            Travel(new Vector3(0, 0, ledges[0].Start - leg), walk, 0, endSpeed: walk);
            for (int i = 0; i < ledges.Length; i++)
            {
                float end = i == ledges.Length - 1 ? farZ : ledges[i + 1].Start - leg;
                Travel(new Vector3(0, 0, ledges[i].RampEnd + leg), walk, i + 1, startSpeed: walk, endSpeed: walk);
                Travel(new Vector3(0, 0, end), i == 1 ? walk : 2f * walk, i + 1,
                    startSpeed: walk, endSpeed: i == ledges.Length - 1 ? 0f : walk);
            }
            Turn(90f);
            Travel(new Vector3(returnX, 0, farZ), walk, 0);
            Turn(180f);
            Travel(new Vector3(returnX, 0, 0), 2f * walk, 0);
            Turn(270f);
            Travel(Vector3.zero, walk, 0);
            Turn(360f);
        }

        /// <summary>Actual access surface in lane-local coordinates, matching the course boxes.</summary>
        public float SurfaceHeight(float x, float z)
        {
            if (Mathf.Abs(x) > height * .5f) return 0f;
            float forward = anchorZ - z;
            foreach (var ledge in ledges)
            {
                if (forward < ledge.Start || forward >= ledge.Edge) continue;
                return ledge.Ramp.Height(0f, forward - ledge.Start);
            }
            return 0f;
        }

        /// <summary>The host follows the same access ramp and plateau that the feet probe.</summary>
        public float RootHeight(float x, float z)
        {
            if (Mathf.Abs(x) > height * .5f) return 0f;
            float forward = anchorZ - z;
            foreach (var ledge in ledges)
            {
                if (forward < ledge.Start - ledge.Ramp.Tread || forward >= ledge.Edge) continue;
                return ledge.Ramp.RootHeight(forward - ledge.Start);
            }
            return 0f;
        }

        public Vector3 SurfaceNormal(float x, float z)
        {
            if (Mathf.Abs(x) > height * .5f) return Vector3.up;
            float forward = anchorZ - z;
            foreach (var ledge in ledges)
            {
                if (forward < ledge.Start - ledge.Ramp.Tread || forward >= ledge.RampEnd) continue;
                var normal = ledge.Ramp.RootNormal(forward - ledge.Start);
                return new Vector3(normal.x, normal.y, -normal.z);
            }
            return Vector3.up;
        }

        public Sample At(double seconds)
        {
            float at = Mathf.Clamp((float)seconds * SamplesPerSecond, 0, samples.Count - 1);
            int k = Mathf.Min(Mathf.FloorToInt(at), samples.Count - 1), next = Mathf.Min(k + 1, samples.Count - 1);
            var result = samples[k];
            result.Position = Vector3.Lerp(result.Position, samples[next].Position, at - k);
            result.Yaw = Mathf.Lerp(result.Yaw, samples[next].Yaw, at - k);
            result.VerticalVelocity = Mathf.Lerp(result.VerticalVelocity, samples[next].VerticalVelocity, at - k);
            result.LandingSeconds = Mathf.Lerp(result.LandingSeconds, samples[next].LandingSeconds, at - k);
            // The course faces back down the original lane; its return is on the outside of that lane.
            result.Position = new Vector3(-result.Position.x, result.Position.y, anchorZ - result.Position.z);
            result.Yaw += 180f;
            return result;
        }

        private static float RampIntegral(float u) => u * u * u * (1f - .5f * u);

        private void Travel(Vector3 end, float maximumSpeed, int dropIndex,
            float startSpeed = 0f, float endSpeed = 0f)
        {
            Vector3 begin = cursor;
            begin.y = end.y = 0f;
            float distance = Vector3.Distance(begin, end);
            if (startSpeed == maximumSpeed && endSpeed == maximumSpeed)
            {
                int count = Mathf.Max(1, Mathf.CeilToInt(distance / maximumSpeed * SamplesPerSecond));
                for (int frame = 1; frame <= count; frame++)
                    Append(Vector3.Lerp(begin, end, (float)frame / count), cursorYaw, dropIndex);
                return;
            }
            float boundaryMean = (startSpeed + endSpeed) * .5f;
            float requestedRamp = Mathf.Min(responseSeconds, distance / (maximumSpeed + boundaryMean));
            float rampDeficit = 1f - boundaryMean / maximumSpeed;
            int frames = Mathf.Max(1, Mathf.CeilToInt((distance / maximumSpeed + requestedRamp * rampDeficit) * SamplesPerSecond));
            float duration = frames / SamplesPerSecond;
            // Absorb sample-grid rounding into the acceleration window so every long plateau reaches
            // the requested walk/run speed exactly. Short cross-lane legs remain triangular profiles.
            // Nonzero boundary speeds join the access slope to the flat approach without a gait restart.
            float ramp = Mathf.Min(duration * .5f, (duration - distance / maximumSpeed) / rampDeficit);
            float speed = (distance - boundaryMean * ramp) / (duration - ramp);
            for (int frame = 1; frame <= frames; frame++)
            {
                float t = frame / SamplesPerSecond;
                float remaining = duration - t;
                float moved = t < ramp ? startSpeed * t + (speed - startSpeed) * ramp * RampIntegral(t / ramp)
                    : t > duration - ramp ? distance - endSpeed * remaining
                        - (speed - endSpeed) * ramp * RampIntegral(remaining / ramp)
                    : speed * t - (speed - startSpeed) * ramp * .5f;
                var point = Vector3.Lerp(begin, end, moved / distance);
                Append(point, cursorYaw, dropIndex);
            }
        }

        private void Turn(float yaw)
        {
            float start = cursorYaw;
            int frames = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(yaw - start) / 180f * turnSeconds * SamplesPerSecond));
            for (int frame = 1; frame <= frames; frame++)
            {
                float u = (float)frame / frames;
                float blend = u * u * u * (u * (u * 6f - 15f) + 10f);
                Append(cursor, Mathf.Lerp(start, yaw, blend), 0);
            }
        }

        private void Append(Vector3 point, float yaw, int dropIndex)
        {
            float dt = 1f / SamplesPerSecond;
            float floor = RootHeight(-point.x, anchorZ - point.z);
            if (grounded && floor < cursor.y - leg * 1e-5f)
            {
                grounded = false;
                verticalSpeed = 0f;
                if (dropIndex > 0) TakeoffSeconds[dropIndex - 1] = samples.Count / SamplesPerSecond;
            }
            if (grounded) point.y = floor;
            else
            {
                point.y = cursor.y + verticalSpeed * dt - .5f * gravity * dt * dt;
                verticalSpeed -= gravity * dt;
                if (point.y <= floor)
                {
                    point.y = floor; verticalSpeed = 0f; grounded = true;
                    if (dropIndex > 0) TouchdownSeconds[dropIndex - 1] = samples.Count / SamplesPerSecond;
                }
            }
            float eta = grounded ? 0f : (verticalSpeed + Mathf.Sqrt(verticalSpeed * verticalSpeed + 2f * gravity * Mathf.Max(0f, point.y - floor))) / gravity;
            samples.Add(new Sample { Position = point, Yaw = yaw, Grounded = grounded,
                VerticalVelocity = verticalSpeed, LandingSeconds = eta, DropIndex = dropIndex });
            cursor = point; cursorYaw = yaw;
        }

        public void BuildGeometry(Transform parent, Vector3 laneOrigin, Material material, string name)
        {
            var root = new GameObject("Jump drop course · " + name).transform;
            root.SetParent(parent, false);
            root.position = laneOrigin + Vector3.forward * anchorZ;
            root.rotation = Quaternion.Euler(0, 180f, 0);
            // Half a body height on each side covers the access platform and return lane. Wider
            // floors overlapped adjacent actors' floors; together with the station floor and ramp
            // they filled the query hit buffer and silently removed the ramp's toe support.
            Box(root, new Vector3(returnX * .5f, -leg * .25f, farZ * .5f),
                new Vector3(returnX + height, leg * .5f, farZ + 2f * leg), material, "Course floor");
            for (int i = 0; i < ledges.Length; i++)
            {
                var ledge = ledges[i];
                float slopeLength = ledge.Ramp.Run / Mathf.Cos(ledge.Ramp.SlopeRadians);
                var rotation = Quaternion.Euler(-ledge.Ramp.SlopeRadians * Mathf.Rad2Deg, 0, 0);
                var surfaceMid = new Vector3(0, ledge.Height * .5f, ledge.Start + ledge.Ramp.Run * .5f);
                var rampBox = Box(root, surfaceMid - rotation * Vector3.up * (ledge.Height * .5f),
                    new Vector3(height, ledge.Height, slopeLength), material, "Access ramp " + (i + 1));
                rampBox.localRotation = rotation;
                Box(root, new Vector3(0, ledge.Height * .5f, (ledge.RampEnd + ledge.Edge) * .5f),
                    new Vector3(height, ledge.Height, ledge.Edge - ledge.RampEnd), material, "Drop " + (i + 1) + " · " + ((i + 1) * .5f) + " L");
            }
        }

        private static Transform Box(Transform parent, Vector3 position, Vector3 size, Material material, string name)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name; box.transform.SetParent(parent, false);
            box.transform.localPosition = position; box.transform.localScale = size;
            if (material != null) box.GetComponent<Renderer>().sharedMaterial = material;
            return box.transform;
        }
    }
}
