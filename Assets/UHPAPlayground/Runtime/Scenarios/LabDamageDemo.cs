using System;
using System.IO;
using System.Linq;
using UHPA.Anatomy;
using UHPA.Body;
using UHPA.Transitions;
using UnityEngine;

namespace UHPA.Playground
{
    [DefaultExecutionOrder(100)]
    public sealed class LabDamageDemo : MonoBehaviour
    {
        [SerializeField] private DamageRiskMatrix matrix;
        [SerializeField] private bool showControls = true;
        [SerializeField, Tooltip("World-space start on the clear flat lane; normally taken from the scene SpawnPoint.")]
        private Vector3 spawnPosition = new Vector3(0, .02f, -4);
        [SerializeField, Tooltip("Optional synchronized PNG recording under output/uhpa/captures.")]
        private bool recordViews;
        private int fixtureIndex, damageIndex;
        private bool held = true, damaged, complete;
        private float elapsed, recordingClock, bodyLength;
        private Vector3 crawlStart;
        private bool crawlStarted;
        private GameObject actor, prop, cameraHost;
        private LabBodyCoordinator coordinator;
        private LabStableViewAnchor anchor;
        private LabDualViewCapture capture;
        private Camera mainCamera, first, observer;
        private bool mainEnabled;
        private int frame;
        private string status = "Нажми «Начать прогон». Это изолированный технический прототип.";
        private static readonly LimbAvailability[] losses =
        {
            LimbAvailability.LeftLeg,
            LimbAvailability.RightLeg,
            LimbAvailability.LeftLeg | LimbAvailability.RightArm,
            LimbAvailability.RightLeg | LimbAvailability.LeftArm
        };
        public void Configure(DamageRiskMatrix source)
        {
            matrix = source;
            if (!gameObject.scene.IsValid()) return;
            var marker = gameObject.scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "SpawnPoint");
            if (marker != null) spawnPosition = marker.position;
        }

