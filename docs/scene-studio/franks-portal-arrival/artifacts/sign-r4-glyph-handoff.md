# Actual volumetric glyphs r4

Owner: art_audit. Offline Blender5.2.3 background, no live Unity/Blender or paid service. Source font Assets/Game/Art/Wayfinding/FarmInscription-Regular.ttf (local renamed OFL derivative; custom sickleF and angular inscription glyphs from output/magical-sign-v2/font-source.py). Generator export_glyphs.py and source.blend preserve production inputs. Existing font/source were not modified.

Export Assets/Game/Art/WayfindingGlyphsR4/FrankInscriptionMeshes.json contains94 printableASCII glyphs. Spaces are layout, curly apostrophes normalized; unsupported characters render actual question-mark glyph and are reported through UnsupportedCharacters. No Cyrillic claim.

Editor entry DarkFantasy.EditorTools.MagicalGlyphMeshBuilder.Build(parent,face,sides,width=3.25f,text="Frank's Farm") imports Mesh assets through AssetDatabase and returns container with MagicalGlyphLabel. Existing imported Mesh assets updated in place on Build (Clear+attributes+submeshes+bounds+SetDirty), preserving GUID and synchronizing geometry with new layout metrics. A rebuild intentionally updates prefabs referencing those owned meshes.

Runtime MagicalGlyphLabel.SetText(string); Configure resets geometry for changed library/materials. Same text is a no-op. Bounds fit width and serializedheightLimit.82m;short labels capped and centered. Actual extrusion remains.10m regardless of XYlayout. Label owns generated children only; place it wholly under directionalheading, no camera-facing carrier.

Phrase11glyphs4856triangles; approximately3.25×.64×.10m. All shapes have actual front/backplane, bevelededge andsidewall. Face/back materialslot0, bevel/side slot1. BevelXYabout.0107m for phrase. No flat TMPduplicate. Front/backplane normals along±Z; glyph baseline+Y, inscription+X. UVs faceplanar. Integrator owns opaque depth-writing face/side shaders and front/backcontainerposes inside volume.

MagicalGlyphMotion.ApplyAtTime(float) supports deterministic recording; Update uses Time.time. Maxdisplacement.006m, rotation.65degrees, independent phases; no livevisualacceptance yet.

Offline checks after export: F,a,R,? positionaledge adjacency each0boundary/0nonmanifold edges. This supports closed extrusions, not visualacceptance. All94glyphs generated;102788triangles in full reusablelibrary, not simultaneously rendered. JSON welded matching vertex/normal/UV tuples and rounded6decimals (~26MB). Runtime geometry only requestedcharacters.

MagicalGlyphLabelTests prepared for dynamicreplacement, unknownfallback/reporting, apostrophenormalization, clear, shortlabelheight/centering andsamevalueno-op. Notrun here. Integrator responsiblefor compile,tests,native224p front/oblique and actualmovement recording. In particular confirm darkbevelreads outline andholesremainopen with finalopaque shader.

## Fidelity correction after first Unity capture
Root authorized broad blackletter lowercase and heavier sickleF because the original small-cap derivative was visibly too thin/Roman. Exporter now overrides F,a,r,n,k,s,m with custom closed polygon contours, actual enclosed counter in a, keeping other printableASCII from the existingfont. Fontfile unchanged. Face width increased by contourdesign; bevel reduced to.010raw, tall proportions normalized1.25Y. Finalphrase3.25×.723×.10m,2712triangles. Positionaledgechecks all7customglyphs:0boundary/0nonmanifold. Blenderpreview heavy-gothic-preview.png precedes final1.25Ynormalization and is offline geometryevidence, not Unityapproval.

Shader MagicGlyphR4.shader added with integrator approval, later gained fronthemisphereclip in bothForward/DepthOnly to hide mirrored rearinscription withoutbillboarding. Faceambientraised locally; side materialvalues unchanged. Runtimecapture and artisticacceptance still integrator/root.
