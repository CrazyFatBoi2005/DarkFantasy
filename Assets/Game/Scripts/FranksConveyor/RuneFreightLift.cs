using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;
using DarkFantasy.Locomotion;

namespace DarkFantasy.FranksConveyor
{
    [DefaultExecutionOrder(-300)]
    public sealed class RuneFreightLift : MonoBehaviour
    {
        private const string CabinFloorName = "Cabin floor";

        [Header("Room and landings")]
        [SerializeField] private Transform cabin;
        [SerializeField] private Vector3 upper;
        [SerializeField] private Vector3 lower;
        [SerializeField] private GameObject upperGate;
        [SerializeField] private GameObject lowerGate;
        [SerializeField] private GameObject cabinGate;
        [SerializeField] private Vector3 passengerHalfSize=new Vector3(2.4f,2.8f,2.4f);
        [SerializeField, Min(.5f)] private float speed=5f;
        [SerializeField, Min(.1f)] private float passengerHeight = 3.5f;
        private struct BodyState
        {
            public Rigidbody body; public bool kinematic, sleeping;
            public Vector3 velocity, angularVelocity;
        }
        private readonly List<Transform> passengers = new List<Transform>();
        private readonly List<BodyState> bodies = new List<BodyState>();
        private readonly List<Transform> transported = new List<Transform>();
        private readonly List<DarkFantasy.Tests.SheepWanderAgent> sheepAgents = new List<DarkFantasy.Tests.SheepWanderAgent>();
        private readonly RaycastHit[] deckSupportHits = new RaycastHit[16];
        private Collider deckCollider;
        private Vector3 target;
        private bool moving;
        public bool IsMoving => moving;
        public bool AtUpper => cabin!=null && Vector3.Distance(cabin.position,upper)<.05f;
        public Transform Cabin => cabin;
        public bool ContainsPlayer(Vector3 feet) => cabin && InsideRoom(feet);
        public Vector3 Landing(bool up) => up ? upper : lower;
        public float TravelSeconds(bool up) => Vector3.Distance(cabin.position,Landing(up)) / speed;
        internal bool NetworkDriven { get; set; }
        private void Awake() => CacheDeckCollider();

        public void Configure(Transform room, Vector3 top, Vector3 bottom, GameObject topGate, GameObject bottomGate, GameObject roomGate)
        {
            cabin = room;
            upper = top;
            lower = bottom;
            upperGate = topGate;
            lowerGate = bottomGate;
            cabinGate = roomGate;
            target = upper;
            CacheDeckCollider();
            RefreshGates();
        }

        private void CacheDeckCollider()
        {
            deckCollider = null;
            if (!cabin) return;
            foreach (var collider in cabin.GetComponentsInChildren<Collider>(true))
            {
                if (collider.name != CabinFloorName || collider.isTrigger) continue;
                deckCollider = collider;
                break;
            }
        }

        internal bool IsStandingOnDeck(CharacterController controller)
        {
            if (!controller || !controller.enabled || !controller.gameObject.activeInHierarchy ||
                !deckCollider || !deckCollider.enabled || !deckCollider.gameObject.activeInHierarchy ||
                controller.gameObject.scene != gameObject.scene) return false;

            // CharacterController.velocity measures Move() independently of the cabin's transform motion.
            if (controller.velocity.y > .05f) return false;
            var actor = controller.transform;
            float scale = Mathf.Abs(actor.lossyScale.y);
            float skin = controller.skinWidth * scale;
            var sole = CapsuleGround.Point(actor.TransformPoint(controller.center), Vector3.zero,
                controller.height * scale, controller.radius * scale, skin);
            float tolerance = Mathf.Max(.06f, skin + .035f);
            if (deckCollider.bounds.SqrDistance(sole) > tolerance * tolerance) return false;

            // Use the nearest walkable surface under the sole. The mesh's bounds also
            // contain the empty corners around its circular deck.
            int count = Physics.RaycastNonAlloc(sole + Vector3.up * tolerance, Vector3.down,
                deckSupportHits, tolerance * 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == deckSupportHits.Length) return false;
            float minNormal = Mathf.Cos(controller.slopeLimit * Mathf.Deg2Rad);
            float nearest = float.PositiveInfinity;
            Collider support = null;
            for (int i = 0; i < count; i++)
            {
                var hit = deckSupportHits[i];
                if (hit.distance >= nearest || hit.normal.y < minNormal || hit.transform.IsChildOf(actor)) continue;
                nearest = hit.distance;
                support = hit.collider;
            }
            return support == deckCollider;
        }

