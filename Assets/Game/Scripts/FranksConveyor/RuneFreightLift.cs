using System.Collections.Generic;
using UnityEngine;
using DarkFantasy.Locomotion;

namespace DarkFantasy.FranksConveyor
{
    public sealed class RuneFreightLift : MonoBehaviour
    {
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
        private struct ControllerState { public CharacterController component; public bool enabled; }
        private struct BodyState
        {
            public Rigidbody body; public bool kinematic, sleeping;
            public Vector3 velocity, angularVelocity;
        }
        private readonly List<ControllerState> passengers = new List<ControllerState>();
        private readonly List<BodyState> bodies = new List<BodyState>();
        private readonly List<Transform> transported = new List<Transform>();
        private readonly List<DarkFantasy.Tests.SheepWanderAgent> sheepAgents = new List<DarkFantasy.Tests.SheepWanderAgent>();
        private readonly List<PlayerZombieMover> movers=new List<PlayerZombieMover>();
        private readonly List<ProceduralRig> rigs=new List<ProceduralRig>();
        private readonly List<WatcherUhpaLocomotion> poseOwners=new List<WatcherUhpaLocomotion>();
        private Vector3 target;
        private bool moving;
        public bool IsMoving => moving;
        public bool AtUpper => cabin!=null && Vector3.Distance(cabin.position,upper)<.05f;
        public Transform Cabin => cabin;
        public void Configure(Transform room,Vector3 top,Vector3 bottom,GameObject topGate,GameObject bottomGate,GameObject roomGate)
        { cabin=room;upper=top;lower=bottom;upperGate=topGate;lowerGate=bottomGate;cabinGate=roomGate;target=upper;RefreshGates(); }
        public static bool ContainsPassenger(Vector3 local,Vector3 half)
        {return Mathf.Abs(local.x)<half.x && Mathf.Abs(local.z)<half.z && local.y>-.3f && local.y<half.y*2;}
        public bool Request(bool goUp)
        {
            if(moving||cabin==null)return false;
            target=goUp?upper:lower;
            if(Vector3.Distance(cabin.position,target)<.05f)return false;
            Physics.SyncTransforms();
            passengers.Clear();bodies.Clear();transported.Clear();sheepAgents.Clear();movers.Clear();rigs.Clear();poseOwners.Clear();
            foreach(var cc in FindObjectsByType<CharacterController>(FindObjectsSortMode.None))
            {
                if(cc.gameObject.scene != gameObject.scene || !InsideRoom(cc.transform.position))continue;
                passengers.Add(new ControllerState { component = cc, enabled = cc.enabled });
                transported.Add(cc.transform);cc.enabled=false;
                var owner=cc.GetComponent<WatcherUhpaLocomotion>();if(owner!=null&&owner.enabled){owner.enabled=false;poseOwners.Add(owner);}
                var rig=cc.GetComponent<ProceduralRig>();if(rig!=null&&rig.enabled){rig.enabled=false;rigs.Add(rig);}
                var mover=cc.GetComponent<PlayerZombieMover>();if(mover!=null&&mover.enabled){mover.enabled=false;movers.Add(mover);}
            }
            foreach (var body in FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))
            {
                if (body.gameObject.scene != gameObject.scene || body.transform.IsChildOf(cabin)) continue;
                // Carried children are frozen as cargo but translated only with their carrier.
                bool carried = false;
                foreach (var cc in passengers)
                    if (body.transform.IsChildOf(cc.component.transform)) { carried = true; break; }
                // Do not pull a held child away from a character who did not board.
                if (!carried && body.GetComponentInParent<CharacterController>() != null) continue;
                if (!carried && !InsideRoom(body.worldCenterOfMass)) continue;
                bodies.Add(new BodyState { body = body, kinematic = body.isKinematic,
                    sleeping = body.IsSleeping(), velocity = body.linearVelocity, angularVelocity = body.angularVelocity });
                body.isKinematic = true;
                if (!transported.Contains(body.transform)) transported.Add(body.transform);
                var sheep = body.GetComponent<DarkFantasy.Tests.SheepWanderAgent>();
                if (sheep != null && sheep.enabled) { sheep.enabled = false; sheepAgents.Add(sheep); }
            }
            moving=true;RefreshGates();return true;
        }
        void Update(){Tick(Time.deltaTime);}
        public void Tick(float dt)
        {
            if(!moving||dt<=0)return;
            var old=cabin.position;cabin.position=Vector3.MoveTowards(old,target,speed*dt);
            var delta=cabin.position-old;
            TranslatePassengers(delta);
            if(Vector3.Distance(cabin.position,target)>.001f)return;
            moving=false;
            RestorePassengers();RefreshGates();
        }

        private bool InsideRoom(Vector3 world)
        {
            // Existing generated room uses this dedicated floor collider. Decorative wall/roof
            // bounds must not enlarge boarding volume; old serialized half sizes remain fallback.
            var half = passengerHalfSize;
            half.y = passengerHeight * .5f;
            var origin = Vector3.zero;
            foreach (var collider in cabin.GetComponentsInChildren<Collider>(true))
            {
                if (collider.name != "Cabin floor") continue;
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
            return ContainsPassenger(cabin.InverseTransformPoint(world) - origin, half);
        }

        private void TranslatePassengers(Vector3 delta)
        {
            foreach (var item in transported)
            {
                if (item == null || item.IsChildOf(cabin)) continue;
                bool hasCarrier = false;
                foreach (var other in transported)
                    if (other != null && other != item && item.IsChildOf(other)) { hasCarrier = true; break; }
                if (!hasCarrier) item.position += delta;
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
            foreach (var state in passengers) if (state.component != null) state.component.enabled = state.enabled;
            foreach (var mover in movers) if (mover != null) { mover.ResetMotionAfterRecovery(); mover.enabled = true; }
            foreach (var rig in rigs) if (rig != null) rig.enabled = true;
            foreach (var owner in poseOwners) if (owner != null) owner.enabled = true;
            foreach (var sheep in sheepAgents) if (sheep != null) sheep.enabled = true;
            passengers.Clear(); bodies.Clear(); transported.Clear(); sheepAgents.Clear();
            movers.Clear(); rigs.Clear(); poseOwners.Clear();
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
                var landing=Vector3.Distance(cabin.position,upper)<Vector3.Distance(cabin.position,lower)?upper:lower;
                var delta=landing-cabin.position;cabin.position=landing;TranslatePassengers(delta);
            }
            RestorePassengers();moving=false;RefreshGates();
        }
    }
}
