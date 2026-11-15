# Ashen equipment UI art

`Resources/UI/AshenEquipmentAtlas.png` is an original transparent sprite atlas generated with the built-in image_gen tool on 2026-11-10. Style reference: approved `output/ui-windows/icon-study/equipment-slots-v2.png`. The full production prompt is saved in `output/ui-windows/ashen-refinement/atlas-prompt.txt`. This is an illustrated UI asset, not a render of an owned or equipped game item.

Grid: 4 columns × 2 rows. Top: Hood, Coat, Bracers, Trousers. Bottom: Amulet, Hand, Torch, unused transparent cell. Source1774×887, genuine alpha; sprite importer rounds grid boundaries to whole pixels. Editor menu `Dark Fantasy/UI/Import Ashen Equipment Art` slices seven stable named Sprite subassets through Unity's Sprite Editor Data Provider API. It preserves existing sprite IDs when repeated.

EquipmentHudArt maps empty slot categories to sprites. Empty slots use translucent watermarks and retain authoritative empty state; a missing icon for an occupied unknown item still uses its actual name. Authored item art overrides empty-category art. Existing torch instances in Item_Torch and NetPlayer prefabs have ItemInventoryPresentation.InventoryIcon assigned by the editor tool, matching the existing Torch ItemDefinition reference, not a guessed display name/category.

Sprites render in the native uGUI overlay like the equipment labels; they do not pass through the world ASCII effect. EquipmentFrameGraphic draws thin paired rules and corner filigree as native UI geometry. Background/camera/player are rendered by the existing EquipmentWorldView.