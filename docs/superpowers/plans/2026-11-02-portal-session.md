# Portal session implementation plan

Goal: connect into PortalFloor and launch Maze through a shared physical portal.
Architecture: LobbyState owns NGO scene transition lifecycle; HubPortal owns server presence and replicated visual feedback; PortalGathering is pure countdown logic.
Tech stack: Unity 6, NGO 2.13, existing Canvas menu.

- [x] Add PortalGathering.cs and tests for empty/missing players, countdown cancellation/restart, membership changes and exact volume boundaries.
- [x] Add HubPortal.cs: server validates every connected client's spawned player; safe per-owner initial placements; replicated counts/progress; four small world markers and glow; call guarded LobbyState.StartGame after hold.
- [x] Update LobbyState: host automatically loads PortalFloor once after connection, wait for scene event completion, launch Maze round after load, clean up on stop and return to Lobby. Ignore legacy Ready in hub.
- [x] Update AdaptiveMainMenu: Escape session page in hub, resume/settings/copy/leave, remove ready/start/destination. Restore cursor and input on close. Preserve preview capture and privacy.
- [x] Add PortalSessionSetup editor installer: open existing PortalFloor, attach scene NetworkObject + HubPortal with serialized references, disable overview camera, remove collider from glow, add build entry. Hook build settings generator. Preserve existing geometry and prefab.
- [x] Adapt runtime smoke to automatic hub flow, cancel/restart gathering and return to Lobby. Capture real hub and portal PNG. Run full EditMode baseline and integration.
- [x] Review console, restore incidental version/package files, document checks and limits, commit and push branch.
