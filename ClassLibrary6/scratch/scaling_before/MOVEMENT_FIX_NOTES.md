# Contact movement repair

## Reliability-first pass (October 11, 2026)

Priority is effective contact, rig displacement, direction and mode handoffs before human-looking animation. This pass changes functional control, not mocap or cosmetic trajectories.

- Retain the complete inward branch launch step after mesh verification. The previous path projected away that component and restored only 12 percent, weakening upward movement intent. The tangent and normal counter-motion now match the planned launch in the compiled math fixtures.
- Apply contact targets without cosmetic position smoothing, while retaining the native head-centered reach limit and collision-resolved visible hands. Release starts at the resolved palm rather than the commanded position inside the surface.
- Do not fabricate a horizontal vault or catch destination when transfer planning fails. Hold the real branch and report that no feasible transfer exists in the gaze direction. Up/down route candidates reject opposite-height targets; the fallback search excludes legacy stump/platform entries.
- Give branch and wall acquisition ownership of the frame so subsequent ground/air hand placement cannot overwrite it. Ground-to-wall acquisition also runs when ground support exists, and real ground support is released by the non-pushing hand during a branch stroke.
- Route vertical trunks through confirmed wall contact rather than an unbound branch vault. Preserve inward wall pressure after mesh projection, select an already colliding hand on entry, retry acquisition with the other palm after 0.25 seconds, and bound alternate-hand recovery to 0.16 seconds. Handoffs require contact with the intended collider, not arbitrary ground contact.
- Do not place an unsuccessful catch at a stale/default surface point. Clear commitments on normal ground recovery and clear transition support on activation release.

### Current verification and artifact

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
