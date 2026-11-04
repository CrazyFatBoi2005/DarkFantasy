# Fixed equipment and character mechanics lab

User approved six direct modifiers, no stat progression, provisional class values and fixed item slots/types. Free placement and stitching are deferred. This specification makes the approved first prototype concrete.

## Scope
Reuse CharacterWardrobe as sole authority for equipped items. Add fixed slot/type validation before visual mutation. Slots: head/headwear, torso/garment, left-hand and right-hand/gloves, left-foot and right-foot/footwear, waist/belt. Existing unspecified wardrobe definitions infer their type from a recognized slot; unknown slots fail. Existing torso aliases body/chest resolve to torso for occupancy and socket lookup remains authored by SlotId. One item per canonical slot; replacement is transactional. Gloves/boots are individual sided pieces for compatibility with existing assets, not two slots occupied by a pair.

ClassDefinition assets contain six integer modifiers. PlayerCharacteristics owns a class reference and reads active equipment from its CharacterWardrobe; no shared mutable definition state. Base temporary profiles: Strongman 3/1/2/0/0/0, Mage 0/0/1/3/1/1, Rogue 0/3/0/1/0/2, Kostoprav 1/0/3/0/2/0 (STR DEX CON INT WIS CHA). No default production profile or automatic lobby assignment.

Extend WardrobeItem with stat modifiers and reusable ScriptableObject effects. Effects first support additive context-specific check bonuses and advantage/disadvantage. Repeated advantage is boolean; advantage and disadvantage cancel. Reading/identification/observation/social contexts are explicit. Natural die and total stay separate; this lab reports arithmetic success only and does not implement narrative truth, knowledge persistence or special natural 1/20 outcomes. Invalid die inputs fail. No rerolls, charges, crafting, inventory, network authority or persistence in this slice.

Expose each source in calculation breakdown; recompute from source data, never incrementally mutate stats. Equipment snapshots are read-only copies, avoiding accidental external mutation. Shared asset effects are stateless. PlayerCharacteristics only sees wardrobe effects while the wardrobe is enabled. Disabling/re-enabling must not accumulate anything.

## Scene and verification
New ItemMechanicsLab scene with camera, light, two independent mannequins, class/item assets and runtime controls for player, class, equip/replace/remove, six totals and seeded/manual d20 checks. Each mannequin has authored fixed sockets. Basic visible geometry is sufficient; no production character or scene mutation. Editor builder creates missing assets and scene using Unity APIs, refuses overwriting existing scene, preserves authored existing asset data on rerun. It restores the previous editor scene setup after creating the lab.

Verify type mismatch leaves existing equipment intact; replacement and removal remove all old contributions; class changes do not compound; two players sharing definitions remain independent; conditional effects and advantage cancellation; totals versus natural die; legacy wardrobe tests. Compile via live editor. Run focused EditMode tests and manually exercise lab controls via editor code/PlayMode; report actual evidence and limitations.
