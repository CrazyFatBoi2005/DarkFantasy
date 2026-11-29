# Interaction outline styles and looks in FranksConveyor

The default is **Inner + Bone**. **Double** is selectable through **Outline Style** on the shared Player prefab's **Conveyor Aim Highlight** component. **Outline Look** selects Bone, Ember, Frost or Silver for either contour style.

## Inner contour and four looks

| Subject | Bone | Ember | Frost | Silver |
| --- | --- | --- | --- | --- |
| Sheep | ![Bone edge on the sheep](sheep-bone.png) | ![Amber tint on the sheep](sheep-ember.png) | ![Frost sweep on the sheep](sheep-frost.png) | ![Silver focus pulse on the sheep](sheep-silver.png) |
| Ring lantern | ![Bone edge on the lantern](lantern-bone.png) | ![Amber tint on the lantern](lantern-ember.png) | ![Frost sweep on the lantern](lantern-frost.png) | ![Silver focus pulse on the lantern](lantern-silver.png) |
| Tie post | ![Bone edge on the post](post-bone.png) | ![Amber tint on the post](post-ember.png) | ![Frost sweep on the post](post-frost.png) | ![Silver focus pulse on the post](post-silver.png) |

## Double contour with the Bone look

| Sheep | Ring lantern | Tie post |
| --- | --- | --- |
| ![Double outline on the sheep](sheep-double.png) | ![Double outline on the lantern](lantern-double.png) | ![Double outline on the post](post-double.png) |

Each row keeps the same scene, subject and camera. The Frost and Silver captures show a fixed phase of the animation. The gameplay highlight starts those animations when focus changes.

Unity 6000.5.10f1 passed all **3** focused graphical checks. The Game View test captured the production pass. The lantern regression verified that the ordinary pickup aim selects the lamp and executes the production render pass. The farm aim-volume regression also passed.

Run `CompareInteractionHighlightsInFarmGameView` with Unity's graphical Edit Mode runner. Set `DF_OUTLINE_PREVIEW` to an absolute directory before launching Unity to save the PNGs.
