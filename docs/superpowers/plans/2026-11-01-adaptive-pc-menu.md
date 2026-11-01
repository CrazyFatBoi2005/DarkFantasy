# Adaptive PC Menu Implementation Plan

**Goal:** Begin a working PC menu with generated art and uniform adaptive layout.
**Architecture:** Native uGUI built by AdaptiveMainMenu, bootstrapped beside LobbyState. ResponsiveMenuLayout fits the design frame to the current safe area. MenuUi owns small reusable UI construction helpers.
**Tech Stack:** Unity 6, uGUI, Input System, existing NGO lobby.

- [x] Add reusable canvas, text, button and input construction in Assets/Game/Scripts/UI/MenuUi.cs.
- [x] Add safe-area and fit calculation in Assets/Game/Scripts/UI/ResponsiveMenuLayout.cs, including resize updates.
- [x] Add main, play, room, settings and controls pages in Assets/Game/Scripts/UI/AdaptiveMainMenu.cs. Route existing Relay and Direct methods, ready/start/disconnect. Keep player fields stable across refreshes and avoid rebuilding text inputs every frame.
- [x] Replace LobbyHud bootstrap with AdaptiveMainMenu in Assets/Game/Scripts/Net/LobbyState.cs. Keep old HUD source for compatibility and reference.
- [x] Add editor capture/layout validation in Assets/Game/Editor/AdaptiveMenuReview.cs and focused geometry tests in Assets/Game/Editor/Tests/ResponsiveMenuTests.cs.
- [x] Compile in isolated Unity worktree, capture real uGUI at multiple aspect ratios, inspect images, fix issues, document exact checks and unverified paths.
