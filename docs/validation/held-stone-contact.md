# Held stone contact correction — 2026-11-04

The previous palm-centred fixture intersected up to98 hand vertices. Sphere radius0.09000003m conservatively encloses the stone mesh. Corrected centre in RightHand local space: (-0.00545246,0.05831731,0.1303227)m, offset0.132144421m from finger-base midpoint. Three authored scene grips updated; mannequin item reattached.

Editor probe sampled165 Idle/Walk/Run frames using the actual HybridLocomotionPose and ArmPoseClearance. Triangle-to-sphere checks returned zero hand triangles and zero remaining body triangles intersecting after carried-volume correction. Mesh baking is validation-only. Two direct compiled assertions passed: CarriedSphereStaysOutsideTorsoWithoutStretchOrAccumulation and ArmClearanceSeparatesHandWithoutStretchOrAccumulation. Final console query returned no error CS entries.

A later extended side/back probe did not run: the active scene had changed to KostopravAccessoriesDemo and actor lookup returned null. No side/back result claimed; active scene left untouched. Full gameplay and observer appearance remain user checks. No finger grasp IK added; other props still require their authored grips. Older patrol-hand.png depicts the superseded placement. Changes remain uncommitted.
