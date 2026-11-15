using System;
using System.Reflection;
using UHPA.Gait;
using UnityEngine;
using UnityEngine.InputSystem;

namespace UHPA.Playground.Showcase
{
    /// <summary>
    /// Live tuning panel for the gait showcase (Tab). Sliders edit the showcase gait profile values,
    /// apply them to every body at once without resetting the gait phase, and can be saved back into
    /// the profile asset. Slider ranges come from the profile's own [Range] attributes.
    /// </summary>
    public sealed class GaitShowcaseTuning : MonoBehaviour
    {
        private struct Entry
        {
            public string Field, Label;
            public float Min, Max;
            public FieldInfo Setting;
        }

        // Settings field (UHPAGaitSettings) -> label. The profile stores the same value in the
        // camelCase field, which also carries the slider range.
        private static readonly (string field, string label)[] Catalogue =
        {
            ("MinimumHalfWidthFraction", "Ширина постановки стоп (минимум, доля ширины таза)"),
            ("StrideCoefficient", "Длина шага (коэффициент Александера)"),
            ("FootLiftFraction", "Подъём стопы (доля длины ноги)"),
            ("WalkDutySlow", "Доля опоры: медленная ходьба"),
            ("WalkDutyFast", "Доля опоры: быстрая ходьба"),
            ("RunDutySlow", "Доля опоры: медленный бег"),
            ("WalkArmDegrees", "Мах рук при ходьбе, °"),
            ("RunArmDegrees", "Мах рук при беге, °"),
            ("WalkElbowDegrees", "Сгиб локтя при ходьбе, °"),
            ("RunElbowDegrees", "Сгиб локтя при беге, °"),
            ("WalkLeanDegrees", "Наклон корпуса при ходьбе, °"),
            ("RunLeanMaxDegrees", "Наклон корпуса при беге, °"),
            ("WalkBobFraction", "Пружинистость ходьбы"),
            ("LateralSwayWidthFraction", "Перенос веса вбок"),
            ("PelvisYawDegrees", "Разворот таза, °"),
            ("AnkleDorsiflexionDegrees", "Голеностоп: предел сгиба (носок к голени), °"),
            ("CrawlStrideFraction", "Ползание: длина цикла (доля ноги)"),
            ("CrawlFroude", "Ползание: скорость (число Фруда)"),
        };

        private GaitShowcaseDirector director;
        private UHPAGaitProfile profile;
        private Entry[] entries = Array.Empty<Entry>();
        private UHPAGaitSettings settings;
        private bool visible;
        private Vector2 scroll;
        private string feedback = "";

        public void Bind(GaitShowcaseDirector owner, UHPAGaitProfile source)
        {
            director = owner;
            profile = source;
            settings = profile != null ? profile.Capture() : UHPAGaitSettings.Default;
            var list = new System.Collections.Generic.List<Entry>();
            foreach (var (field, label) in Catalogue)
            {
                var setting = typeof(UHPAGaitSettings).GetField(field);
                if (setting == null) continue;
                var range = typeof(UHPAGaitProfile).GetField(char.ToLowerInvariant(field[0]) + field.Substring(1),
                    BindingFlags.Instance | BindingFlags.NonPublic)?.GetCustomAttribute<RangeAttribute>();
                if (range == null) continue;
                list.Add(new Entry { Field = field, Label = label, Min = range.min, Max = range.max, Setting = setting });
            }
            entries = list.ToArray();
        }

        /// <summary>Current value of a tuned settings field.</summary>
        public float Value(string field) => (float)typeof(UHPAGaitSettings).GetField(field).GetValue(settings);

        /// <summary>Sets one tuned field and applies the settings to every body (phase is kept).</summary>
        public void SetValue(string field, float value)
        {
            object boxed = settings;
            typeof(UHPAGaitSettings).GetField(field).SetValue(boxed, value);
            settings = (UHPAGaitSettings)boxed;
            Apply();
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.tabKey.wasPressedThisFrame) visible = !visible;
        }

        private void Apply()
        {
            UHPAGaitValidation.Validate(ref settings);
            if (director == null) return;
            foreach (var body in director.Bodies) body.ApplySettings(settings);
        }

        private void OnGUI()
        {
            if (!visible)
            {
                GUI.Label(new Rect(Screen.width - 230, 8, 220, 22), "Tab — настройка походки");
                return;
            }
            float width = Mathf.Min(420, Screen.width * .4f);
            GUILayout.BeginArea(new Rect(Screen.width - width - 8, 8, width, Screen.height - 16), GUI.skin.box);
            GUILayout.Label("НАСТРОЙКА ПОХОДКИ (Tab — скрыть)");
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label("Скорость маршрутов ×" + GaitShowcaseLoop.RouteSpeedScale.ToString("0.00"));
            GaitShowcaseLoop.RouteSpeedScale = GUILayout.HorizontalSlider(GaitShowcaseLoop.RouteSpeedScale, .25f, 2f);
            GUILayout.Label("Разворот стоя (станция 4): секунд на 180°   " + GaitShowcaseLoop.StandingTurnSeconds.ToString("0.00"));
            GaitShowcaseLoop.StandingTurnSeconds = GUILayout.HorizontalSlider(GaitShowcaseLoop.StandingTurnSeconds, .5f, 3f);
            GUILayout.Label("Разворот ползком (станция 9): секунд на 180°   " + GaitShowcaseLoop.CrawlTurnSeconds.ToString("0.0"));
            GaitShowcaseLoop.CrawlTurnSeconds = GUILayout.HorizontalSlider(GaitShowcaseLoop.CrawlTurnSeconds, 1.5f, 10f);
            bool changed = false;
            object boxed = settings;
            foreach (var entry in entries)
            {
                float value = (float)entry.Setting.GetValue(boxed);
                GUILayout.Label(entry.Label + "   " + value.ToString("0.000"));
                float next = GUILayout.HorizontalSlider(value, entry.Min, entry.Max);
                if (!Mathf.Approximately(next, value)) { entry.Setting.SetValue(boxed, next); changed = true; }
            }
            if (changed) { settings = (UHPAGaitSettings)boxed; Apply(); }
            GUILayout.EndScrollView();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Сбросить", GUILayout.Height(28)))
            {
                settings = profile != null ? profile.Capture() : UHPAGaitSettings.Default;
                GaitShowcaseLoop.RouteSpeedScale = 1f;
                GaitShowcaseLoop.StandingTurnSeconds = 1.25f;
                GaitShowcaseLoop.CrawlTurnSeconds = 5f;
                Apply();
                feedback = "Сброшено к профилю.";
            }
            if (GUILayout.Button("Сохранить в профиль", GUILayout.Height(28))) feedback = Save();
            GUILayout.EndHorizontal();
            if (feedback.Length > 0) GUILayout.Label(feedback);
            GUILayout.EndArea();
        }

        private string Save()
        {
#if UNITY_EDITOR
            if (profile == null) return "Нет профиля для сохранения.";
            var serialized = new UnityEditor.SerializedObject(profile);
            object boxed = settings;
            foreach (var entry in entries)
            {
                var property = serialized.FindProperty(char.ToLowerInvariant(entry.Field[0]) + entry.Field.Substring(1));
                if (property != null) property.floatValue = (float)entry.Setting.GetValue(boxed);
            }
            serialized.ApplyModifiedProperties();
            UnityEditor.EditorUtility.SetDirty(profile);
            UnityEditor.AssetDatabase.SaveAssets();
            return "Сохранено в " + UnityEditor.AssetDatabase.GetAssetPath(profile);
#else
            return "Сохранение доступно только в редакторе.";
#endif
        }
    }
}
