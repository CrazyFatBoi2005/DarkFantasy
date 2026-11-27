using UnityEngine;

namespace DarkFantasy.Dialogue
{
    /// <summary>Makes a world-space label face the camera that renders the game view. Used by the lab's NPC names.</summary>
    public sealed class GroupDialogueLabBillboard : MonoBehaviour
    {
        private void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam == null) foreach (var c in Camera.allCameras) if (c.cameraType == CameraType.Game) { cam = c; break; }
            if (cam == null) return;
            transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position, Vector3.up);
        }
    }

}
