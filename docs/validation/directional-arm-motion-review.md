# Directional arm motion review — 2026-11-04

## Method

Isolated Unity runs of the actual FootPlanner source with measured Gloom metrics, current patrol stride factor0.98, forward plant0.14m, backward stride multiplier0.6/plant0.12m, wrongness1, current continuous swing, flat floor. Four world directions relative to fixed body facing, walk/run cadences2.6/4.5,600frames each at60Hz. First61frames warm-up excluded. Source signal and corrected signal sampled from the **same foot trace**; all planner targets/timing unchanged. This measures shoulder-driver input, not final mesh/hands/carry or game visuals.

## Confirmed defect

The old input `(leftFoot-rightFoot) dot travel` includes the fixed width between the left and right stance tracks during strafing. Measured StanceWidth0.248114m exceeds half the current forward stride0.241689m. Even a neutral stance gives a saturated~1.026 normalized input. This creates a large constant bias and asymmetric shoulder movement. Existing arm orientation also reverted to bind at side/back because one directional Weight gated all six arms; palm orientation is reviewed separately by the palm agent. Shoulder pitch cannot repair wrist twist.

## Change reviewed

Subtract the neutral left-minus-right stance vector by adding `bodyRight * StanceWidth` before travel projection. Replace hard backward velocity sign flip with a SmoothStep reversal across normalized forward travel−0.35..0.1. Pure sideways coefficient is~0.748; forward+1/back−1. Existing0.07s shoulder filter and body/ground masks remain. Native arm base is now independent of leg/torso direction; supplemental shoulder amplitude fades against ArmWeight.

## Actual trace results

Normalized mean shown shoulder input (after existing0.07s smoothing), old→new:

| Direction | Walk | Run |
|---|---:|---:|
| Forward |0.047→0.047|0.027→0.027|
| Right |−0.542→−0.154|−0.553→−0.157|
| Back |0.114→0.114|0.103→0.103|
| Left |0.543→0.014|0.557→−0.004|

Right walk range changes−0.999..0.573→−0.743..0.716; left walk−0.738..0.999→−0.701..0.726. Corrected side inputs have no saturation at±1 in the539measured samples; old side cases had330–416saturated input frames. Right-run zero crossings improve38→44, left-run43→43. Forward/back signal traces are identical. Some right-side bias remains from actual foot timing/asymmetry, so this is not a claim of perfectly symmetric gait.

## Evidence / limits

`output/directional-motion-review/*.csv` records every measured foot position and old/new signal; `summary.txt` contains all8cases. Reproduction source in `output/directional-motion-review/probe/Assets/Editor/Probe.cs`. This probe does not exercise the final arm graph, spring/carry/clearance composition. Independent source review of the root patch found no confirmed P1/P2; ArmWeight correctly leaves leg/torso direction gating intact, continuous reversal removes a hard branch, and no physical foot targets are changed. Full visual acceptance remains with the user.
