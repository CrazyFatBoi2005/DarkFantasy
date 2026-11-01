# Adaptive PC menu

User authorized implementation on 2026-11-01. The teacher confirmed mobile controls are not required for this PC game. Preserve the existing network playtest; provide a main menu, connection/room page, settings and controls. Use a generated necromancer-room background as a provisional art direction, not as an assertion about the missing original GD. Keep all labels and interactive controls native Unity uGUI, independent of artwork.

CanvasScaler uses a 1600x900 reference and Expand scaling. A centered 1460x820 composition sits inside the safe area and scales uniformly when the safe area is smaller. Background covers the whole viewport without stretching. Support keyboard navigation, pointer input, resize, ultrawide, 4:3, 16:10 and high DPI. Session state remains owned by LobbyState/RelayLauncher; menu does not implement a second networking layer. Do not pause the network simulation. The existing in-round HUD remains until GD requirements are located.

Validation: Unity compilation, real rendered menu captures at 1280x720, 1920x1080, 1280x1024, 2560x1080 and portrait stress case; layout bounds checks; connection/ready/start/disconnect and settings checks when editor is available. Do not claim external Relay multiplayer has been verified without peers and service configuration.
