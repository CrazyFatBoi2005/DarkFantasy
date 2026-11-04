# Compact PSX zombie — current reference set

2026-11-02. Latest user direction supersedes previous tall, detailed studio renders.

One small low-stature zombie, large intact bald head, thin compact frame, coarse PSX polygons and pixel-painted diffuse texture. Preserve original unequal eyes. Toothless simple dark mouth; no visible dental sockets, no detailed gums. Nose is a small soft centered mark.

## Files

front.png, left.png, right.png, back.png are four intended views of ONE shared base. Left/right are anatomical: left profile faces image-left and shows the small eye; right profile faces image-right and shows the large eye. Plain brown ragged tunic, no belt, no shoes or class accessories. base-zombie-psx-four-views.zip packages only these four views.

prompts.json contains exact built-in image_gen prompts. references/ preserves the user-supplied compact skeleton and PSX fidelity examples. These inputs guide stature/fidelity; they do not turn the zombie into an exposed skeleton or add armor.

## Mesh generation preferences

Generate only on user's command. User requests cheapest suitable Meshy model and 3000 polygon target for base models. Verify currently available model/cost before selection, not by assuming the newest model is cheapest. Do not silently lower target. Exported triangle count must be measured; a 1500–2500 final triangle mesh is only a proposed optimization trial, not an instruction overriding the 3000 request. Image art does not validate a triangle count.

## Teeth

Invisible attachment points authored on actual head/mouth geometry; no holes illustrated in base art. One shared ordinary tooth mesh, random free slot when granted; occupied slots stay fixed. Number of slots remains unapproved. No default teeth baked into texture or mesh.

## Status

Built-in image_gen references, not a new 3D model. No Meshy generation or runtime changes in this task. Generated views can have minor consistency differences; final shared mesh resolves geometry and attachment placement. Previous master-v1 and detailed-mouth master-v2 pass are historical/discarded, not current visual authority.

2026-11-03 right-profile correction: right.png now shows a true silhouette notch between upper lip and chin with a recessed dark mouth, instead of the sealed-looking dark face patch. No teeth or visible sockets added. Previous right is retained as right-before-mouth-fix.png; the four-view zip has been rebuilt with the corrected right profile. Exact edit prompt is in right-mouth-fix-prompt.json.
