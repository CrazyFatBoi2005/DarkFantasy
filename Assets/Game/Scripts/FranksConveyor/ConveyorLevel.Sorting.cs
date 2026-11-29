using System.Collections.Generic;
using DarkFantasy.Skeleton;
using DarkFantasy.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using Bindings = DarkFantasy.UI.ControlBindings;

namespace DarkFantasy.FranksConveyor
{
    public sealed partial class ConveyorLevel
    {
        private struct Daylight
        {
            public float Intensity;
            public Quaternion Rotation;
            public Color Color, Sky, Equator;
        }
        private Daylight daytime;
        private bool nightLighting;
        private void RememberDaylight()
        {
            if (sun) daytime = new Daylight
            {
                Intensity = sun.intensity, Rotation = sun.transform.rotation, Color = sun.color,
                Sky = RenderSettings.ambientSkyColor, Equator = RenderSettings.ambientEquatorColor
            };
        }

        private void RestoreDaylight()
        {
            if (!sun) return;
            sun.intensity = daytime.Intensity;
            sun.transform.rotation = daytime.Rotation;
            sun.color = daytime.Color;
            RenderSettings.ambientSkyColor = daytime.Sky;
            RenderSettings.ambientEquatorColor = daytime.Equator;
            RenderSettings.skybox = daySky;
            nightLighting = false;
        }

        private readonly Dictionary<FarmAction, List<ConveyorInteraction>> stations = new();
        public bool LowerPreviewActive { get; private set; }
        internal CargoSnapshot CargoState => sorting.Snapshot;

        private void CacheStations()
        {
            stations.Clear();
            foreach (var root in gameObject.scene.GetRootGameObjects())
                foreach (var station in root.GetComponentsInChildren<ConveyorInteraction>(true))
                {
                    if (!stations.TryGetValue(station.Action, out var list))
                        stations.Add(station.Action, list = new List<ConveyorInteraction>());
                    list.Add(station);
                }
        }

        private static FarmAction StationFor(StationCommand cmd) => cmd switch
        {
            StationCommand.Bell => FarmAction.StartDelivery,
            StationCommand.Rest => FarmAction.Rest,
            StationCommand.Dock => FarmAction.Operator,
            StationCommand.Release => FarmAction.Release,
            _ => FarmAction.Clerk,
        };

        private bool AtStation(ConveyorPlayerInteraction actor, FarmAction action)
        {
            if (!actor || !actor.isActiveAndEnabled || actor.gameObject.scene != gameObject.scene ||
                DarkFantasy.EventFocus.PlayerActionLocks.Blocks(actor) ||
                actor.TryGetComponent<SkeletonBody>(out var body) && !body.CanInteract ||
                !stations.TryGetValue(action, out var list)) return false;
            foreach (var station in list)
            {
                if (!station || !station.isActiveAndEnabled || !station.Available) continue;
                foreach (var surface in station.GetComponentsInChildren<Collider>())
                    if (surface.enabled && actor.CanReach(station.transform, surface, ignorePlayers: true)) return true;
            }
            return false;
        }

        private void RequestStation(StationCommand cmd, int delta, ConveyorPlayerInteraction actor)
        {
            var seen = CargoState;
            if (sheepRound && sheepRound.IsSpawned && (actor || !sheepRound.IsServer))
                sheepRound.RequestStation(cmd, delta, seen);
            else if (ConveyorSorting.Authority)
                StationFeedback(cmd, ExecuteStation(cmd, delta, seen.Generation, seen.Species, seen.Pen, actor));
        }

