using System.Collections.Generic;
using UnityEngine;
namespace DarkFantasy.FranksConveyor
{
    public sealed class BarnQuoits : MonoBehaviour
    {
        [SerializeField] private Transform launch;
        [SerializeField] private Transform target;
        [SerializeField] private Material tokenMaterial;
        [SerializeField, Tooltip("Optional visual mesh authored at unit diameter. The token keeps its sphere collider.")]
        private Mesh tokenMesh;
        [SerializeField,Min(.1f)] private float cycleSeconds=2.4f;
        private readonly List<Rigidbody> tokens=new List<Rigidbody>();
        private readonly HashSet<Rigidbody> settled=new HashSet<Rigidbody>();
        private int score,throws;
        public float Power => .5f+.5f*Mathf.Sin(Time.time*Mathf.PI*2/cycleSeconds);
        public string Status => "Bone quoits: "+score+" / "+throws+"\nPower: "+Mathf.RoundToInt(Power*100)+"%. Aim for about 50%.";
        public void Configure(Transform from,Transform to,Material material){launch=from;target=to;tokenMaterial=material;}
        public void Toss()
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Sphere);go.name="Bone token";go.transform.position=launch.position;go.transform.localScale=Vector3.one*.18f;go.GetComponent<Renderer>().sharedMaterial=tokenMaterial;
            if (tokenMesh != null)
                go.GetComponent<MeshFilter>().sharedMesh = tokenMesh;
            var rb=go.AddComponent<Rigidbody>();rb.mass=.2f;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            float time=.9f;var delta=target.position-launch.position;var velocity=delta/time-Physics.gravity*time*.5f;velocity-=Vector3.ProjectOnPlane(delta,Vector3.up).normalized*((Power-.5f)*5);
            rb.linearVelocity=velocity;tokens.Add(rb);throws++;
            if(tokens.Count>12){var old=tokens[0];tokens.RemoveAt(0);settled.Remove(old);if(old!=null)Destroy(old.gameObject);}
        }
        void Update()
        {
            foreach(var rb in tokens)
            {
                if(rb==null||settled.Contains(rb)||rb.linearVelocity.sqrMagnitude>.03f)continue;
                settled.Add(rb);if(Vector3.Distance(rb.position,target.position)<.65f)score++;
            }
        }
    }
}