        public void StartRun()
        {
            StopRun();
            if (!Application.isPlaying || matrix == null || matrix.Fixtures.Count == 0)
                return;
            var fixture = matrix.Fixtures[Mathf.Clamp(fixtureIndex, 0, matrix.Fixtures.Count - 1)];
            actor = Instantiate(fixture.Prefab, spawnPosition, Quaternion.identity);
            actor.name = "UHPA Demo Actor";
            var inventory = actor.AddComponent<LabHandInventory>();
            LabHeldItem item = null;
            if (held)
            {
                prop = new GameObject("UHPA Demo two-handed prop");
                item = prop.AddComponent<LabHeldItem>();
                var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
                visual.transform.SetParent(prop.transform, false);
                visual.transform.localScale = new Vector3(.15f, .08f, .3f);
                Destroy(visual.GetComponent<Collider>());
                inventory.Hold(item, HandMask.Both);
            }
            coordinator = actor.AddComponent<LabBodyCoordinator>();
            coordinator.Initialize(actor.transform.Find("Visual"), fixture.Profile,
                new BodyState(LimbAvailability.All, held ? HandMask.Both : HandMask.None, 0), matrix.Limits);
            if (item != null)
            {
                prop.transform.SetParent(coordinator.Rig[BoneRole.RightHand], false);
                inventory.BeginChargedThrow(50);
            }
            UHPA.Diagnostics.RigGeometry.TryMeasureWorldBounds(actor.transform, out var measured);
            bodyLength = Mathf.Max(coordinator.Rig.Height, measured.size.y);
            cameraHost = new GameObject("UHPA Demo views");
            first = new GameObject("UHPA Stable first person").AddComponent<Camera>();
            observer = new GameObject("UHPA Observer").AddComponent<Camera>();
            first.transform.SetParent(cameraHost.transform, false);
            observer.transform.SetParent(cameraHost.transform, false);
            SetViewports();
            first.depth = 11;
            observer.depth = 10;
            first.fieldOfView = 75;
            observer.fieldOfView = 55;
            foreach (var camera in new[] { first, observer })
            {
                camera.nearClipPlane = coordinator.Rig.Height * .015f;
                camera.farClipPlane = 100;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.05f, .06f, .08f);
            }
            mainCamera = Camera.main;
            if (mainCamera != null)
            {
                mainEnabled = mainCamera.enabled;
                mainCamera.enabled = false;
            }
            anchor = cameraHost.AddComponent<LabStableViewAnchor>();
            elapsed = recordingClock = 0;
            frame = 0;
            damaged = complete = crawlStarted = false;
            coordinator.DesiredVelocity = Vector3.forward * coordinator.Rig.Height * .12f;
            if (recordViews)
            {
                capture = cameraHost.AddComponent<LabDualViewCapture>();
                var folder = "output/uhpa/captures/demo-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + fixture.Name;
                capture.Begin(first, observer, folder);
                status = "Запись: " + Path.GetFullPath(folder);
            }
            else
                status = "Движение → повреждение → физическое падение → низкое восстановление → ползание.";
            UpdateViews();
        }

        private void FixedUpdate()
        {
            if (coordinator == null)
                return;
            elapsed += Time.fixedDeltaTime;
            if (!damaged && elapsed >= .6f)
            {
                damaged = true;
                coordinator.Damage(new DamageEvent(1, 1, losses[damageIndex]));
            }
            if (coordinator.Mode == TransitionMode.Crawling && !complete)
            {
                if (!crawlStarted)
                {
                    crawlStarted = true;
                    crawlStart = actor.transform.position;
                }
                coordinator.DesiredVelocity = Vector3.forward * coordinator.Rig.Height * .15f;
                if (Vector3.ProjectOnPlane(actor.transform.position - crawlStart, Vector3.up).magnitude >= bodyLength)
                {
                    complete = true;
                    coordinator.DesiredVelocity = Vector3.zero;
                    capture?.Stop();
                    status = "Прогон завершён. Пройдено не меньше полной видимой длины тела. Внешний вид ещё требует оценки.";
                }
            }
            if (!complete && (!string.IsNullOrEmpty(coordinator.LastFailure) || elapsed > 30))
            {
                complete = true;
                coordinator.DesiredVelocity = Vector3.zero;
                capture?.Stop();
                status = "Прогон остановлен: " + (coordinator.LastFailure ?? "достигнут лимит времени");
            }
        }

        private void LateUpdate()
        {
            if (coordinator == null)
                return;
            UpdateViews();
            if (capture == null || !capture.Running)
                return;
            recordingClock += Time.deltaTime;
            if (recordingClock >= .1f)
            {
                recordingClock -= .1f;
                capture.Capture(frame++, elapsed);
            }
        }

        private void UpdateViews()
        {
            SetViewports();
            float h = coordinator.Rig.Height;
            var hips = coordinator.Rig[BoneRole.Hips].position;
            var ground = coordinator.Owner == LabRootOwner.Controller ? actor.transform.position : hips - Vector3.up * h * .16f;
            var pose = anchor.Evaluate(new LabBodyViewState(ground, Quaternion.Euler(12, 0, 0), coordinator.Mode, h,
                coordinator.Mode == TransitionMode.Normal ? coordinator.StandingViewForward : coordinator.LowViewForward), Time.deltaTime);
            first.transform.SetPositionAndRotation(pose.position, pose.rotation);
            var target = hips + Vector3.up * h * .1f;
            observer.transform.position = target + new Vector3(-1.7f, 1.2f, 2) * h;
            observer.transform.LookAt(target);
        }

        public void StopRun()
        {
            capture?.Stop();
            if (mainCamera != null)
                mainCamera.enabled = mainEnabled;
            foreach (var owned in new[] { actor, prop, cameraHost })
            {
                if (owned == null)
                    continue;
                owned.SetActive(false);
                if (Application.isPlaying)
                    Destroy(owned);
                else
                    DestroyImmediate(owned);
            }
            actor = prop = cameraHost = null;
            coordinator = null;
            capture = null;
        }

        private void SetViewports()
        {
            float visibleHeight = showControls ? Mathf.Clamp01(1 - 255f / Mathf.Max(1, Screen.height)) : 1;
            if (first != null)
                first.rect = new Rect(.62f, 0, .38f, visibleHeight);
            if (observer != null)
                observer.rect = new Rect(0, 0, .62f, visibleHeight);
        }

        private void OnGUI()
        {
            if (!showControls || matrix == null)
                return;
            GUILayout.BeginArea(new Rect(10, 10, Mathf.Max(300, Screen.width - 20), 235), GUI.skin.box);
            GUILayout.Label("UHPA · клинический полигон");
            GUILayout.Label("Слева — общий вид; справа — устойчивая точка первого лица.");
            GUI.enabled = coordinator == null;
            fixtureIndex = GUILayout.SelectionGrid(fixtureIndex, matrix.Fixtures.Select(f => f.Name).ToArray(), 3);
            damageIndex = GUILayout.SelectionGrid(damageIndex,
                new[] { "Левая нога", "Правая нога", "Левая нога + правая рука", "Правая нога + левая рука" }, 2);
            GUILayout.BeginHorizontal();
            held = GUILayout.Toggle(held, "Двуручный предмет и отмена заряженного броска");
            recordViews = GUILayout.Toggle(recordViews, "Записывать оба вида (PNG, 10 кадров/с)");
            GUILayout.EndHorizontal();
            GUI.enabled = true;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Начать / повторить"))
                StartRun();
            if (GUILayout.Button("Остановить"))
                StopRun();
            GUILayout.EndHorizontal();
            if (coordinator != null)
                GUILayout.Label("Режим: " + coordinator.Mode + " · владелец: " + coordinator.Owner + " · записывающих: " + coordinator.ActiveWriterCount);
            GUILayout.Label(status, new GUIStyle(GUI.skin.label) { wordWrap = true });
            GUILayout.EndArea();
        }
        private void OnDisable() => StopRun();
        private void OnDestroy() => StopRun();
    }
}
