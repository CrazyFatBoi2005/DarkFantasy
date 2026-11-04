using UnityEngine;
using UnityEngine.InputSystem;
namespace DarkFantasy.Stealth
{
    [RequireComponent(typeof(NpcVision))]
    public sealed class StealthDebugView : MonoBehaviour
    {
        [SerializeField] private bool showDebugOverlay = true;
        [SerializeField, Min(0)] private int panelIndex;
        [SerializeField, Min(.01f)] private float refreshInterval = .1f;
        private NpcVision vision;
        private LineRenderer cone, lastKnown;
        private readonly Vector3[] points = new Vector3[81];
        private float nextDraw;
        private void Awake() { vision = GetComponent<NpcVision>(); }
        private LineRenderer MakeLine(string title)
        {
            var go = new GameObject(title);
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = Resources.Load<Material>("ThrowPreview");
            line.useWorldSpace = true; line.widthMultiplier = .012f;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; line.receiveShadows = false;
            return line;
        }
        private void LateUpdate()
        {
            if (Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame) showDebugOverlay = !showDebugOverlay;
            if (cone != null) cone.enabled = showDebugOverlay;
            if (lastKnown != null) lastKnown.enabled = showDebugOverlay;
            if (!showDebugOverlay || Time.time < nextDraw) return;
            nextDraw = Time.time + refreshInterval;
            if (cone == null) cone = MakeLine("Vision volume — clipped by geometry");
            if (lastKnown == null) lastKnown = MakeLine("Last actually seen position");
            int index = 0;
            for (int row = -1; row <= 1; row++)
            {
                points[index++] = vision.Eye;
                for (int segment = 0; segment <= 24; segment++)
                {
                    float yaw = Mathf.Lerp(-vision.HorizontalAngle * .5f, vision.HorizontalAngle * .5f, segment / 24f);
                    Vector3 direction = vision.ViewRotation * Quaternion.Euler(-row * vision.VerticalAngle * .5f, yaw, 0) * Vector3.forward;
                    points[index++] = vision.ClipRay(direction);
                }
                points[index++] = vision.Eye;
            }
            cone.positionCount = index; cone.SetPositions(points);
            var state = LocalMemory();
            Color colour = state == null || state.Stage == DetectionStage.Hidden ? new Color(.2f,.8f,.55f)
                : state.Stage == DetectionStage.Detected ? Color.red : new Color(1f,.65f,.1f);
            cone.startColor = cone.endColor = colour;
            lastKnown.positionCount = state != null && state.HasLastKnown && state.Meter > 0 ? 5 : 0;
            if (lastKnown.positionCount > 0)
            {
                Vector3 p = state.LastKnown + Vector3.up * .08f;
                lastKnown.SetPosition(0,p + Vector3.left * .2f); lastKnown.SetPosition(1,p + Vector3.right * .2f);
                lastKnown.SetPosition(2,p); lastKnown.SetPosition(3,p + Vector3.forward * .2f); lastKnown.SetPosition(4,p + Vector3.back * .2f);
                lastKnown.startColor = lastKnown.endColor = colour;
            }
        }
        private DetectionMemory LocalMemory()
        {
            if (vision == null) return null;
            foreach (var pair in vision.Memories) if (pair.Key != null && pair.Key.IsLocal) return pair.Value;
            return null;
        }
        private void OnGUI()
        {
            if (!showDebugOverlay) return;
            var memory = LocalMemory();
            float x = Mathf.Max(10, Screen.width - 380), y = 40 + panelIndex * 158;
            GUI.Box(new Rect(x, y, 370, 150), name + " — обзор от головы");
            if (memory == null) { GUI.Label(new Rect(x+10,y+30,350,30), "Ожидание игрока"); return; }
            string state = memory.Stage == DetectionStage.Hidden ? "Не замечен" : memory.Stage == DetectionStage.Suspicious ? "Подозрение" : "Обнаружен";
            GUI.Label(new Rect(x+10,y+25,350,25), state + " | " + (memory.Visible ? "есть линия обзора" : "обзор перекрыт"));
            GUI.Box(new Rect(x+10,y+55,350,18), "");
            GUI.Box(new Rect(x+10,y+55,350*memory.Meter,18), Mathf.RoundToInt(memory.Meter*100)+"%");
            GUI.Label(new Rect(x+10,y+78,350,25), memory.HasCheck
                ? "d20: " + memory.LastNatural + " → " + memory.LastTotal + " против " + memory.LastDifficulty + (memory.Disadvantage ? " (помеха)" : "")
                : "Проверок ещё не было");
            GUI.Label(new Rect(x+10,y+105,350,30), memory.Evidence ? "NPC замечает движение — шкала растёт" : "Нет признаков — шкала затухает");
        }
        private void OnDisable() { if (cone != null) cone.enabled = false; if (lastKnown != null) lastKnown.enabled = false; }
        private void OnDestroy()
        {
            if (cone != null) Destroy(cone.gameObject);
            if (lastKnown != null) Destroy(lastKnown.gameObject);
        }
    }
}
