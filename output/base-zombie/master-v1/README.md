# Base zombie — four-view master reference

One shared zombie for all four classes. Built-in image_gen generated the front from approved smooth-head/source-eye references, then generated the other views from that canonical front.

- front.png — straight front.
- left.png — anatomical left side, nose toward image-left, small eye visible.
- right.png — anatomical right side, nose toward image-right, large eye visible.
- back.png — straight rear.

All images show the same intended neutral A-pose, plain brown ragged short-sleeved tunic, no belt, no accessories and two bare feet. Bare feet are intentional for separate footwear fitting. Original shoe will be a separate common item; class boots are separate too.

Use these as multiple views of ONE model, not as four separate model-generation tasks. Generated images are visual references and may have small cross-view discrepancies; they do not guarantee mechanically exact orthographic geometry. The anatomy of the eventual shared model is the authority when fitting accessories.

For Kostoprav, the eventual mesh must have a clean detachable head/neck boundary; these images show its normal attached appearance. Class costume production list: docs/game-design/modular-character-assets.md.

Existing Unity mesh, rig, scenes and code were not changed. Exact prompts are in prompts.json. base-zombie-four-views.zip contains only the four final view PNGs.
