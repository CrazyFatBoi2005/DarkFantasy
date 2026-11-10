# Ground road r1 — source handoff, correction1

Scope: portal landing → forest road/shortcut, ending atz=-34. Approved concept main/design/concepts/ground-road-r1/proposal.png. No changes to accepted sign, house, global paletteC, exposure or fog.

Entry: DarkFantasy.EditorTools.GroundRoadR1.Apply(), saved idle FranksConveyor. Preflight arrival+landscape before mutations. Generates scene backup, invokes scoped ForestApproachPass2.0, saves, replaces only portal ground child. Existing obsolete portal surface renderer skins disabled; their physics retained. Forest walking collider cloned from unsculpted originalHeight geometry; new visualskin uses ruts max-.025m and drybanks up to+.02m. Existing routecentres,widths,fork,cliffcoastline unchanged.

Files: GroundRoadR1.cs(new helper), GroundRoadR1.shader(new shader), ForestApproachPass.cs(ground/UV/material changes), PortalArrivalPass.cs(only futureBuildRoad hook and removal of obsolete landing/stamps). Current integration must use GroundRoadR1.Apply, NOT fullPortalArrivalPass.Apply.

Textures supplied byroot: Assets/Game/Art/GroundRoadR1/CompactedSoil.png andForestLitter.png; importRepeat,mips,aniso8,Trilinear,max1024. Soilworldscale3.2m; litter2m; rotatedsample blend suppresses repetition. Noise onlymodulates masks, does not replace authoredtextures. UV0=(mainroad lateral,z),UV1=(footpath lateral,mainhalfwidth). Materialblends continuous across triangles. Portalhalfwidth reachesforest2.8 atsamez=-89.36; rendered shoulder heights reconciled there. Portal landing uses irregularbeveled fragments,worldtexturemineralmode,no repeatedbricktexture.

Lighting: actualSH +mainshadows +additionalwarm lights; currentURP clusteredlight loop supported. No ambientfloor/emission. Scene'sexisting fullscreenfog preserved; no duplicate fog pass.

Correction1 afternative review: added continuouscompressedrutbase(.58albedo multiplier) separatebrokenwetpockets; narrowraisedbanks; visiblemediumsoilcontrast; modestwetglint andreflectedSH. Endstripz[-41,-34] crossfades irregularly intoactualoldSoilVariation+existingpath/soilcolors, sohousearea neednot change. No deeper physicalruts.

Nativefirstpass integrator: no shadererrors,1356routeprobes0issues. It revealed weakruts and abruptendseam; these motivatedcorrection1. Newmatchingnativeviews andruntime traversal still required; thissourcehandoff isNOT artisticPASS.

## Final correction2 — authorized adjacent ground continuity
After native correction1 review, root authorized adjacent forecourtGROUND-only harmonization to remove the remaining material/lighting seam. HarmonizeForecourt clones renderer meshes from their unchanged original collider meshes for exactly `14 | Worn earth vegetation and wind/Undulating forecourt margins` (sourceboundsz[-34,-3]) and `Forest cliff | scoped coastline/Retained plateau floor` (sourceboundsz[-110,0]). Preflight rejects either renderer ifworldbounds.max.z>.05. Housegeometry/props/paths/colliders andbackyardremainuntouched. Old Windingtrail renderer skins only withinz[-34,0) are hidden; route mask interpolates their actualcentres. Allphysicalcolliders retained.

Legacyflatcolorendfade removed; the joinedarea now shares actual authoredtextures,worldscale,curveUV andlighting. Forest/forecourtseam sculptminimum.008m matches. Tracks gain smallcentrevariation±.085m,localwidthvariation,irregularedges,clods in compressedbed anddistinctbrokenwetpockets. No furtheraestheticloop planned after nativefinalreview; integrator owns finalcaptures androutevideo.
