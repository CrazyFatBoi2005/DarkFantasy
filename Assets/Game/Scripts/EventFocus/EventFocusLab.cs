using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.EventFocus
{
    public sealed class EventFocusLab : MonoBehaviour
    {
        [SerializeField] private EventFocusSource first;
        [SerializeField] private EventFocusSource second;
        [SerializeField] private EventFocusPlayer player;
        private System.IDisposable otherLock;
        private void Update()
        {
            var keys = Keyboard.current; if (keys == null) return;
            if (keys.f5Key.wasPressedThisFrame) first.Begin();
            if (keys.f6Key.wasPressedThisFrame) second.Begin();
            if (keys.f7Key.wasPressedThisFrame) { first.Complete(); second.Complete(); }
            if (keys.f8Key.wasPressedThisFrame)
            {
                if (otherLock == null) otherLock = player.GetComponent<PlayerActionLocks>().Acquire();
                else { otherLock.Dispose(); otherLock = null; }
            }
        }
        private void OnDisable() { otherLock?.Dispose(); otherLock = null; }
        private void OnGUI()
        {
            GUI.Box(new Rect(15, Screen.height - 110, 760, 95), "Event focus laboratory");
            GUI.Label(new Rect(25, Screen.height - 85, 740, 25), "F5: left event   F6: replace with right event   F7: complete   F8: independent lock");
            GUI.Label(new Rect(25, Screen.height - 60, 740, 25), "WASD / mouse / E: normal controls. Safety timeout: 8 seconds.");
            GUI.Label(new Rect(25, Screen.height - 35, 740, 25), $"Focus: {player.IsFocusing}   Other lock: {otherLock != null}");
        }
    }
}
