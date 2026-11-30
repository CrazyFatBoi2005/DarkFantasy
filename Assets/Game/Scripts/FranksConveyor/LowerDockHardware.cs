using System;
using DarkFantasy.UI;
using TMPro;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    [DisallowMultipleComponent]
    public sealed class LowerDockHardware : MonoBehaviour
    {
        [SerializeField] private ConveyorLevel level;
        [SerializeField] private ConveyorSorting sorting;
        [SerializeField] private RuneFreightLift lift;
        [SerializeField] private Transform lever, positionNeedle, pawl, servicePin, bellPull, stamp, signalFlag, pageLeaf, liftPointer;
        [SerializeField] private TMP_Text address, guide, speciesField, penField, stampStatus, liftStatus;
        [SerializeField] private GameObject[] pageSymbols;
        [SerializeField] private TMP_Text[] signs;
        [SerializeField] private string[] russianSigns, englishSigns;
        [SerializeField] private GameObject redUnderline, penUnderline;
        private Vector3 closedPin, raisedStamp;
        private int page = -1, knownGeneration = int.MinValue;
        private float bellAt = -10, flagAt = -10, stampAt = -10, pageAt = -10, pressAt = -10, errorUntil;
        private float addressPose;
        private int pressDirection;
        private FarmAction pressed;
        private ManifestResult error;
        private bool showRussian;
        private int drawnPage = int.MinValue, drawnLift = int.MinValue;
        private CargoSnapshot drawn;
        private bool redraw = true;
        private ManifestResult drawnError;
        private static readonly string[] Russian = { "Совомедведь", "Кокатрис", "Ржавник", "Мерцающий пёс", "Василиск", "Овца" };
        private static readonly string[] English = { "Owlbear", "Cockatrice", "Rust monster", "Blink dog", "Basilisk", "Sheep" };
        private static readonly string[] TraitsRu = { "Крюковатый клюв\nМедвежьи лапы", "Петушиный гребень\nЧешуйчатый хвост", "Парные усики\nРжавый панцирь", "Собачья морда\nМерцающая шерсть", "Четыре пары лап\nТяжёлые веки" };
        private static readonly string[] TraitsEn = { "Hooked beak\nBear paws", "Rooster comb\nScaled tail", "Paired antennae\nRust-coloured shell", "Canine muzzle\nFlickering coat", "Four pairs of legs\nHeavy eyelids" };

        private void Awake()
        {
            if (servicePin) closedPin = servicePin.localPosition;
            if (stamp) raisedStamp = stamp.localPosition;
        }
        private void OnEnable()
        {
            if (!level) return;
            level.LocalStationPressed += Press;
            level.LocalStationResult += Result;
            level.StationAccepted += Accepted;
            showRussian = UseRussian;
            Language();
        }
        private void OnDisable()
        {
            if (!level) return;
            level.LocalStationPressed -= Press;
            level.LocalStationResult -= Result;
            level.StationAccepted -= Accepted;
        }
        private static bool UseRussian => UiLanguage.Text("р", "e") == "р";
        private void Language()
        {
            for (int i = 0; signs != null && i < signs.Length; i++)
                if (signs[i] && i < russianSigns.Length && i < englishSigns.Length)
                    signs[i].text = showRussian ? russianSigns[i] : englishSigns[i];
            redraw = true;
        }
        private void Press(FarmAction action, int direction)
        { pressed = action; pressDirection = direction; pressAt = Time.unscaledTime; }
        private void Result(FarmAction action, int value, ManifestResult result)
        {
            if (result != ManifestResult.Accepted)
            {
                error = result;
                errorUntil = Time.unscaledTime + 2.6f;
                return;
            }
            errorUntil = 0;
            if (action != FarmAction.Catalogue) return;
            if (page < 0) page = value < 0 ? 4 : 0;
            else if (value != 0) page = (page + Math.Sign(value) + 5) % 5;
            pageAt = Time.unscaledTime;
        }
        private void Accepted(FarmAction action, int value)
        {
            switch (action)
            {
                case FarmAction.StartDelivery: bellAt = Time.unscaledTime; break;
                case FarmAction.Clerk: stampAt = Time.unscaledTime; break;
                case FarmAction.Signal: flagAt = Time.unscaledTime; break;
            }
        }
        private static float Swing(float now, float at, float seconds) =>
            Mathf.Sin(Mathf.PI * Mathf.Clamp01((now - at) / seconds));
        private static void Tilt(Transform part, float z)
        { if (part) part.localRotation = Quaternion.AngleAxis(z, Vector3.forward); }
        private static void Active(GameObject part, bool value)
        { if (part && part.activeSelf != value) part.SetActive(value); }
        private void LateUpdate()
        {
            if (!sorting) return;
            var state = sorting.Snapshot;
            float now = Time.unscaledTime;
            if (knownGeneration != state.Generation)
            {
                knownGeneration = state.Generation;
                addressPose = state.Dock;
                errorUntil = 0;
                pressAt = -10;
                if (state.Motion is CargoMotion.Empty or CargoMotion.Carried) page = -1;
            }
            bool selectedLanguage = UseRussian;
            if (showRussian != selectedLanguage) { showRussian = selectedLanguage; Language(); }
            float impulse = Swing(now, pressAt, .22f);
            addressPose = Mathf.MoveTowards(addressPose, state.Dock, Time.unscaledDeltaTime * 8);
            float hand = pressed == FarmAction.Operator ? pressDirection * impulse * 5 : 0;
            Tilt(lever, Mathf.Lerp(52, -52, sorting.StopFraction(addressPose)) - hand);
            Tilt(positionNeedle, Mathf.Lerp(52, -52, sorting.StopFraction(sorting.CarriageAddress)));
            Tilt(pawl, state.Motion == CargoMotion.Moving ? -24 : 0);
            if (servicePin) servicePin.localPosition = closedPin + Vector3.right *
                (state.Motion == CargoMotion.Carried ? .31f : pressed == FarmAction.Release ? impulse * .04f : 0);
            Tilt(bellPull, -25 * Swing(now, bellAt, .55f) + 10 * Swing(now, bellAt + .55f, .28f));
            if (stamp) stamp.localPosition = raisedStamp - Vector3.up * .115f * Swing(now, stampAt, .52f);
            Tilt(signalFlag, -65 * Swing(now, flagAt, 1.2f));
            if (pageLeaf) pageLeaf.localRotation = Quaternion.Euler(0, 0, 62 * Swing(now, pageAt, .32f));
            Tilt(liftPointer, !lift ? 0 : lift.IsMoving ? 0 : lift.AtUpper ? -45 : 45);
            Draw(state, now);
        }

        private void Draw(CargoSnapshot state, float now)
        {
            if (redraw || drawnPage != page)
            {
                drawnPage = page;
                if (guide) guide.text = page < 0 ? UiLanguage.Text("КАТАЛОГ\nОткрыть книгу", "FIELD GUIDE\nOpen the book") :
                    $"{(showRussian ? Russian[page] : English[page])}\n{(showRussian ? TraitsRu[page] : TraitsEn[page])}\n{UiLanguage.Text("ЗАГОН", "PEN")} {page + 1}";
                for (int i = 0; pageSymbols != null && i < pageSymbols.Length; i++) Active(pageSymbols[i], i == page);
            }
            if (redraw || drawn.Dock != state.Dock || drawn.Motion != state.Motion)
            {
                if (address) address.text = state.Motion switch
                {
                    CargoMotion.Empty => UiLanguage.Text("ВЫЗОВ", "CALL"),
                    CargoMotion.Feeding => UiLanguage.Text("ПОДАЧА", "FEEDING"),
                    CargoMotion.Departing => UiLanguage.Text("ПОРОЖНЯК → ВЫХОД", "EMPTY → EXIT"),
                    CargoMotion.Moving when state.Dock < 0 => UiLanguage.Text("К ПРИЁМКЕ", "TO INTAKE"),
                    CargoMotion.Docked when state.Dock < 0 => UiLanguage.Text("ПРИЁМКА", "AT INTAKE"),
                    CargoMotion.Carried => UiLanguage.Text("ЗАЩЁЛКА ОТКРЫТА", "LATCH OPEN"),
                    CargoMotion.Moving => UiLanguage.Text("В ПУТИ", "IN TRANSIT") + $" → {state.Dock + 1}",
                    CargoMotion.Unloading => UiLanguage.Text("ВЫГРУЗКА", "UNLOADING") + $" / {state.Dock + 1}",
                    _ => UiLanguage.Text("УПОР ЗАКРЫТ", "DOCK LOCKED") + $" / {state.Dock + 1}"
                };
            }
            bool rejected = now < errorUntil;
            var currentError = rejected ? error : ManifestResult.Accepted;
            if (redraw || drawn.Species != state.Species || drawn.Pen != state.Pen ||
                drawn.Motion != state.Motion || drawnError != currentError)
            {
                drawnError = currentError;
                int index = state.Species == 7 ? 5 : state.Species == 6 ? 3 : state.Species == 5 ? 1 : Mathf.Clamp(state.Species, 0, 4);
                if (speciesField) speciesField.text = UiLanguage.Text("ВИД", "SPECIES") + "\n" + (showRussian ? Russian[index] : English[index]);
                if (penField) penField.text = UiLanguage.Text("ЗАГОН", "PEN") + $"\n{state.Pen + 1}";
                if (stampStatus) stampStatus.text = state.Motion is CargoMotion.Unloading or CargoMotion.Departing ? UiLanguage.Text("ПРИНЯТО", "ACCEPTED") :
                    rejected ? error switch { ManifestResult.WrongSpecies => UiLanguage.Text("СВЕРЬТЕ ВИД", "CHECK SPECIES"),
                        ManifestResult.WrongPen => UiLanguage.Text("СВЕРЬТЕ ЗАГОН", "CHECK PEN"),
                        ManifestResult.WrongDock => UiLanguage.Text("СВЕРЬТЕ ДОК", "CHECK DOCK"),
                        _ => UiLanguage.Text("ОЖИДАНИЕ", "WAIT") } : UiLanguage.Text("ПЕЧАТЬ", "STAMP");
                Active(redUnderline, rejected && error == ManifestResult.WrongSpecies);
                Active(penUnderline, rejected && error == ManifestResult.WrongPen);
            }
            int liftKey = !lift ? 0 : lift.IsMoving ? 1 : lift.AtUpper ? 2 : 3;
            if (redraw || drawnLift != liftKey)
            {
                drawnLift = liftKey;
                if (liftStatus) liftStatus.text = liftKey == 1 ? UiLanguage.Text("ЕДЕТ", "IN TRANSIT") :
                    liftKey == 2 ? UiLanguage.Text("ВЫЗВАТЬ", "CALL LIFT") : UiLanguage.Text("КАБИНА ЗДЕСЬ", "CAR HERE");
            }
            drawn = state;
            redraw = false;
        }
    }
}
