using DarkFantasy.Locomotion;
using DarkFantasy.Net;
using UnityEngine;

namespace DarkFantasy.Items
{
    /// <summary>Single-shot physical test rig. Gameplay radius/LOS autofire is intentionally deferred.</summary>
    [DisallowMultipleComponent]
    public sealed class StoneCannon : MonoBehaviour
    {
        [SerializeField] private HeldItem stonePrefab;
        [SerializeField] private Transform muzzle;
        [Min(1f)] [SerializeField] private float nominalSpeed = 12f;
        [Range(1, 8)] [SerializeField] private int maximumStones = 4;
        [SerializeField] private bool showTestPanel = true;
        private sealed class Projectile
        {
            public HeldItem Item;
            public Rigidbody Body;
            public ThrownStone Stone;
            public float ReusableAt;
        }
        private Projectile[] pool;
        private Projectile flying;
        private readonly RaycastHit[] hits = new RaycastHit[64];
        private readonly Collider[] overlaps = new Collider[64];
        public string Status { get; private set; } = "Esc — курсор; кнопка — один настоящий выстрел";
        public int SpawnedStoneCount { get; private set; }
        public HeldItem LastLaunchedStone { get; private set; }
        public PlayerRagdoll LastTarget { get; private set; }
        public Transform Muzzle => muzzle;

        private void Awake() => pool = new Projectile[Mathf.Clamp(maximumStones, 1, 8)];

        private static bool IsLocalCamera(Camera camera, out PlayerRagdoll target)
        {
            target = null;
            if (!DarkFantasy.Rendering.GameplayView.IsGameplayView(camera)) return false;
            target = camera.GetComponentInParent<PlayerRagdoll>();
            if (target == null) return false;
            NetPlayer net = target.GetComponent<NetPlayer>();
            return net == null || !net.IsSpawned || net.IsOwner;
        }

        private PlayerRagdoll LocalTarget()
        {
            if (IsLocalCamera(Camera.main, out PlayerRagdoll mainTarget)) return mainTarget;
            NetPlayer local = NetPlayer.Local;
            if (local != null && local.IsSpawned && local.IsOwner)
                foreach (var camera in local.GetComponentsInChildren<Camera>())
                    if (IsLocalCamera(camera, out PlayerRagdoll ownerTarget)) return ownerTarget;
            // An untagged single offline view is usable; ambiguity is a failure, never random aim.
            PlayerRagdoll onlyTarget = null;
            foreach (var camera in FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                if (!IsLocalCamera(camera, out PlayerRagdoll candidate)) continue;
                if (onlyTarget != null && onlyTarget != candidate) return null;
                onlyTarget = candidate;
            }
            return onlyTarget;
        }

        public bool FireAtLocalHead() => FireAt(LocalTarget());

        [ContextMenu("Fire one stone at local head (Play Mode)")]
        private void FireFromInspector() { if (Application.isPlaying) FireAtLocalHead(); }

