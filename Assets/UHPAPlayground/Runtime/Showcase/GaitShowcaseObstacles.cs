using UHPA.Gait;
using UnityEngine;

namespace UHPA.Playground.Showcase
{
    public sealed partial class GaitShowcaseLoop
    {
        private enum ObstacleRoutePhase : byte { Travel, Settle, Turn }
        private bool obstacleRoute, obstacleStopping, obstacleCautious;
        private float obstacleDesiredSpeed;
        private bool ObstacleRunning => ObstacleTravelMode == 2 && !obstacleCautious && !obstacleStopping
            && obstaclePhase == ObstacleRoutePhase.Travel;
        private ObstacleRoutePhase obstaclePhase;
        private float obstacleSpeed, obstacleClock, obstacleStopZ, obstacleBrakeAcceleration;
        private int obstacleDirection = 1;
        public bool IsObstacle => obstacleRoute;
        public ObstacleCourse Obstacles { get; private set; }
        /// <summary>0=walk, 1=slow walk, 2=run. Every complete pass advances the mode.</summary>
        public int ObstacleTravelMode => ObstaclePass % 3;
        public int ObstaclePass { get; private set; }
        public int ObstacleStops { get; private set; }
        public bool ObstacleStopping => obstacleStopping;
        public UHPATerrainFeedback LastObstacleBlock { get; private set; }

        public void ConfigureObstacles() => obstacleRoute = true;

        private void RestartObstacles()
        {
            Obstacles = new ObstacleCourse(LegReach, BodyHeight);
            obstacleDirection = 1; obstacleSpeed = obstacleClock = 0f;
            obstaclePhase = ObstacleRoutePhase.Travel; obstacleStopping = false;
            ObstaclePass = ObstacleStops = 0; LastObstacleBlock = default;
            transform.SetPositionAndRotation(laneOrigin + Vector3.forward * Obstacles.Start, Quaternion.identity);
            terrainVelocity = Vector3.zero; terrainYawRate = 0f;
            ResetGaitSource();
            Character.SetMotionSource(GaitSource);
            FeedTerrain(null, 0f);
        }

        private void MoveObstacles(float dt)
        {
            float routeDt = dt * RouteSpeedScale;
            var before = transform.position;
            float previousYaw = transform.eulerAngles.y;
            float yaw = obstacleDirection > 0 ? 0f : 180f;
            if (obstaclePhase == ObstacleRoutePhase.Travel)
            {
                var feedback = GaitSource.TerrainFeedback;
                ref readonly var gait = ref GaitSource.State;
                float seenHeight = Mathf.Max(Mathf.Max(gait.LeftFoot.Obstacle.Height, gait.RightFoot.Obstacle.Height),
                    Mathf.Max(gait.PreviousInput.LeftObstacle.Height, gait.PreviousInput.RightObstacle.Height));
                // Step-over is a grounded action. Keep flat running, but use the existing walking
                // target when the observed bump exceeds ordinary running swing clearance.
                obstacleCautious = seenHeight + settings.ObstacleClearanceFraction * LegReach
                    > settings.FootLiftFraction * settings.RunLiftFactor * LegReach;
                if (!obstacleStopping && feedback.Blocked != 0
                    && feedback.Reason == UHPATerrainBlockedReason.ObstacleTooHigh)
                {
                    // The controller owns the stopping distance. Reserve the measured capsule and a sole
                    // length so the final gathering step has room in front of the sensed face.
                    LastObstacleBlock = feedback;
                    float sole = Mathf.Max(GaitMath.FootHalfLength(Character.RigData.Body.LeftLeg, settings, Character.RigData.Body),
                        GaitMath.FootHalfLength(Character.RigData.Body.RightLeg, settings, Character.RigData.Body));
                    float margin = CapsuleRadius + sole + settings.ObstacleClearanceFraction * LegReach;
                    obstacleStopZ = feedback.Point.z - obstacleDirection * margin;
                    float available = Mathf.Max(settings.ObstacleClearanceFraction * LegReach,
                        obstacleDirection * (obstacleStopZ - before.z));
                    obstacleBrakeAcceleration = obstacleSpeed * obstacleSpeed / (2f * available);
                    obstacleStopping = true;
                }
                float walk = Mathf.Sqrt(.2f * settings.Gravity * LegReach) * terrainSpeedFactor;
                float speed = walk * (ObstacleTravelMode == 1 ? .6f : ObstacleTravelMode == 2 && !obstacleCautious ? 2f : 1f);
                obstacleDesiredSpeed = (obstacleStopping ? obstacleSpeed : speed) * RouteSpeedScale;
                float ramp = Mathf.Max(StandingTurnSeconds, settings.SpeedResponseSeconds);
                float acceleration = speed / ramp;
                float oldSpeed = obstacleSpeed;
                float remaining = obstacleStopping
                    ? Mathf.Max(0f, obstacleDirection * (obstacleStopZ - before.z)) : float.PositiveInfinity;
                obstacleSpeed = Mathf.MoveTowards(obstacleSpeed, obstacleStopping || feedback.Blocked != 0 ? 0f : speed,
                    (obstacleStopping ? Mathf.Max(acceleration, obstacleBrakeAcceleration) : acceleration) * routeDt);
                float distance = Mathf.Min(.5f * (oldSpeed + obstacleSpeed) * routeDt, remaining);
                Vector3 proposed = before + Vector3.forward * (obstacleDirection * distance);
                Vector3 rootBefore = rig.Root.position;
                Vector3 rootProposed = rootBefore + proposed - before;
                Vector3 rootAfter = (Vector3)GaitCycle.ConstrainObstacleRoot(rootBefore, rootProposed, rig.Root.rotation,
                    in gait, Character.RigData.Body, settings);
                transform.position = before + rootAfter - rootBefore;
                if (obstacleStopping && (obstacleSpeed <= 1e-4f * LegReach || distance >= remaining))
                {
                    obstacleSpeed = 0f; obstaclePhase = ObstacleRoutePhase.Settle; obstacleClock = 0f;
                    ObstacleStops++;
                }
            }
            else
            {
                obstacleClock += routeDt;
                if (obstaclePhase == ObstacleRoutePhase.Settle)
                {
                    // A full slow cycle finishes the stopping step before turning starts.
                    if (obstacleClock >= 1f / settings.WalkFrequencyMin
                        && GaitSource.State.LeftFoot.Planted != 0 && GaitSource.State.RightFoot.Planted != 0)
                    { obstaclePhase = ObstacleRoutePhase.Turn; obstacleClock = 0f; }
                }
                else
                {
                    float u = Mathf.Clamp01(obstacleClock / StandingTurnSeconds);
                    float blend = u * u * u * (u * (u * 6f - 15f) + 10f);
                    yaw += 180f * blend;
                    if (u >= 1f)
                    {
                        obstacleDirection = -obstacleDirection;
                        ObstaclePass++; obstacleClock = 0f; obstacleStopping = false;
                        obstaclePhase = ObstacleRoutePhase.Travel;
                    }
                }
            }
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            terrainVelocity = (transform.position - before) / dt;
            terrainYawRate = Mathf.DeltaAngle(previousYaw, yaw) / dt;
        }
    }
}
