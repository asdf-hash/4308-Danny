# Polish pass: clipping and jittery motion

Measured by the play-mode polish checks (`Assets/Personal/Tests/PlayMode/Polish/`, see CLAUDE.md "Polish checks"):
every frame of the 8 full runs (Gear Up / Falling / Lift on / Lift off × Big / Little) at a fixed 1/60 s.
Counts = events over the strict limits in `PolishTolerances` (targets). Lock-in: `Enforce = true` fails a run on
any event above the documented residual allowances (worst seen after this pass × 1.25), and on any instructor rig rebuild.

## Event counts (strict limits)

| Run | Gear Up B / L | Falling B / L | Lift on B / L | Lift off B / L |
|---|---|---|---|---|
| Before (run 1) | 30 / 25 | 65 / 59 | 143 / 136 | 280 / 318 |
| After (run 13) | 8 / 8 | 23 / 23 | 21 / 36 | 44 / 47 |

Run 1 also counted some probe false positives (Pip placed at results, seated ski points measured on a rigid bone
offset, the model's removed pole vertices); those were fixed in the probe, not hidden.

## Top problems found, and what fixed them

| # | Where | Before | After | Fix |
|---|---|---|---|---|
| 1 | Lift off: seated skis into the ramp lip / deck while the chair arrives | kid 0.41 m, instructor 0.60 m | 0 | The arriving cable levels 2.6 m before the deck edge (`FlatEndZ` = `DeckEndZ` + `TipReach`): seated ski tips meet the deck as the cable levels. Instructor's seated root clamped to the kid's ski height (it hung 8.7 cm lower). Scene "4-17". |
| 2 | Camera: title → play / results moves | 470–1480 m/s² | ≤ 50 m/s² | Camera in LateUpdate (500) after all poses; two cascaded critically damped springs (zero start acceleration); cuts instead of flying > 6 m on a phase change. |
| 3 | Instructor wave start/end (all lessons) | 10.5 cm hand pop, 400 m/s² | 38 m/s² | Arm IK goals on a spring in character space (velocity kept) instead of an exponential chase. |
| 4 | Lift on: kid's reaching hand into the armrest as he sits | 0.25 m | 0.03 m | `PropTarget` (push a hand to arm's length) only for hands planted on the snow. |
| 5 | Lift on/off: instructor hand into the armrest while sitting | 0.19 m | 0 | Seated idle hands reach the thighs in the first 40 % of the sit. |
| 6 | Lift off: kid hands swing round the side and back when standing up | 22 cm/frame | 0 | Rising pose: hands on the knees, in front of the shoulders. |
| 7 | Lift off: riders jump forward the frame they stand | 85 m/s² | — | The glide no longer advances on the frame the chair already carried them. |
| 8 | Lift off: glide down the ramp | skis 7 cm off at the kink, root hop, 320 m/s² at the ramp top | 0 float, ≤ 66 m/s² | Rest the real ski span (1.44 m ahead / 0.68 m behind the boot) on the ramp hull; root height from the smoothed pitch; ease from the seat height (no hop). |
| 9 | Lift off: camera through the Unload Sign board | 4.5 cm inside | 0 | Sign moved 0.9 m further out. |
| 10 | Gear Up: wrong-drop "no" wiggle, finale hop/spin, idle bob | 23 800 °/s², hop kink | ≤ 2 520 °/s², smooth | Wiggle inside a sine envelope (starts/ends at rest), hops sin², spin smootherstep, bob (1−cos)/2; outfit animations on unscaled time; the skier's hop/turn applied in LateUpdate (it was a frame late, uneven spin). |
| 11 | Kid elbow flips (raised hands, bar) | 0.32 m in 2 frames | 7.4 cm | Elbow hint: raised hands = out and down; near the arm line it fades to "out to the side" instead of switching. |
| 12 | Lift on / off: hands on the safety bar | hands aimed at a fixed point while the bar moved | follow the live bar | Bar-down / bar-up poses read the crossbar each frame. |
| 13 | Instructor pointing / head | elbow flips, over-turned head | — | Hint kept off the arm line; clamp from the twisted chest (soft edge); seated no-point hysteresis; head look uses the chest twist. |
| 14 | Lift on: placeholder poles through the kid's legs (seen in the browser; the probe skipped poles) | through thigh/shin | 0 (instructor's grip on his thigh 1 cm) | Shaft swings out just enough to clear the holder's thigh/shin bones; seated, tips point forward over the skis; poles now in the probe. |
| 15 | Falling glide start | full speed from rest | eased | SmoothStep. |

## Residuals still above the strict targets (allowed by the lock-in, check by eye)

- Kid elbows when the Lift Off bar goes up / comes down: 7.4 cm pop, up to 282 m/s² (hands follow the moving bar).
- Seated instructor's left elbow into his chest core while he twists toward a cue (Lift on Little, bar step): 13.5 cm for ~0.2 s. Could be the measuring capsule (bind pose is a crouch); please look.
- Chairs easing to a stop at the waits: 84 m/s² for a frame (riders move with them).
- Gear Up wiggle / spin and instructor turns: up to 2 520 °/s² (smooth, deliberate).
- Instructor hands as he stands up in Lift off: 198 m/s² for 2 frames.
- Results-shot camera move: 50 m/s², 1 744 °/s².
- Skis 2–4 cm into the snow everywhere: the ski mesh bottom is 2.04 cm × scale below the root (allowed in the sink limit).

## Model problems (flagged, not faked)

- **Chair hanger** too short: code stretches the rod 1.44 m. A re-export with a ~2.2 m hanger is the real fix.
- **Seats** 0.36 m wide at ×1.5: the ×1.45 instructor fills one seat; his hands touch the divider (1–2 cm). A wider outer seat or a smaller adult scale would help.
- **No footrest** on the bar; rear leg swings behind the seat back.
- **Unload ramp**: hard-kinked primitive boxes. A real ramp model with a rounded lip removes the kink maths.
- **skier_1 / skier_2 have no animation clips**: code poses can't give natural follow-through. Wanted: sit down, stand up, idle, side-step, wave clips.
- **Skis/poles are one skinned mesh**: poles are cut by dropping triangles; a model with separate pole meshes would be cleaner.

## Poses refitted to the new characters (2026-12-23)

Exact mesh crossings (`MeshCross`), not capsules. Arms through the own torso / head / legs: hundreds of triangle edges per frame before, near none now. Left: the instructor's forearm grazes his jacket while pointing (up to ~140 edges), boots / shins against the chair's front edge, his outer arm brushing the bar's side arm as it swings, the kid's mitt on the thigh for a moment while sitting down.