        /// <summary>Real projectile only; public entry also lets physics tests use an explicit target.</summary>
        public bool FireAt(PlayerRagdoll target)
        {
            if (pool == null) Awake();
            LastTarget = target;
            if (target == null) return Fail("Не найдена камера локального игрока");
            if (target.Dead || target.Rising) return Fail("Игрок ещё не встал после падения");
            if (!target.CanRagdoll || !target.GetHeadSphere(out Vector3 head, out _))
                return Fail("Не настроены голова или рэгдолл игрока");
            if (stonePrefab == null || muzzle == null) return Fail("Пушка не настроена");
            // A test shot ends at its first collision. A rolling spent stone still occupies
            // its pool slot, but must not block the next shot after the player recovers.
            if (flying != null && flying.Item != null && !flying.Item.IsHeld && flying.Stone.Armed)
                return Fail("Камень ещё в полёте");
            Rigidbody templateBody = stonePrefab.GetComponent<Rigidbody>();
            SphereCollider shape = stonePrefab.GetComponent<SphereCollider>();
            if (templateBody == null || shape == null || stonePrefab.GetComponent<ThrownStone>() == null) return Fail("Нужен физический камень");
            float radius = shape.radius * Mathf.Max(Mathf.Abs(stonePrefab.transform.lossyScale.x),
                Mathf.Max(Mathf.Abs(stonePrefab.transform.lossyScale.y), Mathf.Abs(stonePrefab.transform.lossyScale.z)));
            // Runtime spawn/respawn can move the player far from the editor's placement.
            // Turn the actual barrel before calculating the physical muzzle and testing clearance;
            // otherwise the correct ballistic velocity can point backward through our own barrel.
            Vector3 facing = Vector3.ProjectOnPlane(head - transform.position, Vector3.up);
            if (facing.sqrMagnitude < .0001f) return Fail("Игрок слишком близко к пушке");
            transform.rotation = Quaternion.LookRotation(facing.normalized, Vector3.up);
            Vector3 gravity = templateBody.useGravity ? Physics.gravity : Vector3.zero;
            if (!TrySolveLaunch(muzzle.position, head, gravity, templateBody.linearDamping,
                Time.fixedDeltaTime, nominalSpeed, radius, out ThrowLaunch launch, out int steps))
                return Fail("Голова слишком далеко для тестового выстрела");
            target.RefreshHeadZone();
            Physics.SyncTransforms();
            if (!ClearPath(launch, steps, target)) return Fail("Голова закрыта препятствием");
            Projectile shot = AvailableStone();
            if (shot == null) return Fail("Нет свободного камня — отпусти подобранные камни");
            // Reuse is a teleport, not a swept physical movement from an old resting spot.
            // Release restores the dynamic body at the fresh muzzle pose before applying velocity.
            shot.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            shot.Body.isKinematic = true;
            shot.Item.gameObject.SetActive(true);
            shot.Item.transform.SetPositionAndRotation(launch.Origin, Quaternion.identity);
            shot.Item.Release(launch);
            shot.ReusableAt = Time.time + 8f;
            flying = shot;
            LastLaunchedStone = shot.Item;
            Status = "Выстрел! Попадание определяется физикой";
            return true;
        }

        private bool Fail(string message) { Status = message; return false; }

        private bool IsFlying(Projectile entry) => entry.Item != null && !entry.Item.IsHeld
            && (entry.Stone.Armed || entry.Body.linearVelocity.sqrMagnitude > .16f);

        private Projectile AvailableStone()
        {
            for (int i = 0; i < pool.Length; i++)
            {
                Projectile entry = pool[i];
                if (entry != null && entry.Item != null)
                {
                    if (!entry.Item.IsHeld && !IsFlying(entry)) return entry;
                    continue;
                }
                Vector3 spawn = muzzle != null ? muzzle.position : transform.position;
                HeldItem item = Instantiate(stonePrefab, spawn, Quaternion.identity);
                item.name = "Cannon stone " + (i + 1);
                entry = new Projectile { Item = item, Body = item.GetComponent<Rigidbody>(), Stone = item.GetComponent<ThrownStone>() };
                pool[i] = entry;
                SpawnedStoneCount++;
                return entry;
            }
            return null;
        }

