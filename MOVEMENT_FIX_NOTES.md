# Contact movement repair

## Pull-based branching, continuous scaling & hand-free ground running (October 21, 2026 — current installed Release)

### Summary of fixes

- **Pulls keep their power as the player accelerates (`ContactLocomotion.strokeBodyDelta`, `ExecuteBranchStroke`, `ExecuteDirectBranchHit`, `BuildWallStrokePose`):** the native solver derives propulsion from palm motion *relative to the rig*, and every contact stroke was written as an absolute world target. Once the player started moving, the body's own motion cancelled most of the hand sweep, so a full-arm pull delivered a fraction of its speed and a scaling push lifted briefly then sagged. Each frame's rig translation is now carried into the stroke command (discarded above 0.5 m/scale as a respawn), so the palm keeps its whole sweep in body space — the same mechanic that makes pulling in the real game carry you further.
- **A completed pull is not a failed route (`ExecuteBranchStroke`):** reaching the end of the arm used to cancel the committed catch and release both hands, which killed the chain right at peak speed. A pull that uses the whole arm now releases through the normal follow-through with its planned catch intact; only a genuinely stalled or opposing stroke still aborts.
- **Scaling that climbs instead of lurching (`ContactStroke.ShouldRecoverClimb`, `RunWallContactStroke`):** climbing hands were released on a fixed 0.4 s timer regardless of progress, so single walls, tree trunks and double walls climbed in bursts and dropped between strokes. Climbing now holds a planted palm while it still has travel, hands off only on lost contact, exhausted reach or 0.16 s of no progress, and one hand always keeps the stroke: a slipped palm hands ownership straight to the arm already reaching for the next patch rather than leaving both hands idle.
- **Ground running no longer needs your arms on the floor (`ContactStroke.CanRunOnGround`, `AutoBranch`):** the ground probe only reached 0.78 m from the head, which is shorter than a standing player, so ground was effectively only recognised when a real controller was pressed into it. The probe now measures standing height (2.35 m/scale) and the gate accepts a real floor anywhere in that band; jumping and falling are still excluded by vertical speed and airborne branch intent, not by hand contact.

## Impossible arms, abandoned reaches, parked controllers, double walls & grounded detection (October 18, 2026 — previous installed Release)

### Summary of fixes

- **Hands stay with the body when falling (`SetHandPlacement` in `Plugin.cs`):** the smoothed free-hand pose was stored in world space, so during a fall the arm was pulled back toward where the body used to be and the controller appeared parked in space while the player dropped. Every placement now carries the per-frame rig delta (`lastPlacementRig`/`rigDelta`, discarded when it exceeds 2 m/scale) before smoothing, so a free hand rides the body. Planted palms are unaffected because they already start from the native collision-resolved position.
- **No teleporting arms on mode hand-offs (`SetHandPlacement`):** a ground → wall → branch switch could request a palm metres away in a single frame on an *unplanted* arm. Such a request is now travelled at the human hand-speed cap (`maxHandSpeed`, 8–22 m/s scaled) instead of snapping; an arm that is actually on a surface still keeps exact contact.
- **No reach toward a limb the flight will not reach (`ContactStroke.FirstCatchTime` / `ShouldStageCatchHand`, `PrepareBranchCatchHand`, `TryCatchCommittedBranch`, `IsAirborneReachableBranch`):** catch hands were extended as soon as a branch was gaze-aligned, even when the catch window was over a second away, which is the "reaches high and far, then does not finish" motion. Staging now requires an actual catch window within 0.55 s **and** that the hand can physically travel to the staging point in the remaining time; otherwise the palm stays on the real controller and follows the body. `IsAirborneReachableBranch` keeps far/high limbs out of the airborne target list entirely.
- **Ground found without looking down (`TryGroundSupport`, `AutoBranch`):** the ground probe started 0.25 m above the *head* and only reached 1.25 m, which cannot touch the floor for a standing player — ground was therefore only ever recognised from a real palm contact, which is why it felt like it needed the player to look at the floor. Probes now measure 2.4 m/scale (or arm reach + 1.1 m) from the head and fall back to the rig root, and reject a candidate when a nearer surface exists (so standing on a branch does not claim the floor below). A palm that is actually on a wall/tree still wins over the grounded state.
- **Double walls recognised as corridors instead of scaling (`AutoBranch`, `ContactStroke.IsDoubleWallCorridor`):** two hand contacts on the *same* wall satisfied "left wall + right wall" and then failed the corridor test, so a real double wall fell through to single-wall/trunk scaling and `doubleWallLeft` stayed null. A non-corridor pair is now discarded and re-probed as geometry: 12 yaws × 3 heights, ±4.5 m/scale, a 0.55 m/scale same-collider floor (so a thin slab is not a corridor), splayed faces up to ~20° and corridors up to 4 m accepted.
- **Shoulder arc no longer self-cancels (`ContactStroke.ApplyShoulderElbowArc`):** the arc is now gated on which side of the *body midline* the palm is on (not the shoulder, which suppressed a hand hanging straight below it), and the outward bow is rescaled back to the palm's original distance instead of being discarded.

## Tree scaling, hand-freeze prevention, facing-wall climbing & human low-bounce ground run (October 14, 2026 — previous installed Release)

### Summary of fixes

- **Hand-freeze prevention during tree scaling & distant branch reaches (`TryFindReachableSurface`, `StartGroundTransition`, `ReachTowardSurface`, `ContinueGroundTransitionCore`, `HasUpcomingBranchCatch`):**
  - Fixed the root cause from session `20261014T225749766Z-baac66e3` where `TryFindReachableSurface` selected a tree trunk point `1.43m` above the head (`SmallTree` at `y=5.078`) and `StartGroundTransition` / `ReachTowardSurface` commanded `SetHandPlacement` directly instead of `TryPlaceBranchAcquisition`, pinning the left palm in the air while the right hand stayed on the ground.
  - Constrained `TryFindReachableSurface` vertical reach (`Mathf.Abs(palm.y - origin.y) <= handReach * 0.72f`) and required a collision-clear palm path (`IsPalmPathClear`).
  - Both branch and wall transitions now use sphere-cast-bounded `TryPlaceBranchAcquisition`, zero out `contactTravelIntent` on the ground-holding support hand (preventing `safety_guard_replaced_command` reverse/outward blocks), and release cleanly after `0.22s` if contact is not confirmed.
  - Restricted airborne `Branch Gaze Catching` hand staging (`HasUpcomingBranchCatch` and `AutoBranch`) to branches within `1.85x` arm reach (`t <= 0.38s`) so looking at distant canopy branches never freezes the hands mid-air.
- **Responsive tree scaling: ground -> trunk -> branch hit-off -> trunk (`WantsTreeTrunkScaling`, `ExecuteWallStroke`, `TryFindWallPlant`, `BuildWallStrokePose`, `RunWallContactStroke`):**
  - Added `ContactStroke.WantsTreeTrunkScaling(gaze, normal)` so looking upward (`gaze.y >= 0.42f`) and into a tree trunk (`Dot(gaze, -normal) >= 0.25f`) enters active trunk scaling rather than requiring a near-vertical `0.94` pitch (which previously caused `Tree hit-off (not automatic scaling)` to stall when approaching a trunk at `gaze.y ~ 0.64`).
  - While scaling a trunk, if a branch above comes within reach along gaze, `ExecuteWallStroke` seamlessly transitions to a branch hit-off (`Tree Scale -> Branch Hit-Off`) and then resumes trunk scaling above it.
  - Raised `TryFindWallPlant` target height (`head + up * 0.08f * scale`), widened its search fan (`15` rays), added direct raycast fallback in `BuildWallStrokePose`, increased `StageWallPlant` speed (`24f * scale`), and allowed the supporting hand to continue a downward stroke during recovery (`0.14s` handoff window) so the arms actively pull down the trunk instead of sitting stationary.
- **Facing-wall & double-wall climbing without outward push-away (`ContactStroke.IsSafeContactTarget`, `ApplySolverHandCommand`, `SetHandPlacement`):**
  - When facing a single wall or double walls (`intent` pointing into `-normal` with shallow `y` while `ScalingDirection` drives upward along the wall plane), `IsSafeContactTarget` now projects `intent` onto the wall plane (`Vector3.ProjectOnPlane(intent, normal)`) before verifying alignment with `bodyStep`, and `doubleWallLeft`/`doubleWallRight` are recognized as wall contacts in both safety guards. This prevents the safety guard from mistaking an upward wall climb for a reverse stroke and kicking the hand/player away from the wall with `SafeRelease`.
- **Human-like low-bounce ground run (`ContactStroke.SampleHumanGroundRun`, `GroundScoopLateralOffset`, `HumanGroundPushTarget`, `BuildGroundStrokePose`):**
  - Implemented the tutorial's low-to-the-ground running style: the lead hand extends forward (`0.62 * travel`) and scoops slightly inward toward the body (`GroundScoopLateralOffset`) while keeping vertical recovery clearance low (`<= 0.09 * scale`), and the rear hand drives strictly backward (`-0.60 * travel`) with minimal vertical lift (`0.65x` release clearance) so the player propels forward smoothly without bouncing.

## Branching consistency, upward lift, controller release, walls & double-walls repair (October 14, 2026 — previous installed Release)

### Summary of fixes

- **Under-branch & glancing bark launch consistency (`ContactStroke.TryBranchLaunchDirection`, `TryBranchAssistVelocity`):**
  - Expanded tangent projection on branch/trunk faces so that touching the underside or glancing side of a branch (`Vector3.Dot(look, n) >= -0.92f`) projects the launch cleanly along the surface tangent as long as it preserves gaze heading (`IsGazeAligned`).
  - Added proportional upward speed scaling (`launchDir.y > 0.15f`) up to the native `maxJumpSpeed * scale` limit so upward branching overcomes gravity without falling short.
  - Shortened the `BranchAssistLatch` minimum inter-launch interval to `0.06s` (while still requiring two consecutive all-wood-clear frames) so rapid consecutive branch touches never miss an assist.
- **Controller transform sticking / freezing on branches (`ApplySolverHandCommand`, `SetHandPlacement`, `BeginAssistedBranchRelease`, `TryStartDirectBranchHit`):**
  - When a command is withdrawing (`Vector3.Dot(target - resolved, normal) > 0.01f * scale`), the safety guard now uses `SafeRelease` instead of snapping the controller back onto the branch with `HoldContactTarget`.
  - `BeginAssistedBranchRelease` now sets `releasedWoodCollider` (`0.22s` local cooldown) and withdraws both hands, and `TryStartDirectBranchHit` withdraws the non-active hand immediately so a second touching hand cannot pin the rig.
- **Wall running vs. wall scaling & faster climbing (`ExecuteWallStroke`, `RunWallContactStroke`, `StageWallPlant`):**
  - Separated horizontal wall running from vertical wall scaling (`Mathf.Abs(forward.y) > 0.42f || Vector3.Dot(forward, -normal) > 0.65f`) so normal wall running uses the smooth `along + wallUp * 0.5f` trajectory without triggering corner-pinch maneuvers during scaling.
  - Increased `StageWallPlant` staging speed (`18f * scale`) and shortened climbing recovery timeout (`0.22s`) for responsive vertical scaling.
- **Double-wall elevator / vertical climbing (`AutoBranch`, `ScalingDirection`):**
  - Double-wall detection now checks actual left/right hand wall collisions and a 5-angle horizontal fan (`wallRight`, `right`, `forward`, and 45° diagonals) so looking straight up or along the gap between two walls maintains opposing-wall climbing.
  - `ScalingDirection` boosts vertical climb weight when looking into a wall (`intoWall * 0.9f`) so double-wall and single-wall climbing drive strongly upward.
- **Ground-to-branch launch distance (`AutoBranch`, `StartGroundTransition`, `TryStartGroundBranchLaunch`):**
  - Ground sprinting now continues until a target branch is directly reachable by hand or within a close, reliable single-arm jump window (`distance <= 2.85f * scale`, horizontal `<= 2.25f * scale`, height `<= 2.4f * scale`), and checks direct hand reach before jumping from the ground.

## Contact-gated branch launch assistance (October 13, 2026 — previous installed Release)

### User-authorized policy change

The user explicitly requested temporary force assistance for branching, activated only after an arm/hand collision, using the supplied old gaze-velocity code as inspiration. This supersedes the earlier blanket no-body-write requirement **only for a one-shot branch-contact assist**. It does not authorize disabling world colliders, proximity-based flight, continuously setting airborne velocity, network sound spam, artificial platforms, or forces for ground/walls/jukes/tagging.

This game's controller exposes native palm contact, not a separate physical forearm collider. The implementation uses **current native hand `isColliding`** after the solver, not `wasColliding`, a branch offset, a nearby ray or visible-hand proximity. No synthetic forearm contact was added. Branch speed and existing activation B are retained; new **Branch contact launch assist (one-shot)** toggle defaults ON in the Branches page and lasts for this plugin session. OFF restores the existing hand-stroke-only path. Recorder JSON/report schemas and offsets are unchanged.

### Exact assist behavior

- The existing post-`GTPlayer.LateUpdate` observer applies the assist after native velocity averaging/jump code. It independently checks B, branch/assist toggles, native controller tracking validity, current actual hand contact, enabled non-trigger/non-player wood, normal/gaze compatibility, real hand reach, nonkinematic body, movement-not-disabled and nonpaused state. Active wall/scaling/double-wall/maneuver/transition ownership refuses assistance.
- Desired velocity is current normalized headset gaze times Branch Speed (default 6.8 m/s before scale), capped at native `maxJumpSpeed * scale` and 14 scaled m/s. Ordinary incoming motion is corrected to that heading/speed rather than adding another 7 m/s every frame. Extreme incoming motion gets a velocity change capped at twice the launch limit; its resulting heading/speed may therefore differ, and existing extreme speed is not claimed to be eliminated.
- The only new body write is the audited `TryApplyBranchContactAssist` assignment. The latch consumes once for both hands, survives B/assist/branch toggles, normal stroke resets and counter resets, and rearms only after two observed all-hands-clear frames plus a 0.18-second minimum inter-launch interval. Stale contact flags may delay rearming but cannot trigger force. No delayed airborne token, continuous thrust or midair gaze steering.
- The contact triggers ordinary hand withdrawal/recovery and clears obsolete route/wall ownership. All world colliders stay enabled and visible hands remain collision-resolved. Free arms resume the existing reach/acquisition logic; this is not the example's teleport/Lerp of visible hands onto arbitrary offset points. A next branch is not required to launch, and a successful landing is not guaranteed.
- Inward/through-wood gaze is still refused instead of projected sideways. An underside needs an appropriate face before it can launch upward. Ground, accepted wall/scaling/double-wall stroke math and unassisted direct branch math are text-identical to this task's starting snapshot.
- Menu text/counters now disclose assistance instead of falsely claiming that body velocity is never written. Branch-assist count and last commanded speed are shown separately from refused legacy forces.

### Verification and installation

- Final Release and Debug: **28,318 movement assertions + 804 recorder/overlay assertions each**, **275 existing warnings / zero errors**. Includes mandatory activation/enabled/tracking/current-contact/wood/latch gates, report-normal/gaze cases, level/up/down/side commands, caps, opposite/extreme incoming motion, invalid numeric refusal, continuous contact/flicker/cooldown/rearm, toggle/reset nonrearming, compiled unique writer and post-solver hook wiring. These are compiled helper/assembly tests, not a Unity physics playtest.
- The no-force build guard now permits exactly one specified assignment in exactly one audited method, checks its required gates, and rejects every remaining writer. The old prohibition had to change for the user's new requirement; legacy writer prohibition and all earlier movement assertions remain. Guard rejects empty/ignored scans. Nine adversarial fixture cases pass: valid writer accepted; contact/tracking/activation bypass, duplicate write, additive force, foreign-method/file writes and comment-only exemption rejected. [Guard runner](ClassLibrary6/scratch/check_assist_guard.ps1), [guard results](ClassLibrary6/scratch/assist_guard_checks.log), [final policy check](ClassLibrary6/scratch/assist_policy_final.log).
- [Release build](ClassLibrary6/scratch/assist_release_build.log), [movement](ClassLibrary6/scratch/assist_release_contact.log), [recorder/overlay](ClassLibrary6/scratch/assist_release_recorder.log); [Debug build](ClassLibrary6/scratch/assist_debug_build.log), [movement](ClassLibrary6/scratch/assist_debug_contact.log), [recorder/overlay](ClassLibrary6/scratch/assist_debug_recorder.log); [source review](ClassLibrary6/scratch/assist_review.diff).
- Initial compilation exposed an internal tracking type; cached read-only reflection now uses the installed native validity properties and refuses if unavailable. Initial guard-fixture runs were incorrectly under ignored `scratch` and then hit PowerShell native-stderr handling; the harness now runs outside ignored paths and checks actual process exit status. Leftover fixture `.cs` files briefly caused duplicate compilation; they were renamed `.fixture` and both configurations were rebuilt/retested. No final build/test failures remain. No tracking/force check was removed to silence an error.
- [Release DLL](ClassLibrary6/bin/Release/net472/vynscastingmod.dll) installed with the game closed at `C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag\BepInEx\plugins\vynscastingmod.dll`; independent installed/build hashes match. SHA-256 `F620D9F4F9A0CEA29146206994A4D7E8261371E1726E2EC1C39D7E425908AC5E`; report build ID `747fe55b1521401598ff0ee413197c90`. Previous plugin [backup](ClassLibrary6/scratch/installed_plugin_backups/vynscastingmod.dll.a6679a5b184c4beea5bf1f06b1b90776.backup) verified by installer. [Install receipt](ClassLibrary6/scratch/assist_install.log), [independent artifact identity](ClassLibrary6/scratch/assist_artifact_verification.log). Offsets unchanged; no dependency DLLs copied or game launched.
- **Headset/runtime unavailable:** actual native hook execution, tracking reflection under the running game's Mono, prompt departure, subsequent collision braking, hand release/catch feel, repeated branching success and frame cost remain unverified. A one-shot commanded velocity is not proof it survives later native collisions or produces a successful catch. No measured gameplay speedup, instant launch guarantee or no-fall claim.

