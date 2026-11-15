# Player Map Implementation Plan

Goal: standalone functional map, shared exploration, floors, persistence and group pings; separate designer brief.
Architecture: authored ScriptableObject floor plans, compact exploration mask, server-owned NGO state and an owner-only temporary UI. No final art is baked into mechanics.
Tech: Unity 6000.5, Input System, NGO, NUnit.

- [x] Create MapDefinition: world bounds, stable floor IDs, height bands, texture and discovered landmarks.
- [x] Create MapExploration: circular cell reveal and versioned persistence, isolated per campaign/location/layout. Test union, floor isolation, round trip and incompatible saves.
- [x] Create MapSession: offline authority or network server; NetworkList words for late-join snapshots, validated ping RPCs with independent expiry and rate limiting.
- [x] Create PlayerMapView: M/Escape, floor buttons, drag/zoom, fog overlay and world markers; independent movement block, held-renderer suppression and damage close.
- [x] Create a separate two-floor MapLab with procedural temporary plans, offline and host/client controls. Never replace production scenes.
- [x] Patch movement and confirmed hit entry points only; do not enable disabled components when closing map.
- [x] Run isolated Unity compile and EditMode tests, build lab and verify a multiplayer smoke test when supported.
- [x] Record actual verification and designer requirements in separate documents; no commit or merge without request.

Provisional choices: M opens, Escape closes, left click pings, right drag pans, wheel zooms, floor buttons switch. Radius 4 m, cell size 1 m, ping life 4 s. Active controlled camera supplies offline position; network body position supplies authority until skeleton-specific integration. Floor height is authored, not inferred from hidden geometry. Other save groups never merge automatically.
