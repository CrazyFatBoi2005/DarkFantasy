# Interactive Well

In Unity, open **Dark Fantasy → Review → Open Interactive Well** and press **Play**. Use WASD and the mouse. Aim at the crank hub and hold **E** to turn it. Release the key or look away to stop; holding E over the hub again resumes from the current angle.

The test scene contains the reusable [InteractiveWell prefab](../../../Assets/Game/Art/InteractiveWell/InteractiveWell.prefab). The shot displays the open shaft and the rotating 64×64 crank; the shaft liner remains in place. The hub stays still so the aim target does not orbit with the grip.

The turn rate is an inspector value for the prototype. The motion is local; there is no coupled drum, rope, sound, reward, quest state, or multiplayer synchronization. Decide the consequence of turning in a later design pass.

[Play Mode video](demo.mp4) · [Animated preview](demo.gif)

Verified through Unity Input System: hold E, release, hold again, then aim away while E remains held. The angle stays fixed on release and when aim leaves the hub. 14 targeted EditMode tests passed.
