# Network equipment implementation plan

Goal: gameplay-owned cached equipment with server-authoritative replication and actual player integration.
Architecture: definitions -> fixed-array state -> PlayerEquipment -> NetworkEquipment; visuals subscribe separately. No rendering dependencies in gameplay definitions/state.

- [x] Add definitions/catalog, fixed state, snapshot/validation and no-allocation tests.
- [x] Move PlayerCharacteristics to state; add EquipmentVisuals adapter; migrate lab data and controls.
- [x] Add NGO authoritative snapshot, owner requests, ownership grants, session store, check/pickup targets.
- [x] Add player panel, strength adapter, class departure gate and prefab/catalog migration tool.
- [x] Compile, run core/regression tests, real host/client integration and allocation measurement.
- [x] Inspect live models, document evidence/limits and update validated handoff.
