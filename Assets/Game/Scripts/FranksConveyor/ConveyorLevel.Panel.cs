using UnityEngine.InputSystem;
using DarkFantasy.UI;
using Bindings = DarkFantasy.UI.ControlBindings;

namespace DarkFantasy.FranksConveyor
{
    public sealed partial class ConveyorLevel
    {
        private bool TryLowerPanelAction(FarmAction action, ConveyorPlayerInteraction actor)
        {
            switch (action)
            {
                case FarmAction.PreviousDock:
                case FarmAction.NextDock:
                    RequestStation(StationCommand.Dock, action == FarmAction.NextDock ? 1 : -1, actor);
                    return true;
                case FarmAction.ManifestSpecies:
                case FarmAction.ManifestPen:
                    RequestStation(action == FarmAction.ManifestSpecies ? StationCommand.Species : StationCommand.Pen, 1, actor);
                    return true;
                case FarmAction.CataloguePrevious:
                case FarmAction.CatalogueNext:
                    RequestStation(StationCommand.Catalogue, action == FarmAction.CatalogueNext ? 1 : -1, actor);
                    return true;
                default:
                    return false;
            }
        }

        private bool TryLowerFieldKeys(FarmAction action, Keyboard keyboard, ConveyorPlayerInteraction actor)
        {
            if (action is not (FarmAction.ManifestSpecies or FarmAction.ManifestPen or FarmAction.PreviousDock or FarmAction.NextDock))
                return false;
            var previous = Bindings.KeyFor(Bindings.Action.StationPrevious, Key.LeftArrow);
            var next = Bindings.KeyFor(Bindings.Action.StationNext, Key.RightArrow);
            int direction = (keyboard[next].wasPressedThisFrame ? 1 : 0) - (keyboard[previous].wasPressedThisFrame ? 1 : 0);
            if (direction != 0)
            {
                var command = action switch
                {
                    FarmAction.ManifestSpecies => StationCommand.Species,
                    FarmAction.ManifestPen => StationCommand.Pen,
                    _ => StationCommand.Dock
                };
                RequestStation(command, direction, actor);
            }
            return true;
        }

        internal bool TryPanelLabel(FarmAction action, out string prompt)
        {
            string ru = null, en = null;
            switch (action)
            {
                case FarmAction.Rest: ru = "Отдохнуть до ночной смены"; en = "Rest until the night shift"; break;
                case FarmAction.StartDelivery: ru = "Ударить в приёмный колокол"; en = "Ring the intake bell"; break;
                case FarmAction.Inspect: ru = "Осмотреть груз через заслонку"; en = "Inspect through the shutter"; break;
                case FarmAction.Operator:
                    var previous = Bindings.Name(Bindings.KeyFor(Bindings.Action.StationPrevious, Key.LeftArrow));
                    var next = Bindings.Name(Bindings.KeyFor(Bindings.Action.StationNext, Key.RightArrow));
                    if (sorting && sorting.Dock < 0)
                    {
                        ru = $"Рычаг на приёмке · {next} — к доку 1";
                        en = $"Lever at intake · {next} to dock 1";
                    }
                    else
                    {
                        int dock = sorting ? sorting.Dock + 1 : 1;
                        ru = $"Рычаг дока {dock} · {previous} / {next} — перевести";
                        en = $"Dock lever {dock} · {previous} / {next} to shift";
                    }
                    break;
                case FarmAction.PreviousDock: ru = "Перевести на предыдущий док"; en = "Shift back one dock"; break;
                case FarmAction.NextDock: ru = "Перевести на следующий док"; en = "Shift forward one dock"; break;
                case FarmAction.Release: ru = "Отвести сервисную задвижку"; en = "Pull the service bolt"; break;
                case FarmAction.Catalogue: ru = "Открыть каталог"; en = "Open the field guide"; break;
                case FarmAction.CataloguePrevious:
                    bool first = ShiftEvents && ShiftEvents.State.GuideSpread == 1;
                    ru = first ? "Закрыть книгу" : "Перелистнуть назад";
                    en = first ? "Close the book" : "Turn back";
                    break;
                case FarmAction.CatalogueNext: ru = "Листать вперёд"; en = "Next page"; break;
                case FarmAction.ManifestSpecies: ru = "Изменить поле «Вид»"; en = "Change species"; break;
                case FarmAction.ManifestPen: ru = "Изменить поле «Загон»"; en = "Change pen number"; break;
                case FarmAction.Clerk:
                    if (!HasPaperManifest) { ru = "Поставить печать"; en = "Stamp the manifest"; }
                    else if (CanReclaimPaperManifest) { ru = "Забрать накладную"; en = "Collect the stamped manifest"; }
                    else if (CargoState.ManifestStage == PaperManifestStage.Draft)
                    { ru = "Заполнить накладную"; en = "Fill out the manifest"; }
                    else { ru = "Накладная уже подписана"; en = "The manifest is already stamped"; }
                    break;
                case FarmAction.ManifestHandoff:
                    if (PaperManifestHeldLocally) { ru = "Передать накладную рабочему"; en = "Hand the manifest to the worker"; }
                    else { ru = "Окошко сдачи накладных"; en = "Manifest handover window"; }
                    break;
                case FarmAction.Signal: ru = "Подать сигнал напарнику"; en = "Signal your partner"; break;
                case FarmAction.RepeatLesson: ru = "Постучать и попросить подсказку"; en = "Knock for a reminder"; break;
            }
            prompt = ru == null ? null : UiLanguage.Text(ru, en);
            return prompt != null;
        }
    }
}