        internal ManifestResult ExecuteStation(StationCommand cmd, int delta, int generation, int species, int pen,
            ConveyorPlayerInteraction actor)
        {
            if (!ConveyorSorting.Authority || rollbackPending || PartyFailurePlaying || generation != CargoState.Generation)
                return ManifestResult.Stale;
            if (actor && !AtStation(actor, StationFor(cmd))) return ManifestResult.OutOfReach;
            switch (cmd)
            {
                case StationCommand.Bell:
                    if (phase != ConveyorPhase.Arrival || !YardReady) return ManifestResult.Inactive;
                    phase = ConveyorPhase.DayDelivery;
                    sorting.StartBatch();
                    Ring();
                    return ManifestResult.Accepted;
                case StationCommand.Rest:
                    if (phase != ConveyorPhase.Rest) return ManifestResult.Inactive;
                    EnterNightDelivery();
                    sorting.StartBatch(5, 8);
                    Ring();
                    return ManifestResult.Accepted;
            }
            if (phase is not (ConveyorPhase.DayDelivery or ConveyorPhase.NightDelivery) || !sorting.Active)
                return ManifestResult.Inactive;
            if (CargoState.Motion == CargoMotion.Feeding) return ManifestResult.Feeding;
            if (CargoState.Motion == CargoMotion.Unloading) return ManifestResult.Busy;
            if (cmd == StationCommand.Submit) return sorting.TrySubmit(generation, species, pen);
            if (cmd == StationCommand.Release)
            {
                if (phase != ConveyorPhase.NightDelivery || sorting.Index != 7) return ManifestResult.Inactive;
                if (sorting.Dock != 0) return ManifestResult.WrongDock;
                if (!sorting.Docked) return ManifestResult.Moving;
                var carrier = actor ? actor.transform : player;
                if (!CanCarryRescuedSheep(carrier))
                    return ManifestResult.CannotCarry;
                sheep = sorting.TakeCurrent();
                if (!sheep) return ManifestResult.Inactive;
                AttachRescuedSheep(carrier);
                phase = ConveyorPhase.Escape;
                return ManifestResult.Accepted;
            }
            if (delta != -1 && delta != 1) return ManifestResult.Stale;
            switch (cmd)
            {
                case StationCommand.Dock: sorting.MoveDock(delta); break;
                case StationCommand.Pen: sorting.Pen(delta); break;
                case StationCommand.Species: sorting.Species(delta); break;
                default: return ManifestResult.Inactive;
            }
            return ManifestResult.Accepted;
        }

        private static bool CanCarryRescuedSheep(Transform carrier) =>
            carrier && (!carrier.TryGetComponent<SkeletonBody>(out var body) || body.CanInteract && body.ArmCount >= 2) &&
            (!carrier.TryGetComponent<DarkFantasy.Items.ItemHands>(out var hands) || !hands.Held || hands.Held.HandCount == 1);

        private void EnterNightDelivery()
        {
            phase = ConveyorPhase.NightDelivery;
            ApplyNightLighting();
            SetFrontDoorOpen(false);
            if (surfaceGreeting) surfaceGreeting.SetActive(false);
            if (frank) frank.SetActive(false);
        }

        private void SetLowerPreview(bool active)
        {
            if (active && !LowerPreviewActive)
            {
                // A new lower participant should immediately see the shift objective.
                message = null;
                messageUntil = 0;
            }
            LowerPreviewActive = active;
        }

        internal void ApplyShift(CargoSnapshot cargo, ConveyorPhase next, bool preview)
        {
            SetLowerPreview(preview);
            sorting.Receive(cargo);
            // The hunt owns the carrier, lights and subsequent phases from Escape onward.
            if (next >= ConveyorPhase.Escape) return;
            if (next == ConveyorPhase.NightDelivery && (phase != next || !nightLighting)) EnterNightDelivery();
            else if (next < ConveyorPhase.NightDelivery && nightLighting) RestoreDaylight();
            phase = next;
        }

        internal void PlayShiftBell() { if (bell && audioSource) audioSource.PlayOneShot(bell, .55f); }

