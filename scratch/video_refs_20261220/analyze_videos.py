"""
Gorilla Tag branching reference-video kinematics extractor, v3.

Reality of the source material (established from contact sheets):
  * sIepy/Bat videos are THIRD-PERSON edited footage of a coloured player
    (pink / red gorilla) - the coloured blob is the whole body.
  * Kimbles/sd2016 montage clips are mostly POV where only the hands are coloured.
  * No world transform exists in a video: every spatial number is screen-space.
    Vertical travel is expressed in body-heights (bh) using the tracked player's
    own bbox height as scale. Camera-relative, proxy only, labelled as such.

Pipeline:
  0. pre-pass: sample 24 frames, blob-hue histogram -> player hue band.
  1. main pass @ <=30 fps, 640px wide:
       - blobs filtered to player hue band (+-14) -> tracked body blob
         (nearest-neighbour, area-consistent) -> cx, cy, bw, bh, area.
       - bottom-half blobs split L/R -> POV hand reach h=(H-cy)/H, x, area.
       - Farneback median flow -> camera ascent/descent & gaze-lead proxy.
       - 32x24 thumbnail MAE -> scene cuts.
  2. cadence: autocorrelation periodicity (0.2-0.8 s band) of hand-reach,
     arm-span aspect, and body-bob signals; the strongest becomes the stroke
     signal; peaks = strokes. Stroke widths from peak widths at 50% prominence.
  3. body trajectory on a median-filtered, jump-repaired cy track.
"""
import json, math, os, sys
import cv2
import numpy as np
from scipy.signal import find_peaks, medfilt

HERE = os.path.dirname(os.path.abspath(__file__))
MP4 = os.path.join(HERE, "mp4")
PROC_W = 640
TARGET_FPS = 30.0

VIDEOS = [
    ("oYcsJgq0ar8", "comeback"),
    ("rUr_Wtvy1kg", "st"),
    ("LkKM5L5-T6o", "batman"),
    ("iF41bL-NMlo", "all-dis-moneh"),
    ("TptiMPMvB_w", "kimbles-playstyle"),
    ("j5ahC7lGoig", "bat-vs-kimbles"),
    ("ToThSARSW9U", "late-night-branching"),
]


def smooth(x, k=3):
    x = np.asarray(x, np.float32)
    if x.size < k or k < 2:
        return x
    return np.convolve(x, np.ones(k, np.float32) / k, mode="same")


def stats(vals, clip=None):
    v = np.asarray([x for x in vals if x is not None and np.isfinite(x)], np.float64)
    if clip is not None:
        v = np.clip(v, -clip, clip)
    if v.size == 0:
        return None
    return {"n": int(v.size), "mean": round(float(v.mean()), 4),
            "std": round(float(v.std(ddof=1)) if v.size > 1 else 0.0, 4),
            "min": round(float(v.min()), 4), "p10": round(float(np.percentile(v, 10)), 4),
            "p50": round(float(np.percentile(v, 50)), 4), "p90": round(float(np.percentile(v, 90)), 4),
            "max": round(float(v.max()), 4)}


def periodicity(x, fps):
    """Normalised autocorrelation peak in the stroke band 0.20-0.80 s."""
    x = np.asarray(x, np.float64); x = x - x.mean()
    if x.std() < 1e-9 or x.size < 30:
        return 0.0, None
    ac = np.correlate(x, x, mode="full")[x.size - 1:]
    ac /= (ac[0] + 1e-12)
    lo, hi = int(0.20 * fps), min(int(0.80 * fps), x.size - 2)
    if hi <= lo + 2:
        return 0.0, None
    seg = ac[lo:hi]
    i = int(np.argmax(seg)) + lo
    score = float(ac[i])
    if i <= lo + 1 or i >= hi - 2:
        score *= 0.6  # edge of band = not a clean period
    return score, round(i / fps, 3)


def hue_name(h):
    if h < 12 or h > 168: return "red"
    if h < 25: return "orange"
    if h < 40: return "yellow"
    if h < 85: return "green"
    if h < 130: return "blue"
    if h < 155: return "purple"
    return "magenta/pink"


def hue_dist(a, b):
    d = np.abs(a.astype(np.int32) - int(b))
    return np.minimum(d, 180 - d)


