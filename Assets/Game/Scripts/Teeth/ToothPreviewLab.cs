using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Teeth
{
    /// <summary>Offline fitting stand using the real pickup/occupancy path, one selected shape per run.</summary>
    public sealed class ToothPreviewLab : MonoBehaviour
    {
        [SerializeField] private ToothMouth mouth;
        [SerializeField] private GameObject[] installedVariants;
        [SerializeField] private ToothPickup[] pickupVariants;
        [SerializeField] private Transform tray;
        [SerializeField] private Camera reviewCamera;
        [SerializeField] private Vector3 viewTarget;
        private int variant = 4;
        private string status = "";
        private readonly System.Collections.Generic.List<ToothPickup> pickups = new System.Collections.Generic.List<ToothPickup>();
        private static readonly string[] Names = { "Сколотый", "Коренной", "Клык", "Узкий", "Широкий" };
        public ToothMouth Mouth => mouth;
        public int Remaining => pickups.Count(p => p != null && !p.Consumed);
        public void Configure(ToothMouth target, GameObject[] visuals, ToothPickup[] items, Transform itemTray, Camera camera, Vector3 focus)
        { mouth = target; installedVariants = visuals; pickupVariants = items; tray = itemTray; reviewCamera = camera; viewTarget = focus; }
        private void Start() { ResetPreview(variant); }
        public void ResetPreview(int selection)
        {
            if (mouth == null || mouth.IsSpawned) return;
            variant = Mathf.Clamp(selection, 0, installedVariants.Length - 1);
            foreach (Transform child in tray.Cast<Transform>().ToArray()) RemovePreview(child.gameObject);
            pickups.Clear();
            var sockets = mouth.GetComponentsInChildren<ToothSocket>(true).OrderBy(s => s.name).ToArray();
            // Editor previews can be serialized into this isolated scene; don't duplicate them after reload.
            foreach (var socket in sockets)
                foreach (Transform child in socket.transform.Cast<Transform>().ToArray()) RemovePreview(child.gameObject);
            mouth.Configure(installedVariants[variant], sockets);
            for (int i = 0; i < mouth.Capacity + 1; i++)
            {
                var p = Instantiate(pickupVariants[variant], tray);
                p.transform.localPosition = new Vector3((i % 9 - 4) * .075f, 0, (i / 9) * .09f);
                p.transform.localRotation = Quaternion.identity;
                pickups.Add(p);
            }
            status = "Рот пуст. E — подобрать зуб с подноса.";
            Physics.SyncTransforms();
        }
        private static void RemovePreview(GameObject obj)
        {
            obj.SetActive(false);
            if (Application.isPlaying) Destroy(obj); else DestroyImmediate(obj);
        }
        public bool CollectNext()
        {
            var p = pickups.FirstOrDefault(x => x != null && !x.Consumed);
            Physics.SyncTransforms();
            bool accepted = p != null && p.Collect(mouth);
            status = accepted ? "Зуб подобран и установлен в свободный слот." : "Рот заполнен: лишний зуб остаётся на подносе.";
            return accepted;
        }
        public void SetSide(bool side)
        {
            reviewCamera.transform.position = viewTarget + (side ? new Vector3(2, .12f, 2) : new Vector3(0, .12f, 3));
            reviewCamera.transform.LookAt(viewTarget);
        }
        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.eKey.wasPressedThisFrame) CollectNext();
            if (keyboard.rKey.wasPressedThisFrame) ResetPreview(variant);
        }
        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(12, 12, 390, 210), GUI.skin.box);
            GUILayout.Label("Зубы — примерка и подбор");
            GUILayout.Label("Во рту: " + mouth.ToothCount + "/" + mouth.Capacity + "   На подносе: " + Remaining);
            GUILayout.Label(status);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("E · Подобрать")) CollectNext();
            if (GUILayout.Button("R · Сброс")) ResetPreview(variant);
            GUILayout.EndHorizontal();
            GUILayout.Label("Форма (начинает примерку заново):");
            GUILayout.BeginHorizontal();
            for (int i = 0; i < Names.Length; i++) if (GUILayout.Button(Names[i])) ResetPreview(i);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Спереди")) SetSide(false);
            if (GUILayout.Button("Сбоку")) SetSide(true);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }
    }
}
