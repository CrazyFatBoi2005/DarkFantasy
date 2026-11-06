using System;
using System.Linq;
using UnityEngine;
namespace UHPA.Playground
{
    [Serializable]
    public readonly struct LabRunId : IEquatable<LabRunId>
    {
        public int Value
        {
            get;
        }
        public LabRunId(int value)
        {
            Value = value;
        }
        public bool Equals(LabRunId other) => Value == other.Value;
    }
    public sealed class LabScenarioRunner : MonoBehaviour
    {
        [SerializeField, Min(.001f)] private float stepSeconds = 1f / 60f;
        private LabScenarioDefinition scenario; private GameObject actor; private LabCharacterMotor motor;
        private bool previousEnabled, addedMotor; private Pose initialPose; private float accumulated, elapsed; private int sequence; private LabRunId current;
        private CharacterController controller;
        private bool addedController, previousControllerEnabled;
        private LabPlatformMotion[] platforms = Array.Empty<LabPlatformMotion>(); private bool[] automatic = Array.Empty<bool>(); private Pose[] platformPoses = Array.Empty<Pose>();
        public bool Running
        {
            get; private set;
        }
        public LabRecorder Recorder
        {
            get; private set;
        }
        public float Elapsed => elapsed;
        public LabRunId Current => current;
        private void Start()
        {
        }
        public LabRunId Start(LabScenarioDefinition definition, GameObject target)
        {
            if (definition == null || target == null)
                throw new ArgumentNullException();
            if (Running)
                Stop(current);
            scenario = definition;
            actor = target;
            initialPose = new Pose(actor.transform.position, actor.transform.rotation);
            controller = actor.GetComponent<CharacterController>();
            addedController = controller == null;
            previousControllerEnabled = controller != null && controller.enabled;
            motor = actor.GetComponent<LabCharacterMotor>();
            addedMotor = motor == null;
            if (addedMotor)
                motor = actor.AddComponent<LabCharacterMotor>();
            controller = actor.GetComponent<CharacterController>();
            controller.enabled = true;
            previousEnabled = motor.enabled;
            motor.enabled = true;
            motor.ResetMotion();
            platforms = FindObjectsByType<LabPlatformMotion>(FindObjectsSortMode.None).Where(p => p.gameObject.scene == actor.scene).ToArray();
            automatic = platforms.Select(p => p.Automatic).ToArray();
            platformPoses = platforms.Select(p => new Pose(p.transform.position, p.transform.rotation)).ToArray();
            foreach (var p in platforms)
                p.Automatic = false;
            Recorder = new LabRecorder(Mathf.CeilToInt(definition.Duration / stepSeconds) + 2);
            elapsed = 0;
            accumulated = 0;
            current = new LabRunId(++sequence);
            Running = true;
            return current;
        }
        public void Tick(float dt)
        {
            if (!Running)
                return;
            if (actor == null || motor == null || scenario == null)
            {
                Stop(current);
                return;
            }
            if (dt <= 0 || float.IsNaN(dt) || float.IsInfinity(dt))
                return;
            float amount = Mathf.Min(dt, scenario.Duration - elapsed);
            var command = scenario.CommandAt(elapsed);
            foreach (var p in platforms)
                if (p != null)
                    p.Step(elapsed);
            UnityEngine.Physics.SyncTransforms();
            var motion = motor.Step(command, amount);
            elapsed += amount;
            Recorder.Record(new LabSample(elapsed, motion, "Controller"));
            if (elapsed >= scenario.Duration - .00001f)
                Stop(current);
        }
        public void Stop(LabRunId id)
        {
            if (!Running || !id.Equals(current))
                return;
            Running = false;
            for (int i = 0; i < platforms.Length; i++)
                if (platforms[i] != null)
                {
                    platforms[i].transform.SetPositionAndRotation(platformPoses[i].position, platformPoses[i].rotation);
                    platforms[i].Automatic = automatic[i];
                }
            if (actor != null && scenario != null && scenario.RestoreActor)
            {
                var capsule = actor.GetComponent<CharacterController>();
                bool enabled = capsule != null && capsule.enabled;
                if (capsule != null)
                    capsule.enabled = false;
                actor.transform.SetPositionAndRotation(initialPose.position, initialPose.rotation);
                if (capsule != null)
                    capsule.enabled = enabled;
            }
            if (motor != null)
            {
                motor.enabled = previousEnabled;
                motor.ResetMotion();
                if (addedMotor)
                {
                    // This isolated probe has a synchronous Stop/restart contract. Leaving owned
                    // components alive until frame end lets Start acquire doomed components.
                    DestroyImmediate(motor);
                }
            }
            if (controller != null)
            {
                controller.enabled = previousControllerEnabled;
                if (addedController)
                {
                    DestroyImmediate(controller);
                }
            }
        }
        private void Update()
        {
            if (!Running)
                return;
            accumulated += Time.deltaTime;
            for (int i = 0; i < 8 && accumulated >= stepSeconds && Running; i++)
            {
                accumulated -= stepSeconds;
                Tick(stepSeconds);
            }
        }
        private void OnDisable()
        {
            if (Running)
                Stop(current);
        }
        private void OnDestroy()
        {
            if (Running)
                Stop(current);
        }
    }
}
