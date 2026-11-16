# Skull thread feedback — farm camera capture

Unity 6000.5.10f1, FranksConveyor, real solo lobby. The camera was held beside the start portal to expose the thread shape. The clips show the current runtime responding to pull and jump commands; movement and jump timing were not changed. The short loop is cropped around the effect for readability.

![Ground pull left, smooth turn to the right, windup, and release](turn-and-jump.gif)

Left: pale pull in the previous implementation. Right: player hue and independent moving strands. Both use the farm gameplay camera near the same portal.

![Before and after: pale strands versus the player's hue](pull-before-after.jpg)

Left to right: the new windup opens, rapidly gathers into a compact knot, and releases. These three frames stage the phase ages for a side-by-side comparison; the loop above uses the running controller.

![Open, compressed and released thread bundle](jump-phases.jpg)
