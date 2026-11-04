using UnityEngine;
using UnityEngine.InputSystem;
namespace DarkFantasy.Stealth
{
    [DefaultExecutionOrder(400)]
    public sealed class StealthHeadSweep : MonoBehaviour
    {
        [SerializeField] private Transform head;
        [SerializeField] private bool sweeping;
        [SerializeField] private float degrees = 40f;
        [SerializeField] private float period = 8f;
        private Quaternion baseRotation;
        private bool applied;
        private void Update()
        {
            if (applied && head != null) head.localRotation = baseRotation;
            applied = false;
            if (Keyboard.current != null && Keyboard.current.f7Key.wasPressedThisFrame) sweeping = !sweeping;
        }
        private void LateUpdate()
        {
            if (!sweeping || head == null) return;
            baseRotation = head.localRotation;
            head.rotation = Quaternion.AngleAxis(Mathf.Sin(Time.time * Mathf.PI * 2f / Mathf.Max(.1f,period)) * degrees, Vector3.up) * head.rotation;
            applied = true;
        }
        private void OnDisable() { if (applied && head != null) head.localRotation = baseRotation; applied = false; }
    }
}
