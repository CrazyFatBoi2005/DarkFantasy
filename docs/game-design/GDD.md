# DarkFantasy - verified design notes

This is a continuity note based on verified implementation and current user decisions. It is not a replacement for the missing original GDD or the final course-submission PDF.

## Accepted platform and interface requirements
On 2026-11-01 the user confirmed with the teacher that a PC game does not require mobile controls. The user requested generated menu artwork and implementation of menus that preserve their composition across resolutions and aspect ratios. The original UI design requirements still need to be recovered from the external GD archive.

## Verified prototype state
Unity PC first-person zombie prototype. Existing systems include procedural locomotion, held items, ragdoll death/recovery, ASCII rendering, voice integration, and network lobby/playtest scenes. Maze is explicitly described in its source as a small monster-versus-survivors test environment, not the full intended game. Do not describe it as the final game genre or core loop without the original GDD.

## Menu implementation
A native uGUI main menu is bootstrapped in Lobby. Pages: main, connection, party room, settings, controls, quit confirmation. Connection actions use the existing Direct IP / Relay services. Main-menu art is a provisional generated view of the necromancer's room. Text and controls are native Unity elements; the art does not contain baked-in buttons. See the implementation document for validation and limitations.

## Open information needed for course deliverables
- Original game's genre, core loop, levels and intended UI specification.
- Team members and assigned roles.
- The user's English voice recording for the required 2-3 minute MP4.
