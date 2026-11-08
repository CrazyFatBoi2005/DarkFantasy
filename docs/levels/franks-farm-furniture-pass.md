# FranksFarm — furniture detail pass 01

Status: first detail pass applied and saved. Three tables, one toy chest, cabinet fittings and three dolls; 80 decorative meshes. Native route validation passed.

## Sample card

Existing AssetReview furniture in FranksFarm remains the shape/material reference. Review camera/light reference: `output/franks-farm-moonlight/play-kitchen.png` and `play-nursery.png`, 224-line Ashen Night render. Recognition distance: 1–4 metres. Preserve current table/chest/cabinet dimensions and placement; derive fittings from actual native renderer bounds. Adjacent player/table/chair provide scale.

Kitchen/workshop/dining tables: broad plank joints, forged end straps, square fastenings, apron repair and sparse edge wear. Nursery toy chest: iron lid bands and latch. Cabinet: handles and strap hinges. Existing dolls: cloth arms, feet and collars. Tilted story table/letter preserved for a separate narrative-prop pass. No new lore, lighting changes or interactions.

## Implementation

`Assets/Game/Editor/FranksFarm/FranksFarmFurniture.cs`, native `DetailFurniture()`; request `output/franks-farm-furniture/apply.request`. Dedicated replaceable scene root; saves a uniquely named native backup before changes. Existing imported models/materials/colliders stay untouched. Decorative ProBuilder geometry uses current oak/iron/linen family and persists as mesh assets. Verify silhouettes/placement in the actual game view, not just mesh count. Small joinery remains secondary to silhouette and broad tonal patches.

## Verification

Native route validation passed; farm integration tests 3/3 passed. Play Mode capture from identical kitchen/nursery viewpoints visually checked, zero runtime errors, 30/30 sheep moved. PlayReview output/request directory changed to `output/franks-farm-furniture`. No claim of final furniture art quality or performance budget until checked.