### Private-practice acceptance

Restart Gorilla Tag; verify build ID, Branches enabled and **Branch contact launch assist (one-shot)** ON. Look into open space and hold B with a real palm on useful branch wood: expect `Branch assist: real hand contact / one-shot gaze launch` and one counter increment, followed by normal release. Confirm no increment/no force in empty air, merely near an offset, with B released, with assist/branches off, or on normal ground/wall/scaling modes. Hold contact and toggle B/assist repeatedly: it must not refire. Fully detach, wait at least 0.18s, then touch the next branch: exactly one new launch. Test both hands together, tracking loss, level/up/down gaze, blocked inward gaze and successive catches. Turn while airborne: no steering expected. Use F8 on a failure and include build ID `747fe55b1521401598ff0ee413197c90`.

Everything below describes historical builds or policies, not current assistance behavior.

## Direct gaze hit-off (October 13, 2026 — previous installed Release)

### Requested behavior and report evidence

User request: go to a branch, activate B, and promptly swing/push off in the direction currently being looked at. A receiving branch must NOT be required to start or complete that hit. Keep the existing controls, sliders, report schema, native reach/collision safeguards and contact-only body motion.

Session `20261013T012846180Z-40f70d71`, previous build `b9d71adcf7b9413f9184e8d5f95113b3`, has `stroke=False` throughout its supplied timeline. At 929.901 the actual SmallTree normal `(-0.898,0.403,-0.175)` supports gaze `(-0.078,0.562,0.824)` (dot about +0.152), but the controller refuses to push without a verified catch, loops through local replants, and later withdraws the support. The fall heuristic occurs after B release; it is not proof of a new independent freeze. The demonstrated fault is that route-planning policy prevented the requested hit-off despite useful contact.

### Current behavior

- Actual useful native wood contact dispatches direct hit-off before wall maneuvers, target visualization, settling, handoffs and next-catch planning. A branch ray alone still must acquire native palm contact first; no fabricated contact or body impulse.
- Desired launch is exactly normalized current headset gaze times the configured/native-capped branch speed. No automatic level-gaze lift, horizontal flattening, marker aim, or inward-to-sideways projection on this path. Every contacted frame reads current gaze and reorients hand counter-motion without preserving an old heading. No airborne steering.
- A nonzero bounded hand command begins on the first useful-contact controller frame. Existing 35ms hand ramp, 45 scaled m/s² acceleration limit for a fixed heading, gain compensation, bark verification, reach limiting, placement and consumption safety remain. Representative 6.8 m/s / gain 1.25 helper fixtures reach full hand command within 140ms; this is NOT measured game latency.
- The pushing palm owns launch intent; free-hand XR return uses zero-intent bounded passive acquisition so it cannot produce a second unintended contact push.
- Release no longer needs a receiving branch. After at least 60ms confirmed pushing, useful observed rig counter-motion (gain-compensated) OR native outgoing directed velocity can authorize normal withdrawal. Zero/backward/timer-only motion cannot. Lost native contact ends propulsion immediately. Source patch has a short local release exclusion to avoid instantly catching it again. A later reachable wood acquisition remains available; catching is not guaranteed.
- A blocked bark/reach/traction attempt retains actual support, with a bounded retry/local replant. Gaze into the supporting wood still needs a useful face; it is not silently redirected. Under-branch reach-over retains collision-checked waypoints and routes real top contact into the direct hit.
- Core ground, wall, scaling and double-wall stroke methods are byte-for-text unchanged from the start of this task. Branch/contact dispatch changes still need a gameplay regression test. No dependencies, native collision flags, velocity/force writes or artificial supports added.

### Final verification and install

- Release and Debug each: **26,761 movement assertions + 804 recorder/overlay assertions**, **275 existing warnings / zero errors**. Natural-motion guard passed for all eleven production sources. New cases cover the exact report gaze/normal, top/side/level/shallow/up/down intent, first-frame command, fixed-heading acceleration, projection/placement safety, current-gaze turn, no-contact refusal, observed release and compiled early dispatch.
- [Release build](ClassLibrary6/scratch/direct_release_build.log), [movement checks](ClassLibrary6/scratch/direct_release_contact.log), [recorder/overlay checks](ClassLibrary6/scratch/direct_release_recorder.log); [Debug build](ClassLibrary6/scratch/direct_debug_build.log), [movement checks](ClassLibrary6/scratch/direct_debug_contact.log), [recorder/overlay checks](ClassLibrary6/scratch/direct_debug_recorder.log).
- The previous test forbidding release-patch exclusion was updated to require the new intentional-release exclusion while still forbidding acquisition-failure/timestamp blacklists of real support. This is a requested behavior change, not a removed safety assertion. Legacy settled/planned-route checks remain for the blocked-direct fallback, with labels clarified; new direct-path checks explicitly reject catch-planning/settling dependencies.
- Initial build accidentally included newly created source snapshots in the compile glob; those snapshots were renamed `.cs.before` and all final builds/checks rerun. An initial source-review script used an overly exact declaration matcher; repaired matcher verified all five untouched core movement methods. No final failed checks remain, no suppressions or skipped tests.
- [Release DLL](ClassLibrary6/bin/Release/net472/vynscastingmod.dll) installed at `C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag\BepInEx\plugins\vynscastingmod.dll`, game closed. SHA-256 `6115A0F7F6225F015927F8B29D100D067ED2BC323E6E768E07274AE23742606D`; report build ID `b537daa872464579b19f919897d68df7`. Independent installed/build hash comparison passed, offsets unchanged/verified, dependencies not copied.
- [Install receipt](ClassLibrary6/scratch/direct_install.log), [artifact identity](ClassLibrary6/scratch/direct_artifact_verification.log), [previous installed DLL backup](ClassLibrary6/scratch/installed_plugin_backups/vynscastingmod.dll.2d7d650578384efb8f3b3fef21ccade9.backup), [task source diff](ClassLibrary6/scratch/direct_hit_review.diff).
- **No Unity/headset interface is available.** Automated results verify compiled command math/wiring, not native traction, in-game latency/direction, successful departures/catches, or frame overhead. Exact in-game body velocity is still subject to native averaging, gravity, incoming motion and collisions. A direct hit deliberately need not have a safe landing: falls are possible. No guaranteed instant body launch or zero-freeze claim.

### Focused private-practice test

Restart Gorilla Tag to load this build. Touch useful top/side wood, look into open space (no next branch required), hold B: expect `Direct gaze hit-off / physical push`, then `/ release (native momentum)`, not repeated safe-catch planning. Try level, shallow-up and steep-up gaze; turn during supported push, then after release (no air steering expected). If standing on wood without a palm contact, allow the initial bounded reach. Check real underside/top reach, blocked inward gaze and normal ground/wall/double-wall controls. Release B restores tracking. Press F8 during any failure and confirm build ID `b537daa872464579b19f919897d68df7`.

All sections below are historical, not the current behavior or verification.

## Report-driven hit-off / frozen-palm repair (October 13, 2026 — previous installed Release)

### Acceptance and evidence

Address delayed branch hit-off, launches that do not follow current gaze, and the repeated frozen-palm acquisition loop in session `20261013T004003419Z-df171e00`, previous build `e0b2ca83dc184541b78ad3420b4e5eb2`. Keep contact-only movement and existing controls; no forced body velocity, teleport, synthetic support, new dependencies or configuration/schema changes.

The report shows log support `511604` repeatedly switching between branch settling and wall reach with `stroke=False`, often with 28–83 cm of spare arm reach. This is not a completed hit-off or evidence that reach exhaustion explains the entire stall. Native solver inspection exposes two input-timing hazards: FixedUpdate calculates stuck flags from XR/controller poses before the mod supplies its command, and body translation moves child controllers between FirstIteration and FinalizeHandPosition. Both can discard/destabilize actual support. These are code-level faults; the report alone does not prove every observed contact loss has this cause.

The reported normal `(0.975,0,0.220)` opposes gaze `(-0.075,0.594,-0.801)` (dot approximately -0.249). That face cannot supply an exact gaze-directed hit through the log. The repair must reposition or disengage, not convert that intent into a sideways/backward push.

### Changes

- Cache the exact safety/reach-checked world palm consumed by FirstIteration and replay it before FinalizeHandPosition. The second cast gets the same palm, not translated child input, a second stroke, or another rig-follow offset. Native collision/finalization still runs normally.
- Immediately before native late stuck-hand clearing, re-evaluate the game's existing fixed-update stuck policy with the commanded controller poses. Preserve its invalid-tracking, separation threshold and obstruction ray checks; preserve old flags for uncontrolled hands. This does not forcibly set native collision or bypass game freeze/tracking rules.
- Actual branch contact clears stale wall/ground acquisition ownership before dispatch. Settling still requires current and previous native contact for 35 ms; remove the additional 100 ms post-landing hold. Shorten the hand-command ramp from 90 to 35 ms while retaining the 45 scaled m/s² acceleration cap and native jump-gain compensation. In compiled representative 6.8 m/s / gain 1.25 fixtures, full hand command is reached within 140 ms at all tested refresh rates/scales. This is not measured in-game launch latency.
- Check cached versus current gaze on every contacted push (dot >= 0.999). A meaningful change either replans a checked route or stops the old push immediately, even during the scan cooldown. Failed-replant attempts yield to changed gaze. Only actually released flight keeps its catch commitment; no fabricated airborne steering.
- A branch palm with no useful progress cannot remain held indefinitely: 0.65 seconds accumulated idle support triggers normal withdrawal, followed by a local 0.25-second reacquisition cooldown. Reset the budget only for ownership/patch changes or at least 4 scaled cm of gaze-directed rig travel, not headset bob, backward drift or irrelevant falling. Branch disable/reactivation clears this state. A normal withdrawal may allow gravity to drop the player; this is not a no-fall promise.
- Keep geometry, speed/reach caps, measured departure and receiving-catch checks. Impossible routes do not become instant blind launches. Core ground, wall, scaling and double-wall stroke math remains unchanged, but shared solver-input hooks necessarily affect their consumption and need a regression playtest.

### Final checks and installation

- Final Release and Debug: **275 existing warnings / zero errors** each; **22,008 movement assertions + 804 recorder/overlay assertions** each. Natural-motion guard passed for all eleven production sources. All earlier assertions retained; new fixtures cover native hook signatures/policy, exact rotated/scaled palm reconstruction, report gaze rejection, bounded idle recovery, activation/disable state, settling and prompt ramp at 72/90/120 Hz and scales 0.5/1/2.
- [Release build](ClassLibrary6/scratch/hitoff_release_build.log), [Release movement/overlay checks](ClassLibrary6/scratch/hitoff_release_checks.log), [Debug build](ClassLibrary6/scratch/hitoff_debug_build.log), [Debug movement/overlay checks](ClassLibrary6/scratch/hitoff_debug_checks.log).
- [Release DLL](ClassLibrary6/bin/Release/net472/vynscastingmod.dll) installed into `C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag\BepInEx\plugins` with the game closed. DLL SHA-256 `8CEECEB8281607A4416DEB1B074B8E85141E7D25E321CCF94FBB40657D58894A`; report build ID `b9d71adcf7b9413f9184e8d5f95113b3`. Independent installed/workspace SHA-256 comparison passed. Offsets unchanged and byte-verified; no dependency DLLs or unrelated plugins copied.
- Old installed DLL backed up and hash-verified: [previous DLL backup](ClassLibrary6/scratch/installed_plugin_backups/vynscastingmod.dll.7c07edeea9ed44bda2c28811c8e3df17.backup). [Install receipt](ClassLibrary6/scratch/hitoff_install.log), [artifact identity](ClassLibrary6/scratch/hitoff_artifact_verification.log), [task source review](ClassLibrary6/scratch/hitoff_review.diff).
- A UTF-8 source-review script initially failed under Windows' default encoding; rerun explicitly as UTF-8 succeeded. Repository-wide diff whitespace checking reports pre-existing unrelated Plugin whitespace; those lines were left untouched. No final build/regression checks failed or were skipped. Tests are compiled helper/assembly fixtures, **not a native Unity physics test**.
- **No Unity/headset interface was available.** Runtime Harmony hook execution, successful branch catches, hit-off feel/direction, actual freeze removal, shared wall/ground feel and added hook overhead remain unverified. No measured gameplay speedup or guaranteed instant launch is claimed.

### Required private-practice retest

Start Gorilla Tag; hold B and test the pavilion log sequence, useful top/side wood, blocked inward gaze and at least ten successive catches. Turn gaze during support/push: old-direction commands should stop, then a checked new route should begin. Observe the 35 ms native settling state versus geometry/replant states. On an infeasible stationary log, expect normal withdrawal/reacquisition rather than endless settling; gravity may drop the body. Repeat normal ground, accepted wall run, scaling and double-wall strokes because their input-consumption hooks are shared. Release B restores tracking. Save F8 during any failure and share the new build ID; check BepInEx errors for hook failures.

Earlier sections describe historical builds/installations, not the current repair.

## Overlay Release installed (October 12, 2026 — current installation)

Installed at the user's explicitly requested destination:

```text
C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag\BepInEx\plugins
```

- Installed `vynscastingmod.dll` and `branch_offsets.json` only through the project's checked Release build/install target. No game/Unity dependencies copied, no game launch, no source-code edits in this installation pass.
- Release install build passed the natural-motion guard, **21,029 movement assertions and 804 recorder/overlay assertions**, **231 warnings / zero errors** on this incremental build. The earlier full compilation reported 275 warnings; unchanged warnings are not necessarily repeated during incremental compilation.
- Installed and workspace DLL hashes independently match: SHA-256 `3AB6BDD372CE06B361D8A152AB966EB43FA702E9480CDAB731113D2820EC5EB4`, build ID `e0b2ca83dc184541b78ad3420b4e5eb2` from the previously checked identical Release artifact. Installed/source offsets hash: `4949A9558C1D3FA9416A634EB7A05DFF505239BE34F1B251BC980C2B2BC12675`.
- Both exact destination files were absent before installation, so no previous-file backup was required. Other plugins remain untouched. Game was closed at preflight; installer also refuses replacement while Gorilla processes run.
- [Build/check/install receipt](ClassLibrary6/scratch/overlay_install_build.log). A combined secondary verification command failed with only `[BLOCKED]` in its log; it is not counted as a pass. A subsequent narrow read-only check independently confirmed both destination files and their matching SHA-256 hashes and the successful build/check/install receipt.
- Start Gorilla Tag to load the plugin. Hold **B** for the overlay; **F7** or General → Movement diagnostic overlay toggles visibility; **F8** saves a problem report. The installed DLL includes the preceding wall/branch-flow changes.
- **Installation and byte identity verified, not headset functionality.** No Unity/headset gameplay interface was available; actual overlay readability/visibility, controls, movement behavior and frame cost still require the focused retest below.

The workspace-only status in the following historical section describes the build before this installation.

## In-game movement diagnostic overlay (October 12, 2026 — workspace build, NOT installed)

### Controls and presentation

- Enabled by default while **B is held**, regardless of whether the main menu is open. **F7** toggles it; General → **Movement diagnostic overlay (headset + desktop, F7)** uses the same control. The preference lasts for this plugin session; no configuration-file/schema change.
- Shows a head-following TextMeshPro panel in the headset and a separate upper-right desktop overlay. Text has an outlined private font-material instance, no collider or Rigidbody, and uses the game's existing default TMP font. Missing font/setup errors appear in General; desktop diagnosis remains available. No new package or downloaded font.
- Releasing B hides the panel and clears observations; plugin disable destroys its text and owned material. New sessions cannot inherit a previous missed-catch label. Stale samples older than 0.5 seconds are hidden. Text sampling is capped at approximately 10 Hz (catch misses force an immediate next sample); headset pose follows every plugin LateUpdate. This is not a measured in-game overhead claim.

### Three independent rows, not a guessed freeze cause

1. **Geometry: UNREACHABLE / reason** means an existing controller search/acquisition could not verify a usable route: no gaze-directed catch, obstructed top reach, out-of-corridor drop, expired local replant/handoff, bark edge, or unavailable corner/ledge patch. Retained for 0.65 seconds since the observation. It means **unreachable by the current checked attempt**, not mathematical proof that all possible routes are impossible. Normal airborne motion and generic stalls do not automatically receive this label.
2. **Arm reach: EXHAUSTED L/R** comes from the current resolved palm's distance to the head versus that hand's actual arm limit. Flags hands with contact/current command within 3 scaled centimeters of the limit, including negative margins. Both margins display in world centimeters. Uncommanded noncontact XR hands and invalid numerical samples do not falsely claim exhaustion. Being at reach is an observation, not proof it caused the stall.
3. **Branch catch: FAILED (recent)** is emitted only when a released catch's existing deadline expires without accepted contact; it stays for three unscaled seconds. A failed plan or unreleased acquisition is instead geometry evidence. Other states are **planned / not released**, **in flight / awaiting real contact**, and **no active plan**. A missed-catch row can coexist with reach/geometry rows or a new rescue attempt.

Also shows bounded controller-state text, current command refusal and generic stalled/cause-unconfirmed status. Rich-text interpretation is disabled; strings cannot inject extra rows. This is passive instrumentation: no extra physics scans, no hand placement, route mutation, body movement, network I/O or extra recorder samples. Works even with recorder disabled/unavailable. Recorder schema/report contents remain unchanged; use **F8** to save the existing report during a problem.

