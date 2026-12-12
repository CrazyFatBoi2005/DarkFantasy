# Cloth equipment backing

## Worn canvas equipment overview

The selected B design uses three decorative variants of `EquipmentCloth`. `EquipmentColumnB` is a vertically sliced backing for both slot columns, `EquipmentPocketB` is a simple image inside each slot button, and `EquipmentTitleB` is a horizontally sliced title tab. The item chooser still uses the original cloth backing. The pockets are render-only and reuse the existing button, focus outline, equipment font and model icons.

Each PNG keeps the source alpha. The Unity importer stores a sprite rectangle around its artwork, uses Point filtering, and leaves mipmaps disabled. Padding, labels and the focus outline belong to the Unity layout.

An empty slot shows its name and status. The hand overview uses the model thumbnail in the slot and the item name and status on the right. The item chooser retains its detailed preview and equipped clothing retains its bonus rows.

Backing.png is decorative UI art generated with the built-in image_gen tool on2026-11-16 for the user's approved cloth/open-description layout. It contains no text, character or equipment. All game portraits/icons still come from actual meshes/materials. Native EquipmentClothArt configures point filtering,512 max size, transparency and slice borders.

Prompt: one reusable9-slice near-black charcoal rough cloth patch on genuinely transparent background; sparse large dark-brown-gray side stitches, narrow ragged edge and worn hems, broad angular PSX folds at corners, flat stretch-friendly center. No perspective, stone, metal, text, items, symbols, character or glowing borders. Original generated output: exec-e689d0c6-2eb7-40aa-a568-777f7fbfdb6b.png. Copied into this project's Resources/UI/Cloth/Backing.png; original retained.
