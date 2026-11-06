# Handoff: One playable base body, live team vote
Date: 2026-11-06. Continues [previous NPC scene search](2026-11-06-142014-player-psx-team-ballot.md). Main project checkout contains unrelated changes.

## Current State Summary
The user clarified that M01–M50 were NPC illustrations and asked for fifty monster bodies to choose the common playable avatar. The P01–P50 collection was independently generated for this purpose. Teammates submit ballots to one hosted database and the organizer reads results without collecting files. No final body has been selected and no playtest, rigging or model replacement has occurred.

## Important Context
P means a possible body for ALL player classes, not a profession, class or new ability. Toothless mouth, articulated hands, modular clothing clearance and controlled movement are design constraints. Eye treatment varies. Artwork is a hypothesis for modeling and not evidence that a humanoid rig or animation works.

## Architecture Overview
Site uses a Worker, protected voting and results links, and D1 ballots keyed by a hash of a random browser-local voter secret. One browser can update its prior vote. Fresh browsers can submit independent ballots; this is team curation, not impersonation-resistant authentication. Organizer capability must not be shared with voters. Access links were given in chat, not in project documentation.

## Critical Files
- design/concepts/player-redesign/player-base-selection/candidates.json: fifty IDs and prompts.
- design/concepts/player-redesign/player-base-selection/50 тел игрока.html: standalone offline visual catalog.
- design/concepts/player-redesign/player-base-selection/overview.jpg: contact sheet.
- design/concepts/player-redesign/player-base-selection/site/.openai/hosting.json: existing site project ID; reuse it.
- design/concepts/player-redesign/player-base-selection/build.py: build gallery and Worker bundle.
- design/concepts/player-redesign/player-base-selection/site/scripts/test-ballots.mjs: isolated SQLite integration checks.

## Files Modified
New P-series output, gallery and hosted site; updated the design index and redesign plan to supersede M. No Unity changes. Hosted source resides in its own Sites-provisioned source repository.

## Decisions Made
Use neutral full-body selection images rather than job-specific NPC illustrations. Aggregate server-side, separate organizer access, avoid invented votes. Existing M and Z remain historical assets.

## Immediate Next Steps
1. User distributes only the voting link to colleagues and retains the organizer link.
2. Review number of ratings, favorites, mean score and comments; select one ID together.
3. Only then develop consistent front/side/back views, detachable head detail, jaw motion, teeth and rig trials in current actions.

## Assumptions Made
Same-browser identity is sufficient for a small trusted team. Unrated images are not zeros. Finalists marked by star are separate from ordinary 1–5 scores.

## Potential Gotchas
Cookie required after entering full link. Reopening bare origin on a new device intentionally denies access. Offline HTML is browsing only. Preserve the existing Site and DB on updates; never transfer previous M votes.

## Validation
50 unique PNGs and 50 offline gallery cards. Live voting page and P50 image returned 200, organizer API returned empty ballots at handoff, voter API access to totals returned 403. Isolated Worker/SQLite integration verified two ballots, updating one without duplication, and rejection of old-series IDs. Hosted deployment succeeded.