### Verification and artifact

- Final Release and Debug each pass **21,029 unchanged movement assertions + 804 recorder/overlay assertions** (657 newly added), with **275 existing warnings and zero errors**. New tests invoke the compiled classification/format/visibility model for independent and simultaneous symptoms, scales 0.5/1/2, 72/90/120 Hz, timer boundaries, invalid margins, generic stalls, stale/idle/toggled display, planned versus in-flight catches, bounded strings, and production hooks. Recorder-disabled independence and observation-only integration are checked in the delivered assembly.
- An initial build exposed an obsolete TMP word-wrapping property; switched to its installed replacement API without suppressions, then reran both complete configurations. A source-comparison check initially failed because it did not normalize an equivalent early-return brace expansion; corrected the verification script and confirmed that stripping only added diagnostic calls restores the pre-overlay movement controller. No movement tests were skipped or weakened.
- [Release DLL](ClassLibrary6/bin/Release/net472/vynscastingmod.dll), SHA-256 `3AB6BDD372CE06B361D8A152AB966EB43FA702E9480CDAB731113D2820EC5EB4`, report build ID `e0b2ca83dc184541b78ad3420b4e5eb2`. Built with `InstallToPlugins=false`: **no game plugin installed/replaced** and no game launched. This artifact includes the preceding wall/branch-flow work.
- [Release build](ClassLibrary6/scratch/overlay_release_build.log), [movement checks](ClassLibrary6/scratch/overlay_release_contact.log), [recorder/overlay checks](ClassLibrary6/scratch/overlay_release_recorder.log); [Debug build](ClassLibrary6/scratch/overlay_debug_build.log), [movement checks](ClassLibrary6/scratch/overlay_debug_contact.log), [recorder/overlay checks](ClassLibrary6/scratch/overlay_debug_recorder.log).
- [Source review verification](ClassLibrary6/scratch/overlay_source_verification.log), [artifact freshness/identity](ClassLibrary6/scratch/overlay_artifact_verification.log), [natural-motion guard](ClassLibrary6/scratch/overlay_natural_motion.log). Natural-motion guard passes for all eleven production sources. Changes limited to existing diagnostics, additive controller observations, F7/desktop draw wiring and existing tests; unrelated workspace edits preserved.
- **No running Unity/headset interface was available.** Classification and actual formatted strings are tested, but stereo visibility, font availability, readable size/placement, material occlusion, real F7/menu clicks and actual movement-frame cost remain unverified. No claim that the overlay identifies every freeze or diagnoses the native physics/tracking root cause.

### Headset acceptance after separate installation

Hold B with menu closed: confirm readable headset/desktop panel. Toggle F7 and General setting; disable recorder and confirm overlay still updates. Approach a blocked top/corner and confirm geometry reason. Extend an actively commanded/planted arm and confirm correct L/R margin. Miss a released branch catch and confirm FAILED appears only after deadline, persists briefly, then expires. Check normal flight is not FAILED, generic stall remains unconfirmed, release B hides everything, reactivation has no old labels, and scene/plugin disable leaves no floating diagnostic text. Save F8 promptly and share state plus intended movement if the arm still freezes.

Older sections below describe earlier artifacts and installations.

## Wall points / slip-slap / branch-flow follow-up (October 12, 2026 — workspace build, NOT installed)

### Acceptance and scope

Preserve normal wall rhythm and decent ground movement; slow hand strokes at difficult wall geometry, retain one real palm while reaching around a point or onto a box/ledge, improve slip-slap sequencing, and address slow branching and stuck-arm controller paths. No body forces, fabricated adhesion, airborne propulsion, new services, or settings/schema changes. A full-map corner throw or sustained branching is not established by this pass.

### Changes

- Ordinary stone-wall lookahead runs at most once per 0.06 seconds: one head-radius forward sweep plus a projected surface check. A close obstacle scales requested wall-stroke pace from 1 down to 0.35; an upcoming hard facet/end caps it at 0.55. This changes hand input, not native momentum: it is **not a guarantee of braking a fast-moving body**. Clear flat walls retain full requested pace.
- At a detected obstacle/seam, a bounded 15-proposal fan searches actual reachable non-wood geometry, including three downward ledge probes. Points must progress along travel; staged palm routes/normal approaches are checked. One supporting palm remains while the receiver withdraws, routes outside if necessary, and acquires. Same-frame touch is held for confirmation rather than immediately released. Acquisition ends after 0.45 seconds; failed attempts return to actual support and defer another attempt for 0.20 seconds. Failed searches retry no more often than 0.15 seconds.
- A confirmed side patch hands off to the next wall face (corner hug/pinch); it does **not** magically launch across an unreachable corner. A confirmed top patch permits a checked short down/back hit to lift over a box/ledge lip, ending after 0.16 seconds, 0.20 scaled meters of directed travel, or early arm-reach exhaustion. The native solver owns all body movement. No blind release at the end: retain real top support. Geometry can still make the maneuver infeasible; no success guarantee.
- Red-wall sliding skims stage the receiver during the active stroke and can alternate directly after the existing 0.06-second contact budget **only with current and previous real receiver contact**. Recovery uses staged local plants on those skims. Ordinary slippery surfaces are not reclassified as red; existing red-name identification limits remain. Normal wall and ground hand trajectories remain unchanged.
- Branch planning now ranks feasible exact-gaze arcs near the branch-speed setting rather than choosing minimum launch speed. Equal-speed choices favor shorter flight. All native speed caps, receiving geometry and measured release/catch corridors remain required. This is a requested-pace policy change, **not a measured gameplay speedup**.
- Nearby branch handoffs now have a 0.32-second acquisition budget, then defer that same source/target for 0.45 seconds while falling through to checked transfer/replant logic. Actual sustained receiving contact wins over timeout. The old path could retain support and repeatedly try the same receiver indefinitely.
- A trailing branch palm at 90% reach requests a replant before exhaustion. Completed replants and new strokes reset stale stall feedback; stalled pushes clear their stroke ramp and replant scan timer. Lost native support immediately withdraws the old palm and continues a verified receiver/staging attempt rather than issuing stationary source acquisition during the 0.12-second loss interval. No claim that these paths explain every headset/tracking freeze; no new gameplay report was supplied.

### Verification and delivered artifact

- Final Release and Debug builds each: **275 existing warnings, zero errors**. Each compiled DLL passes **21,029 movement assertions + 147 recorder assertions**. All prior assertions retained; 1,937 new movement assertions cover obstacle pace, useful corner/top patches, handoff timeouts, reach exhaustion, skim confirmation combinations, scales 0.5/1/2, and 72/90/120 Hz. These are helper/assembly fixtures, not Unity collision/friction tests.
- [Release DLL](ClassLibrary6/bin/Release/net472/vynscastingmod.dll), SHA-256 `C8F50BC16BB3AA03A770DE7A490D9AB94551058D9E08894F08C21D949EFA84C6`, report build ID `27bcf49372834ee3bd926faa452e703d`. Built with `InstallToPlugins=false`; **no game plugin was replaced**. No Gorilla process was running; the configured Steam plugins folder exists, but this task did not install or replace a plugin. Installation is a separate step; never copy the build's Unity/game dependencies into plugins.
- [Release build](ClassLibrary6/scratch/flow_release_build.log), [movement checks](ClassLibrary6/scratch/flow_release_contact.log), [recorder checks](ClassLibrary6/scratch/flow_release_recorder.log); [Debug build](ClassLibrary6/scratch/flow_debug_build.log), [movement checks](ClassLibrary6/scratch/flow_debug_contact.log), [recorder checks](ClassLibrary6/scratch/flow_debug_recorder.log).
- Natural-motion guard passes for all eleven production sources. [Source verification](ClassLibrary6/scratch/flow_source_verification.log) compares this turn's saved inputs: ground pose, wall pose/reset staging, double-wall dispatcher, consumption guard, acquisition helper, wall/ground math, idle support and branch acceleration helpers are unchanged. Wall dispatch and shared skim sequencing necessarily change; unchanged core methods do not prove unchanged gameplay feel.
- Initial tests were blocked by inherited downloaded-file markers on local build dependencies (HRESULT 0x80131515); removed those markers from workspace Debug/Release DLLs only. A new bound fixture compared a Single result to a Double literal; changed the expectation literal to Single, with no tolerance/assertion weakening. Both final configurations reran all checks after the last production edit. The first source comparison used Windows' default text encoding and failed; reran it explicitly as UTF-8 with failure-preserving execution.
- **No Unity/headset gameplay interface was available.** Actual collision safety, braking, box traversal, corner handoff, red-wall recognition/feel, sustained branch-transfer success and total movement-frame cost remain unverified. No measured speedup, full wall lap, no-fall promise or solved-arm-freeze claim.

### Focused private-practice retest after installation

1. Confirm flat normal walls and ground feel as before, then approach a wall point, concave corner and low box/ledge separately. Observe slowed strokes, original support, receiver acquisition, and confirmed face/top handoff. Infeasible geometry should return to support rather than snap or launch blindly.
2. Test real red-wall slip-slap separately from ordinary slippery walls. Confirm receiver staging/alternation; ordinary slippery walls must not acquire red-wall cadence merely because they slide.
3. Try ten or more consecutive branch transfers, including a nearby blocked handoff, a narrow tip, side contact and a lost catch. Verify branch-speed setting changes planned pace without exceeding native caps; compare actual success rate and elapsed travel time before claiming improvement.
4. Press F8 promptly if an arm freezes, wait two seconds, then use General → Copy latest report. Include intended mode, gaze change/release and the build ID above. Release B must restore normal tracking. Current no-safe-route support holds can still pause deliberately.

Older sections below refer to earlier installations, not this workspace build.

## Hand-freeze follow-up (October 12, 2026 — current installed build)

User acceptance: ordinary walls are back to the desired feel; scaling and double walls are alright. Preserve those stroke/plant paths. Remaining complaint: intermittent frozen hand/arm on double walls, branches and scaling, with poor branching.

### What this report establishes

Session `20261012T194906808Z-a40e0f96`, previous build `67950007fab34864afa03e143c307aea`:

- **350.910–351.326:** SmallTree side contact repeatedly alternates between native contact and no contact. State flips between support settling and wall contact reach; `stroke=False` throughout. The support timer repeatedly returns to zero, the rig falls, and the right palm reaches its arm limit. This is not a successful branch launch.
- **351.465 onward:** left then right palms acquire lower patches on the same tree while support settling continues. **352.229–352.840** shows a real stationary support and an explicit no-safe-catch hold, with changing gaze but no stroke. The previous no-catch policy offered only repeated planning/holding, not local repositioning.
- **353.619–354.188:** another acquisition briefly settles, then returns to the same contact flicker/fall sequence. At 353.826 the applied support offset includes `(0.016,-0.088,0.020)` with normal `(-0.724,-0.041,0.688)`; its outward-normal component is about **5.8 mm**, greater than the approximately **1 mm** cast-entry allowance. The old idle command can therefore withdraw from bark instead of entering it. This is a deterministic command defect, but native friction, finalization and other physics effects still require a headset check.
- Double-wall frames at **349.466** have no actual native hand support. This supplied window does not establish a separate cause for every double-wall/scaling freeze. It does expose shared hold behavior used during climbing recovery.

### Narrow repair

- Idle-support consumption now preserves bounded tangential/into-surface rig-follow but removes its **outward normal component**, then adds the existing capped cast entry. Intentional push/release targets still use the original safety path; no finalization hook, body-force/velocity write or artificial adhesion object was added.
- Native branch selection prefers the same real settling palm/patch before incidental second-hand touches. Confirmed local handoffs still alternate hands.
- A failed gaze-directed transfer plan now offers a **verified local wood replant**, keeping the actual supporting palm. Candidate patches must make at least 8 cm spatial / 4 cm gaze-directed progress (scaled), have a useful normal, and pass existing bounded acquisition/path checks. No fabricated destination or target-free launch.
- Replant scans run at most once per 0.06 seconds; a found receiver target continues every frame rather than resetting between scans. An attempt ends after **0.35 seconds**, followed by a **0.15-second** planning retry delay. If no safe patch/route exists, real support remains held: this intentionally does **not** guarantee movement when geometry/gaze is infeasible.
- Failed climbing recovery retries the other palm only when the old palm no longer has compatible native support. Ordinary wall recovery/ownership remains on its accepted path.
- Unchanged compiled methods were compared against the user's accepted installed DLL: wall stroke construction, staged plants, plant search, wall/double-wall dispatch, final placement and wall/scaling math/cadence/handoff predicates. Shared idle holds and failed climbing recovery necessarily change contact input; actual accepted feel must still be retested. The earlier claim that tree fallback always picked the right hand was incorrect; that fallback already handles a left-only support and was left unchanged.

### Final artifact and verification

- [Release DLL](ClassLibrary6/bin/Release/net472/vynscastingmod.dll) installed with the game closed, after final checks. SHA-256 `6FD80FF06428112F2F8D4557D7E767BB989DA3B9C8D282EA04ABF4E7EACCD0AF`; report build ID `a92adf34f21d4bab968eb377fe4c2d4b`.
- [Previous accepted plugin backup](ClassLibrary6/scratch/installed_plugin_backups/vynscastingmod.dll.74c980a3927d4bb8b96e8b0f9454b8d9.backup), SHA-256 `32E288BB3D3EEED02AC8D66F4AB8C34090A7B4175DC2D05F8AC483A929BC47DC`. [Install receipt](ClassLibrary6/scratch/freeze_install.log) verifies backup/staged/installed bytes; offsets were already identical. Only plugin DLL/offsets handled, no game dependencies copied. No game launch or hot loading performed.
- Release and Debug each passed **19,092 contact-math/assembly assertions + 147 recorder assertions**; builds have **275 existing warnings and zero errors**. [Release build](ClassLibrary6/scratch/freeze_release_build.log), [movement checks](ClassLibrary6/scratch/freeze_release_contact.log), [recorder checks](ClassLibrary6/scratch/freeze_release_recorder.log); [Debug build](ClassLibrary6/scratch/freeze_debug_build.log), [movement checks](ClassLibrary6/scratch/freeze_debug_contact.log), [recorder checks](ClassLibrary6/scratch/freeze_debug_recorder.log). Natural-motion guard passes for eleven sources.
- New compiled fixtures exercise exact report drift/normal samples, opposing corridor faces, top support, 72/90/120 Hz, scales 0.5/1/2, bounded contact entry and progressive replant eligibility. Existing tests remain. One new fixture initially failed because PowerShell selected an integer `Math.Min` overload; explicitly typing zero as Single corrected the expectation calculation, with no tolerance/assertion weakening. All final checks reran after the last source repair.
- [Compiled accepted-method/artifact comparison](ClassLibrary6/scratch/freeze_artifact_verification.log) verifies installed baseline identity, unchanged methods and final build IDs/hashes. [Source review](ClassLibrary6/scratch/freeze_source_review.diff) limits production changes to ContactLocomotion and ContactStroke; no Plugin, Menu, diagnostics/schema or recorder change.
- **No Unity/headset runtime was available.** These tests do not simulate native collision/friction/finalization or prove sustained branching/actual freeze removal. No gameplay speedup, transfer success rate or total frame-cost improvement is claimed. Recorder's final Release synthetic paced benchmark was 0.0101 ms mean / 0.0439 ms max, worker report 1.12 ms, zero paced dropped jobs; this excludes Unity sampling and movement queries.

### Retest

Start Gorilla Tag with this installed Release. In private practice, first confirm ordinary walls still feel right, then test repeated scaling/double-wall handoffs, then branching separately. Save F8 immediately when an arm freezes and wait two seconds before copying. Describe intended mode and whether you turned/released. Verify the report build ID above. Look for support progressing beyond settling and local-replant/handoff states; a no-safe-route hold is still possible and is not a solved transfer. For a long lead-in, attach rolling trace JSONL files soon after the failure. Release B should restore normal tracking.

Older sections below describe historical builds, not current verification.

## Gameplay report follow-up: contact flicker and wall reset rollback (October 12, 2026 — previous installed build)

### Evidence from the supplied report

Report session `20261012T191258612Z-0367101e`, build `7b9e0e2d7d8c4a86b6496a6108fd668a`:

- At **366.731 / seq 16099**, left palm reports native contact on SmallTree `501648`. At **366.746 / seq 16100**, support settling holds that palm, the catch plan is cleared, and native contact disappears. Downward velocity increases from **-5.096 to -5.235 m/s**. This is a transient contact, not a settled landing.
- At **366.940 / seq 16114** and **366.968 / seq 16116**, travel intent is zero, yet the left requested palm is roughly half a meter below its last resolved pose. Guarded/consumed pulls still reach **0.15–0.20 m**, accompanied by solver-motion observations around **12 m/s upward and -6.5 m/s Z**. The hand was uncontacted before those solver passes, so the planted-contact guard did not cover that first collision. These are observed commands/corrections, not a measurement attributing every velocity change to one cause.
- The report then shows airborne motion, an underside rescue, loss of support and ground arrival. All supplied wall IDs/pair IDs are zero: this timeline does **not** establish the cause of wall/scaling stalls. Earlier header events at 364.871 and 365.356 precede the supplied frame window and cannot be reconstructed from their labels alone.

### Narrow repairs and rollback scope

