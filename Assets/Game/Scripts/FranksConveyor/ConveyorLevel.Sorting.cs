using System.Collections.Generic;
using DarkFantasy.Castle;
using Unity.Netcode;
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
        internal bool HasPaperManifest => sorting && CargoState.DedicatedIntake && stations.ContainsKey(FarmAction.ManifestHandoff);
        internal bool CanFillPaperManifest => HasPaperManifest && phase is (ConveyorPhase.DayDelivery or ConveyorPhase.NightDelivery)
            && CargoState.Index != 7 && CargoState.Motion is (CargoMotion.Docked or CargoMotion.Moving);
        internal string PaperManifestSpeciesName => sorting.ManifestSpeciesName;
        internal bool PaperManifestHeldLocally => HasPaperManifest && CargoState.ManifestStage == PaperManifestStage.Stamped
            && CargoState.ManifestHolder == LocalManifestPeer;
        internal bool CanReclaimPaperManifest => CanFillPaperManifest && CargoState.ManifestStage == PaperManifestStage.Stamped
            && !IsManifestHolderAvailable(CargoState.ManifestHolder);

        private static ulong LocalManifestPeer => NetworkManager.Singleton is { IsListening: true } manager ? manager.LocalClientId : 0;

        private static bool IsManifestHolderAvailable(ulong holder)
        {
            var manager = NetworkManager.Singleton;
            if (!manager || !manager.IsListening) return true;
            foreach (var peer in DarkFantasy.Net.NetPlayer.All)
            {
                if (!peer || !peer.IsSpawned || peer.OwnerClientId != holder || !peer.NetworkObject.IsPlayerObject) continue;
                return (!manager.IsServer || IsCurrentFarmPlayer(peer.NetworkObject)) &&
                    (!peer.TryGetComponent<SkeletonBody>(out var body) || !body.AshDead);
            }
            return false;
        }

        internal void EditPaperManifest(ConveyorPlayerInteraction actor, bool species, int direction) =>
            RequestStation(species ? StationCommand.Species : StationCommand.Pen, direction, actor);

        internal void StampPaperManifest(ConveyorPlayerInteraction actor) => RequestStation(StationCommand.Stamp, 0, actor);

        internal void HandOffPaperManifest(ConveyorPlayerInteraction actor) => RequestStation(StationCommand.Handoff, 0, actor);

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
            StationCommand.Inspect => FarmAction.Inspect,
            StationCommand.Catalogue => FarmAction.Catalogue,
            StationCommand.Repeat => FarmAction.RepeatLesson,
            StationCommand.Signal => FarmAction.Signal,
            StationCommand.Species => FarmAction.ManifestSpecies,
            StationCommand.Pen => FarmAction.ManifestPen,
            StationCommand.Handoff => FarmAction.ManifestHandoff,
            _ => FarmAction.Clerk,
        };

        private bool AtStation(ConveyorPlayerInteraction actor, FarmAction action)
        {
            if (!actor || !actor.isActiveAndEnabled || actor.gameObject.scene != gameObject.scene ||
                !stations.TryGetValue(action, out var list)) return false;
            bool ownDeskFocus = action == FarmAction.Clerk && InPaperDeskFocus(actor);
            if (DarkFantasy.EventFocus.PlayerActionLocks.Blocks(actor) && !ownDeskFocus) return false;
            if (actor.TryGetComponent<SkeletonBody>(out var body) && !CanUseStationBody(body, ownDeskFocus)) return false;
            foreach (var station in list)
            {
                if (!station || !station.isActiveAndEnabled || !station.Available) continue;
                foreach (var surface in station.GetComponentsInChildren<Collider>())
                    if (surface.enabled && actor.CanReach(station.transform, surface, ignorePlayers: true)) return true;
            }
            return false;
        }

        private static bool CanUseStationBody(SkeletonBody body, bool ownDeskFocus)
        {
            if (!ownDeskFocus) return body.CanInteract;
            // The desk's own focus locks general actions. Preserve the body's physical and control-route checks.
            return body.HasHead && body.ArmCount > 0 && !body.Blocked &&
                (!body.Controls || body.Controls.Route(body).CanAct);
        }

        private void RequestStation(StationCommand cmd, int delta, ConveyorPlayerInteraction actor)
        {
            var seen = CargoState;
            LocalStationPressed?.Invoke(StationFor(cmd), delta);
            if (sheepRound && sheepRound.IsSpawned && (actor || !sheepRound.IsServer))
                sheepRound.RequestStation(cmd, delta, seen);
            else if (ConveyorSorting.Authority)
            {
                var result = ExecuteStation(cmd, delta, seen.Generation, seen.Species, seen.Pen, seen.Dock,
                    seen.ManifestFields, actor, LocalManifestPeer);
                if (result == ManifestResult.Accepted) ConfirmShiftAction(cmd, delta, 0, actor);
                StationFeedback(cmd, result, delta);
            }
        }

        internal ManifestResult ExecuteStation(StationCommand cmd, int delta, int generation, int species, int pen, int observedDock,
            PaperManifestFields observedFields, ConveyorPlayerInteraction actor, ulong sender)
        {
            if (!ConveyorSorting.Authority || rollbackPending || PartyFailurePlaying || generation != CargoState.Generation)
                return ManifestResult.Stale;
            var requestedSurface = cmd switch
            {
                StationCommand.Catalogue when delta != 0 => delta < 0 ? FarmAction.CataloguePrevious : FarmAction.CatalogueNext,
                StationCommand.Species or StationCommand.Pen when HasPaperManifest => FarmAction.Clerk,
                _ => StationFor(cmd),
            };
            if (actor && !AtStation(actor, requestedSurface))
            {
                // The selector and manifest have alternate controls on the same machine.
                bool alternate = cmd switch
                {
                    StationCommand.Dock => AtStation(actor, delta < 0 ? FarmAction.PreviousDock : FarmAction.NextDock),
                    StationCommand.Species or StationCommand.Pen => AtStation(actor, FarmAction.Clerk),
                    _ => false,
                };
                if (!alternate) return ManifestResult.OutOfReach;
            }
            if (cmd is StationCommand.Inspect or StationCommand.Catalogue or StationCommand.Repeat or StationCommand.Signal)
                return ReadStation(cmd, delta);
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
            if (CargoState.Motion == CargoMotion.Departing) return ManifestResult.Departing;
            if (phase is not (ConveyorPhase.DayDelivery or ConveyorPhase.NightDelivery) || !sorting.Active)
                return ManifestResult.Inactive;
            if (CargoState.Motion == CargoMotion.Feeding) return ManifestResult.Feeding;
            if (CargoState.Motion == CargoMotion.Unloading) return ManifestResult.Busy;
            if (HasPaperManifest)
            {
                if (cmd == StationCommand.Submit) return ManifestResult.PaperUnstamped;
                if (cmd is StationCommand.Species or StationCommand.Pen or StationCommand.Stamp or StationCommand.Handoff)
                {
                    if (!actor) return ManifestResult.OutOfReach;
                    if (sorting.Index == 7) return ManifestResult.ServiceLatch;
                    return cmd switch
                    {
                        StationCommand.Species => sorting.EditPaperManifest(PaperManifestFields.Species, delta, species, pen, observedFields),
                        StationCommand.Pen => sorting.EditPaperManifest(PaperManifestFields.Pen, delta, species, pen, observedFields),
                        StationCommand.Stamp => sorting.StampPaperManifest(sender, species, pen, CanReclaimPaperManifest),
                        _ => sorting.HandOffPaperManifest(generation, species, pen, observedDock, sender)
                    };
                }
            }
            if (cmd == StationCommand.Submit) return sorting.TrySubmit(generation, species, pen);
            if (cmd == StationCommand.Release)
            {
                if (phase != ConveyorPhase.NightDelivery || sorting.Index != 7) return ManifestResult.Inactive;
                if (!CargoState.AtInspection) return ManifestResult.WrongDock;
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
                case StationCommand.Dock:
                    if (observedDock != CargoState.Dock) return ManifestResult.Stale;
                    if (!sorting.HasDockInDirection(delta)) return ManifestResult.DockLimit;
                    sorting.MoveDock(delta);
                    break;
                case StationCommand.Pen:
                    if (pen != CargoState.Pen) return ManifestResult.Stale;
                    sorting.Pen(delta); break;
                case StationCommand.Species:
                    if (species != CargoState.Species) return ManifestResult.Stale;
                    sorting.Species(delta); break;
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
            int newOutcomes = observedManifestOutcomes ? cargo.ManifestOutcomeMask & ~CargoState.ManifestOutcomeMask : 0;
            observedManifestOutcomes = true;
            sorting.Receive(cargo);
            // Joining players receive history without a banner. For live changes show the latest completed delivery.
            for (int delivery = 6; newOutcomes != 0 && delivery >= 0; delivery--)
            {
                int bit = 1 << delivery;
                if ((newOutcomes & bit) == 0) continue;
                ShowPaperManifestOutcome((cargo.ManifestPassMask & bit) != 0, (cargo.ManifestCreditedMask & bit) != 0);
                break;
            }
            // The hunt owns the carrier, lights and subsequent phases from Escape onward.
            if (next >= ConveyorPhase.Escape) return;
            if (next == ConveyorPhase.NightDelivery && (phase != next || !nightLighting)) EnterNightDelivery();
            else if (next < ConveyorPhase.NightDelivery && nightLighting) RestoreDaylight();
            phase = next;
        }

        internal void PlayShiftBell()
        {
            if (TryGetComponent<LowerConveyorAudio>(out var sound)) sound.PlayBell();
            else if (bell && audioSource) audioSource.PlayOneShot(bell, .55f);
        }

        private void ReadStationInput(ConveyorInteraction focus, Keyboard keyboard)
        {
            int side = (keyboard[Bindings.KeyFor(Bindings.Action.StationNext, Key.RightArrow)].wasPressedThisFrame ? 1 : 0) -
                (keyboard[Bindings.KeyFor(Bindings.Action.StationPrevious, Key.LeftArrow)].wasPressedThisFrame ? 1 : 0);
            if (TryLowerFieldKeys(focus.Action, keyboard, interactor)) return;
            if (focus.Action == FarmAction.Operator && side != 0) RequestStation(StationCommand.Dock, side, interactor);
            if (focus.Action != FarmAction.Clerk || HasPaperManifest) return;
            int species = (keyboard[Bindings.MenuPrevious].wasPressedThisFrame ? 1 : 0) - (keyboard[Bindings.MenuNext].wasPressedThisFrame ? 1 : 0);
            if (species != 0) RequestStation(StationCommand.Species, species, interactor);
            if (side != 0) RequestStation(StationCommand.Pen, side, interactor);
        }

        private const int PaperManifestReward = 10;
        private bool observedManifestOutcomes;

        private void OnPaperManifestReleased(int delivery, bool passed)
        {
            bool credited = false;
            if (passed && !LowerPreviewActive && NetworkManager.Singleton is { IsServer: true, IsListening: true } manager)
            {
                string key = $"franks-lower-manifest-{delivery}";
                foreach (var peer in manager.ConnectedClientsList)
                {
                    var member = peer.PlayerObject;
                    if (member && member.gameObject.scene == gameObject.scene && member.TryGetComponent<ConveyorPlayerInteraction>(out _))
                        credited |= CastleHooks.AwardCurrency(peer.ClientId, key, PaperManifestReward);
                }
                if (credited) sorting.MarkManifestCredited(delivery);
            }
            ShowPaperManifestOutcome(passed, credited);
        }

        private void ShowPaperManifestOutcome(bool passed, bool credited)
        {
            if (!passed)
            {
                Say(UiLanguage.Text("Накладная не сошлась. Наставление Некроманта +0.", "The manifest failed the check. Necromancer's Guidance +0."));
                return;
            }
            if (credited) Say(UiLanguage.Text("Накладная верна. Наставление Некроманта +10.", "The manifest is correct. Necromancer's Guidance +10."));
            else if (LowerPreviewActive) Say(UiLanguage.Text("Накладная верна. Результат проверки +10.", "The manifest is correct. Preview score +10."));
            else Say(UiLanguage.Text("Накладная верна.", "The manifest is correct."));
        }

        private int lastRejectionGeneration = -1;
        private float repeatRejectionAt;
        private StationCommand lastRejectedStation;
        private ManifestResult lastRejection;

        internal void StationFeedback(StationCommand cmd, ManifestResult result, int delta = 0)
        {
            int generation = CargoState.Generation;
            if (result != ManifestResult.Accepted && generation == lastRejectionGeneration && cmd == lastRejectedStation &&
                result == lastRejection && Time.unscaledTime < repeatRejectionAt) return;
            lastRejectionGeneration = result == ManifestResult.Accepted ? -1 : generation;
            lastRejectedStation = cmd;
            lastRejection = result;
            repeatRejectionAt = Time.unscaledTime + .75f;
            LocalStationResult?.Invoke(StationFor(cmd), delta, result);
            if (result != ManifestResult.Accepted)
            {
                if (cmd == StationCommand.Submit) sorting.ShowManifestRejection();
                UiAudio.Play(UiCue.Denied, .22f);
                Say(result switch
                {
                    ManifestResult.FieldsMissing => UiLanguage.Text("Заполните вид и номер загона перед печатью.", "Fill in the species and pen before stamping."),
                    ManifestResult.PaperOwned => UiLanguage.Text("Накладная у другого игрока. Передать её может он.", "Another player is holding the manifest and can hand it in."),
                    ManifestResult.PaperUnstamped => UiLanguage.Text("Возьмите проштампованную накладную со стола оформления.", "Bring a stamped manifest from the dispatch desk."),
                    ManifestResult.IntakeOnly => UiLanguage.Text("Из окна приёмки выпуск запрещён. Поставьте клетку к загону.", "The intake cannot unload. Move the cage to a pen dock."),
                    ManifestResult.DockLimit => UiLanguage.Text("Рычаг у крайнего упора.", "The lever is at its end stop."),
                    ManifestResult.WrongSpecies => UiLanguage.Text("Проверьте вид по каталогу.", "Check the species in the field guide."),
                    ManifestResult.WrongPen => UiLanguage.Text("Исправьте номер загона в накладной.", "Correct the pen number on the manifest."),
                    ManifestResult.WrongDock when cmd == StationCommand.Inspect => UiLanguage.Text("Для осмотра верните клетку к окну приёмки.", "Return the cage to the intake window for inspection."),
                    ManifestResult.WrongDock when cmd == StationCommand.Release => UiLanguage.Text("Для защёлки пристыкуйте клетку к окну приёмки.", "Dock the cage at intake to reach the service latch."),
                    ManifestResult.WrongDock => UiLanguage.Text("Переместите клетку к доку, указанному в накладной.", "Move the cage to the dock on the manifest."),
                    ManifestResult.Feeding => UiLanguage.Text("Идёт подача. Дождитесь клетки у окна приёмки.", "Wait for the cage at the intake window."),
                    ManifestResult.Moving => UiLanguage.Text("Дождитесь остановки клетки.", "Wait for the carriage to stop."),
                    ManifestResult.ServiceLatch => UiLanguage.Text("Груз требует осмотра. Проверьте сервисную защёлку у окна приёмки.", "This cargo needs inspection. Check the service latch at intake."),
                    ManifestResult.Departing => UiLanguage.Text("Пустая клетка уезжает в тоннель.", "The empty cage is leaving through the tunnel."),
                    ManifestResult.Busy => UiLanguage.Text("Створка открыта. Дождитесь окончания выгрузки.", "The gate is open. Wait until the pen is clear."),
                    ManifestResult.Stale => UiLanguage.Text("Состояние изменилось. Сверьте номер груза и накладную.", "The cargo changed. Check the delivery number and manifest."),
                    ManifestResult.OutOfReach => UiLanguage.Text("Подойдите ближе к рабочему месту.", "Move closer to the station."),
                    ManifestResult.CannotCarry => UiLanguage.Text("Для переноски нужны две целые руки. Положите двуручный предмет.", "You need both arms. Set down the two-handed item."),
                    _ when cmd == StationCommand.Bell => UiLanguage.Text("Колокол доступен после сдачи стада во дворе.", "Deliver the flock in the yard to unlock the bell."),
                    _ when cmd == StationCommand.Rest => UiLanguage.Text("Койка станет доступна после дневной смены.", "The bunks open when the day shift ends."),
                    _ => UiLanguage.Text("Сейчас это действие недоступно.", "This station is currently unavailable."),
                });
                return;
            }
            switch (cmd)
            {
                case StationCommand.Catalogue:
                case StationCommand.Signal: return;
                case StationCommand.Repeat:
                    if (ShiftEvents) ShiftEvents.Repeat();
                    return;
                case StationCommand.Inspect:
                    if (ShiftEvents && ShiftEvents.SuppressInspectionText) return;
                    ShowInspectionPrompt();
                    return;
                case StationCommand.Stamp:
                    Say(UiLanguage.Text("Печать поставлена. Отнесите накладную рабочему к окошку.", "Stamped. Bring the manifest to the worker's window."));
                    break;
                case StationCommand.Handoff:
                case StationCommand.Submit:
                    UiAudio.Play(UiCue.Result, .22f); Say(UiLanguage.Text("Накладная принята. Идёт выгрузка.", "Manifest accepted. Unloading.")); break;
                case StationCommand.Release:
                    Say(UiLanguage.Text("Овца у вас. Возвращайтесь к грузовому лифту.", "You have the sheep. Return to the freight lift."), 12); break;
                case StationCommand.Bell:
                    Say(UiLanguage.Text("Пять грузов. Осмотрите первый груз и сверьтесь с каталогом на настиле.", "Five deliveries. Inspect the first cargo and consult the field guide on the platform.")); break;
                case StationCommand.Rest:
                    Say(UiLanguage.Text("Ночная смена. Проверьте следующий груз.", "Night shift. Inspect the next delivery.")); break;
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
