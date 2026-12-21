# Gorilla Tag Branching Reference Study — 7 Expert Videos

Output folder: `scratch/video_refs_20261220/`
Data: `reference_kinematics.json` (per-video + aggregate), `per_video_raw.json`, `video_meta.json`.
Visuals: `contact_<n>_<slug>.jpg` (≈1 frame/s, 4-column grids), `strokes_<n>_<slug>.png` (stroke signal + detected events + cuts).
Code: `analyze_videos.py` (v3, colour-blob + optical-flow), `build_deliverables.py`, `collect_meta.py`. MP4s kept in `mp4/`.

## 1. What downloaded

| # | ID | Title | Uploader | Date | Views | Dur (s) | Res / fps | Footage | Color | Cuts |
|---|----|-------|----------|------|-------|---------|-----------|---------|-------|------|
| 1 | oYcsJgq0ar8 | comeback. | sIepy | 2026-03-15 | 688 | 93.2 | 720p60 | 3rd-person cinematic (pink gorilla) | purple H≈143 | 13 |
| 2 | rUr_Wtvy1kg | st (thx @Surio696 4 casting) | sIepy | 2026-06-27 | 570 | 125.9 | 720p30 | 3rd-person cinematic (blue gorilla) | blue H≈110 | 9 |
| 3 | LkKM5L5-T6o | Batman | sIepy | 2025-11-28 | 561 | 135.0 | 720p60 | 3rd-person (red gorilla, dark forest) | red H≈176 | 2 |
| 4 | iF41bL-NMlo | all dis moneh | sd2016 | 2026-12-18 | 18 | 64.2 | 720p24 | POV (purple hands), one take, wall/rock climbing | purple H≈133 | 0 |
| 5 | TptiMPMvB_w | The BEST PLAYSTYLE... (Gorilla Tag Montage) | Kimbles | 2026-06-17 | 16,288 | 213.6 | 720p60 | POV (red hands), montage | red H≈175 | 17 |
| 6 | j5ahC7lGoig | I Out Ran Kimbles, Citrus, And itzTapu On Branches... | Bat | 2026-11-16 | 8,710 | 260 total, **60.7 analysed** | 720p60 (AV1) | POV (red hands) + text cards | red H≈0 | 9 |
| 7 | ToThSARSW9U | Late Night Branching...(This Was Made At 1am) | Bat | 2026-12-13 | 985 | 292.9 | 720p60 | POV (red hands), night, 2 long takes | red H≈178 | 2 |

**Download status:** 6 of 7 full. **Video 6 failed to complete**: yt-dlp 2026.10.26 got HTTP 403 mid-stream on format 398 (AV1 720p60) with `web`/`default` clients; `android,web_safari,tv` → "page needs to be reloaded"; `ios`/`mweb`/`web_embedded`/`tv_simply`/`android_vr` → SABR-only or GVS PO-token required; `web_creator` → sign-in required; `--cookies-from-browser chrome` → DPAPI decrypt failure. Salvaged the first 10.2 MB of the stream = **3,646 decodable frames = 60.7 s** (`mp4/j5ahC7lGoig_partial.mp4`). Numbers for #6 cover that prefix only. Full metadata still came from `j5ahC7lGoig.info.json`.

## 2. Method and what the numbers actually mean