- **Keep catch ownership through settling:** first-frame contact no longer clears the receiving plan. Clearance requires the same hand/collider/local patch and the existing 0.035-second native-contact settling threshold. Any observed post-solver support loss resets settling time; flickering samples cannot accumulate into a landing.
- **Restore native rig-follow for idle support:** the installed game's `FirstIteration` consumes controller motion relative to the last resolved palm. A fixed-world idle target removes the normal child-controller drift that can arrest incoming motion. Idle holds now carry measured inter-frame/pre-solver rig drift into hand input, capped at 14 scaled m/s and discarding teleport-sized drift. This is not a body-force/velocity write, but it changes contact input and is **not yet verified against native Unity traction/jump gain**. Intentional push/release commands remain on their guarded fixed-world path. Reports explicitly expose `trackingSupport` and `rigFollowOffset` so this input is not mistaken for a deliberate launch.
- **Bound passive first contact:** final zero-intent, uncontacted palm placement now sphere-sweeps and stops at the first hit plus capped cast-entry tolerance. This includes cosmetic/XR return paths, not only named catch helpers. Overlapping start poses hold rather than sweep through geometry. No claim that all possible collision impulses are eliminated.
- **Stop early wood scans stealing planted contacts:** opportunistic standing/automatic wood acquisition at the top of dispatch requires both hands to be clear of current/previous native contact.
- **Ordinary wall reset rollback:** compared the saved pre-reliability installed build [baseline DLL](ClassLibrary6/scratch/installed_plugin_backups/vynscastingmod.dll.7425c25f3dd64a13b26204454ae122f2.backup) and saved source. Ordinary stone walls now use direct projected reset, exact-collider support selection/reset, single projection with withdrawal on failure, and the earlier counter-stroke rather than adaptive plant searching/shortened-facet hold. This applies even when stone-wall pitch selects scaling. Tree climbing and double walls retain their separate staged acquisition. **This is a targeted rollback, not a byte-for-byte restoration of the entire old wall controller**: current red-versus-slippery classification, contact safety, and shared support fixes remain.
- **Double-wall face validation:** equal collider identity no longer bypasses the normal check. Opposing faces on one shared mesh cannot falsely confirm the other-side support; compatible nearby facets remain available to climbing. This repairs a deterministic bug, not a proven complete solution to scaling/double-wall ascent.
- No finalization hook was added. Inspection of the installed native `LateUpdate` showed that child-controller motion between first iteration and finalization is intentional; replaying fixed-world commands there would remove it.

### Verification and artifact

- Final [Release build/check log](ClassLibrary6/scratch/report_release_build.log) and [Debug log](ClassLibrary6/scratch/report_debug_build.log): **275 existing warnings, zero errors; 18,860 movement + 147 recorder assertions per configuration**. No assertions removed/weakened and no diagnostics suppressed. Natural-motion guard passes for 11 production sources.
- Added analytic sticky-support fixtures using the report's incoming velocity, resting/level/falling drift at scales 0.5/1/2 and 72/90/120 Hz, teleport rejection, first-hit acquisition bounds, same-mesh opposite-face rejection, settled-plan wiring and ordinary-wall/climbing isolation. These are compiled helper/assembly tests, **not a native collision simulation or a gameplay success rate**. Existing ideal climb fixtures likewise do not prove actual ascent.
- Recorder tests read actual UTF-8 reports and JSONL, including new support-tracking fields, retention/rotation/paste cap and I/O error handling. Release paced DTO capture: **0.0092 ms mean / 0.0483 ms maximum**, worker report **0.99 ms**, zero dropped jobs. Excludes Unity sampling and all movement physics queries; no headset performance claim.
- Release installed only after both final configurations passed; [install receipt](ClassLibrary6/scratch/report_install.log). [Current Release DLL](ClassLibrary6/bin/Release/net472/vynscastingmod.dll), SHA-256 `32E288BB3D3EEED02AC8D66F4AB8C34090A7B4175DC2D05F8AC483A929BC47DC`, report build ID `67950007fab34864afa03e143c307aea`. Final installed/build/fixture/offset hashes, check-log freshness and the previous-plugin backup were independently verified. [Previous installed plugin backup](ClassLibrary6/scratch/installed_plugin_backups/vynscastingmod.dll.179d2dc5b1e54f918a3dfca2f9940371.backup). Debug and Release installer fixtures remain workspace-only; real plugins use Release. No game dependency DLLs installed.
- Intermediate checks failed because temporary decompiler/source snapshots under scratch still had `.cs` extensions and were picked up by SDK compilation; renamed only these task-created diagnostic files to non-source extensions. A new PowerShell fixture also initially failed on unary vector negation; corrected its expression without changing the expected result. Final builds/checks above cover all repairs.
- **No running Unity/headset test was available.** Cannot verify actual support retention, backwards-launch elimination, ordinary wall feel, sustained climbing/double walls, clipboard interaction or total frame cost. This build is ready for a controlled retest, not a declaration that the gameplay problem is solved.

### Short private-practice retest (separate modes)

Restart Gorilla Tag. First test ordinary stone walls with branching disabled, then tree scaling and double walls separately. Save F8 promptly on a stall, wait two seconds and copy the report. Finally enable branching and repeat the failed catch; capture whether `trackingSupport` stays true during settling and whether the plan survives transient contact loss. State which mode you intended and whether you deliberately turned/released. Keep each run short so its failing wall/branch segment remains inside the report window; attach trace files for longer lead-in context.

Older sections below describe prior builds and their historical checks, not verification of this new behavior.

## Local failure recorder (October 12, 2026 — latest installed build)

### How to send a useful report

1. Restart Gorilla Tag to load the new [Release DLL](ClassLibrary6/bin/Release/net472/vynscastingmod.dll). The recorder is **on by default**; no mocap recording or extra button is needed. Hold **B** and use branching, ground, scaling or double walls as usual.
2. Reproduce the fault. Automatic heuristic incidents include three seconds before and one second after the trigger, limited by the 1,024-frame ring. Release B and wait about two seconds for the final one-second tail and background save. Continuing for a long time can move an earlier fault out of the final session timeline; use the timestamped incident report in that case.
3. Open the mod's **General** tab and click **Copy latest report**, then paste it into this conversation. **F8** or **Save problem report** manually saves the recent six seconds; wait a moment before copying. Mark promptly after a problem. Automatic and manual reports include a header, event times and selected before/after solver frames. Extremely busy reports are thinned to a 131,072-character cap; attachments may be easier than pasting a long report.
4. Alternatively press **Win+R**, enter `%LOCALAPPDATA%\AutoBranch\Diagnostics`, and open `latest-report.txt`. For an older failure use the corresponding `incident-<UTC>-<id>.txt`. The General tab displays the resolved local folder and write errors. If a write fails, the latest in-memory report can still be copied. Check that the report describes the fault before sharing.
5. If more detail is needed, attach `trace.jsonl`, `trace.1.jsonl` and `trace.2.jsonl` **soon after reproducing**; the older parts rotate. Describe what you wanted to do, what actually happened, and whether you deliberately changed gaze or released B. No upload occurs automatically.

### What is recorded

- Both hands: actual current/previous contact, sliding, real geometry collider ID/name/material (other player collider names excluded), surface point/normal, resolved palm, arm reach and remaining reach margin.
- Commands: last requested palm, post-placement-safety palm, actual consumption-time guarded palm, pre-solver contact/normal/palm, number of requests, both safety replacements, intent and transfer flag. `consumed=false` means there is no applied command, not a zero-position command. `bodyStep` is the commanded difference, not a measured body impulse. Intermediate requests are counted but only the last request and any blocked flags are retained per frame.
- Rig/head pose, gaze, actual rigidbody velocity and solver rig displacement velocity, frame time, mode/state/notice, wall side/recovery/stall state, transition collider and speed/toggle settings. An extra downward ground probe runs at most ten times per second while recording; ground-near is a ray observation, not native feet contact.
- Branch plan: source/destination collider, locked target, sampled catch point/normal/palm, arrival, launch intent, flight time, remaining deadline, push/lost-contact/support timing, release/replant/wrap state.
- Heuristics: abrupt backwards or sideways motion with stable heading, post-support fall/ground arrival, commanded stall, no-height-gain scaling, lost catch plan, overdue catch deadline, replaced unsafe command, long frame and controller exceptions. Exceptions include type and method stack, not message, local source paths or tokens.
- Each report/JSONL record includes schema version, UTC/session ID and the installed assembly module build ID so recordings can be matched to the code.

### Bounds, privacy and limits

- Every post-solver frame is retained in a **1,024-frame memory ring** (about 8.5 seconds at 120 Hz). Rolling JSONL uses roughly 20 Hz plus controller/contact transitions and exact heuristic frames. A report selects up to 40 evenly spaced frames plus 40 transitions and exact event frames; size thinning retains first/last/event frames under normal bounded detector load.
- Automatic incidents collect **3 seconds before / 1 second after**; manual/session reports include at most six seconds. Recurring identical events have a three-second cooldown; event reasons are capped at eight per automatic incident. A brief session or plugin disable may yield less history/tail. JSONL provides longer context only until it rotates.
- File I/O, JSON formatting, rotation and reports run on one background worker with a bounded **eight-job queue**. Defaults retain three **4 MiB** trace files, **12** incident text files plus `latest-report.txt`, with a maximum 131,072 characters per report. Only generated trace/incident files inside this recorder's folder rotate; unrelated files are untouched. Disk use is approximately 12 MiB plus bounded reports; UTF-8 bytes can exceed the character count. Disk overload can drop jobs; `droppedJobs` and write failures are reported, not hidden. A forced game/process termination may lose queued/unflushed recent data.
- Local only: no network transport, account names, player identities, room codes, chat or authentication/session data. World positions, geometry names and motion timing are included; review before pasting. The recorder can be disabled in the General tab. It observes existing movement commands and does not change propulsion, selection, handoff or catch policy.
- **Not literally every game fault:** the recorder cannot see all Unity collision impulses, other mods' internals or headset tracking internals. It labels suspected symptoms, not proven causes. Intentional movement/gravity may trigger a heuristic; missed symptoms can be marked manually. No automatic repair, no route-success guarantee and no headset performance claim.

### Verification

- Final Release and Debug: **275 warnings, zero errors**, **18,738 existing contact assertions** plus **145 recorder assertions per configuration**. Release is installed in the real plugins directory; Debug is installed only to a workspace fixture. [Release log](ClassLibrary6/scratch/recorder_install_build.log) · [Debug log](ClassLibrary6/scratch/recorder_debug_build.log).
- Tests invoke the compiled recorder, inspect actual UTF-8 reports and parse real JSONL, simulate backwards/sideways/fall/ground arrival/stall/scaling/missed catch/deadline/guard/long-frame/gaze reversal/early exception/manual save, verify trigger and post-event preservation under long names, ring cap, rotation, retention and error reporting. Compiled-hook checks cover enable/disable, post-solver capture, placement/consumption hooks, F8 and clipboard wiring. The build runs both regression scripts before installation; no assertions were weakened or skipped. Initial fixture failure was PowerShell nested value-type writes modifying copies; corrected fixture assignments and reran all checks.
- Release paced 120 Hz / 240 synthetic frames: **0.0087 ms mean / 0.0524 ms max capture**, **1.37 ms report formatting on worker**, zero dropped jobs. An unpaced 20,000-frame overload test exercised bounded backpressure and reported 188 dropped jobs. These measurements exclude Unity snapshot/property queries, garbage-collector behavior in-game and headset timing. [Synthetic report example](ClassLibrary6/scratch/recorder_fixture_2baa6790fac74fd68b036b5713435219/backwards/latest-report.txt) (not real gameplay).
- Final Release SHA-256: `CAE77FB03370826804FED11C93445ADDCE1BC7C2F02B1B3FB14B1C0E44DFE753`. Installed DLL bytes, branch offsets, Debug fixture and pre-task installed-DLL backup match. [Pre-task DLL backup](ClassLibrary6/scratch/installed_plugin_backups/vynscastingmod.dll.55fc02cac1314e5dbc8e8238710ef218.backup).
- Contact-only guard passes for eleven source files. No new packages/services were added; uses existing Newtonsoft.Json and .NET threading/files. Client change hooks are unsupported here, so project checks were run directly. **No Unity/headset test or actual GUI clipboard click was available.** Real in-game capture, clipboard usability, detector usefulness and full snapshot frame cost remain to verify on the next playtest.

## Sustained catch staging and climbing handoffs (October 12, 2026 — latest installed build)

Feedback: ordinary wall movement works, but scaling/double walls stall and branching falls after one or two hits. This pass repairs specific controller transitions; it does **not** establish successful sustained gameplay.

### Causes found and repairs

- **Airborne catcher reset:** once a transfer released, out-of-reach catches fell through to XR controller poses instead of continuing the prepositioned receiving hand. The release and flight paths now preserve collision-clear, reach-limited staging while measured momentum has an upcoming catch window. If staging cannot work, nearby real-wood rescue remains available. Failed catch fallback uses contact-safe withdrawals, not an XR overwrite while still planted.
- **Premature target timeout:** commitment expired 0.8 seconds after planning, including the supporting push. Release now starts a deadline covering the measured catch time plus 0.25 seconds. Drops and ground launches get their own release deadlines. Expiry happens before staging returns so it cannot become an endless stale-target loop.
- **Arrival ownership:** confirmed destination contact ends the old release animation even if the source still reports last-frame collision. Real shortfall wood landings can become the next support; only the still-departing source palm is excluded. Settling and new planning resume on actual contact. The early flight dispatcher is gated on a released catch, not merely a plan, so unstarted ground launches keep their acquisition/push path.
- **Candidate-order bias:** the fallback previously exhausted its eight-candidate budget on the first qualifying offsets. It now ranks all nearby direction-compatible offsets plus a local real-geometry proposal, then physics-plans at most eight distinct candidates. Surface sampling, native speed cap, exact-gaze intent, and flight-corridor requirements remain intact. No blind launch or fabricated flight was added.
- **Climbing reset paths:** free palms lift parallel to the surface in checked clear space before a bounded normal plant. Previously a diagonal path toward a high patch could hit the old low patch first. Scaling/double walls stage the free palm during the supporting push and request handoff before absolute reach exhaustion. During climbing recovery the low palm holds instead of continuing a reach-exhausting downstroke. Handoff still requires native receiving contact.
- **Double-wall continuity:** preserve the measured corridor axis even when gaze rotates and no palm currently confirms a side. Each palm has an independent throttled plant cache, avoiding opposing-side cache invalidation. Existing wall/branch propulsion math, activation button, toggles, sliders, and contact-only body-movement guard are unchanged. Wall-run reset timing remains on its old path; shared wall acquisition now uses staged entry.
- **Not a full route planner:** the multi-node route line is still approximate gaze-selected guidance, not a certified multi-hop path. Execution verifies one transfer at a time. Long routes, catch success, curved-tree traction, and ascent speed remain headset acceptance work; no learning system, no-fall guarantee, or measured speedup is claimed.

### Final verification

- Release/default real-plugin build: **275 warnings, zero errors; 18,738 assertions passed**. [Build/install log](ClassLibrary6/scratch/sustained_install_build.log).
- Debug/default installer pointed at a workspace-only fixture: **275 warnings, zero errors; the same 18,738 assertions passed**. [Debug log](ClassLibrary6/scratch/sustained_debug_build.log). The real plugins folder remains on Release.
- Contact-only guard: passed for nine source files. Assertions include the existing wall math, twelve synthetic consecutive catch-staging transfers, twenty-four idealized single/double-wall strokes, 72/90/120 Hz, scales 0.5/1/2, candidate ordering, and compiled production dispatch wiring. **These are math/assembly fixtures without Unity collision, friction, or native jump dynamics; they do not prove successful gameplay.**
- Final source review caught an early-dispatch ground-launch conflict; production release gating was corrected and both final builds/checks rerun. Final build/regression checks passed without removing/weakening existing assertions or suppressing diagnostics. Configured file-change hooks are unsupported on this host; project build checks were used directly. Repository-wide `git diff --check` for the already-modified Plugin file failed (exit 2) on pre-existing trailing whitespace outside this task's edits; those unrelated hunks were left unchanged. [Whitespace report](ClassLibrary6/scratch/sustained_whitespace_check.log).
- [Release DLL](ClassLibrary6/bin/Release/net472/vynscastingmod.dll) installed to `C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag\BepInEx\plugins\vynscastingmod.dll`. SHA-256: `D7BC055E7C4862C4F7750203F307C11E4D0F03EEAD9C674F9416C33A9261A9D8`.
- Built/installed Release bytes, Debug fixture bytes, installed branch offsets, source freshness, and the prior installed DLL backup were independently checked. [Previous DLL backup](ClassLibrary6/scratch/installed_plugin_backups/vynscastingmod.dll.e70ceb7ea49644639aaa0af4d163aad9.backup). No Unity/game dependency DLLs were installed.

### Headset acceptance still required

No Gorilla Tag/headset process was running and no automated Unity/headset interface is available. Test privately: (1) ordinary wall run unchanged; (2) at least twenty alternating scaling/double-wall strokes, rotating gaze along the corridor; (3) ten or more consecutive branch transfers including narrow tops, shared tree colliders, a long flight, and shortfall wood landing; (4) ground entry and activation release. Capture hands/body plus the displayed controller state when it fails. Measure ascent/transfer success and frame cost in-game before claiming an improvement. Red-wall identity retains the prior explicit-name limitation.

## Reliability-first branching and wall/tree continuity (October 12, 2026 — previous installed build)

User feedback: the wall motion is now good; ordinary slippery surfaces trigger slip-slap too early, branch transfers frequently fall/reverse, and tree ascent stalls. This pass preserves the working down/back wall stroke math and changes surface selection, recovery and release policy.

### Changes