        private void ReadStationInput(ConveyorInteraction focus, Keyboard keyboard)
        {
            int side = (keyboard[Bindings.KeyFor(Bindings.Action.StationNext, Key.RightArrow)].wasPressedThisFrame ? 1 : 0) -
                (keyboard[Bindings.KeyFor(Bindings.Action.StationPrevious, Key.LeftArrow)].wasPressedThisFrame ? 1 : 0);
            if (focus.Action == FarmAction.Operator && side != 0) RequestStation(StationCommand.Dock, side, interactor);
            if (focus.Action != FarmAction.Clerk) return;
            int species = (keyboard[Bindings.MenuPrevious].wasPressedThisFrame ? 1 : 0) - (keyboard[Bindings.MenuNext].wasPressedThisFrame ? 1 : 0);
            if (species != 0) RequestStation(StationCommand.Species, species, interactor);
            if (side != 0) RequestStation(StationCommand.Pen, side, interactor);
        }

        internal void StationFeedback(StationCommand cmd, ManifestResult result)
        {
            if (result != ManifestResult.Accepted)
            {
                if (cmd == StationCommand.Submit) sorting.ShowManifestRejection();
                UiAudio.Play(UiCue.Denied, .22f);
                Say(result switch
                {
                    ManifestResult.WrongSpecies => "Проверьте вид по каталогу.",
                    ManifestResult.WrongPen => "Исправьте номер загона в накладной.",
                    ManifestResult.WrongDock when cmd == StationCommand.Release => "Для защёлки пристыкуйте клетку к первому доку.",
                    ManifestResult.WrongDock => "Переместите клетку к доку, указанному в накладной.",
                    ManifestResult.Feeding => "Идёт подача. Дождитесь клетки у первого дока.",
                    ManifestResult.Moving => "Дождитесь остановки клетки.",
                    ManifestResult.ServiceLatch => "Груз требует осмотра. Проверьте сервисную защёлку у первого дока.",
                    ManifestResult.Busy => "Створка открыта. Дождитесь окончания выгрузки.",
                    ManifestResult.Stale => "Состояние изменилось. Сверьте номер груза и накладную.",
                    ManifestResult.OutOfReach => "Подойдите ближе к рабочему месту.",
                    ManifestResult.CannotCarry => "Для переноски нужны две целые руки. Положите двуручный предмет.",
                    _ when cmd == StationCommand.Bell => "Колокол доступен после сдачи стада во дворе.",
                    _ when cmd == StationCommand.Rest => "Койка станет доступна после дневной смены.",
                    _ => "Сейчас это действие недоступно.",
                });
                return;
            }
            switch (cmd)
            {
                case StationCommand.Submit:
                    UiAudio.Play(UiCue.Result, .22f); Say("Накладная принята. Идёт выгрузка."); break;
                case StationCommand.Release:
                    Say("Овца у вас. Возвращайтесь к грузовому лифту.", 12); break;
                case StationCommand.Bell:
                    Say("Пять грузов. Осмотрите первый груз и сверьтесь с каталогом на настиле."); break;
                case StationCommand.Rest:
                    Say("Ночная смена. Проверьте следующий груз."); break;
                default: UiAudio.Play(UiCue.Select, .18f); break;
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public bool TryStartLowerPreview(bool nightTarget)
        {
            if (!HuntAuthority || !sorting || !player || !checkpointLift || checkpointLift.AtUpper || checkpointLift.IsMoving ||
                (sheepRound && (!sheepRound.IsSpawned || !sheepRound.IsServer)) || phase != ConveyorPhase.Arrival ||
                LastCheckpoint >= FarmCheckpoint.LowerLanding || FarmLiftNetwork.Active && FarmLiftNetwork.Active.Moving ||
                partyCheckpoint.Members.Count == 0 || rollbackPending || PartyFailurePlaying) return false;
            SyncCheckpointMembers();
            SetLowerPreview(true);
            if (nightTarget)
            {
                EnterNightDelivery();
                sorting.PrepareTargetPreview();
            }
            SaveCheckpoint(nightTarget ? FarmCheckpoint.DayBatchDone : FarmCheckpoint.LowerLanding, true);
            if (sheepRound) sheepRound.SyncShift(this);
            return LastCheckpoint == (nightTarget ? FarmCheckpoint.DayBatchDone : FarmCheckpoint.LowerLanding);
        }
#endif
    }
}
