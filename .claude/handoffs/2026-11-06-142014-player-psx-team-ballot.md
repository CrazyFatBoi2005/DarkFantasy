# Handoff: PSX playable-zombie team ballot
Created: 2026-11-06. Project: DarkFantasy. Existing checkout; no branch work or runtime changes.

## Handoff Chain
Continues from [the prior visual search](./2026-11-05-210543-player-research-50-concepts.md). Supersedes its recommendation to review Z01–Z50.

## Current State Summary
The user rejected the earlier studio zombie series as homogeneous and too far from the game. After examining the approved moodboards (inhabitants, architecture and outdoors) and the user's cursed-sheep example, two PSX co-op scene pilots established a better direction. The user requested fifty variants and one portable page for colleagues to evaluate together. The revised M-series uses actual playing-partner scenes and avoids putting the same wet eyes on every corpse.

## Important Context
Approval applies to the visual direction of the two pilots, not a winner, feature implementation or model. Retain medieval gothic atmosphere, PSX mesh and painted texture language, visibly undead bodies, readable social gestures and a toothless base. Eye designs vary between dark sockets, narrow lids, dull iris, bandage and cataract; a living gaze is exceptional. Maintain unrelated existing changes.

## Architecture Overview
The review is an offline HTML document with inline CSS, JavaScript, candidate names, scene captions and embedded WebP artwork. No server or shared online storage. Each reviewer keeps a ballot in local browser storage and exports JSON; organizer imports ballots, compares candidates and exports the summary as CSV. A participant's stable local key permits replacing their own earlier submission rather than counting it twice.

## Critical Files
- design/concepts/player-redesign/psx-vote/README.md — workflow and art direction.
- design/concepts/player-redesign/psx-vote/candidates.json — IDs and prompts.
- design/concepts/player-redesign/psx-vote/page.template — review UI.
- design/concepts/player-redesign/psx-vote/build-page.py — packs standalone page from original images.
- docs/game-design/player-model-redesign-plan.md — corrected project status.
- docs/game-design/visual-reference-review.md — approved moodboard index and interpretation.

## Decisions Made
1. Keep old Z-series as archive and start new M01–M50 numbering. No old votes transfer.
2. Use the two pilot images as direction; the 50 voting options are new images.
3. Vary eye treatments after explicit user correction. Communicate attitude via shape and action.
4. Use portable offline ballots; user said they would forward materials to colleagues. No messages sent on user's behalf.

## Immediate Next Steps
1. User forwards just the final HTML file. Colleagues download it, open it in a browser and return exported JSON ballots.
2. Organizer imports them, compares shortlisted concepts with vote counts and comments, then records the team's chosen ID and must-keep features.
3. Only after selection, prepare orthographic references and test grip, speech, teeth, locomotion, wardrobe and first-person camera.

## Assumptions Made
Participants use independent browser profiles/devices and one ballot per person. Opening a second copy may create a new ballot depending on browser storage. A rating of zero means unrated; unreviewed concepts do not lower the average.

## Potential Gotchas
Concept art in simulated game scenes does not prove topology, textures, cost or animation compatibility. Some action captions describe the intended situation, not necessarily an exact mechanical action confirmed by the image. Keep the existing runtime model until a finalist has been prototyped. The historical research link and approved screenshots are references, not new player-design decisions.

## Files Modified
- [Project design index](../../docs/game-design/README.md) and [redesign plan](../../docs/game-design/player-model-redesign-plan.md): mark Z-series archived and M-series current.
- [Portable page build](../../design/concepts/player-redesign/psx-vote/build-page.py), [review template](../../design/concepts/player-redesign/psx-vote/page.template) and [candidate records](../../design/concepts/player-redesign/psx-vote/candidates.json) accompany the fifty PNG originals and standalone deliverable.

## Validation
The final 3.6 MiB page was copied alone to an unrelated directory. Offline Chrome loaded all 50 images; two isolated reviewers rated, shortlisted, commented, reopened the file and exported ballots. A third profile merged both, checked the mean (3 and 5 → 4.00), imported one ballot again without counting it twice, compared two finalists and exported all 50 rows as CSV. Layout fitted a 390 px viewport. No votes are embedded in the delivered file.