- **Red-wall identity is separate from slipperiness.** Removed slide percentage, slippery material, surface override index, altitude, and broad pit/rim/canyon guesses. Only explicit red-wall/crimson-wall collider/ancestor/material names trigger the short slip-slap cadence. Ordinary sliding walls retain their real support while the next palm acquires rather than being forcibly released after 0.06 seconds. Native slippery traction remains unchanged.
- **Wall continuity at bumps/seams:** mesh steps shorten on their original line before rejecting a facet; a failed confirmed projection holds support instead of withdrawing it. A throttled 12-ray local patch finds real reachable plants on nearby compatible facets/colliders, with palm-path checks. Handoffs and controller continuity accept adjacent confirmed wall contacts; collider changes alone do not restart the rhythm. The local plane still owns the down/back stroke, and handoffs still require actual contact.
- **Tree scaling:** tilted trunk faces up to absolute normal Y < 0.7 remain in the explicit steep-up climbing path, preventing a climb-to-branch mode flip. New plants target a head/torso-relative patch rather than the exhausted low palm, leaving room for the next downstroke. No two simultaneous forced pulls, deep pressure or body-force assistance was added. Near-straight-up gaze is still required for tree scaling.
- **Basic branching first:** removed the no-destination directional launch fallback. No safe receiving surface means retain support and retry, not leap into a gap. Release checks require a plan, directed actual departure, a usable flight/catch corridor and a collision-clear receiving-hand route. Ground launches also stage the free catcher and verify its route before intentionally releasing support. Existing necessary underside reaches remain; no new fakeouts/tricks were added.
- **Gaze-controlled transfers:** the transfer solver searches speed/time along exact gaze instead of rotating launch toward a minimum-speed marker solution. It aims head arrival to the free side of the catch palm. Gravity bends the resulting flight; an infeasible exact-gaze catch keeps support. Pure-up launches can use arm reach to catch slightly off-center limbs without demanding fabricated horizontal velocity. Turning while contact exists replans; midair momentum is not artificially steered.
- **Backwards-feeling catches:** reject high-speed catches on horizontally front-facing obstacle normals. Top/side/with-motion catches remain allowed. Catch recovery withdraws the old palm rather than resetting it toward its real controller while still planted. A brief 0.10-second post-catch settling interval precedes the next hit. Existing guards continue to reject deliberate reverse/downward-up-gaze hand commands; collision impulses cannot be made impossible.
- **Receiving surfaces and rescue:** a nine-ray gaze-local geometry search can find nearby branch/wood support without an exact marker; existing wooden structures may be receiving surfaces. Missing a planned catch no longer blocks automatic reachable-wood rescue until a two-second timeout: descending flight can scan for real nearby wood, and failed target commitment expires after 0.8 seconds. Rescue may hold a surface below/behind gaze to arrest a fall, but does not propel backwards or fabricate flight.
- These are deterministic local geometry/feedback controls, **not imitation or reinforcement learning**. Runtime scans are bounded/throttled; actual frame cost is not measured. No claim of a no-fall full-map wall lap, never-stuck branching or faster ascent without headset measurements.

### Verification and installed artifact

- Final Release build/default real plugin installation: **zero errors, 275 warnings; 5,061 compiled assertions passed**. [Release log](ClassLibrary6/scratch/reliability_routes_build.log).
- Final Debug build/default installer to an isolated workspace fixture: **zero errors, 275 warnings; the same 5,061 assertions passed**. [Debug log](ClassLibrary6/scratch/routes_debug_build.log). The real plugins folder remains on Release.
- Contact-only guard passed for all nine source files. Tests cover existing wall stroke math at 72/90/120 Hz and scales 0.5/1/2, compiled entrypoints, red/slippy separation, support retention, receiving-route conjunction, horizontally braking catch rejection, exact-gaze catch math and vertical off-center catch acceptance. These are **command-math/assembly tests, not Unity collision/headset tests**.
- An intermediate exact-gaze test failed because the production solver initially aimed the head at the palm center, violating free-side clearance on a pure upward catch. Corrected the production arrival computation to the free side; reran all checks without weakening/removing that assertion. Two old wiring assertions were updated because the requested reliability-first policy deliberately removes the previously permitted no-catch launch, not to suppress a failure.
- [Release DLL](ClassLibrary6/bin/Release/net472/vynscastingmod.dll), installed at `C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag\BepInEx\plugins\vynscastingmod.dll`.
- Built/installed SHA-256: `961E120FE8C34C9C04431DE2AE6006C1E91E8DEB1F7097FD82B9F3EB5833CD73`. Automatic builds install by default after regression checks; no Unity/game dependencies are copied. Prior installed versions were backed up, including the pre-task build: [pre-task backup](ClassLibrary6/scratch/installed_plugin_backups/vynscastingmod.dll.e4b849a6870c4141b623032cf5e95dd1.backup).

### Remaining acceptance checks

- **Red-wall recognition is not proven in the game.** The saved map dump names ordinary `pit upper slippery wall` / `pit lower slippery wall`, but contains no explicit red-wall identity; renderer colors in that dump are not usable evidence. The new classifier deliberately fails closed rather than guessing high/slippery means red. If the actual red surface uses a different name, capture its collider/material identity before adjusting the mapping.
- No Unity/headset execution was available. Test actual red-wall versus slippy transition, a full perimeter lap across bumps/seams, standard/double/slippy walls, near-straight-up curved-tree ascent, top/side/under branch catches, grounded entry, gaze reversals and activation release. Measure gained height/transfer success and retain BepInEx logs plus hands/body/state video.
- Natural traction, arm reach, native launch caps, solid geometry and gravity can still make routes impossible. A successful build cannot prove no falls, no backwards collision impulses, never getting stuck, complete map traversal or improved speed. Reliability-first holds may pause when there is no feasible gaze-directed catch; that is intentional rather than an unverified blind launch.

## Upward hits, branch faces and single-arm ground launches (October 12, 2026 — previous pass)

This section supersedes the older artifact hashes/counts below. The reported headset failures motivated the repair; local assertions are not proof of gameplay success.

### Repairs

- Upward gaze now rejects negative vertical travel even when horizontal direction and total dot product agree. Downward gaze rejects opposite upward propulsion. Directional launch projection uses that same check; a newly opposing underside aborts the active stroke before its upward component can be erased.
- Tangential side-branch hits now include the bounded native sphere-shrink cast-entry gap. For outward launches, this entry follows launch intent to avoid unrelated sideways deflection. Both final placement guards allow only the existing capped tolerance, not arbitrary adhesion/ejection. Side contacts can lift without requiring a top marker; top/side/sloped contact targets are exercised in compiled fixtures.
- Branch surface resolution samples front/back as well as top/bottom/left/right and favors head-accessible faces instead of always preferring the top. Reachable handoffs do not stop upward propulsion on a face opposing the requested lift. Top wraps search a two-dimensional patch; stalled replants inspect a local patch on actual wood for useful alternate contact.
- Mesh-verified branch steps halve up to six times at narrow tips/facet seams, retaining the original stroke direction and scaling the normal launch component proportionately. A miss still retains support/replans; it does not invent a successful hit.
- Near-straight-up scaling produces vertical surface-tangent downstrokes without lateral gaze noise. Wall planting uses the existing bounded first-hit sphere approach instead of a mesh-point snap. Recovery checks last-frame contact as well as current contact before returning up. Automatic wood reaches cannot overwrite an active wall controller.
- Ground-to-branch attempts now prefer a geometry-planned **single-arm downward/down-back launch** from actual ground. The other arm releases; the active stroke ramps with native gain compensation, respects reach, and checks measured departure before the catch. Pure overhead plans produce a straight-down palm command; diagonal plans depend on relative target placement. Acquisition/lost contact/timeout cancels or hands off to the real catch instead of air propulsion.
- Activation button, toggles, speed sliders and contact-only body-movement policy are unchanged. Intended gaze-directed outward/sideways branch launches remain permitted. No reachable support or clear feasible trajectory means no artificial flight. An underside cannot universally launch upward through solid wood: it still needs accessible side/top leverage or a clear reach-around.

### Final verification and installation

- Release build plus automatic real plugins installation: **zero errors, 275 warnings; 4,963 compiled regression assertions passed**. [Release build/install log](ClassLibrary6/scratch/lift_repair_build.log).
- Debug build plus automatic installation to an isolated workspace fixture: **zero errors, 275 warnings; the same 4,963 assertions passed**. [Debug build/install log](ClassLibrary6/scratch/lift_debug_build.log). Real game plugins remain on Release.
- Contact-only guard passed for nine source files. Installed native solver signatures/collision shrink/gain checks passed. Coverage includes 72/90/120 Hz, scales 0.5/1/2, top/side/sloped bark, opposite-pitch rejection, wall downstrokes, ground launch vectors and production compiled wiring. No assertions were removed or weakened.
- First build compiled but failed on a new PowerShell fixture's unparenthesized vector expressions in an array. Correcting the fixture syntax resolved it; final checks were rerun. A one-off probe also failed to load the pre-build DLL and a diagnostic script initially lacked the process-scoped execution flag; neither was counted as a pass. During the closing artifact check the workspace Release DLL had disappeared while the installed plugin remained intact; the cause was not established (no matching Defender events). A final Release rebuild restored the workspace artifact, reran all 4,963 assertions, and confirmed identical installed/build bytes.
- Installed at `C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag\BepInEx\plugins\vynscastingmod.dll`. [Release artifact](ClassLibrary6/bin/Release/net472/vynscastingmod.dll).
- Final built/installed SHA-256: `D2C01BBCBFA6BE5D87D134301B3494185E937A6A5FF71E3CB043F024DD3B9657`. DLL source freshness, installed offsets, Debug fixture hashes and default Debug/Release install wiring were checked. The immediately preceding installed DLL was backed up and verified: [backup](ClassLibrary6/scratch/installed_plugin_backups/vynscastingmod.dll.7425c25f3dd64a13b26204454ae122f2.backup). A backup of the pre-task installed DLL is retained by the first successful install; see its receipt in the earlier local logs/backups.
- **No Unity/headset execution was available.** Actual height gained, unintended downward collisions, wall retention, branch hit/catch success, motion smoothness and runtime frame cost remain unverified. No speedup, universal any-face launch, no-fall/no-stuck guarantee or physical collision-immunity claim.

### Focused private-practice retest

1. Look up from top, side, tilted bark and narrow branch tips. Record hands/body/state: a commanded upward push must not become a downward planted reset. Try moderate up and straight up separately.
2. Look along and away from the branch, including sideways travel: confirm intended hit-off direction and distinguish deliberate launch from unwanted collision ejection.
3. Look almost straight up at a tree/wall: downward contact stroke, separated upward recovery, measurable gained height rather than vibrating palms. Repeat double/slippery walls; native slipperiness remains a limit.
4. From ground, target a branch directly overhead and then diagonally offset: one active arm should push down/down-back, the other should release, followed by the real catching hand. Out-of-range/obstructed branches must not cause midair propulsion.
5. Test gaze changes and activation release; verify normal controller tracking returns. Supply a short hands/body/state recording if stalls or downward impacts persist.

## Automatic contact, directional wood hits, and default installation (October 12, 2026 — previous pass)

The user explicitly chose **automatic contact**, not a no-contact/midair-assist mode. Hands find and touch actual reachable wood automatically; the game's solver still owns propulsion.

### Behavior

- A throttled 26-ray nearby scan checks wood above/below/beside/behind gaze and both real hand reaches. Support selection does not require staring at that branch or a destination marker. Clear palm paths and native collision confirmation remain mandatory. Each acquisition has a 0.28-second attempt budget; failed local points cool down for 0.45 seconds so one obstructed reach cannot monopolize the controller.
- Existing feasible branch-to-branch plans remain preferred. When no plan works, a directional hit can use actual wood to travel with gaze without an exact next-branch aim. It has a bounded native speed, supporting-normal compatibility and an immediate head-sphere flight check. Release requires measured directed outgoing velocity, not just a timer. This **deliberately permits leaving support without a guaranteed destination** to honor target-free travel; falls remain possible.
- A level directional hit includes modest lift. A top contact supports pure upward hit-down motion without a route marker. Downward intent from a top is a short-corridor-checked gravity release rather than forcing the body through wood. An underside still needs a reachable, clear around-edge top acquisition before upward propulsion. No reachable wood means no artificial flight.
- Tree/trunk side contact normally uses branch hit-off logic. Tree scaling is reserved for normalized gaze Y >= 0.94 (about 70 degrees upward), with the existing wall toggle enabled. A requested trajectory into the trunk is rejected if projecting onto its support plane would turn it sideways/backward; it does not secretly climb instead.
- Wood hit stalls and hard facet changes try a bounded other-palm support replant, retaining actual support until native receiving contact. Failed attempts reset/retry rather than asserting successful movement. Wall pushes also reject sharp changed facets (normal dot < 0.985) before sweeping the old plane across a seam. Native sliding-wall contacts use brief skims and release/acquire instead of pretending they have a static friction latch. No fixed half-second friction constant was assumed.
- After a deliberate release, only automatic reacquisition of that same local wood point is briefly deferred (0.12 seconds). Actual native hand contacts are not blacklisted. This prevents the new auto-reach from immediately grabbing the source and canceling the hit.
- No imitation/reinforcement learning was added. These are deterministic geometry/feedback controls. No promise of never getting stuck, no backwards physical collision impulses, no falls, or higher-than-human skill.

### Automatic build/install default

- [ClassLibrary6.csproj](ClassLibrary6/ClassLibrary6.csproj) now installs on successful **Debug and Release** builds by default. Regression checks run before copying. Design-time builds do not install. Opt out only for diagnostic builds with `-p:InstallToPlugins=false`; change destination with `-p:PluginsDirectory=...`.
- [deploy_to_plugins.ps1](ClassLibrary6/deploy_to_plugins.ps1) uses the same single build/install path. It refuses replacement while Gorilla Tag is running, validates source files, backs up changed installed files, stages and verifies the copy, atomically replaces it, and verifies final SHA-256. Matching files skip redundant backups. It copies only the plugin DLL and branch offsets, not game dependencies.
- Fixed interrupted installer testing: Windows PowerShell converted `$null` to an invalid empty backup path in `File.Replace`; explicit `[NullString]::Value` fixes it. Fixture replacement/first install, DLL/JSON backups, hashes, idempotency, missing-source refusal and running-game refusal passed.

### Verified and installed

- Real default Release build/install passed: **zero errors, 275 warnings** on compilation; **3,833 compiled regression assertions passed**; contact-only guard passed for nine sources. [Build/install log](ClassLibrary6/scratch/automatic_install_build.log).
- Debug automatic installation passed to an isolated workspace fixture with the same 3,833 assertions, leaving real plugins on Release. Its first test was blocked by inherited ZIP download markers on existing Debug dependency DLLs; removing those markers from local Debug output only resolved the load failure. No check was skipped or assertion weakened. [Debug log](ClassLibrary6/scratch/debug_install_build.log).
- Installed path: `C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag\BepInEx\plugins\vynscastingmod.dll`.
- Built/installed DLL SHA-256: `E9E711437BBF0296333938984CBC191352F9A54C29A2B9417FFAD898F3235E36`. [Build artifact](ClassLibrary6/bin/Release/net472/vynscastingmod.dll).
- Previous installed DLL: [backup](ClassLibrary6/scratch/installed_plugin_backups/vynscastingmod.dll.b4e73e85331f4ed9b8a2db39cbb537f3.backup). Branch-offset source/installed hashes also match; offsets were already identical and did not need replacing.
- DLL source freshness and edited-line whitespace checks passed. Gorilla Tag was closed at installation. **No Unity/headset gameplay interface was available**: actual ascent, directional hit/catch success, seam retention, slip response, frame cost and comfort remain unverified. No measured gameplay speedup is claimed.

### Private-practice acceptance

1. Activate with reachable wood beside/below/behind you while looking along travel rather than at the support. Confirm autonomous palm approach, real touch, then a directional hit; no contact means no flight.
2. Tree side: level/moderately up gaze should hit-off, not climb; near-straight-up should select scaling. Aim into a trunk and confirm no backward shove or hidden climb. Turn around it across facet seams.
3. Top branch: pure up should command a downward palm hit; down should release into a clear immediate corridor. Under a branch: upward movement still requires the real top reach-around. Record unreachable cases rather than treating empty air as support.
4. Test repeated stalls/reach edges and confirm an actual alternate palm attempt, then repeat walls/double/slippy contacts. Record state, hands/body and BepInEx errors together. Target-free hits can lead into gaps: this is not a safe-landing guarantee.


## Activation kick and hit-off timing follow-up (October 12, 2026 — newest)

The user reports being knocked off when activating atop a branch, wrong-direction departures, and hits that occur too early/late. Earlier local checks did not establish in-game landing consistency or human-level performance.

### Changes in this pass

- Activation clears stale stroke, destination, cooldown and departure feedback. An already touching hand settles on real native contact (`isColliding` plus `wasColliding`, at least 0.035 seconds) before ordinary launch planning. A ray-verified branch beneath the head proposes a bounded support reach when neither hand is touching; the ray itself never counts as a branch hit.
- First-contact and catch commands advance at bounded speed and stop at the actual palm sphere-cast hit plus only the small cast-entry tolerance. They do not command a whole mesh-distance/palm-radius correction past initial collision. A wrong collider/obstructed path is rejected. Ground-to-branch acquisition uses the same helper.
- The actual headset-ray bark hit takes priority over approximate route nodes. Contacted gaze scans originate at the head, not the planted hand. When that specific visible target is infeasible, retain support instead of silently choosing another branch. Geometry/reach/gravity/native speed still constrain what is possible; exact camera-ray motion is not a physical ballistic promise.
- Removed the ordinary untargeted upward top-push fallback. Only the dedicated confirmed underside-to-top reach maneuver may start the existing top-only pull.
- Branch hand counter-motion ramps over 0.09 seconds with bounded acceleration and compensates the installed native jump multiplier, surface extra-velocity factor and native scale adjustment. These are read-only native calls; there are no body velocity writes, force injection, fabricated platforms or physics-state patches.
- Inspected installed `StoreVelocities` and native `LateUpdate`: native launches use averaged rig velocity with jump/scale multipliers. Flight release now reads the measured native outgoing Rigidbody velocity, separately from contact-driven rig displacement. Contact feedback uses rig translation rather than headset bob/pitch.
- Release requires an on-target horizontal departure (dot at least 0.98), clear flight corridor, a 0.06-second predicted catch window and receiving-hand travel lead time. Removed the blanket 0.07-second minimum-push gate: real usable flight, not an animation timer, determines release. A fast one-sample pass is rejected.
- The release phase stays active until native current/previous contact actually clears instead of ending at an arbitrary 0.08-second timer. Its committed catch survives gaze changes during release/flight.
- Gaze reversal while supported stops/replans the push without intentionally dropping support. A blocked unsafe branch command retains a bounded legal hold when reachable, rather than making safety refusal itself a withdrawal. Removed the 0.15-second last-contact blacklist that could ignore the only support after an aborted stroke. Ordinary branch handling no longer leaves a native support uncommanded behind a vault cooldown.