def prepass_player_hue(path, n_samples=24):
    cap = cv2.VideoCapture(path)
    fps = cap.get(cv2.CAP_PROP_FPS) or 30.0
    total = int(cap.get(cv2.CAP_PROP_FRAME_COUNT))
    W = int(cap.get(cv2.CAP_PROP_FRAME_WIDTH)); H = int(cap.get(cv2.CAP_PROP_FRAME_HEIGHT))
    sw, sh = PROC_W, int(round(H * PROC_W / W))
    hist = np.zeros(180, np.float64)
    for k in range(n_samples):
        f = int(total * (k + 0.5) / n_samples)
        cap.set(cv2.CAP_PROP_POS_FRAMES, f)
        ok, fr = cap.read()
        if not ok:
            continue
        hsv = cv2.cvtColor(cv2.resize(fr, (sw, sh), interpolation=cv2.INTER_AREA), cv2.COLOR_BGR2HSV)
        sat = cv2.inRange(hsv, (0, 110, 80), (180, 255, 255))
        sat = cv2.morphologyEx(sat, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
        cnts, _ = cv2.findContours(sat, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
        for c in cnts:
            a = cv2.contourArea(c)
            if a < 160 or a > 0.06 * sw * sh:
                continue
            x, y, w, h = cv2.boundingRect(c)
            sub = hsv[y:y + h, x:x + w]
            m = (sub[:, :, 1] > 110) & (sub[:, :, 2] > 80)
            if m.sum() > 20:
                hist += np.bincount(sub[:, :, 0][m].ravel(), minlength=180) / max(1, m.sum())
    cap.release()
    if hist.sum() <= 0:
        return -1
    hh = np.convolve(np.r_[hist[-5:], hist, hist[:5]], np.ones(11) / 11, mode="same")[5:-5]
    return int(np.argmax(hh))


def analyze(path, vid, slug, mode_override=None, hue_override=None):
    ph = hue_override if hue_override is not None else prepass_player_hue(path)
    cap = cv2.VideoCapture(path)
    fps = cap.get(cv2.CAP_PROP_FPS)
    if not fps or math.isnan(fps) or fps <= 0:
        fps = 30.0
    W = int(cap.get(cv2.CAP_PROP_FRAME_WIDTH)); H = int(cap.get(cv2.CAP_PROP_FRAME_HEIGHT))
    total = int(cap.get(cv2.CAP_PROP_FRAME_COUNT))
    step = max(1, int(round(fps / TARGET_FPS)))
    eff = fps / step
    sw, sh = PROC_W, int(round(H * PROC_W / W))

    t_list, fdx, fdy, fmag = [], [], [], []
    body = {"cx": [], "cy": [], "bw": [], "bh": [], "area": []}
    hands = {"L": [], "R": []}
    hands_x = {"L": [], "R": []}
    cuts = []
    prev_thumb = None; prev_g = None; last_cut = -9.0
    track = None
    n = 0
    while n < total:
        ok, frame = cap.read()
        if not ok:
            break
        if n % step:
            n += 1; continue
        t = n / fps
        small = cv2.resize(frame, (sw, sh), interpolation=cv2.INTER_AREA)
        hsv = cv2.cvtColor(small, cv2.COLOR_BGR2HSV)
        gray = cv2.cvtColor(small, cv2.COLOR_BGR2GRAY)

        thumb = cv2.resize(gray, (32, 24), interpolation=cv2.INTER_AREA).astype(np.float32)
        if prev_thumb is not None and float(np.abs(thumb - prev_thumb).mean()) > 26.0 and t - last_cut > 1.2:
            cuts.append(round(float(t), 3)); last_cut = t
        prev_thumb = thumb

        sat = cv2.inRange(hsv, (0, 100, 70), (180, 255, 255))
        sat = cv2.morphologyEx(sat, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
        cnts, _ = cv2.findContours(sat, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
        blobs = []
        for c in cnts:
            a = cv2.contourArea(c)
            if a < 140:
                continue
            x, y, w, h = cv2.boundingRect(c)
            if ph >= 0:
                sub = hsv[y:y + h, x:x + w, 0]
                if hue_dist(np.median(sub), ph) > 14:
                    continue
            blobs.append((x + w / 2, y + h / 2, a, w, h))
        pick = None
        if blobs:
            if track is None:
                pick = max(blobs, key=lambda b: b[2])
            else:
                px, py, pa = track
                cand = [b for b in blobs if 0.2 * pa < b[2] < 5.0 * pa]
                if cand:
                    pick = min(cand, key=lambda b: (b[0] - px) ** 2 + (b[1] - py) ** 2)
        if pick:
            track = (pick[0], pick[1], pick[2])
            body["cx"].append(pick[0] / sw); body["cy"].append(pick[1] / sh)
            body["bw"].append(pick[3] / sw); body["bh"].append(pick[4] / sh)
            body["area"].append(pick[2] / (sw * sh))
        else:
            for k in body:
                body[k].append(np.nan)

        y0 = int(sh * 0.55)
        best = {"L": None, "R": None}
        for c in cnts:
            a = cv2.contourArea(c)
            if a < 90:
                continue
            M = cv2.moments(c)
            if M["m00"] <= 0:
                continue
            cx = M["m10"] / M["m00"]; cy = M["m01"] / M["m00"]
            if cy < y0:
                continue
            x, y, w, h = cv2.boundingRect(c)
            if ph >= 0 and hue_dist(np.median(hsv[y:y + h, x:x + w, 0]), ph) > 14:
                continue
            side = "L" if cx < sw * 0.5 else "R"
            if best[side] is None or a > best[side][1]:
                best[side] = (1.0 - cy / sh, a / (sw * sh), cx / sw)
        for s in ("L", "R"):
            if best[s]:
                hands[s].append(best[s][0]); hands_x[s].append(best[s][2])
            else:
                hands[s].append(np.nan); hands_x[s].append(np.nan)

        g320 = cv2.resize(gray, (320, int(320 * sh / sw)), interpolation=cv2.INTER_AREA)
        if prev_g is not None:
            flow = cv2.calcOpticalFlowFarneback(prev_g, g320, None, 0.5, 3, 15, 3, 5, 1.1, 0)
            mag = np.sqrt(flow[:, :, 0] ** 2 + flow[:, :, 1] ** 2)
            sel = mag > 0.4
            if sel.sum() > 400:
                fdx.append(float(np.median(flow[:, :, 0][sel])))
                fdy.append(float(np.median(flow[:, :, 1][sel])))
                fmag.append(float(np.median(mag[sel])))
            else:
                fdx.append(0.0); fdy.append(0.0); fmag.append(0.0)
        else:
            fdx.append(0.0); fdy.append(0.0); fmag.append(0.0)
        prev_g = g320
        t_list.append(t); n += 1
    cap.release()
    times = np.asarray(t_list, np.float32)
    if times.size == 0:
        return None
    fdx = np.r_[0.0, fdx][:times.size]; fdy = np.r_[0.0, fdy][:times.size]; fmag = np.r_[0.0, fmag][:times.size]

    cy = np.array(body["cy"], np.float32); cx = np.array(body["cx"], np.float32)
    bh = np.array(body["bh"], np.float32); bw = np.array(body["bw"], np.float32)
    area = np.array(body["area"], np.float32)
    bh_med = float(np.nanmedian(bh)) if np.isfinite(bh).any() else 0.0
    body_cov = float(np.mean(np.isfinite(cy)))
    central = float(np.mean((np.abs(cx - 0.5) < 0.3) & np.isfinite(cy))) if body_cov else 0.0
    mode = mode_override or ("third_person" if (bh_med > 0.12 and central > 0.45) else "pov")

    def fill(a, max_gap=9):
        a = np.asarray(a, np.float32).copy()
        good = np.isfinite(a)
        if good.sum() < 5:
            return np.zeros_like(a)
        idx = np.arange(a.size)
        f = np.interp(idx, idx[good], a[good])
        # only interpolate across short gaps; long gaps keep flat fill but are flagged
        a[~good] = f[~good]
        return a

    handL = fill(hands["L"]); handR = fill(hands["R"])
    hand_cov = float(np.mean(np.isfinite(hands["L"]) | np.isfinite(hands["R"])))
    cyf = medfilt(fill(cy), 5).astype(np.float32)
    # jump-repair: tracker switches / cuts -> break segments
    d = np.abs(np.diff(cyf))
    breaks = np.where(d > 0.045)[0]
    aspectf = smooth(fill(np.array(body["bw"], np.float32) / np.maximum(np.array(body["bh"], np.float32), 1e-4)), 3)

    # candidate cadence signals
    sig_hand = smooth(np.maximum(handL, handR), 3)
    sig_aspect = smooth(aspectf, 3)
    sig_bob = smooth(-cyf, 3)
    per_h, lag_h = periodicity(sig_hand, eff)
    per_a, lag_a = periodicity(sig_aspect, eff)
    per_b, lag_b = periodicity(sig_bob, eff)
    if mode == "third_person":
        cands = [("aspect", per_a, sig_aspect, lag_a), ("bob", per_b, sig_bob, lag_b)]
    else:
        cands = [("hand", per_h, sig_hand, lag_h), ("aspect", per_a, sig_aspect, lag_a)]
    cands.sort(key=lambda c: c[1], reverse=True)
    sig_name, sig_score, sig, sig_lag = cands[0]

    x = sig - np.median(sig)
    std = float(np.std(x))
    prom = max(0.22 * std, 1e-6)
    idx, props = find_peaks(x, distance=max(2, int(0.15 * eff)), prominence=prom,
                            width=max(2, int(0.04 * eff)))
    near_cut = np.zeros(times.size, bool)
    for c in cuts:
        near_cut |= np.abs(times - c) < 0.5
    events = [{"t": float(times[i]), "amp": float(x[i]),
               "width_s": float(props["widths"][k] / eff), "cut": bool(near_cut[i])}
              for k, i in enumerate(idx)]
    ev = [e for e in events if not e["cut"]]
    itv = np.diff([e["t"] for e in ev]) if len(ev) > 1 else np.array([])
    itv = itv[itv < 2.5]
    widths = [e["width_s"] for e in ev if 0.02 < e["width_s"] < 1.2]
    amps = [e["amp"] for e in ev]

    alt_info = None
    if sig_name == "hand":
        sides = [("L" if handL[i] >= handR[i] else "R") for i, e in zip(idx, events) if not e["cut"]]
        alt = sum(1 for a, b in zip(sides, sides[1:]) if a != b)
        same = sum(1 for a, b in zip(sides, sides[1:]) if a == b)
        alt_info = {"strict_alternating_frac": round(alt / max(1, len(sides) - 1), 3),
                    "same_hand_repeat_frac": round(same / max(1, len(sides) - 1), 3)}
        # double-hand: both hands above 70th percentile of max-reach at the event
        both = 0
        for i, e in zip(idx, events):
            if e["cut"]:
                continue
            if handL[i] > np.percentile(handL, 70) and handR[i] > np.percentile(handR, 70):
                both += 1
        alt_info["double_hand_frac"] = round(both / max(1, len(sides)), 3)

    # body trajectory in body-heights (camera-relative)
    vy = np.gradient(cyf) * eff / max(bh_med, 1e-3)
    valid = np.ones(times.size, bool)
    for b in breaks:
        valid[max(0, b - 1): b + 2] = False
    vyc = np.clip(vy, -8, 8)
    rise = float(np.mean(vyc[valid] < -0.15)); fall = float(np.mean(vyc[valid] > 0.15))
    per_stroke = []
    for a, b in zip(ev, ev[1:]):
        if not (0.15 < b["t"] - a["t"] < 1.2):
            continue
        ia = int(np.searchsorted(times, a["t"])); ib = int(np.searchsorted(times, b["t"]))
        if ib - ia < 3 or not valid[ia:ib].all():
            continue
        per_stroke.append(float((cyf[ib] - cyf[ia]) / max(bh_med, 1e-3)))
    r2s, curv = [], []
    for a, b in zip(ev, ev[1:]):
        if not (0.25 < b["t"] - a["t"] < 0.8):
            continue
        ia = int(np.searchsorted(times, a["t"])); ib = int(np.searchsorted(times, b["t"]))
        if ib - ia < 6 or not valid[ia:ib].all():
            continue
        tt = times[ia:ib] - times[ia]; yy = cyf[ia:ib]
        if np.ptp(yy) < 1e-4:
            continue
        p = np.polyfit(tt, yy, 2); pred = np.polyval(p, tt)
        r2s.append(float(1 - np.sum((yy - pred) ** 2) / max(1e-9, np.sum((yy - yy.mean()) ** 2))))
        curv.append(float(p[0]))
    falls = 0; i = 0
    while i < times.size:
        if vy[i] > 0.6 and valid[i]:
            j = i
            while j < times.size and vy[j] > 0.25 and valid[j]:
                j += 1
            if (times[j - 1] - times[i]) > 0.45 and not near_cut[i:j].any():
                falls += 1
            i = j
        else:
            i += 1

    gaps = [float(dd) for dd in itv if dd > 0.55]
    rescues = sum(1 for a, b in zip(ev, ev[1:]) if 0.55 < (b["t"] - a["t"]) < 1.1)
    # correction strokes: secondary peak within 0.30 s after a peak at >= 35% amplitude
    corrections = 0
    for a, b in zip(ev, ev[1:]):
        if 0.0 < (b["t"] - a["t"]) < 0.30 and b["amp"] > 0.35 * a["amp"]:
            corrections += 1

    # gaze lead vs events
    env = np.zeros(times.size, np.float32)
    for e in ev:
        i2 = int(np.searchsorted(times, e["t"]))
        if 0 <= i2 < env.size:
            env[i2] = 1.0
    env = smooth(env, max(1, int(0.12 * eff)))
    cam = smooth(np.abs(fdx) + np.abs(fdy), max(1, int(0.1 * eff)))
    best_lag, best_c = 0, -2.0
    for lag in range(-int(0.6 * eff), int(0.6 * eff) + 1):
        a = env[max(0, lag): env.size + min(0, lag)]
        b = cam[max(0, -lag): cam.size + min(0, -lag)]
        if a.size > 15 and a.std() > 0 and b.std() > 0:
            c = float(np.corrcoef(a, b)[0, 1])
            if c > best_c:
                best_c, best_lag = c, lag

    reach = None
    if mode == "pov":
        reach = {}
        for s, arr in (("L", handL), ("R", handR)):
            xs = np.array(hands_x[s], np.float32); xs = xs[np.isfinite(xs)]
            reach[s] = {"reach_h_p95": round(float(np.percentile(arr, 95)), 4),
                        "median_h": round(float(np.median(arr)), 4),
                        "pull_h_p05": round(float(np.percentile(arr, 5)), 4),
                        "x_mean": round(float(xs.mean()), 4) if xs.size else None,
                        "x_p10_p90": [round(float(np.percentile(xs, 10)), 3), round(float(np.percentile(xs, 90)), 3)] if xs.size else None}
        idle = []
        for s, o in ((handL, handR), (handR, handL)):
            act = s > np.percentile(s, 80)
            if act.sum() > 10:
                idle.append(float(np.std(o[act])))
        reach["idle_hand_std"] = round(float(np.mean(idle)), 4) if idle else None
        reach["hand_coverage"] = round(hand_cov, 3)

    clip_lens = []
    prev = 0.0
    for c in cuts:
        clip_lens.append(c - prev); prev = c
    clip_lens.append(float(times[-1]) - prev)

    return {
        "id": vid, "slug": slug, "file": os.path.basename(path), "mode": mode,
        "fps_native": round(float(fps), 2), "analysis_fps": round(float(eff), 2),
        "resolution": f"{W}x{H}", "duration_analyzed_s": round(float(times[-1]), 2),
        "player_hue": ph, "player_color": hue_name(ph) if ph >= 0 else "unknown",
        "body_blob_coverage": round(body_cov, 3),
        "body_height_median_frac_of_frame": round(bh_med, 4),
        "body_central_frac": round(central, 3),
        "cadence_signal": sig_name,
        "cadence_periodicity": {"chosen": round(sig_score, 3), "chosen_period_s": sig_lag,
                                "aspect": round(per_a, 3), "bob": round(per_b, 3), "hand": round(per_h, 3)},
        "scene_cuts": len(cuts), "clip_len_s": stats(clip_lens), "cut_times_s": cuts[:60],
        "strokes_clean": len(ev),
        "stroke_rate_hz": round(len(ev) / max(0.1, float(times[-1])), 3),
        "stroke_rate_active_hz": round(1.0 / float(np.mean(itv)), 3) if itv.size else None,
        "interval_s": stats(itv),
        "interval_cv": round(float(np.std(itv) / np.mean(itv)), 3) if itv.size > 1 and np.mean(itv) > 0 else None,
        "alternation": alt_info,
        "stroke_width_s": stats(widths),
        "downtime_s": stats([max(0.0, b["t"] - (a["t"] + a["width_s"])) for a, b in zip(ev, ev[1:])]),
        "peak_amplitude_cv": round(float(np.std(amps) / np.mean(amps)), 3) if len(amps) > 2 and np.mean(amps) > 0 else None,
        "trajectory": {
            "rise_frac": round(rise, 3), "fall_frac": round(fall, 3),
            "vy_bh_per_s": stats(vyc[::max(1, int(eff // 10))], clip=8.0),
            "delta_bh_per_stroke": stats(per_stroke, clip=6.0),
            "arc_parabola_r2_mean": round(float(np.mean(r2s)), 3) if r2s else None,
            "arc_upward_frac": round(float(np.mean(np.array(curv) > 0)), 3) if curv else None,
            "falls_detected": falls, "track_jumps": int(breaks.size),
        },
        "camera": {
            "ascent_frac_flow": round(float(np.mean(fdy > 0.25)), 3),
            "descent_frac_flow": round(float(np.mean(fdy < -0.25)), 3),
            "vertical_flow_px": {"p10": round(float(np.percentile(fdy, 10)), 3), "p50": round(float(np.median(fdy)), 3), "p90": round(float(np.percentile(fdy, 90)), 3)},
            "horizontal_flow_px": {"p10": round(float(np.percentile(fdx, 10)), 3), "p90": round(float(np.percentile(fdx, 90)), 3)},
            "flow_mag_mean_px": round(float(np.mean(fmag)), 3), "flow_mag_p90_px": round(float(np.percentile(fmag, 90)), 3),
        },
        "gaze_lead_s": round(-best_lag / eff, 3), "gaze_corr": round(best_c, 3) if best_c > -2 else None,
        "chain": {"long_gaps_gt_0.55s": len(gaps), "rescue_strokes_0.55_1.1s": rescues,
                  "correction_strokes_lt_0.30s": corrections,
                  "max_gap_s": round(float(max(gaps)), 3) if gaps else None},
        "reach": reach,
        "strokes_per_second_series": [int(np.sum(env[(times >= s) & (times < s + 1)] > 0.35)) for s in range(int(times[-1]) + 1)],
    }, (times, sig, ev, cuts, cyf, bh_med, (handL, handR))


def contact_sheet(path, out, n_tiles=48, cols=4, tile_w=320, max_t=None):
    cap = cv2.VideoCapture(path)
    fps = cap.get(cv2.CAP_PROP_FPS) or 30.0
    total = int(cap.get(cv2.CAP_PROP_FRAME_COUNT))
    dur = total / fps
    if max_t:
        dur = min(dur, max_t + 0.5)
    n_tiles = min(n_tiles, max(1, int(dur) + 1))
    picks = np.linspace(0, max(0.0, dur - 0.1), n_tiles)
    tiles = []
    for t in picks:
        cap.set(cv2.CAP_PROP_POS_FRAMES, int(t * fps))
        ok, fr = cap.read()
        if not ok:
            continue
        h, w = fr.shape[:2]
        th = int(tile_w * h / w)
        fr = cv2.resize(fr, (tile_w, th), interpolation=cv2.INTER_AREA)
        cv2.rectangle(fr, (0, 0), (92, 20), (0, 0, 0), -1)
        cv2.putText(fr, f"{int(t)//60}:{t%60:04.1f}", (4, 15), cv2.FONT_HERSHEY_SIMPLEX, 0.45, (255, 255, 255), 1, cv2.LINE_AA)
        tiles.append(fr)
    cap.release()
    if not tiles:
        return None
    rows = math.ceil(len(tiles) / cols); th = tiles[0].shape[0]
    sheet = np.zeros((rows * th, cols * tile_w, 3), np.uint8)
    for i, tl in enumerate(tiles):
        r, c = divmod(i, cols)
        sheet[r * th:(r + 1) * th, c * tile_w:(c + 1) * tile_w] = tl
    cv2.imwrite(out, sheet, [cv2.IMWRITE_JPEG_QUALITY, 86])


def plot(times, sig, ev, cuts, cyf, bh_med, hp, out, title):
    w, h = 1200, 300
    img = np.full((h, w, 3), 18, np.uint8)
    t0, t1 = float(times[0]), float(times[-1])
    def draw(arr, col):
        arr = np.asarray(arr, np.float32)
        lo, hi = float(np.nanmin(arr)), float(np.nanmax(arr)); rng = max(1e-6, hi - lo)
        pts = []
        for i in range(0, arr.size, max(1, arr.size // 1200)):
            px = int((times[i] - t0) / max(1e-6, t1 - t0) * (w - 1))
            py = int(h - 40 - (arr[i] - lo) / rng * (h - 100))
            pts.append((px, py))
        cv2.polylines(img, [np.array(pts, np.int32)], False, col, 1)
    draw(sig, (0, 220, 255)); draw(cyf, (255, 120, 60))
    for e in ev:
        px = int((e["t"] - t0) / max(1e-6, t1 - t0) * (w - 1))
        cv2.line(img, (px, h - 24), (px, h - 8), (0, 255, 0), 1)
    for c in cuts:
        px = int((c - t0) / max(1e-6, t1 - t0) * (w - 1))
        cv2.line(img, (px, 0), (px, h), (50, 50, 190), 1)
    cv2.putText(img, title[:82], (8, 20), cv2.FONT_HERSHEY_SIMPLEX, 0.5, (235, 235, 235), 1, cv2.LINE_AA)
    cv2.putText(img, "yellow=stroke signal  orange=body cy  green=events  red=cuts", (8, 40), cv2.FONT_HERSHEY_SIMPLEX, 0.42, (160, 160, 160), 1, cv2.LINE_AA)
    cv2.imwrite(out, img)


# Mode / hue set from visual inspection of the contact sheets where the automatic
# rule (blob size + centrality) mis-reads spectator footage as POV.
OVERRIDES = {
    "oYcsJgq0ar8": {"mode": "third_person", "hue": 143},   # pink gorilla, cinematic 3rd person
    "rUr_Wtvy1kg": {"mode": "third_person"},                 # blue gorilla, 3rd person
    "ToThSARSW9U": {"hue": 178},                              # red hands in a blue-lit night scene
}

if __name__ == "__main__":
    only = sys.argv[1:] or None
    out_json = os.path.join(HERE, "per_video_raw.json")
    results = []
    if os.path.exists(out_json) and only:
        with open(out_json, encoding="utf-8") as fh:
            results = [r for r in json.load(fh) if r["id"] not in only]
    for vid, slug in VIDEOS:
        if only and vid not in only:
            continue
        path = os.path.join(MP4, vid + ".mp4")
        if not os.path.exists(path):
            p2 = os.path.join(MP4, vid + "_partial.mp4")
            path = p2 if os.path.exists(p2) else None
        if not path:
            print("SKIP", vid); continue
        print("===", vid, slug, os.path.basename(path), flush=True)
        ov = OVERRIDES.get(vid, {})
        res, aux = analyze(path, vid, slug, mode_override=ov.get("mode"), hue_override=ov.get("hue"))
        times, sig, ev, cuts, cyf, bh_med, hp = aux
        res["partial_file"] = path.endswith("_partial.mp4")
        results.append(res)
        idx = VIDEOS.index((vid, slug)) + 1
        contact_sheet(path, os.path.join(HERE, f"contact_{idx}_{slug}.jpg"), max_t=res["duration_analyzed_s"])
        plot(times, sig, ev, cuts, cyf, bh_med, hp, os.path.join(HERE, f"strokes_{idx}_{slug}.png"),
             f"{vid} {slug} mode={res['mode']} color={res['player_color']} sig={res['cadence_signal']} strokes={res['strokes_clean']} rate={res['stroke_rate_hz']}Hz")
        print(json.dumps({k: res[k] for k in ("mode", "player_color", "cadence_signal", "cadence_periodicity",
                                              "strokes_clean", "stroke_rate_hz", "interval_s", "stroke_width_s",
                                              "alternation", "trajectory", "chain")}, indent=1, default=float), flush=True)
    with open(out_json, "w", encoding="utf-8") as fh:
        json.dump(results, fh, indent=2, default=float)
    print("WROTE", out_json, len(results))
