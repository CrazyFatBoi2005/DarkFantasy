using UnityEngine;
namespace UHPA.Playground
{
    public sealed class LabOwnedObject : MonoBehaviour
    {
        [SerializeField, Tooltip("Stable identity of an object created by the UHPA playground builder.")] private string ownerId;
        public string OwnerId => ownerId;
        public void Initialize(string id)
        {
            ownerId = id;
        }
    }
}