        public static bool ContainsPassenger(Vector3 local,Vector3 half)
        {return Mathf.Abs(local.x)<half.x && Mathf.Abs(local.z)<half.z && local.y>-.3f && local.y<half.y*2;}
        public bool Request(bool goUp)
        {
            if (NetworkDriven) return false;
            return BeginTrip(goUp);
        }

        internal bool BeginTrip(bool goUp)
        {
            if(moving||cabin==null)return false;
            target=goUp?upper:lower;
            if(Vector3.Distance(cabin.position,target)<.05f)return false;
            Physics.SyncTransforms();
            passengers.Clear();bodies.Clear();transported.Clear();sheepAgents.Clear();
            foreach(var cc in FindObjectsByType<CharacterController>(FindObjectsSortMode.None))
            {
                if (cc.gameObject.scene != gameObject.scene) continue;
                if (NetworkDriven && cc.TryGetComponent<NetworkObject>(out var owner) && owner.IsSpawned && !owner.IsOwner) continue;
                // At a landing the fixed walkway overlaps the corners of the cabin's bounds.
                // Grounded players board from their actual support; an airborne rider can still travel inside.
                bool groundedPlayer = deckCollider && cc.enabled && (cc.isGrounded ||
                    cc.TryGetComponent<PlayerBodyMover>(out var mover) && mover.IsGrounded);
                if (groundedPlayer ? !IsStandingOnDeck(cc) : !InsideRoom(cc.transform.position)) continue;
                passengers.Add(cc.transform);
                transported.Add(cc.transform);
            }
            foreach (var body in FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))
            {
                if (body.gameObject.scene != gameObject.scene || body.transform.IsChildOf(cabin)) continue;
                if (NetworkDriven && body.TryGetComponent<NetworkObject>(out var worldItem) && worldItem.IsSpawned && !worldItem.IsOwner) continue;
                // Carried items and the player rig already follow their parent. Leave their physics ownership alone.
                if (body.GetComponentInParent<CharacterController>() != null) continue;
                if (!InsideRoom(body.worldCenterOfMass)) continue;
                bodies.Add(new BodyState { body = body, kinematic = body.isKinematic,
                    sleeping = body.IsSleeping(), velocity = body.linearVelocity, angularVelocity = body.angularVelocity });
                body.isKinematic = true;
                if (!transported.Contains(body.transform)) transported.Add(body.transform);
                var sheep = body.GetComponent<DarkFantasy.Tests.SheepWanderAgent>();
                if (sheep != null && sheep.enabled) { sheep.enabled = false; sheepAgents.Add(sheep); }
            }
            moving=true;RefreshGates();
            Physics.SyncTransforms();
            return true;
        }
        void Update(){if (!NetworkDriven) Tick(Time.deltaTime);}
        public void Tick(float dt)
        {
            if(!moving||dt<=0)return;
            MoveCabin(Vector3.MoveTowards(cabin.position,target,speed*dt));
        }

        internal void MoveCabin(Vector3 position)
        {
            if (!cabin) return;
            if (moving) RemoveSeparatedPassengers();
            var delta=position-cabin.position;
            cabin.position=position;
            TranslatePassengers(delta);
            // Publish the cabin and passenger displacement before their normal controller updates.
            // Translate from their current positions so walking and turning remain independent.
            Physics.SyncTransforms();
            if(!moving || Vector3.Distance(cabin.position,target)>.001f)return;
            moving=false;
            RestorePassengers();RefreshGates();
            Physics.SyncTransforms();
        }

        internal void SetLanding(bool up)
        {
            if (moving) MoveCabin(Landing(up));
            else
            {
                cabin.position = Landing(up);
                RefreshGates();
                Physics.SyncTransforms();
            }
        }