### Final local verification

- Release build: **zero errors, 275 warnings**, not suppressed. [Build log](ClassLibrary6/scratch/activation_build.log).
- **3,516 compiled assertions passed**: earlier fixtures plus activation overshoot bounds, native support settling, gain-compensated ramp direction/acceleration at 72/90/120 Hz and scales 0.5/1/2, early/late/too-short catch windows, precise departure rejection, compiled support-first wiring and installed native gain-method interfaces. [Regression log](ClassLibrary6/scratch/activation_checks.log).
- Contact-only guard passed for nine source files. DLL freshness and added-line whitespace checks passed. Python was unavailable for the whitespace helper; the equivalent PowerShell check passed instead.
- Artifact: [vynscastingmod.dll](ClassLibrary6/bin/Release/net472/vynscastingmod.dll), 184,832 bytes. SHA-256: `25AAE669BD794EB13DBECB9BAEDE0D7F9184992BB7A0A66B4C716777E86560F8`.
- **Not installed.** The installed plugin still has SHA-256 `A8C49542C4E5B7B8498B611B96FEC0B25AB88563A2379A1259344DD09A22F41C` as checked after this build.
- **No Unity/headset interface was available for runtime testing.** Actual activation impulses, native gain/traction, handoff timing, transfer success, frame cost and comfort remain unverified. No claim of outperforming humans, exact gaze-vector travel or never falling. Passing command/assembly fixtures are not a physics playtest.

### Next private-practice acceptance

1. Activate while atop the same branch with one/two/no palms touching. Look level, steeply up/down, left/right. Verify initial support acquisition/settling, then a deliberate target-directed hit rather than an activation kick. Release and reactivate on that same branch to test stale-state cleanup.
2. Aim directly at narrow reachable branch bark, including branches sharing one tree collider. Verify that specific destination is selected; an infeasible target must retain support rather than launch to a different limb.
3. Record early/late cases with hands/body/state together: short and long gaps, fast incoming momentum, gaze reversal and reach-edge failure. Confirm a prepared receiving hand, usable catch window and real support clearance.
4. Repeat ground entry, overhead reach, walls and double walls for regressions. Check BepInEx errors and measure dense-canopy frame cost. Compare repeated same-route completion rate before making quality/performance claims.


## Wall vibration and geometry-aware branch flow (October 12, 2026 — current)

This section supersedes earlier timer-based release and smaller cast-tolerance behavior. The user's headset report remains evidence that the earlier builds did not establish useful wall travel.

### Implemented

- Inspected the installed Steam game's native `FirstIteration`, `FinalizeHandPosition`, `CollisionsSphereCast` and `MaxSphereSizeForNoOverlap`. Native casts shrink the sphere by 0.995 and can shrink further on overlap retries. Cast-entry tolerance now accounts for that gap: `min(radius * 0.025 + 0.00025 * scale, 0.002 * scale)`. This is bounded, speed-independent hand input, not a body force or guaranteed traction fix.
- Wall/tree/double-wall recovery now distinguishes native contact from a useful commanded step. A contacted palm at exhausted reach starts alternate-support acquisition even when the step is zero. No directed travel for 0.18 seconds, completed travel, or a 0.4-second stroke also initiates recovery. A destination palm must actually collide before switching support.
- Idle support uses only the same bounded normal cast-entry tolerance, with zero tangential command. Initial placement and consumption-time guards permit exactly that hold; deeper compression, sideways holds and reverse resets remain rejected. Initial reach correction shortens a contacting stroke along its own line before safety checks instead of radial dragging.
- Transfer destinations resolve to actual collider hits with a fixed point, normal, palm and head-arrival envelope, not just offset centers. The same sampled surface is retained across replans and catch execution. Head arrival must be within 80% of real hand reach and on the surface's accessible side.
- Try alternate ballistic angles within the native speed limit. Sweep the head sphere along each tested gravity arc against all locomotion geometry, including wood. Expensive planning is bounded to seven arcs per candidate and eight fallback candidates, with 0.08-second contacted replans and 0.15-second failed-plan retries. These are bounds, not measured Unity frame-time results. This checks head clearance, not a complete articulated-body simulation.
- Release checks actual observed contact-driven travel against the sampled catch envelope and a clear predicted flight path. A completed timer, light tap, mesh edge or stalled stroke no longer authorizes a blind launch. Stalls retain real support and replan. A top pull with no destination gains travel but retains support at its end rather than deliberately launching into empty canopy.
- The free catching hand prepositions during the hit in collision-clear space without adding a second planted anchor. Catches stage outside the locked surface and plant with a sphere cast that must hit that exact collider near the intended point. Same-tree/last-frame old contact releases before reaching to another limb.
- Gaze replans while pushing, but a geometry-planned airborne catch stays committed until actual arrival instead of moving the catch away from existing momentum. No midair steering force is added.
- Close up/down destinations can use support-preserving direct handoffs before the distant-drop path. Downward transfers require a mesh-sampled lower catch and clear falling trajectory; otherwise support remains. Upward top contact commands a real downward palm stroke. Existing underside-to-top collision-checked reach remains active.
- Ground-to-branch/wall transition holds the support hand's native resolved position rather than continually replanting a fixed compressed point. The branch-transition completion no longer overwrites the commands from underside wraps or direct handoffs.

### Final local checks

- Release build passed: **zero errors, 275 warnings**. No suppressions. [Build log](ClassLibrary6/scratch/flow_build.log).
- **2,929 compiled regression assertions passed**, including cast shrink/tolerance, zero-step wall recovery, precise surface-side arrival, alternate angles, up-route downward palm commands, support holds, catch staging and compiled native hook interfaces. [Check log](ClassLibrary6/scratch/flow_checks.log).
- Contact-only guard passed for nine source files: no player velocity assignments, added body forces or fabricated supports.
- Final DLL newer than edited source files. Artifact: [vynscastingmod.dll](ClassLibrary6/bin/Release/net472/vynscastingmod.dll).
- SHA-256: `D1FCBD582F86DFF57E9B3D2B1F9337ACEA630A909368C1BB0DF077AAF04B76CE`.
- **Not installed by this pass.** Previous installation is unchanged. No Unity/headset runtime test was available. In-game hook registration, wall ascent, narrow catches, route completion, comfort and physics-query frame cost remain unverified. No success-rate or speedup claim; no guarantee of never falling or avoiding tags. This is single-transfer geometry validation, not a complete multi-hop route optimizer.

### Required private-practice checks

1. Walls, tree trunks and double walls: record hands/body/state together; verify actual height gain rather than vibration, particularly at reach edges and during support handoffs. Repeat shallow/up/side/down gaze and slippery surfaces.
2. Branch A → B → C: short and longer gaps, narrow tips, shared-tree colliders, curved bark and obstacles. Verify a precise prepared catch, real destination collision, and no timer-only release when a route is unreachable.
3. Look steeply up: top contacts should show downward palm commands and useful rig gain; underside contacts must reach around wood before pulling. Look down: close limbs should hand off; distant drops should require a clear reachable falling corridor.
4. Ground entry: preserve real ground support while the receiving palm reaches, then give the confirmed surface controller ownership. Check that top-reach/direct-handoff commands aren't replaced.
5. Reverse gaze during contact and flight; flight retains its reachable commitment without pretending to alter momentum. Release activation/disable features and verify normal VR tracking returns. Measure frame cost in dense canopy before claiming performance.


## Stalled walls, underside-to-top reach and gaze steering (latest build, October 11, 2026)

The user reports wall contact without movement, improving branch transfers but persistent backward/sideways kicks, and requests reaching around an overhead branch onto its top. Previous math passes did not establish actual wall propulsion.

### Changes

- Wall and branch mesh rays validate contact without letting a shifted mesh projection change the intended local-plane counter-stroke. Contact strokes shorten along their original line at reach edges rather than radial clamping or immediate release. The consumption-time hook applies the same reach-direction rule.
- Wall switching uses actual head travel along the requested direction rather than treating a contact timer as achieved propulsion. Reach exhaustion or a genuine stall starts the alternate-hand acquisition. Missing handoffs retry after a bounded interval instead of cycling indefinitely in a stationary recovery. State text now shows actual stroke travel in meters and distinguishes consumption-time blocked commands from native traction/reach stalls.
- Last-frame native `wasColliding` also participates in command safety and release, matching the native solver's transition behavior. Backward recovery during the contact-clear transition cannot silently bypass the guard.
- Upward gaze from a native branch underside starts a dedicated reach-around sequence. The other hand is withdrawn, moves below/outside the limb, rises beside it, moves above it, then plants onto a ray-verified upward-facing top. Waypoints must stay within native reach and sphere-swept paths must be clear; overlapping start poses are rejected. The old palm retains support until the reaching palm confirms the actual top collision. Timeout, obstructed geometry, lowered gaze or lost reach cancels without inventing a top contact.
- After confirmed top acquisition, contact-only upward/forward pull follows gaze, even when no feasible next route node exists. No player force, teleport, phantom collider or midair steering is introduced. Tops beyond actual reach/blocked by wood remain unavailable.
- Branch targeting and final non-wall command safety reject substantially sideways travel as well as backward travel (horizontal heading dot at least 0.85, roughly a 32-degree cone). Curved-surface projection cannot inject a sideways launch component. A caught palm holds its actual resolved destination instead of sliding toward a mesh-corrected point or compressing it.
- Contacted branch pushes replan for gaze turns above roughly six degrees, with route scans throttled to 0.06 seconds. Catch targets also follow gaze before acquisition. If no compatible real transfer exists, the old push is released instead of continuing against gaze. Airborne momentum remains native physics and cannot be redirected without contact.
- Top catch normals keep their actual mesh orientation rather than being flipped toward a head that is still below the limb.

### Final verification

- Release build: **275 warnings, zero errors**; no warning suppressions. Log: `ClassLibrary6/scratch/wrap_build.log`.
- **2,802 compiled regression assertions passed**, including tight heading rejection, native contact-transition guarding, underside intent/top-contact confirmation, wrapped-path collision-check wiring, reach-limited stroke direction, and earlier wall/ground/branch fixtures at 72/90/120 Hz and scales 0.5/1/2.
- Contact-only guard: passed for nine source files; no direct body-force/velocity writes.
- Artifact: `ClassLibrary6/bin/Release/net472/vynscastingmod.dll`. **This build has not been installed or loaded.** The Steam plugins folder still contains the previous tested build unless separately replaced.
- **No Unity physics/headset playtest was available.** Wall displacement and retention, successful overhead top acquisition, steering responsiveness and comfort remain unverified. The known external-.NET Unity ECall hook-test limitation from the earlier pass remains; native/compiled hook interfaces can be inspected, but runtime registration must be checked in-game.

### Private-practice acceptance

1. Test level/up wall gaze, tree scaling, sideways wall runs and double-wall turns. Record actual-travel state text plus hands/body; check whether stalls report blocked command versus traction/reach. Do not infer propulsion just from moving arms.
2. Start below a reachable thin branch while looking up: verify the free palm withdraws, reaches around the edge rather than through wood, confirms a visible top collision, releases old support and gives upward/forward movement. Wide/unreachable or obstructed limbs must retain support or cancel.
3. Turn gaze during branch contact and catch acquisition: verify compatible replanning and no opposite/mostly sideways stroke. A direction change in midair cannot erase existing momentum.
4. Release activation/disable branching during the reach-around: normal controller tracking resumes without stale contact. Test multiple refresh rates/scales and check the BepInEx log for exceptions.


## Playtest-feedback repair (current build, October 11, 2026)

The user reported the previously installed DLL still moved down/backwards on walls, tapped branches without useful travel, ran slowly on ground and failed vertical routes. Earlier passing math/wiring checks were not proof of gameplay correctness. This section supersedes the previous zero-compression and timeout-handoff behavior.

### Controller changes

- Cache each frame's final world palm target, rotation, travel intent and transfer permission. Reapply that command at native `HandState.FirstIteration`, after `GTPlayer.LateUpdate` has already translated the rig for gravity/sliding. This prevents child-controller parent motion between the frame prefix and the collision cast from changing the intended stroke. Recheck reach and contact safety at consumption time.
- Unsafe controller placement always writes a withdrawal target instead of returning early and leaving a stale/XR pose active. Contact poses bypass the cosmetic torso exclusion; native reach still applies. Ground contact now participates in reverse-stroke checking too.
- Ground push is native resolved-palm counter-motion at the Ground Sprint slider's requested rate, not a head-relative footprint that follows the rig and cancels propulsion. Confirmed ground contact releases before any forward reset; free-hand recovery still samples actual terrain. Contact targets bypass smoothing and include the palm collision radius.
- Wall/tree/double-wall pushes have a strict cast-entry tolerance: the smaller of 2% palm radius and 0.0005 times player scale. Perfectly tangent sphere sweeps can fail to report contact. The safety guard allows exactly this bounded tolerance but still rejects larger pressure and wrong tangential direction. This deliberately changes the previous zero-compression assertion; new tests verify the exact cap and that production targets pass the production guard.
- Wall recovery retains the old support while the next palm acquires contact. Handoffs require confirmed destination contact; time alone cannot count as a successful handoff. Missing support triggers bounded acquisition retry rather than a forced no-contact switch. Double-wall side probes use confirmed corridor normals once acquired instead of rotating with gaze, and entry chooses an already contacting palm.
- Branch pushes observe actual frame solver displacement, not only Rigidbody velocity (which excludes contact-driven transform movement). Extend useful contact before release; a timed light tap with no rig gain no longer counts as completed propulsion. Catching does not add a second static anchor during the active push.
- Explicit downward branch intent uses controlled support release and lower-branch catch, not an upward ballistic hop. It requires the destination to enter the real hand envelope along the predicted falling trajectory/current momentum; otherwise retain support rather than invent horizontal steering or release toward an unreachable limb.
- A stalled/reversed commanded push sets the visible locomotion state after the solver, rather than reporting successful contact solely because the hand touched a collider.

### Final local verification

- Release build passed: **275 warnings, zero errors**, without suppressions. Log: `ClassLibrary6/scratch/feedback_build.log`.
- **2,769 compiled regression assertions passed**, including parent-motion/consumption fixtures, ground slider counter-motion rate, up/down and paired-wall direction signs, bounded cast tolerance accepted by production safety, support-confirmed handoff, stalled/light-tap branch release policy, and real falling-envelope drop acceptance/rejection. Representative rates: 72/90/120 Hz; scales: 0.5/1/2; ground slider: 2/8.5/14.
- Contact-only guard passed for nine source files. No direct body-force/velocity writes or fabricated support surfaces were added.
- Attempted isolated .NET Harmony registration against game assemblies **could not run**: Unity ECall methods require the Unity runtime (`SecurityException: ECall methods must be packaged into a system module`). Failure occurred on patching the existing `LateUpdate` hook; it is not evidence that the new hand hook registers in-game. Log: `ClassLibrary6/scratch/feedback_hook_check.log`.
- Artifact: `ClassLibrary6/bin/Release/net472/vynscastingmod.dll`. This new build has **not been installed or loaded**; the game plugin folder still contains the prior build unless separately replaced.
- No Unity/headset automation is available. **In-game hook registration, actual ascent, wall retention, transfer completion, ground speed and comfort remain unverified.** The math fixtures are not the native physics engine. No measured gameplay speedup or guarantee of perfect movement is claimed.

### First retest

In private practice after installing and restarting: check the BepInEx log for Harmony/exception errors; test level/up/down wall gaze, trees and double-wall turns; compare Ground Sprint low/high on the same course; test short up/level/down branch routes with hands/body/state visible. Record any `Contact stalled/reversed` state. Release activation and verify real-controller tracking returns. Keep the previous DLL backup for rollback.


## Wall ejection, branch transfers and direction response (latest: October 11, 2026)

This section supersedes the older minimal-pressure and unconditional target-lock behavior below.

### Repairs

