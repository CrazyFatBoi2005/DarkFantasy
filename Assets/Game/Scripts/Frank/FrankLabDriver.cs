using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Frank
{
    /// <summary>
    /// Frank lab: walks Frank's actor around a circle the way the farm moves him (only the transform moves; the character
    /// animates what it sees). Keys: H hunt on/off, T talk on/off (head tilt), P pause. Walk up to him with the player to
    /// feel each step in the camera.
    /// </summary>
    public sealed class FrankLabDriver : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float radius = 5f;
        [SerializeField, Min(.1f)] private float calmSpeed = .95f;
        [SerializeField, Min(.1f)] private float huntSpeed = 1.7f;

        private FrankCharacter character;
        private FrankDialogueHead talk;
        private float angle;
        private bool paused;

        private void Start()
        {
            character = GetComponentInChildren<FrankCharacter>();
            talk = GetComponentInChildren<FrankDialogueHead>();
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.hKey.wasPressedThisFrame && character != null) character.ForceHunt = !character.ForceHunt;
                if (kb.tKey.wasPressedThisFrame && talk != null) talk.ForceTalking = !talk.ForceTalking;
                if (kb.pKey.wasPressedThisFrame) paused = !paused;
            }
            bool talking = talk != null && talk.ForceTalking;
            if (paused || talking) return;
            float speed = character != null && character.ForceHunt ? huntSpeed : calmSpeed;
            angle += speed / radius * Time.deltaTime;
            var position = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            var tangent = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(tangent, Vector3.up));
        }

        private void OnGUI()
        {
            string state = character == null ? "" : (character.Hunting ? "охота" : "спокойный шаг") + $" · {character.Speed:0.00} м/с · шагов: {character.Steps}";
            GUI.Label(new Rect(16, 16, 900, 24), "H — охота вкл/выкл · T — разговор (наклон головы) · P — пауза · " + state);
        }
    }
}