        private bool InsideRoom(Vector3 world, float separationTolerance = 0)
        {
            // Existing generated room uses this dedicated floor collider. Decorative wall/roof
            // bounds must not enlarge boarding volume; old serialized half sizes remain fallback.
            var half = passengerHalfSize;
            half.y = passengerHeight * .5f;
            var origin = Vector3.zero;
            foreach (var collider in cabin.GetComponentsInChildren<Collider>(true))
            {
                if (collider.name != CabinFloorName) continue;
                Bounds local;
                if (collider is BoxCollider box) local = new Bounds(box.center, box.size);
                else if (collider is MeshCollider mesh && mesh.sharedMesh != null) local = mesh.sharedMesh.bounds;
                else continue;
                var bounds = new Bounds(cabin.InverseTransformPoint(collider.transform.TransformPoint(local.min)), Vector3.zero);
                for (int i = 0; i < 8; i++)
                {
                    var point = new Vector3((i & 1) == 0 ? local.min.x : local.max.x,
                        (i & 2) == 0 ? local.min.y : local.max.y, (i & 4) == 0 ? local.min.z : local.max.z);
                    bounds.Encapsulate(cabin.InverseTransformPoint(collider.transform.TransformPoint(point)));
                }
                origin = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
                half.x = Mathf.Max(.1f, bounds.extents.x - .15f);
                half.z = Mathf.Max(.1f, bounds.extents.z - .15f);
                break;
            }
            var passengerLocal = cabin.InverseTransformPoint(world) - origin;
            if (separationTolerance <= 0) return ContainsPassenger(passengerLocal, half);
            return Mathf.Abs(passengerLocal.x) < half.x + separationTolerance &&
                Mathf.Abs(passengerLocal.z) < half.z + separationTolerance &&
                passengerLocal.y > -.3f - separationTolerance && passengerLocal.y < half.y * 2 + separationTolerance;
        }

        private void RemoveSeparatedPassengers()
        {
            // A rescue, death reset or other external relocation owns the passenger after leaving the cabin.
            for (int i = passengers.Count - 1; i >= 0; i--)
            {
                var passenger = passengers[i];
                if (passenger && passenger.gameObject.scene == gameObject.scene && InsideRoom(passenger.position, .35f)) continue;
                transported.Remove(passenger);
                passengers.RemoveAt(i);
            }
        }

        private void TranslatePassengers(Vector3 delta)
        {
            if (delta == Vector3.zero) return;
            foreach (var item in transported)
            {
                if (item == null || item.IsChildOf(cabin)) continue;
                bool hasCarrier = false;
                foreach (var other in transported)
                    if (other != null && other != item && item.IsChildOf(other)) { hasCarrier = true; break; }
                if (hasCarrier) continue;
                item.position += delta;
                if (item.TryGetComponent<WatcherUhpaLocomotion>(out var rig)) rig.CarryBySupport(cabin, delta);
            }
        }

        private void RestorePassengers()
        {
            // Publish translated transforms before handing control back to physics/controllers.
            if (transported.Count > 0) Physics.SyncTransforms();
            foreach (var state in bodies)
            {
                if (state.body == null) continue;
                state.body.isKinematic = state.kinematic;
                if (!state.kinematic)
                {
                    state.body.linearVelocity = state.velocity;
                    state.body.angularVelocity = state.angularVelocity;
                    if (state.sleeping) state.body.Sleep(); else state.body.WakeUp();
                }
            }
            foreach (var sheep in sheepAgents) if (sheep != null) sheep.enabled = true;
            passengers.Clear(); bodies.Clear(); transported.Clear(); sheepAgents.Clear();
        }
        void RefreshGates()
        {
            if(upperGate!=null)upperGate.SetActive(moving||!AtUpper);
            if(lowerGate!=null)lowerGate.SetActive(moving||AtUpper);
            if(cabinGate!=null)cabinGate.SetActive(moving);
        }
        void OnDisable(){CancelTrip();}
        public void CancelTrip()
        {
            if(moving&&cabin!=null)
            {
                RemoveSeparatedPassengers();
                var landing=Vector3.Distance(cabin.position,upper)<Vector3.Distance(cabin.position,lower)?upper:lower;
                var delta=landing-cabin.position;cabin.position=landing;TranslatePassengers(delta);
            }
            RestorePassengers();moving=false;RefreshGates();
            Physics.SyncTransforms();
        }
    }
}
