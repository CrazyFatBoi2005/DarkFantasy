using System;
using Unity.Services.Vivox;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Voice
{
    /// <summary>
    /// F2 — микрофон, наушники, громкость. Всё, что игрок должен уметь покрутить, не выходя из игры:
    /// выбрать устройство ввода и вывода, подвинуть две громкости, заткнуть себя.
    ///
    /// Микрофон включён по умолчанию и остаётся включённым — mute это сознательное действие игрока,
    /// а не состояние, в котором он оказывается сам. Выбор устройств и громкости переживают перезапуск
    /// через PlayerPrefs: на плейтесте никто не будет заново искать свою гарнитуру в списке.
    ///
    /// IMGUI по той же причине, что и LobbyHud: это строительные леса под плейтест, канвас-префаб был
    /// бы четвёртой вещью, которую надо не забыть положить в сцену.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VoiceSettingsHud : MonoBehaviour
    {
        internal const string PrefMuted = "voice.muted";
        const string PrefInput = "voice.input";
        const string PrefOutput = "voice.output";
        const string PrefInputVolume = "voice.inputVolume";
        const string PrefOutputVolume = "voice.outputVolume";

        /// Vivox мерит громкость в -50..50 с нулём как «как есть».
        const int VolumeMin = -50;
        const int VolumeMax = 50;

        const float DesignHeight = 900f;
        const float Width = 340f;

        bool visible;
        bool muted;
        int inputVolume;
        int outputVolume;
        Vector2 inputScroll;
        Vector2 outputScroll;

        /// Настройки применяются к сервису один раз после того, как он поднялся: до логина Vivox
        /// список устройств пуст, а SetInputDeviceVolume уходит в никуда.
        bool applied;

        void Awake()
        {
            muted = PlayerPrefs.GetInt(PrefMuted, 0) != 0;
            inputVolume = PlayerPrefs.GetInt(PrefInputVolume, 0);
            outputVolume = PlayerPrefs.GetInt(PrefOutputVolume, 0);
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f2Key.wasPressedThisFrame) visible = !visible;

            var service = VoiceRuntime.Instance != null ? VoiceRuntime.Instance.Service : null;
            if (service == null || !service.IsConnected)
            {
                applied = false;
                return;
            }

            if (!applied)
            {
                applied = true;
                RestoreSaved();
            }
        }

        /// Поднимает сохранённый выбор после того, как Vivox залогинился и увидел устройства.
        void RestoreSaved()
        {
            Safe(() =>
            {
                VivoxService.Instance.SetInputDeviceVolume(Mathf.Clamp(inputVolume, VolumeMin, VolumeMax));
                VivoxService.Instance.SetOutputDeviceVolume(Mathf.Clamp(outputVolume, VolumeMin, VolumeMax));

                if (muted) VivoxService.Instance.MuteInputDevice();
                else VivoxService.Instance.UnmuteInputDevice();

                string wantInput = PlayerPrefs.GetString(PrefInput, "");
                if (!string.IsNullOrEmpty(wantInput))
                {
                    foreach (var device in VivoxService.Instance.AvailableInputDevices)
                    {
                        if (device.DeviceName != wantInput) continue;
                        _ = device.SetActiveDeviceAsync();
                        break;
                    }
                }

                string wantOutput = PlayerPrefs.GetString(PrefOutput, "");
                if (string.IsNullOrEmpty(wantOutput)) return;
                foreach (var device in VivoxService.Instance.AvailableOutputDevices)
                {
                    if (device.DeviceName != wantOutput) continue;
                    _ = device.SetActiveDeviceAsync();
                    break;
                }
            });
        }

        void OnGUI()
        {
            if (!visible) return;

            float scale = Mathf.Max(1f, Screen.height / DesignHeight);
            var previous = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

            // Внизу слева: лобби сидит сверху слева, статус раунда — сверху справа.
            float height = 400f;
            float y = Screen.height / scale - height - 12f;
            GUILayout.BeginArea(new Rect(12f, y, Width, height), GUI.skin.box);

            GUILayout.Label("Voice  (F2)");

            var service = VoiceRuntime.Instance != null ? VoiceRuntime.Instance.Service : null;
            if (service == null)
            {
                GUILayout.Label("Not in a session — voice starts with the game");
                GUILayout.EndArea();
                GUI.matrix = previous;
                return;
            }

            if (!service.IsConnected)
            {
                GUILayout.Label(string.IsNullOrEmpty(service.LastError)
                    ? "Connecting…"
                    : "Error: " + service.LastError);
                GUILayout.EndArea();
                GUI.matrix = previous;
                return;
            }

            DrawMute();
            DrawVolume("Microphone", ref inputVolume, PrefInputVolume,
                value => VivoxService.Instance.SetInputDeviceVolume(value));
            DrawVolume("Headphones", ref outputVolume, PrefOutputVolume,
                value => VivoxService.Instance.SetOutputDeviceVolume(value));

            DrawInputDevices();
            DrawOutputDevices();

            GUILayout.EndArea();
            GUI.matrix = previous;
        }

        void DrawMute()
        {
            bool next = GUILayout.Toggle(muted, muted ? "Microphone OFF" : "Microphone ON");
            if (next == muted) return;

            muted = next;
            PlayerPrefs.SetInt(PrefMuted, muted ? 1 : 0);
            Safe(() =>
            {
                if (muted) VivoxService.Instance.MuteInputDevice();
                else VivoxService.Instance.UnmuteInputDevice();
            });
        }

        void DrawVolume(string label, ref int value, string pref, Action<int> apply)
        {
            GUILayout.Label($"{label}  {value:+#;-#;0}");
            int next = Mathf.RoundToInt(GUILayout.HorizontalSlider(value, VolumeMin, VolumeMax));
            if (next == value) return;

            value = next;
            PlayerPrefs.SetInt(pref, next);
            Safe(() => apply(next));
        }

        void DrawInputDevices()
        {
            GUILayout.Label("Input");
            inputScroll = GUILayout.BeginScrollView(inputScroll, GUILayout.Height(90f));
            foreach (var device in VivoxService.Instance.AvailableInputDevices)
            {
                bool active = VivoxService.Instance.ActiveInputDevice != null
                              && VivoxService.Instance.ActiveInputDevice.DeviceName == device.DeviceName;
                if (!GUILayout.Toggle(active, device.DeviceName) || active) continue;

                PlayerPrefs.SetString(PrefInput, device.DeviceName);
                var chosen = device;
                Safe(() => _ = chosen.SetActiveDeviceAsync());
            }

            GUILayout.EndScrollView();
        }

        void DrawOutputDevices()
        {
            GUILayout.Label("Output");
            outputScroll = GUILayout.BeginScrollView(outputScroll, GUILayout.Height(90f));
            foreach (var device in VivoxService.Instance.AvailableOutputDevices)
            {
                bool active = VivoxService.Instance.ActiveOutputDevice != null
                              && VivoxService.Instance.ActiveOutputDevice.DeviceName == device.DeviceName;
                if (!GUILayout.Toggle(active, device.DeviceName) || active) continue;

                PlayerPrefs.SetString(PrefOutput, device.DeviceName);
                var chosen = device;
                Safe(() => _ = chosen.SetActiveDeviceAsync());
            }

            GUILayout.EndScrollView();
        }

        /// Vivox кидает, если сервис успел отвалиться между кадром отрисовки и кликом. Пугать этим
        /// игрока посреди раунда нечем — пишем в консоль и живём дальше.
        static void Safe(Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Voice] {e.Message}");
            }
        }
    }
}
