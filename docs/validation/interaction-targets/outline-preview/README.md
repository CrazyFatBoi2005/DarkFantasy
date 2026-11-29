# Interaction highlight options in FranksConveyor

The six Game View screenshots show the same sheep, camera and lighting from a solo host in the game scene. The Editor comparison holds the sheep pose and selects it for the stock outline, then switches the rendering pass between captures. Nearby flock members were positioned out of the foreground for the matched silhouette views.

| 00 Current | 01 Outer | 02 Inner |
| --- | --- | --- |
| ![Current highlight draws between mesh parts](00-current.png) | ![Single contour outside the visible silhouette](01-outer.png) | ![Soft highlight just inside the visible silhouette](02-inner.png) |

| 03 Fill | 04 Double | 05 Simplified |
| --- | --- | --- |
| ![Brighter visible surface with texture intact](03-fill.png) | ![Pale line and dark outer edge](04-double.png) | ![Contour with small silhouette details removed](05-simplified.png) |

The five candidates use the visible sheep renderers as a shared mask. The compositing pass compares depth where a line extends beyond the mask. The fill modulates the existing surface colour, and the simplified variant filters the screen mask. The prototypes run through the Editor comparison test. Ordinary gameplay continues to use the current material while the choice is open.

Run `CompareInteractionHighlightsInFarmGameView` from Unity's graphical Edit Mode test runner. Set `DF_OUTLINE_PREVIEW` to an absolute output directory before launching Unity to also save the six PNGs.

The final graphical run passed the comparison and the existing farm interaction-volume check (2/2) on Unity 6000.5.10f1.