- Single-wall, tree and double-wall mesh-projected pushes preserve the resolved palm's exact normal offset: **zero added normal compression**, including already penetrating and over-radius collision positions. The old 1 mm/frame correction still requested an outward body step on sticky surfaces.
- Release from the current native resolved palm, not a stale recovery anchor. Reset travel is projected onto each palm's local plane. Planted recovery/catch targets cannot silently oppose the requested direction.
- A shared safety check runs after reach limits, comfort adjustments and smoothing, immediately before controller placement. It refuses reverse intent, horizontal backward movement and horizontal ejection during wall scaling/holding. Unsafe targets hold the native palm when within reach or use a checked withdrawal at the reach edge. Explicit normal withdrawal is allowed to disengage contact; the native solver is not patched and no body forces are added.
- Looking sideways now steers along the wall rather than being reduced to a tiny lateral term; looking directly into a wall still requests ascent. Explicit down gaze requests descent.
- Branch direction/height selection on contact uses the supporting branch rather than the head, and the blanket exclusion shrinks to 0.45 scaled meters. Nearby upper/lower limbs can now be selected without the old 1.32-meter rejection or head-height mismatch.
- Already reachable destinations use a real mesh catch and retain the supporting palm until native destination contact. Old contact releases before resetting a catching palm, even when two limbs share one tree collider. Destination arrival is checked against the actual sampled catch surface as well as the route node.
- Larger gaps plan a near-side head arrival within the hand envelope, rather than a fixed head position above the branch. Fallbacks prefer gaze alignment and reject backward horizontal launch intent. Catch targets preserve normal offset instead of adding a second outward push.
- Turning away or reversing vertical intent cancels an obsolete commitment before another push. Small compatible gaze changes retain the catch; this changes the old rule that gaze never cancels a transfer. Shortfall rescues also respect direction rather than choosing arbitrary nearby wood.

### Verified final artifact

- Release build: **275 warnings, zero errors**. Full log: `ClassLibrary6/scratch/direction_build.log`.
- Final compiled regression: **2,051 assertions passed**, at 72/90/120 Hz and scales 0.5/1/2. Includes zero wall compression, sideways steering, adversarial backward/outward/idle target rejection, close up/down candidates, catch-envelope planning, direction reversal and compiled production safety/handoff wiring.
- Contact-only movement guard: passed for nine source files. No direct player velocity/force writes.
- Deliverable: `ClassLibrary6/bin/Release/net472/vynscastingmod.dll`. Existing activation button and toggles are unchanged. Install only this plugin DLL, not the Unity/game dependency DLLs.
- The first build attempt found backup source copies in the compiler glob; those copies were renamed to `.cs.before` and the full build and checks passed afterward. No tests were skipped or warnings suppressed.
- **Not installed, hot-loaded or headset-tested.** No automated Unity/headset interface is available. These checks prove command math and compiled wiring, not physical wall retention or successful in-game branch routes. No measured speed or transfer-success improvement is claimed.

### Meaning of the hard safety rule

The mod can forbid its own reverse/wall-ejecting contact commands; it cannot make collision impulses, slipping, gravity or other mods impossible. An intentional branch-to-branch launch must leave the supporting branch, so its directed launch component is permitted only during a planned branch push. Holding/scaling and catch acquisition do not get that permission. Blocking every movement away from every branch would also block the transfers requested here.

### Required private-practice acceptance tests

1. Face a wall while looking level/up, then turn sideways/down: measure height/travel per stroke and distance from the wall. Repeat on trees, slippery walls and opposing double walls; record the hands, body and state text.
2. Perform close and larger-gap branch transfers while looking level/up/down. Confirm a direct handoff keeps support until the destination palm contacts; confirm catches do not push backward and the route advances from the actual catch.
3. Reverse your direction during the push and during flight. Confirm the old push stops and the catch replans without pretending to steer the body in midair. Existing momentum cannot be canceled without contact.
4. Test tree limbs sharing a single collider, curved bark, reach limits, low/high speeds, player scales and refresh rates. Release activation and verify normal tracking resumes.


## Scaling-first follow-up (October 11, 2026)

Lobby movement imitation/learning is deliberately deferred. This pass addresses single walls, trees, double walls and recovery without changing the activation button or existing sliders/toggles.

- Each confirmed palm now uses its own native contact point/normal, avoiding a shared plane between hands on curved trunks.
- Resting palms release directly along the surface normal before resetting higher. Resetting up while still touching would oppose the active palm's downward stroke.
- Confirmed pushes preserve the resolved palm's surface offset and use at most 0.001 times player scale in normal compression. Removed the extra pressure/radius restoration that requested repeated outward rig correction. Downward tangential counter-motion remains intact.
- Wall release is unsmoothed and uses the normal captured when the push ended. Failed mesh projection or unreachable targets explicitly release the hand instead of leaving a stale command.
- Scaling keeps strong upward intent at shallow gaze angles; deliberate downward gaze below -0.15 selects downward intent. Sideways traversal remains on the wall-run path.
- Double-wall detection verifies opposing vertical normals, uses horizontal side probes, and takes priority over single/slippery acquisition. Climbing directions are derived per wall rather than from a cancelling sum of opposing normals.
- Unconfirmed branch reaches do not interrupt an active scaling controller; actual branch contact can still take over. Slippery ground/ceilings no longer enter the vertical slippery-wall path, and slippery status retains the actual contact state text.

### Latest verification

- Release build: **passed, zero errors, 275 warnings** (not suppressed). Log: `ClassLibrary6/scratch/scaling_build.log`.
- Contact regression: **1,955 assertions passed**, exercising compiled production math at 72/90/120 Hz and scales 0.5/1/2, vertical/leaning wall targets, release separation, compression bounds, gaze intent and opposing-wall rejection, plus earlier branch/ground tests and active DLL wiring. A PowerShell unary-vector negation in a new fixture initially failed; using an explicit downward vector repaired the fixture without removing or weakening an assertion.
- Natural-motion guard: **passed for nine source files**, with no direct body forces or velocity assignments.
- Latest artifact: `ClassLibrary6/bin/Release/net472/vynscastingmod.dll`. Not copied to the game or hot-loaded.
- **No Unity physics/headset playtest was available.** No measured improvement in climbing speed, retention, height gained or transfer success is claimed. Earlier sections describe previous passes, not additional verification of this build.

Test in a private practice setting: repeated front-wall/tree ascent with both palms visible, shallow upward versus deliberate downward gaze, entry from ground, narrow double walls (including slippery), exiting a corridor, and loss of contact at a ledge. Record hands, rig movement and status together. Compare height gained and stalls before considering animation or imitation work.

## Reliability-first pass (October 11, 2026)

Priority is effective contact, rig displacement, direction and mode handoffs before human-looking animation. This pass changes functional control, not mocap or cosmetic trajectories.

- Retain the complete inward branch launch step after mesh verification. The previous path projected away that component and restored only 12 percent, weakening upward movement intent. The tangent and normal counter-motion now match the planned launch in the compiled math fixtures.
- Apply contact targets without cosmetic position smoothing, while retaining the native head-centered reach limit and collision-resolved visible hands. Release starts at the resolved palm rather than the commanded position inside the surface.
- Do not fabricate a horizontal vault or catch destination when transfer planning fails. Hold the real branch and report that no feasible transfer exists in the gaze direction. Up/down route candidates reject opposite-height targets; the fallback search excludes legacy stump/platform entries.
- Give branch and wall acquisition ownership of the frame so subsequent ground/air hand placement cannot overwrite it. Ground-to-wall acquisition also runs when ground support exists, and real ground support is released by the non-pushing hand during a branch stroke.
- Route vertical trunks through confirmed wall contact rather than an unbound branch vault. Preserve inward wall pressure after mesh projection, select an already colliding hand on entry, retry acquisition with the other palm after 0.25 seconds, and bound alternate-hand recovery to 0.16 seconds. Handoffs require contact with the intended collider, not arbitrary ground contact.
- Do not place an unsuccessful catch at a stale/default surface point. Clear commitments on normal ground recovery and clear transition support on activation release.

### Previous reliability-pass verification and artifact

- Release build passed with **275 warnings and zero errors**. Warnings include unresolved optional assembly references, nullability and obsolete APIs; they were not suppressed. Log: `ClassLibrary6/scratch/reliability_build.log`.
- Contact regression passed **1,136 assertions**, including production compiled branch normal/tangent counter-motion at 72/90/120 Hz and scales 0.5/1/2, vertical target filtering, bounded wall handoffs, and active DLL wiring.
- Natural-motion guard passed for all nine plugin source files: no direct player velocity/force writes.
- Output: `ClassLibrary6/bin/Release/net472/vynscastingmod.dll`. This pass did not copy it to the game, restart the game or hot-load it.
- **No Unity physics/headset playtest was available.** These checks verify the requested hand math and wiring, not actual ascent, transfer success rate, traction or comfort. The earlier verification below is historical, not evidence that this latest build has been played.

Before animation work, test this DLL in a private practice session: measure height gained over repeated wall/tree/double-wall strokes, successful top/side/underside transfers when looking up/level/down, and ground-to-contact handoffs. Record state text, hands and body together, including any stall. A feasible ballistic plan alone does not guarantee the native solver produces the required launch velocity.

## Route execution and vertical-contact follow-up

This build fixes another compatibility problem found by inspecting the installed game's `HandState.FirstIteration` and `FinalizeHandPosition`: both write **lastHitInfo**, while the old mod read **hitInfo/hitPoint**. Active movement and recording now read the actual native collision result.

- Branch execution and the existing path renderer share a committed next target. Gaze changes no longer replace that target during a transfer.
- Transfer intent is adapted to target distance/height and gravity within a conservative native speed cap. This is a prediction, not a body-velocity assignment or proof of actual launch speed.
- An infeasible target triggers a closer feasible candidate search; if none exists, the controller keeps real contact rather than knowingly making a blind launch.
- Top/side/under-branch strokes use the actual contact normal. An underside cannot launch upward through the supporting wood.
- Branch push progress waits for native collision feedback, checks observed travel, and starts the next hand's catch during release.
- Catches search mesh hits near the committed route node, not arbitrary nearby wood. A falling shortfall can try another genuinely reachable branch, with throttled rescue scans.
- Wall/tree/double-wall pushes counter-move from the native collision-resolved palm each frame, instead of following a fixed timer animation anchor. Push progress requires confirmed contact, and the alternate hand plants while the support hand releases.
- Palm targets account for the game's collision sphere radius, avoiding the unnecessary outward correction caused by putting the sphere center directly on the mesh.
- Activation release, branch disabling, grounded recovery and exceptions clear stale commitments.

The running game's installed DLL was older than the previous workspace build when inspected. **This new DLL has not been copied into the running game or hot-loaded.** Restart with the new DLL to test it. "Never fall" remains unverified and cannot be guaranteed by contact-only movement; routes can exceed real reach, traction or native jump capability.

## Build to test

`ClassLibrary6/bin/Release/net472/vynscastingmod.dll`

Built against the installed Gorilla Tag assemblies in Release mode. No plugin was copied into the game installation and no game was launched. Install only this plugin DLL using your normal mod workflow; do not copy the game/Unity dependency DLLs from the build folder. Keep a backup of your current plugin and avoid loading two copies of this plugin.

Hold the existing right-controller secondary button to activate movement; release to return to normal controllers. Existing ground, wall and branch toggles remain in place.

## Repairs

- Run hand placement immediately before `GTPlayer.LateUpdate` consumes controller transforms, using the already referenced Harmony library. Avoid arbitrary Update/XR ordering and double execution.
- Let GT update the visible hand followers from collision-resolved positions instead of drawing hands at unverified targets.
- Match the game's head-centered, scaled per-hand arm reach envelope.
- Remove the deliberate branch surfing/running mode and underfoot/bounding-box/near-offset "impact" detection. A branch hit-off now starts only after GT reports a hand collision with actual wood.
- Recheck the actual branch mesh during the hit, compress into its real surface, then release/recover. Stop planting if the hand sweeps beyond the branch edge.
- Reach for mesh-verified branch surfaces as soon as they enter the real arm envelope, rather than waiting until the shoulder is almost touching the branch.
- Sample ground at each hand's current footprint without overwriting its height with a forward probe. Separate backward contact from lifted forward recovery on slopes and flat ground.
- Use the Ground Speed slider for actual hand travel and cadence, not a refused body-velocity write. No measured in-game speed improvement is claimed.
- Use surface-projected wall strokes with native resolved-palm counter-motion, downward push and outward clearance during upward recovery. Wall Run/Scale sliders now control hand strokes. Slippery and double-wall variants use the same release mechanics.
- Keep walkable slopes out of the vertical-wall path. Remove broad elevated-geometry and `wallclimb` name guesses from wood classification.
- Clear stuck/frozen hand flags only after a stationary check when Anti Stuck is enabled, not every frame.
- Preserve contact-only locomotion: no direct player forces/velocity writes, artificial platforms or flight.

## Verification

Commands from the `auto branch` directory:

```bash
dotnet build ClassLibrary6/ClassLibrary6.csproj -c Release --no-restore
powershell -NoProfile -ExecutionPolicy Bypass -File ClassLibrary6/check_contact_strokes.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File ClassLibrary6/check_natural_motion.ps1
```

- Release build: passed, zero errors; 270 warnings remain, predominantly existing assembly-path/nullability/obsolete-API warnings. Full output: `ClassLibrary6/scratch/contact_build.log`.
- Contact regression: 1,049 assertions passed. Executes the compiled stroke math at 72/90/120 Hz; covers phase continuity, backward/downward contact, lifted forward/upward recovery, +/-50-degree slope fixtures, slider effects and compiled active-path/solver wiring. Added compiled transfer-planner tests for flat/higher/lower targets, impossible gaps, underside constraints and target locking, plus upward-wall counter-motion consistency across frame rates and scales.
- Natural motion guard: passed for all nine plugin source files. Its standalone default-path handling was repaired so Windows PowerShell does not accidentally scan the sibling project.
- Gorilla Tag was running with an older installed DLL during this follow-up, but no automated headset/gameplay interface was available and the new DLL was not installed or loaded. These checks do **not** prove actual contact traction, launch velocity, hillside speed, wall retention, multiplayer behavior or headset comfort.
- A Git whitespace check reports existing whitespace in the already modified plugin plus a few edited legacy lines; unrelated existing changes were not reformatted.

## Headset acceptance checklist (still required)

Use a private practice setting and record the hands/body together:

1. Top and sloping branches: visible hand touches the bark, pushes once, releases and crosses the gap; no prolonged running along the branch. Turn your head mid-transfer: the committed marker and catch target should stay on the same branch until real contact or explicit shortfall recovery.
2. Branch underside/side and narrow tips: no false tap/launch in empty space; no upward launch through an underside. A missed collider should cause recovery, not flight.
3. Flat ground, uphill, downhill and slope crests: each hand follows its own footprint, releases on its forward reset and does not stall at a height change.
4. Ground Speed low/high: compare repeated runs on the same flat route; verify responsiveness and measure travel time before claiming faster ground movement.
5. Front-facing wall/tree scaling and sideways wall running: downward/backward contact gives ascent/traversal; upward/forward recovery is visibly separated from the surface, not an opposing planted stroke. Confirm the state reports a native downward push rather than waiting indefinitely for contact; measure height gained over repeated strokes.
6. Double/slippery walls: verify real reachable contact; no invisible platform or permanent adhesion. Slippery materials retain the game's normal traction limitations.
7. Release activation, disable each mechanic and disable the plugin: normal VR tracking resumes; no residual planted hand.
8. Repeat at available refresh rates and player scales.

## Video references

The supplied TikTok and YouTube URLs returned titles/metadata but no inspectable frames or readable movement transcripts through the research tools. No frame-by-frame recreation is claimed. Local MP4 clips or a recording of this build would enable direct timing/contact comparison.

## 2026-10-21 — feedback round: ground hands, jitter, hit power, wall reach, red/double walls

- Ground running no longer depends on the player's real controllers colliding with the floor. `BuildGroundStrokePose` used to keep a `groundedPalm` branch that only pushed when the native palm was already on the ground; it now drives the virtual palm onto the sampled ground plane every cycle (reach-limited, `downReach`), so the stroke supplies the contact itself.
- The ground pose no longer pops between "floor" and "mid-air" regimes. One continuous target: real sampled floor pulled up along its normal to the reachable distance, compact low scrabble arm motion beside the hips (`HumanGroundArmPose`), press during push and lift on recovery.
- Anti-jitter: per-hand low-pass on the sampled ground point/normal (`SmoothGroundSample`), short-range low-pass on contact hand requests (`ContactStroke.DampTarget` inside `SetHandPlacement`), and lower rotation-follow rate. Long deliberate moves pass through unfiltered.
- Arm speed: hand speed cap lowered from 7–16 m/s to 4.6–10.4 m/s, contact teleport threshold 0.20→0.16 m/frame, branch step clamp 7.6–11.4→4.6–8.2 m/s.
- Hit power: `BranchHitSpeed` replaces the gaze/distance mixture. Every branch hit lands at the same baseline power (≥0.90 of the native cap), then ramps to the cap with target distance. The pitch re-weighting inside `TryBranchAssistVelocity` was removed, and the call sites pass `branchSpeed` instead of a pre-clamped 14 so distance owns the ramp.
- Wall reach: wall probes and acquisition are limited to a plant range (0.74 m probe, 0.62 of reach plant) so the arm no longer locks straight at a distant wall and shoves the player backwards; the wall hand envelope caps at 0.74–0.78 of reach.
- Scaling freeze: a near-exhausted climbing hand now hands off instead of holding the same world pose, and a stroke that cannot project peels away along the normal instead of freezing until a timer expires.
- Red walls: name recognition broadened to red/crimson rock, moss, pit and climb families plus a material-tint fallback (`IsRedWallTint`, `_Color`, texture name); the detection probe is now a six-direction fan instead of one forward ray.
- Double walls: climb direction is always vertical — gaze no longer gates it; corridor recognition relaxed (faces up to ~66°, dot > −0.22, width ≤ 4.6·scale, 5.5 m sweep).

Verification: `dotnet build` Debug and Release both 0 errors (existing warnings unchanged); `check_contact_strokes.ps1` 29,392 assertions OK (new assertions cover gaze-independent hit power and the distance ramp); `check_natural_motion.ps1` OK (11 files); Release DLL installed to the BepInEx plugins folder with SHA-256 verified. Still not a headset playtest — hand traction, climb height and comfort need in-game acceptance.

## 2026-12-20 - no-fall branch recovery pass, humanized branch motion, 7-video reference study