        /// <summary>Exact inverse of ThrowMath's semi-implicit step, choosing the short low arc.</summary>
        public static bool TrySolveLaunch(Vector3 origin, Vector3 target, Vector3 gravity, float damping,
            float dt, float speed, float radius, out ThrowLaunch launch, out int steps)
        {
            launch = default;
            steps = 0;
            if (float.IsNaN(dt) || float.IsNaN(speed) || float.IsInfinity(speed)
                || float.IsNaN(damping) || float.IsInfinity(damping)
                || dt <= 0f || dt > .1f || speed < 1f || !Finite(origin) || !Finite(target) || !Finite(gravity)) return false;
            float attenuation = Mathf.Max(0f, 1f - Mathf.Max(0f, damping) * dt);
            float response = 0f;
            float velocityResponse = 1f;
            Vector3 falling = Vector3.zero, fallingVelocity = Vector3.zero;
            float best = float.MaxValue;
            int maximumSteps = Mathf.Min(100, Mathf.CeilToInt(1.5f / dt));
            for (int n = 1; n <= maximumSteps; n++)
            {
                velocityResponse *= attenuation;
                response += velocityResponse * dt;
                ThrowMath.Step(ref falling, ref fallingVelocity, gravity, damping, dt);
                if (response < .000001f || n * dt < .12f) continue;
                Vector3 velocity = (target - origin - falling) / response;
                float actualSpeed = velocity.magnitude;
                if (!Finite(velocity) || actualSpeed > speed * 1.3f || actualSpeed < 1f) continue;
                // Prefer speed close to authored value; flight-time penalty rejects a high lob.
                float score = Mathf.Abs(actualSpeed - speed) + n * dt * .1f;
                if (score >= best) continue;
                best = score;
                steps = n;
                launch = new ThrowLaunch(origin, velocity, gravity, damping, radius);
            }
            return steps > 0;
        }

        private static bool Finite(Vector3 v) => !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z)
            && !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);

        private bool ClearPath(ThrowLaunch launch, int steps, PlayerRagdoll target)
        {
            int count = Physics.OverlapSphereNonAlloc(launch.Origin, launch.Radius + .01f, overlaps, ~0, QueryTriggerInteraction.Ignore);
            if (count == overlaps.Length) return false;
            // Even our own barrel blocks an occupied muzzle: no spawning through geometry.
            if (count > 0) return false;
            Vector3 position = launch.Origin, velocity = launch.Velocity;
            for (int n = 0; n < steps; n++)
            {
                Vector3 from = position;
                ThrowMath.Step(ref position, ref velocity, launch.Gravity, launch.Damping, Time.fixedDeltaTime);
                Vector3 delta = position - from;
                float distance = delta.magnitude;
                if (distance < .000001f) continue;
                int hitCount = Physics.SphereCastNonAlloc(from, launch.Radius, delta / distance, hits,
                    distance, ~0, QueryTriggerInteraction.Ignore);
                if (hitCount == hits.Length) return false;
                int nearest = -1;
                for (int h = 0; h < hitCount; h++)
                {
                    if (nearest < 0 || hits[h].distance < hits[nearest].distance) nearest = h;
                }
                if (nearest >= 0)
                {
                    RaycastHit hit = hits[nearest];
                    return hit.collider.transform.IsChildOf(target.transform)
                        && (hit.collider == target.HeadHitCollider || target.TryGetComponent(out PlayerImpactReceiver receiver) && receiver.IsHeadContact(hit.point, .1f));
                }
            }
            return false;
        }

        private void OnGUI()
        {
            if (!showTestPanel) return;
            float scale = Mathf.Max(1f, Screen.height / 900f);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUILayout.BeginArea(new Rect(12f, Screen.height / scale - 150f, 365f, 138f), GUI.skin.box);
            GUILayout.Label("Камнеметательная пушка · тест");
            GUILayout.Label("Esc — освободить курсор");
            if (GUILayout.Button("Выстрелить мне в голову"))
            {
                if (FireAtLocalHead()) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            }
            GUILayout.Label(Status);
            GUILayout.EndArea();
            GUI.matrix = previous;
        }

        private void OnDestroy()
        {
            if (pool == null) return;
            for (int i = 0; i < pool.Length; i++)
                if (pool[i]?.Item != null && !pool[i].Item.IsHeld)
                {
                    if (Application.isPlaying) Destroy(pool[i].Item.gameObject);
                    else DestroyImmediate(pool[i].Item.gameObject);
                }
        }
    }
}
