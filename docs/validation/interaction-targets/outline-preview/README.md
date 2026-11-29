# Interaction highlight shortlist in FranksConveyor

Three options remain in the comparison. Each row uses the same subject, pose and camera across all three screenshots. The lantern is the ring lantern given to the solo host. The post is a registered sheep tie post in the farm scene.

| Subject | 01 Outer contour | 02 Inner rim | 04 Double contour |
| --- | --- | --- | --- |
| Ring lantern | ![Outer contour on the ring lantern](lantern-01-outer.png) | ![Inner rim on the ring lantern](lantern-02-inner.png) | ![Double contour on the ring lantern](lantern-04-double.png) |
| Tie post | ![Outer contour on the tie post](post-01-outer.png) | ![Inner rim on the tie post](post-02-inner.png) | ![Double contour on the tie post](post-04-double.png) |
| Sheep | ![Outer contour on the sheep](sheep-01-outer.png) | ![Inner rim on the sheep](sheep-02-inner.png) | ![Double contour on the sheep](sheep-04-double.png) |

The visible model parts form a shared silhouette mask. The flame billboard stays visible in the scene and is excluded from the lantern's outline mask. This prevents its transparent quad from drawing a rectangle around the model.

Run `CompareInteractionHighlightsInFarmGameView` from Unity's graphical Edit Mode test runner. Set `DF_OUTLINE_PREVIEW` to an absolute output directory before launching Unity to save the nine PNGs. These are Editor comparison modes, and the ordinary gameplay highlight keeps its existing default.

The final graphical run passed the comparison and the farm interaction-volume check (2/2) on Unity 6000.5.10f1.
