# Gloom Sprout integration evidence

`audit.json`: offline Blender inspection of all 15 supplied FBXs. Every mesh has1544 triangles; skin is weighted and native finger bones are retained.

`front.png` / `three-quarter.png`: isolated source mesh renders for appearance inspection. These are not runtime screenshots.

`test-results.xml`: isolated Unity EditMode results for base migration, clip skin deformation, tooth mechanics/input targeting, and wardrobe integration regressions. No manual gameplay or two-client claim.

`audit_source.py` / `render_source.py`: reproducible offline audit/render helpers; source folder remains in Downloads and is not required to run imported game assets.

An initial broad filter also selected the pre-existing physical shirt/RenderTexture test. It failed under -nographics with RenderTexture.Create failed (headless-render-limitation.xml); that rendering/gameplay test is outside these editor-only checks. The focused run lists the four pure wardrobe binding tests explicitly.
