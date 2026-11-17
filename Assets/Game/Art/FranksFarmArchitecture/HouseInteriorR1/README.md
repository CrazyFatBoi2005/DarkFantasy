# Frank house interior R1

Versioned study of the approved room plans. Native 64×64 diffuse tiles, Point filtering, no metallic/plastic highlights. Architecture, gameplay, windows, roof and installed lighting retain their existing sources. Tables, beds, storage and seats are shared reusable prefabs, not scene mesh copies.

| Content | Original pack | Terms |
|---|---|---|
| Tables, beds, trunk, crate, shelves, cookware, books, logs | [Chilly Durango — Medieval Building Parts](https://chilly-durango.itch.io/medieval-building-parts) | CC0, commercial/noncommercial allowed |
| Chair, bench, workbench | [Avramania — Interiors Furniture free set](https://avramania.itch.io/interiors-furniture) | CC0, commercial/noncommercial allowed |
| Upholstered armchair mesh | [heyheythere — PSX Furniture Free](https://heyheythere.itch.io/psx-furniture-free) | CC BY 4.0. Credit: heyheythere. Modified material, UVs and dimensions. [License](https://creativecommons.org/licenses/by/4.0/) |
| Selected wood, plaster, masonry swatches | [Screaming Brain Studios — Tiny Texture Pack 2](https://screamingbrainstudios.itch.io/tiny-texture-pack-2) | CC0. Recolored and reduced to 64px |
| Floor boards, iron | Existing approved house textures | Project source retained; recolored floor variants keep the same board joints |
| Rugs, cloth weave, simple small props | Local authoring | Project-authored |

`texture-sources.json` records individual source images; `models.json` records exported material slots, dimensions and triangles. Rebuild mesh exports with Blender running `tools/Art/export_frank_house_library.py -- --library <library-root>`; run `tools/Art/frank_house_textures.py --library <library-root>` with Python and Pillow for the texture study. Run from the checkout root. Source archives remain in the shared local library, outside Git.

Apply with **Dark Fantasy → House → Apply furnished interior R1** in the saved house scene. The command replaces only its named generated furnishing group. **Validate furnished interior R1** checks native texture resolution, agreed counts and reserved routes. Room placements are maintained in the existing house builder partials. Gameplay objects G01–G05, the final wife mesh, sheep carcass/head and crusher/anti-skeleton artifact are a separate production queue; the existing concealed discovery marker is retained.