- Footage split by visual inspection of the contact sheets: **1–3 are third-person spectator/cinematic edits** (the coloured blob is the whole gorilla); **4–7 are POV** (only the player's own hands are coloured, at the bottom corners). Two earlier auto-detections were overridden from the sheets (see `OVERRIDES` in `analyze_videos.py`).
- Per-frame at 30 fps, 640 px wide: hue-filtered colour blobs → tracked player body (nearest-neighbour) and bottom-half L/R hand blobs; Farneback median flow for camera motion; 32×24 thumbnail MAE for scene cuts (cut frames ±0.5 s excluded from stroke stats).
- **Strokes** = peaks of the strongest periodic signal per video: POV → higher-hand reach height `h=(H−cy)/H`; third-person → arm-span aspect ratio or body bob. Peak widths at 50 % prominence = stroke duration.
- **Autocorrelation periodicity was weak in every clip (0.34–0.58; best lag hit the 0.20 s band edge)**, so cadence is peak-counting, not a clean oscillator. Treat rates as **medium confidence**.
- **No world coordinates exist in video.** Vertical body travel is in *body-heights (bh)* from the tracked bbox; camera follows the player, so screen motion under-represents real travel. `falls_detected` counts sustained downward screen bursts (tracker/flow events, **not verified falls**) — do not read it as "players fell N times".
- Gaze-lead correlations are 0.02–0.10 → **low confidence**, direction only.
- Reach numbers are POV-only, in fractions of frame height from the bottom edge (h) and frame width (x).

## 3. Aggregate numbers

**Cadence — POV gameplay clips (4,5,6,7), the ones to copy for fast branching**

| Metric | Median | Range |
|---|---|---|
| Stroke rate (strokes/s) | 1.07 Hz | 0.61 – 1.38 |
| Inter-stroke mean | 0.80 s | 0.64 – 1.11 |
| Inter-stroke p10 / p50 / p90 | 0.28 / 0.63 / 1.53 s | p10 0.23–0.62, p50 0.43–1.00, p90 1.30–1.95 |
| Shortest / longest gap | 0.17 / 2.41 s | min 0.13–0.42, max 2.20–2.47 |
| Interval CV (jitter) | 0.66 | 0.45 – 0.73 |
| Stroke width mean (p50) | 0.34 s (0.24 s) | mean 0.29–0.49, p50 0.20–0.43 |
| Down-time mean (p50) | 0.57 s (0.32 s) | mean 0.45–0.94, p50 0.22–0.59 |
| Peak amplitude CV | 1.0 – 1.5 | — |

**Cadence — third-person cinematic clips (1,2,3)**: rates 0.28 / 0.25 / 1.06 Hz; intervals p50 1.43 / 1.87 / 0.70 s; stroke width mean 0.45 / 0.54 / 0.32 s. Clips 1–2 are slow, floaty, edited slow-motion style; clip 3 (Batman) is normal-speed gameplay at ~1 Hz.

**Alternation (POV clips with hand identity: 5,6,7)**

| Pattern | Median | Range |
|---|---|---|
| Strict L/R alternation | 46.5 % | 34.9 – 48.7 % |
| Same hand repeated | 53.5 % | 51.2 – 65.1 % |
| Double-hand pull (both hands at reach) | 17.0 % | 16.7 – 18.7 % |

**Reach envelope (POV clips 4–7, both hands pooled)**

| Metric | Median | Range |
|---|---|---|
| Reach peak (h, p95) | 0.415 | 0.305 – 0.442 |
| Hand height median (h) | 0.18 – 0.33 per clip | — |
| Pull endpoint (h, p05) | 0.033 | 0.014 – 0.145 |
| Left hand x mean (p10–p90) | 0.26 – 0.31 (0.06–0.46) | — |
| Right hand x mean (p10–p90) | 0.72 – 0.75 (0.53–0.95) | — |
| Idle-hand std while other hand at reach | 0.11 frame heights | 0.05 – 0.13 |

Active reach range is ≈ 0.38–0.40 frame heights, so the idle hand moves at roughly **25–35 % of the active hand's amplitude**.

**Body trajectory (all clips, screen proxy in body-heights)**

| Metric | Median | Range |
|---|---|---|
| Time rising / falling (|vy| > 0.15 bh/s) | 33 % / 34 % | rise 0.26–0.46, fall 0.27–0.47 |
| Parabolic fit R² of vertical motion between strokes | 0.86 (POV 0.60–0.91) | 0.60 – 0.91 |
| Upward-curved windows (POV 5,6,7 / 4) | 42–56 % (4: 33 %) | — |
| Net Δ per stroke (bh) | +0.17 (5), +0.23 (7), −0.03 (4), −0.28 (6) | std 1.0–1.6 |
| Camera flow: ascent / descent fraction | 0.40 / 0.36 | — |

**Chain behaviour (all clips)**: 449 gaps > 0.55 s; **261 (58 %) followed by a stroke within 0.55–1.1 s** (rescue); 88 short correction strokes (< 0.30 s after a peak at ≥ 35 % amplitude). In POV clips 41–93 % (median 57 %) of all intervals are > 0.55 s — long-ish gaps are normal, not failure.

**Gaze (low confidence)**: camera motion led stroke events by +0.10 to +0.37 s in 5/7 clips (third-person bob clips +0.47/+0.60 s), lags in 2 clips (−0.58, −0.07 s); corr 0.02–0.10.

## 4. Per-video notes (measured + visual reading of contact sheets)

1. **comeback. (sIepy)** — 3rd-person pink gorilla, dark cinematic edit by drywall, 13 cuts (~6.6 s/shot). Measured: bob signal 0.28 Hz, 26 events, widths 0.45 s, R² 0.79. Visual: long floaty glides between branches, body hangs in a spread-eagle arc, camera slowly orbits; very slow, stylised, lots of screen time with no strokes. Not a cadence reference; good reference for glide/arc silhouette.
2. **st (sIepy)** — 3rd-person blue gorilla, 9 cuts (~12.6 s). Measured: 0.25 Hz bob, 31 events, widths 0.54 s, parabolic R² 0.91. Visual: same floaty style; body swings arm-out, hangs, drifts down slowly; some faster scrambling at 0:30–1:10.
3. **Batman (sIepy)** — 3rd-person red gorilla, 2 cuts (~45 s takes), the priority clip. Measured: aspect signal 1.06 Hz, 143 strokes, intervals mean 0.82 / p50 0.70 / p10 0.36 / p90 1.45 s, CV 0.58, widths mean 0.32 s, R² 0.63. Visual: dark forest, body arcs clearly up then down between branches; arms swing wide on reach and tuck to chest on pull; frequent small re-adjust taps; long stretches of clean chaining with occasional longer pauses.
4. **all dis moneh (sd2016)** — POV purple hands, single 64 s take, 0 cuts, 24 fps. Measured: 0.61 Hz, 39 strokes, intervals p50 1.00 / p10 0.62 / p90 1.63 s, CV 0.45; hands reach to only 0.30–0.33 frame height (lower than others), median hand height 0.06–0.08 → hands mostly tucked low; hand x centred at 0.31 / 0.71. Visual: frantic vertical wall/rock climbing; hands slap surfaces close to the body and vanish below frame, heavy camera spin, little horizontal travel. Style = short low reaches, high camera motion.
5. **The BEST PLAYSTYLE... (Kimbles)** — POV red hands, montage, 17 cuts (~11.9 s/shot). Measured: 1.33 Hz, 283 strokes, intervals p50 0.50 / p10 0.23 / p90 1.30 s, CV 0.68, widths mean 0.29 / p50 0.21 s; alternation 46.5 % alt / 53.5 % same-hand / 17 % double; reach p95 0.42, pull p05 0.027; idle-hand std 0.13. Visual: big red mitts at the bottom corners snapping up into view and ripping back down; rapid multi-player chaining, constant motion, very messy/chaotic timing.
6. **Bat vs Kimbles (Bat)** — POV red hands, 60.7 s prefix only. Measured: 1.38 Hz, 84 strokes, intervals p50 0.43 / p10 0.23 / p90 1.43 s, CV 0.73, widths mean 0.31 / p50 0.20 s; 35 % alt / 65 % same-hand / 17 % double; reach p95 0.44, pull p05 0.04; idle std 0.13. Visual: intro text cards, then fast POV chase/branch sequences with red hands flashing in and out; same-hand double-taps visible.
7. **Late Night Branching (Bat)** — POV red hands, night, 2 cuts (~98 s takes). Measured: 0.82 Hz, 241 strokes, intervals p50 0.77 / p10 0.33 / p90 1.95 s, CV 0.65, widths mean 0.38 / p50 0.27 s; 49 % alt / 51 % same-hand / 19 % double; reach p95 0.41, pull p05 0.14; idle std 0.09. Visual: dark blue-lit forest, red hands large in the lower third, slower deliberate chaining with pauses, hands hover around 0.23 median height (less retracted than Kimbles), end segment switches to spectator "TRASH" clips.

## 5. What "looks human" here (visual + measured)

- **Irregular timing**: CV 0.45–0.73 on inter-stroke intervals; p90 is 2–3× the median. No metronome.
- **Not strict alternation**: same hand repeats ~55 % of the time, with occasional double-hand pulls (~1 in 6 strokes).
- **Idle hand never freezes**: it drifts at ~1/3 of the active hand's amplitude while the other hand pulls.
- **Short active pull, long-ish gap**: pull is 0.2–0.3 s, then a variable hang/glide 0.25–0.6 s (up to ~2.4 s pauses).
- **Arcs, not lines**: vertical motion between strokes is parabolic (R² 0.86); body rises, hangs, falls.
- **Small corrections**: 88 short correction strokes (< 0.30 s, ≥ 35 % amplitude) across 7 clips — quick re-taps after slight overshoot.
- **Rescue after a gap**: 58 % of > 0.55 s gaps end with a stroke within 0.55–1.1 s — tuck briefly, then reach again.
- **Slight left/right asymmetry**: reach peaks match within 0.01 frame height, but timing/alternation is uneven (L vs R means differ up to 0.1 s in POV clips).

## 6. COPY LIST — rules for the auto-branch bot (max 15)

1. **Cadence**: chain at **1.0–1.4 strokes/s** (POV median 1.07; fast clips 1.33–1.38); allow 0.6–0.8 Hz when exploring/regrouping. Never sustain > 1.6/s.
2. **Sample intervals, don't clock them**: draw each inter-stroke interval from a right-skewed distribution with **p10 ≈ 0.25 s, median ≈ 0.55 s, p90 ≈ 1.5 s, hard floor 0.15 s** (per-clip medians 0.43–0.77 s).
3. **Jitter target**: interval **CV 0.55–0.70**; mix ~60 % fast taps (0.2–0.4 s), ~25 % medium (0.5–0.8 s), ~15 % long (1.2–2.4 s).
4. **Stroke duration**: active pull **0.20–0.34 s** (mean 0.29–0.38 s, p50 0.20–0.27 s); quick tap 0.09–0.12 s; heavy pull up to 0.6–0.8 s at p90.
5. **Down-time**: **median 0.22–0.39 s** between strokes (mean 0.45–0.69 s); insert a 0.6–2.4 s pause every ~8–15 strokes.
6. **Hand pattern**: **~45 % strict alternation, ~55 % same-hand repeat, ~17 % double-hand pulls** — not strict L/R alternation.
7. **Reach envelope**: hand extends to **0.41–0.44 of view height above the bottom edge** at peak; median hand hover 0.18–0.33; pull ends at **0.03–0.14** (bottom edge / chest-hip).
8. **Hand lanes**: left hand x ≈ **0.26–0.30** (0.06–0.46), right x ≈ **0.72–0.75** (0.53–0.95) — forward-inward from the shoulder corners, slight inward drift at reach peak.
9. **Idle hand**: while one hand strokes, the other oscillates at **std ≈ 0.09–0.13 frame heights (25–35 % of active amplitude)** — never a frozen pose.
10. **Arc shape**: interpolate body height between strokes as a **parabola** (hang-time curve) rather than linear; rise/fall split ≈ 50/50, net per-stroke drift small (−0.28 to +0.23 body-heights across POV clips).
11. **Up/down balance**: spend ~30–46 % of time rising and ~27–47 % falling; vertical speed 0.15–8 body-heights/s.
12. **Look first**: point head/camera toward the next branch **0.10–0.25 s before the reach** (observed lead +0.10 to +0.37 s in 5/7 clips; low confidence).
13. **Rescue on miss**: tuck for **0.5–1.0 s**, then fire a rescue stroke; 58 % of > 0.55 s gaps resolve in 0.55–1.1 s.
14. **Correction strokes**: after a slightly overshot reach, add a short re-tap **< 0.30 s later at 35–60 % of full amplitude** (about 1 per 8–15 strokes).
15. **Two style presets**: "chain" (rules 1–14, fast POV) and "cinematic float" (sIepy-style: 0.25–0.28 Hz body arc, stroke width 0.45–0.54 s, wide arm-spread hang) for stylish non-racing motion.

*Caveats*: clip 6 is a 60.7 s prefix; cadence relies on peak counting with weak autocorrelation; trajectory/gaze numbers are screen-space proxies; `falls_detected` values are noisy downward-burst counts and were not used in the COPY LIST.
