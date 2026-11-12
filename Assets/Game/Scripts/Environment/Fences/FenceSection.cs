using UnityEngine;
namespace DarkFantasy
{
    public sealed class FenceSection : MonoBehaviour
    {
        [Tooltip("Independent rails, each modeled from x=0 to bank length; pivot Y gives its joint height.")]
        [SerializeField] private Transform[] rails;
        public Transform[] Rails => rails;
    }
}
