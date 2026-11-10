using UnityEngine;

namespace DarkFantasy.Items
{
    public sealed partial class GripWorkshop
    {
        private bool pickDisplay;
        public float LastDisplayError { get; private set; }
        public Vector3 LastDisplayViewport { get; private set; }
        private ItemCarryPose Carry => hands.GetComponent<ItemCarryPose>();
        public void CaptureDisplayAnchor()
        {
            if (!Draft || !eye || !PalmSocket) return;
            Remember();
            var target = eye.ViewportToWorldPoint(Carry.DisplayViewport(Draft));
            Draft.CaptureDisplay(CurrentItem.transform.InverseTransformPoint(target),
                Quaternion.Inverse(eye.transform.rotation) * PalmSocket.rotation);
            message = "Точка кадра привязана к текущей позе. Хват и пальцы сохранены.";
        }
        public bool PickDisplayAt(Vector2 guiPoint)
        {
            var camera = view == 2 ? eye : studio;
            var screen = new Vector2(guiPoint.x, Screen.height - guiPoint.y);
            if (!camera.pixelRect.Contains(screen)) return false;
            if (!GripSurfacePicker.Pick(CurrentItem, camera.ScreenPointToRay(screen), out var point))
            { message = "Нет попадания по предмету."; return false; }
            Remember();
            Draft.SetDisplayPoint(point); pickDisplay = false;
            message = "Точка отображения на предмете изменена; хват остаётся прежним.";
            return true;
        }
        private void DrawDisplayControls()
        {
            GUILayout.Label("Камера → точка предмета → хват → кисть");
            if (GUILayout.Button("Привязать текущую позу к точке кадра")) CaptureDisplayAnchor();
            bool enabled = GUILayout.Toggle(Draft.DisplayAnchorEnabled, "Фиксировать положение в кадре");
            // Capture first so opting in never uses an uninitialized orientation.
            if (enabled != Draft.DisplayAnchorEnabled)
            {
                if (enabled) CaptureDisplayAnchor(); else Draft.SetDisplayEnabled(false);
            }
            var position = Carry.DisplayViewport(Draft);
            position.x = Slider("По горизонтали (0 слева — 1 справа)", position.x, .1f, .95f);
            position.y = Slider("По вертикали (0 снизу — 1 сверху)", position.y, .05f, .95f);
            position.z = Slider("Расстояние перед камерой, м", position.z, .15f, .75f);
            Draft.SetDisplayTrim(position - Carry.BaseDisplayViewport);
            if (GUILayout.Button(pickDisplay ? "Нажмите на предмет справа…" : "Выбрать точку отображения на предмете"))
            { pickDisplay = !pickDisplay; pickContact = false; }
            GUILayout.Label("Точка отображения в предмете, метры");
            var point = Draft.DisplayPoint;
            var edited = VectorControls(point, -1, 1);
            if (edited != point) Draft.SetDisplayPoint(edited);
            if (Draft.DisplayAnchorEnabled)
            {
                var actual = CurrentItem.transform.TransformPoint(Draft.DisplayPoint);
                float error = Vector3.Distance(actual, eye.ViewportToWorldPoint(position));
                GUILayout.Label("Отклонение от цели: " + (error * 100).ToString("F1") + " см");
                if (error > .025f) GUILayout.Label("Рука не достаёт или ещё движется к цели. Приблизьте точку.");
            }
            GUILayout.Label("Общие координаты задаются в ItemCarryPose; здесь — поправка предмета. При ползании действует безопасная поза руки.");
        }
        private void DrawDisplayGuides()
        {
            if (view != 2 || !eye || !CurrentItem) return;
            var viewport = Carry.DisplayViewport(Draft);
            var target = eye.ViewportToWorldPoint(viewport);
            var faint = new Color(.3f, .65f, .85f, .45f);
            float[] rows = { .25f, .5f, .75f };
            foreach (float row in rows)
                WorldLine(eye, eye.ViewportToWorldPoint(new Vector3(0, row, viewport.z)),
                    eye.ViewportToWorldPoint(new Vector3(1, row, viewport.z)), row == .5f ? Color.cyan : faint);
            WorldLine(eye, eye.ViewportToWorldPoint(new Vector3(viewport.x, 0, viewport.z)),
                eye.ViewportToWorldPoint(new Vector3(viewport.x, 1, viewport.z)), faint);
            DrawMarker(eye, target, eye.transform.rotation, Color.cyan, "Цель кадра");
            if (!Draft.DisplayAnchorEnabled) return;
            var actual = CurrentItem.transform.TransformPoint(Draft.DisplayPoint);
            if (Event.current.type == EventType.Repaint)
            {
                LastDisplayError = Vector3.Distance(target, actual);
                LastDisplayViewport = eye.WorldToViewportPoint(actual);
            }
            DrawMarker(eye, actual, eye.transform.rotation, Color.magenta, "Точка предмета");
            WorldLine(eye, target, actual, Color.magenta);
            WorldLine(eye, actual, CurrentItem.transform.TransformPoint(Draft.ObjectPoint), Color.yellow);
        }
    }
}
