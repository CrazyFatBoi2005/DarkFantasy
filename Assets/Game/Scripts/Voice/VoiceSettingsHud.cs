using System;
using System.Linq;
using DarkFantasy.UI;
using UnityEngine.EventSystems;
using UnityEngine.UI;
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
    /// All visible controls are instances of the shared UI library. WindowRouter owns focus, cursor and Back.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VoiceSettingsHud : MonoBehaviour, IUiWindow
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

        private static IVivoxService DeviceService =>
            VoiceRuntime.Instance && VoiceRuntime.Instance.Service && VoiceRuntime.Instance.Service.ChannelService != null
                ? VoiceRuntime.Instance.Service.ChannelService : VivoxService.Instance;

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard[ControlBindings.VoicePanel].wasPressedThisFrame) { if(visible)CloseWindow();else OpenWindow(); }
            if(visible)RefreshUi();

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
                DeviceService.SetInputDeviceVolume(Mathf.Clamp(inputVolume, VolumeMin, VolumeMax));
                DeviceService.SetOutputDeviceVolume(Mathf.Clamp(outputVolume, VolumeMin, VolumeMax));

                if (muted) DeviceService.MuteInputDevice();
                else DeviceService.UnmuteInputDevice();

                string wantInput = PlayerPrefs.GetString(PrefInput, "");
                if (!string.IsNullOrEmpty(wantInput))
                {
                    foreach (var device in DeviceService.AvailableInputDevices)
                    {
                        if (device.DeviceName != wantInput) continue;
                        _ = device.SetActiveDeviceAsync();
                        break;
                    }
                }

                string wantOutput = PlayerPrefs.GetString(PrefOutput, "");
                if (string.IsNullOrEmpty(wantOutput)) return;
                foreach (var device in DeviceService.AvailableOutputDevices)
                {
                    if (device.DeviceName != wantOutput) continue;
                    _ = device.SetActiveDeviceAsync();
                    break;
                }
            });
        }

        private Canvas canvas;
        private CanvasGroup focus;
        private Text connection, inputName, outputName, inputLevel, outputLevel, muteLabel, closeLabel;
        private Button muteButton, inputButton, outputButton;
        private Slider inputSlider, outputSlider;
        private bool focused;

        private void OpenWindow()
        {
            if(canvas==null)BuildUi();
            visible=true;WindowRouter.Open(this,this);RefreshUi();
            EventSystem.current?.SetSelectedGameObject(muteButton.interactable?muteButton.gameObject:canvas.GetComponentsInChildren<Button>().Last().gameObject);
        }
        public void SetWindowFocus(bool value)
        {
            focused=value;
            if(canvas!=null)canvas.gameObject.SetActive(visible&&value);
            if(focus!=null)focus.interactable=focus.blocksRaycasts=value;
        }
        public void HandleBack()=>CloseWindow();
        public void CloseWindow(){visible=false;WindowRouter.Close(this);if(canvas!=null)canvas.gameObject.SetActive(false);}
        private void OnDisable()=>CloseWindow();
        private void OnDestroy(){WindowRouter.Close(this);if(canvas!=null)Destroy(canvas.gameObject);}
        private void BuildUi()
        {
            MenuUi.EnsureEventSystem();canvas=MenuUi.Canvas("Voice settings",null,260);
            focus=canvas.gameObject.AddComponent<CanvasGroup>();
            var panel=UiLayout.At("Panel",canvas.transform,"Voice settings panel",new Vector2(600,690),new Vector2(500,-105));
            UiLayout.Text("Heading",panel,"Title",UiLanguage.Text("ГОЛОС","VOICE"),new Vector2(544,36),new Vector2(28,-22));
            connection=UiLayout.Text("Meta",panel,"Connection",string.Empty,new Vector2(544,60),new Vector2(28,-66));
            muteButton=MakeButton(panel,"Microphone",-140,ToggleMute,out muteLabel);
            inputLevel=UiLayout.Text("Body",panel,"Input volume",string.Empty,new Vector2(544,32),new Vector2(28,-202));
            inputSlider=UiLayout.At<UiSoundSlider>("Slider",panel,"Input slider",new Vector2(544,32),new Vector2(28,-242));
            inputSlider.onValueChanged.AddListener(v=>SetVolume(true,Mathf.RoundToInt(v)));
            outputLevel=UiLayout.Text("Body",panel,"Output volume",string.Empty,new Vector2(544,32),new Vector2(28,-290));
            outputSlider=UiLayout.At<UiSoundSlider>("Slider",panel,"Output slider",new Vector2(544,32),new Vector2(28,-330));
            outputSlider.onValueChanged.AddListener(v=>SetVolume(false,Mathf.RoundToInt(v)));
            inputButton=MakeButton(panel,"Input device",-398,NextInput,out inputName);
            outputButton=MakeButton(panel,"Output device",-464,NextOutput,out outputName);
            MakeButton(panel, "Close", -612, CloseWindow, out closeLabel);
        }
        private static Button MakeButton(Transform parent,string name,float y,UnityEngine.Events.UnityAction clicked,out Text label)
        {
            var button=UiLayout.At<Button>("Button",parent,name,new Vector2(544,52),new Vector2(28,y));
            label=UiPrefabLibrary.Require<Text>(button.transform,"Label");button.onClick.AddListener(clicked);return button;
        }
        private void RefreshUi()
        {
            if(canvas==null||!focused)return;
            closeLabel.text = UiLanguage.Text("Закрыть", "Close") + " [" + ControlBindings.Name(ControlBindings.Back) + "]";
            var service=VoiceRuntime.Instance!=null?VoiceRuntime.Instance.Service:null;
            bool connected=service!=null&&service.IsConnected;
            connection.text=service==null?UiLanguage.Text("Голос подключится при входе в игру","Voice starts when you enter the game")
                :connected?UiLanguage.Text("Подключён","Connected"):string.IsNullOrEmpty(service.LastError)?UiLanguage.Text("Подключение…","Connecting…"):service.LastError;
            muteLabel.text=muted?UiLanguage.Text("Микрофон выключен","Microphone off"):UiLanguage.Text("Микрофон включён","Microphone on");
            muteButton.interactable=inputButton.interactable=outputButton.interactable=inputSlider.interactable=outputSlider.interactable=connected;
            inputLevel.text=UiLanguage.Text("Микрофон","Microphone")+"  "+inputVolume;
            outputLevel.text=UiLanguage.Text("Наушники","Headphones")+"  "+outputVolume;
            inputSlider.SetValueWithoutNotify(inputVolume);outputSlider.SetValueWithoutNotify(outputVolume);
            inputName.text=UiLanguage.Text("Вход: ","Input: ")+(connected?DeviceService.ActiveInputDevice?.DeviceName: "—")+" ›";
            outputName.text=UiLanguage.Text("Выход: ","Output: ")+(connected?DeviceService.ActiveOutputDevice?.DeviceName: "—")+" ›";
        }
        private void ToggleMute()
        {
            UiAudio.Play(UiCue.Confirm, .24f);
            muted=!muted;PlayerPrefs.SetInt(PrefMuted,muted?1:0);
            Safe(()=>{if(muted)DeviceService.MuteInputDevice();else DeviceService.UnmuteInputDevice();});
        }
        private void SetVolume(bool input,int next)
        {
            if(input)inputVolume=next;else outputVolume=next;
            PlayerPrefs.SetInt(input?PrefInputVolume:PrefOutputVolume,next);
            Safe(()=>{if(input)DeviceService.SetInputDeviceVolume(next);else DeviceService.SetOutputDeviceVolume(next);});
        }
        private void NextInput()=>Safe(()=>
        {
            var devices=DeviceService.AvailableInputDevices.ToArray();if(devices.Length==0)return;
            int current=Array.FindIndex(devices,d=>d.DeviceName==DeviceService.ActiveInputDevice?.DeviceName);
            if (devices.Length > 1) UiAudio.Play(UiCue.Select, .18f);
            var next=devices[(current+1)%devices.Length];PlayerPrefs.SetString(PrefInput,next.DeviceName);_=next.SetActiveDeviceAsync();
        });
        private void NextOutput()=>Safe(()=>
        {
            var devices=DeviceService.AvailableOutputDevices.ToArray();if(devices.Length==0)return;
            int current=Array.FindIndex(devices,d=>d.DeviceName==DeviceService.ActiveOutputDevice?.DeviceName);
            if (devices.Length > 1) UiAudio.Play(UiCue.Select, .18f);
            var next=devices[(current+1)%devices.Length];PlayerPrefs.SetString(PrefOutput,next.DeviceName);_=next.SetActiveDeviceAsync();
        });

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