### Sources of truth (scratch, not production)
- `ClassLibrary6/scratch/branch_audit_20261220/FALL_AUDIT.md` - read-only fall-cause audit of the live `AutoBranch` + `ContactLocomotion` path (10 ranked failure modes; live path map; `AutoBranchModule.cs` confirmed dead code and left untouched).
- `ClassLibrary6/scratch/branch_audit_20261220/HUMAN_AUDIT.md` - human-likeness audit (section C ranked robots tells, section D per-stroke humanization spec).
- `auto branch/scratch/video_refs_20261220/REPORT.md` + `reference_kinematics.json` + `per_video_raw.json` + `contact_1..7_*.jpg` + `strokes_1..7_*.png` - frame analysis of the 7 linked expert videos (6 full 720p downloads; #6 `j5ahC7lGoig` only a 60.7 s prefix because the AV1 stream returned HTTP 403 mid-download on every client). All video numbers are screen-space proxies from colour-blob tracking at 30 fps - not world-space mocap.

### A. Fall-rate fixes (live path only)
- **Airborne rescue window:** `ContactLocomotion.AirborneRescueWindow = 1.9f` and `airborneRescueUntil` are armed on every release path (assisted release, direct hit, stroke release, idle recovery). `AutoBranch` now gives flight ownership to `UpdateCommittedCatch` while `HasReleasedBranchCatch` OR the rescue window is open with neither hand swinging/holding and the player not standing on ground, so a release with no solved plan still runs the rescue scan and air brace instead of dropping straight into ground/wall fallback. Ground contact clears the window. `IsBranchRecoveryLocked` is exposed so the desktop bot can freeze aim while recovery owns the body.
- **Direct launch no longer overwritten:** both callers of `TryDirectBranchLaunch` (`TryStartDirectBranchHit`, `ExecuteDirectBranchHit`, and the execute-path fallback) use the projected launch when it returns true and fall back to `ComputeFallbackBranchLaunch` only on false. The planned ballistic arc still takes priority in `ExecuteDirectBranchHit`.
- **Gaze tolerance:** `ContactStroke.IsCurrentBranchGaze` dot threshold relaxed 0.999 (~2.56 deg) -> 0.95 (~18 deg) so 1-2 frames of bot steering or a target refresh no longer cancel a stroke mid-push.
- **Curved-bark catch tolerance:** committed-catch re-projection accepts up to `0.35 * scale` drift from `plan.point`; same-collider re-catch up to `0.35 * scale` (released-wood guard) / `0.45 * scale` (candidate re-project); side-crossover rejection only past `0.30 * scale`. Released-wood exclusion radius widened to `0.35 * scale`.
- **Idle support retention:** `ShouldReleaseRearOrUnderBranchHold` no longer force-releases a front-facing planted support at 0.24 s - unconditional hold limit raised to 0.9 s (behind-back 0.11 s and underside 0.17 s quick-return limits unchanged). `BranchIdleExpired` now 0.65 s.
- **Aim lock:** `AIBranchBot` keeps steering at one captured `lockedAimTarget` while a branch stroke / direct hit / release owns the body instead of retargeting mid-push.

### B. Humanized branch motion (`HumanBranchMotion.cs` wired into the live path)
Deterministic per-stroke motor plan (no per-frame `Random`; every value is a hash of the global stroke counter and side, so a recorded frame replays identically):
- **Cadence:** AR(1) deviation `c_i = clamp(0.80*c_{i-1} + N(0,.06), +/-.16)` shapes `durationFactor` in 0.84-1.16; 10% pause strokes stretch the motor window 1.30-1.55x (cap 1.60) and the follow window 1.12x; plan retry interval 0.08-0.12 s (x1.5 on pause), launch-solve interval 0.072-0.088 s.
- **Reach:** `reachFactor = clamp(1 + N(0,.06), .84, 1.12)`, non-dominant arm x0.90-0.94; scales the branch stroke reach/push duration.
- **Grip / release timing:** min contact `0.075 +/- 0.012` s with 7% early slip (-15..-25 ms) and 7% late hold (+15..+30 ms); lost-contact grace `0.12 +/- 0.025` s (clamped .08-.16); forced timeout `.24 +/- .02` s; stall `.14 +/- .015` s; direct-swing minimum `.125 +/- .012` s. All replace the old literal constants in `ExecuteBranchStroke` / `ExecuteDirectBranchHit` / `ShouldReleaseBranch` / `DirectBranchReleaseReady`.
- **Follow-through:** per-stroke out .055-.075 s, back .055-.085 s, settle .045-.065 s; amplitude .80-.94 (non-dominant x0.85-0.92), side .22-.40, back .78-.92, up .20-.28, arcs .04-.07; overshoot-and-settle phase on the return; symmetric legacy path preserved when variation is inactive (reflection fixtures unchanged).
- **Wrist:** `HumanWristRollDegrees` / `HumanWristPitchDegrees` gain per-stroke amplitude .85-1.15 (dominant x1.05, non-dominant x0.90), 0-35 ms phase lag, .4-.8 deg tremor and .1-.3 deg breathing, clamped roll +/-20 deg / pitch -12..+18 deg; inactive baseline output stays exact.
- **Acquisition:** both the overhead waypoint arc and the normal `AcquisitionTarget` approach are bent by `BowAcquisitionStep` (lateral bow 2-4 cm, lift 1.5-3 cm, vanishes at the plant, never exceeds the straight step's length so existing hit-bound invariants hold).
- **Launch variation that still lands:** yaw `N(0,3 deg)` clamped +/-5 deg with +1.5 deg dominant-side bias, pitch `N(0,2 deg)` clamped +/-4 deg, speed `x(1 + N(0,.05))` clamped .90-1.10. Applied by `HumanizeBranchLaunch` only after the catch plan is solved; the jittered launch is accepted only when the predicted arrival stays within `0.06 * scale` of the nominal planned arrival and still passes `IsForwardCatch` - otherwise the nominal launch is thrown untouched.
- **Limb drive (solver):** `ApplySolverHandCommand` runs `StepHumanHandDrive` (critically damped, velocity-feed-forward limb drive in the target's moving frame, reach-clamped) for any hand in live branch mode, independent of the `enableDcBranch` menu toggle: omega 30 while `command.transfer` (21 on hold), max speed `clamp(13.5*armSpeed*scale, 6.5, 16.5)`, max accel `1200*scale` transfer / `380*scale` hold, plus `HumanPhysiologicalTremorOffset`; idle holds stay inside the safe-contact envelope around the native-resolved palm. Wrist uses `StepHumanWristRotationTracked` (omega 24, cap 1080 dps). The free-limb DC spring branch is skipped while the branch drive owns the hand so the two filters never stack.
- **Idle hand:** free hands receive `HumanIdleHandOffset` (breathing 2.0 cm at 0.26 Hz, postural sway 0.8/0.7 cm at 1.75-1.85 Hz, 7-11 Hz tremor, out of phase L/R), scaled 1.0 while the contact controller is armed and 0.6 otherwise, applied before the reach clamp.
- **Gaze (`AIBranchBot`):** 0.15 s target lead (video study: head leads branch by 0.10-0.37 s in 5/7 clips), per-turn `smoothTime` jitter +/-15% clamped .075-.22, peak rate +/-10%, pitch smoothTime x1.10-1.20 and rate x0.80-0.90, held micro-saccades of .3-1.0 deg yaw / .2-.7 deg pitch over 30-60 ms every .15-.60 s, 1-2 deg catch-up saccade on target changes > 8 deg, 0.35 deg breathing pitch at 0.24 Hz.

### C. What the 7 reference videos measured (POV clips 4-7 = fast branching)
- Cadence 0.61-1.38 Hz (median 1.07), inter-stroke p10 / p50 / p90 = 0.28 / 0.63 / 1.53 s, CV 0.66 (range 0.45-0.73); stroke width mean 0.34 s (p50 0.24 s); down-time p50 0.32 s.
- Hand pattern: 46.5% strict alternation, 53.5% same-hand repeat, 17% double-hand pulls - not strict L/R alternation.
- Reach peak 0.41-0.44 of frame height, pull end 0.03-0.14, left lane x ~0.26-0.31, right lane x ~0.72-0.75; idle hand moves at 25-35% of active amplitude.
- Vertical body arcs fit parabolas (R2 median 0.86), rise 30-46% / fall 27-47% of time. 58% of gaps > 0.55 s end with a rescue stroke in 0.55-1.1 s; 88 short correction strokes (< 0.30 s) across the 7 clips.
- What is wired vs what is bounded: per-stroke reach, grip, follow, wrist, acquisition and launch now follow the study and HUMAN_AUDIT. Full inter-stroke resampling (60% fast taps / 25% medium / 15% long 1.2-2.4 s pauses) and same-hand repeat / double-hand patterns are NOT forced - live stroke timing is owned by the catch solver and native propulsion cadence, and forcing pauses or same-hand repeats past the catch model would trade the no-fall goal for style. Only bounded duration/pause-window/retry modulation is applied. The 0.06*scale corridor rule is the only launch deviation allowed.

### Changed files
- `ClassLibrary6/HumanBranchMotion.cs` - new humanization layer (per-stroke sample, AR(1) cadence, limb/wrist drives, idle sway, bowed acquisition).
- `ClassLibrary6/ContactStroke.cs` - `IsCurrentBranchGaze` 0.95, `BranchIdleExpired` 0.65 s, `ShouldReleaseRearOrUnderBranchHold` 0.9 s front-hold limit, `BoundHumanBranchStep` speed clamp widened, `BranchFollowThroughPose` per-stroke + overshoot/settle, release gates read active sample, `JitteredBranchLaunch`, wrist variation/lag/tremor.
- `ClassLibrary6/ContactLocomotion.cs` - fall-fix batch edits (rescue window, catch tolerances, idle hold, launch overwrite, unconditional catch-deadline arming on every direct-hit release) + humanization wiring (per-stroke sampling in `TryStartDirectBranchHit`/`ExecuteBranchStroke`, `HumanizeBranchLaunch`, bounded `BowAcquisitionStep` acquisition, phase math normalized by sampled durations, limb/wrist drives in `ApplySolverHandCommand`, filter reset in `ClearBranchCommitment`/`ResetContactStrokes`).
- `ClassLibrary6/Plugin.cs` - `SetHandPlacement` branch-mode flags for the solver limb layer and idle free-hand offset; `AutoBranch` airborne recovery window ownership.
- `ClassLibrary6/AIBranchBot.cs` - aim lock, lead/prediction, per-turn jitter, micro-saccades, breathing pitch.
- `MOVEMENT_FIX_NOTES.md` - this section. Scratch reports/video analysis under `ClassLibrary6/scratch/branch_audit_20261220/` and `auto branch/scratch/video_refs_20261220/`.

### Verification (2026-12-20)
- `dotnet build ClassLibrary6.csproj -c Release -nologo -p:InstallToPlugins=false` (from `ClassLibrary6/`): 0 errors, 54 warnings (pre-existing baseline: nullable CS8604/CS8625, unused `airborneSwingTimer`, 2 unresolved Fusion reference MSB3245). Built with `InstallToPlugins=false` so the live BepInEx plugins folder was NOT touched.
- `check_contact_strokes.ps1`: 29,392 assertions OK (compiled solver wiring, 72/90/120 Hz stroke math, reflection fixtures on default inactive variation).
- `check_natural_motion.ps1`: 14 source files OK (only the audited native branch-contact assist velocity writer).
- `check_locomotion_recorder.ps1`: 804 assertions OK (reports, JSONL, bounded history, detector fixtures, compiled hooks).
- **Not done:** no Unity / Gorilla Tag / headset playtest was possible here. "Never falls" and "looks human" are verified only by compile + assertion suites + video-derived parameter choice; in-game acceptance on real branches is still required.

### Headset acceptance checklist for this pass
1. Chain 10+ branches on the steep/curved tree route: count drops; check `UpdateCommittedCatch` keeps owning flight after any release with no plan (rescue scan should grab a nearby branch instead of falling).
2. Watch hand motion at 72/90/120 Hz: no straight-line snapping into bark; wrists lag/inertia on direction changes; idle hand breathes instead of freezing.
3. Watch head motion in desktop bot mode: leads branch by ~0.15 s, micro-saccades visible without jitter, no head whip while locked.
4. Check pause strokes (roughly 1 in 10) do not stall the chain or miss a catch.
5. Toggle off B / disable the plugin mid-stroke: native tracking resumes with no stuck limb filter state (filters reset on next enable).
6. Compare against the reference contact sheets in `auto branch/scratch/video_refs_20261220/` for cadence feel and reach envelope.

### D. Launch/catch fix pass (same day, follow-up)
Root cause: native `GTPlayer` jump caps body launch at `ApplyNativeScaleAdjustment(maxJumpSpeed * ExtraVelMaxMultiplier()) * siJumpMultiplier` (~6.5x scale) and only fires while a hand is colliding, with direction `averagedVelocity.normalized`. Planner/stroke code solved arcs, catch arrival and release gates around a 13.5-14x scale hand-sweep speed the body never received, released on instantaneous contact velocity instead of the native jump actually firing, and had three unarmed release sites (no rescue window / catch deadline when no plan existed).

- `ContactLocomotion.cs`
  - Reflection helpers `NativeBranchLaunchCap(scale)` (reads `maxJumpSpeed`, `ExtraVelMaxMultiplier`, `siJumpMultiplier`, `ApplyNativeScaleAdjustment`) and `BranchHandDrive(launch, scale)` (keeps 15.6-16.5x hand sweep while plans stay on the native ceiling). `BranchStrokeLaunchSpeed`, chain/fallback/execute planning and `nativeMax` now use the native cap; removed the 13.5-14x hard floors and the minStrokeSpeed boost.
  - `TryRefitCappedArc`: speed-clamped fallback arcs re-solve flight time for the clamped speed (rejects no-root, outside 0.18-1.2 s, corridor fail, non-forward catch); fallback arc stores the refit, otherwise clears the lock.
  - `BeginBranchRelease(gaze, from, scale)`: single release entry used by direct contact-loss, direct release-ready and gaze-cancel paths. Unconditionally arms `airborneRescueUntil`, `branchCatchDeadline`, `branchRecoveryStart`, and fills a `FindLocalBranchCatch` rescue target when no plan exists.
  - Direct hit: committed plan wins over live gaze drift; release requires `DirectBranchReleaseReady` AND post-jump `observedDepartureVelocity` (`IsTransferVelocityReady`); `DirectBranchReleaseReady` helper unchanged for fixtures.
  - Direct push: tangent step bounded on the arm-reach sphere before `ReachLimitedStroke` so high/far branches no longer collapse to zero step and self-release; inward press preserved in `surfaceProbe` / `intendedSurface`.
  - Gaze cancel: hysteresis (cancel only when gaze dot < 0.90 for > 0.08 s, reset on return) replaces the 0.95 instant abort; cancel releases through `BeginBranchRelease`; `RefreshBranchIntent` keeps a live swing's plan and no longer wipes it mid-stroke.
  - Catch hand: plan age measured from stroke start until release then from release time; pre-release staging toward the committed palm allowed within the 0.32 s cover budget; `TryCatchCommittedBranch` projects the committed face first (drift tolerance palm radius + 0.10x scale) and falls back to `TryResolveBranchSurface` only when needed, writing point/normal back; `airborneRescueUntil` no longer cleared on first contact.
  - `UpdateCommittedCatch`: trajectory veto skips the first 0.12 s after release and requires flight speed > 1 m/s; on failure clears only the stale lock and falls through to the rescue scan in the same call.
  - Limb filter: `driveSpeed` raised to `Clamp(15.6 * Clamp(armSpeed,1,1.5) * scale, 6.5, 16.5)` (same in `Plugin.cs` `maxHandSpeed`), spring stores pre-tremor palm position, drive reset gated on >= 0.10 s off-dwell or `!isBranchSwinging` instead of `branchPlacement*` toggling.
  - `HumanizeBranchLaunch`: plan path validates against the predicted arrival corridor as before; planless path now bounds speed factor 0.97-1.03 and scales yaw/pitch jitter to the 0.06x scale corridor, gated by `IsForwardCatch`. Re-solve in `ExecuteBranchStroke` re-applies humanization when gaze/forward-catch hold.
- `HumanBranchMotion.cs`: `BowAcquisitionStep` bows only perpendicular to travel (capped 0.25x step) and preserves the full forward component; forced-release floor raised to 0.24 (0.24-0.28).
- `AIBranchBot.cs`: gaze lead rate EMA'd (~4 frames), gain zeroed while action-locked, lead term clamped (-1.0..1.0 deg yaw, +/-0.7 deg pitch).
- `Plugin.cs`: `SetHandPlacement` `maxHandSpeed` base 13.5 -> 15.6 (cap still 16.5); CRLF preserved.

Verification (2026-12-20, follow-up pass):
- `dotnet build ClassLibrary6.csproj -c Release -nologo -p:InstallToPlugins=false`: 0 errors (same pre-existing warnings/refs). `bin/Release/net472/vynscastingmod.dll` rebuilt; live BepInEx plugin untouched (15:23:29 build still in place).
- `check_contact_strokes.ps1`: 29,392 assertions OK.
- `check_natural_motion.ps1`: 14 source files OK (single writer `TryApplyBranchContactAssist`, `enableBranchAssist` still default false).
- `check_locomotion_recorder.ps1`: 804 assertions OK.
- Not done: no Unity/Gorilla Tag/headset playtest. In-game check needed: native jump firing at the capped speed, release only after jump, branch-to-branch catches with and without a resolved plan, rescue grab on a missed catch, and hand/head motion feel at 72/90/120 Hz. User must copy the rebuilt DLL to BepInEx plugins manually to test.
