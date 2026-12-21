"""Build reference_kinematics.json (per-video + aggregate) from per_video_raw.json + video_meta.json."""
import json, os, statistics as st

HERE = os.path.dirname(os.path.abspath(__file__))
raw = json.load(open(os.path.join(HERE, "per_video_raw.json"), encoding="utf-8"))
meta = {m["id"]: m for m in json.load(open(os.path.join(HERE, "video_meta.json"), encoding="utf-8"))}
ORDER = ["oYcsJgq0ar8", "rUr_Wtvy1kg", "LkKM5L5-T6o", "iF41bL-NMlo", "TptiMPMvB_w", "j5ahC7lGoig", "ToThSARSW9U"]
raw_by = {r["id"]: r for r in raw}

METHODS = {
    "stroke_cadence": "MEASURED (medium-high confidence): per-frame colour-blob tracking at 30 fps; stroke events = peaks of the strongest periodic signal per video (POV: max hand reach height h=(H-cy)/H; third-person: arm-span aspect ratio / body bob). Cut frames (+-0.5 s) excluded.",
    "alternation": "MEASURED for POV clips only (which hand blob is higher at each peak). Third-person clips: not measurable.",
    "reach": "MEASURED (medium confidence, POV clips only): hand blob centroid height as fraction of frame height from bottom; x as fraction of width. No depth, so no metric arm length.",
    "body_trajectory": "PROXY (low-medium confidence): tracked player bbox centroid in screen space, converted to body-heights (bh) via median bbox height. Third-person camera follows the player, so screen motion under-represents world travel. vy clipped to +-8 bh/s, tracker jumps >0.045 frame/frame removed.",
    "gaze": "PROXY (low confidence): Farneback median flow magnitude vs stroke event envelope, best cross-correlation lag over +-0.6 s. Positive gaze_lead_s = camera turns before the stroke.",
    "chain": "MEASURED (medium confidence): intervals between consecutive stroke peaks; long gap >0.55 s = freefall/regroup, 0.55-1.1 s follow-up = rescue stroke; correction stroke = secondary peak <0.30 s at >=35% amplitude.",
    "visual": "VISUAL ESTIMATE (human-style reading of contact sheets, medium confidence, qualitative).",
}


def get(r, path, default=None):
    cur = r
    for k in path.split("."):
        if cur is None:
            return default
        cur = cur.get(k) if isinstance(cur, dict) else None
    return default if cur is None else cur


per_video = []
for i, vid in enumerate(ORDER, 1):
    r = raw_by.get(vid)
    if not r:
        continue
    m = meta.get(vid, {})
    pr = m.get("probe") or {}
    per_video.append({
        "index": i, "id": vid, "url": m.get("url"), "slug": r["slug"],
        "title": m.get("title"), "uploader": m.get("uploader"),
        "upload_date": m.get("upload_date"), "views": m.get("view_count"),
        "duration_s": pr.get("duration_s") or r["duration_analyzed_s"],
        "duration_analyzed_s": r["duration_analyzed_s"],
        "resolution": r["resolution"], "fps_native": r["fps_native"],
        "download": "full mp4" if not r.get("partial_file") else "PARTIAL ONLY (first ~60.7 s decodable; YouTube 403/SABR block on the rest)",
        "footage_mode": r["mode"],
        "player_color": r["player_color"],
        "scene_cuts": r["scene_cuts"], "clip_len_s": r["clip_len_s"],
        "cadence": {
            "signal_used": r["cadence_signal"], "periodicity": r["cadence_periodicity"],
            "strokes": r["strokes_clean"], "rate_hz": r["stroke_rate_hz"],
            "rate_active_hz": r["stroke_rate_active_hz"],
            "interval_s": r["interval_s"], "interval_cv": r["interval_cv"],
            "stroke_width_s": r["stroke_width_s"], "downtime_s": r["downtime_s"],
            "peak_amplitude_cv": r["peak_amplitude_cv"],
            "alternation": r["alternation"],
        },
        "reach": r["reach"] if r["mode"] == "pov" else None,
        "body_trajectory": r["trajectory"],
        "camera": r["camera"],
        "gaze": {"lead_s": r["gaze_lead_s"], "corr": r["gaze_corr"]},
        "chain": r["chain"],
        "body_blob_coverage": r["body_blob_coverage"],
        "body_height_median_frac_of_frame": r["body_height_median_frac_of_frame"],
        "strokes_per_second_series": r["strokes_per_second_series"],
    })

# ---- aggregates ----
def vals(path, only_pov=False, sig=None):
    out = []
    for r in per_video:
        if only_pov and r["footage_mode"] != "pov":
            continue
        if sig and r["cadence"]["signal_used"] != sig:
            continue
        v = get(r, path)
        if v is not None:
            out.append(v)
    return out


def agg(v):
    v = [x for x in v if x is not None]
    if not v:
        return None
    return {"n_videos": len(v), "median": round(float(st.median(v)), 4),
            "min": round(float(min(v)), 4), "max": round(float(max(v)), 4),
            "mean": round(float(st.mean(v)), 4)}


pov = [r for r in per_video if r["footage_mode"] == "pov"]
tp = [r for r in per_video if r["footage_mode"] == "third_person"]
total_strokes = sum(r["cadence"]["strokes"] for r in per_video)
total_dur = sum(r["duration_analyzed_s"] for r in per_video)

aggregate = {
    "videos": {"total": len(per_video), "pov": len(pov), "third_person": len(tp),
               "pov_ids": [r["id"] for r in pov], "third_person_ids": [r["id"] for r in tp]},
    "pooled": {"strokes": total_strokes, "duration_s": round(total_dur, 1),
               "overall_rate_hz": round(total_strokes / max(1.0, total_dur), 3)},
    "cadence": {
        "rate_hz_all": agg([r["cadence"]["rate_hz"] for r in per_video]),
        "rate_hz_pov": agg([r["cadence"]["rate_hz"] for r in pov]),
        "rate_hz_third_person": agg([r["cadence"]["rate_hz"] for r in tp]),
        "interval_mean_s_pov": agg([get(r, "cadence.interval_s.mean") for r in pov]),
        "interval_p50_s_pov": agg([get(r, "cadence.interval_s.p50") for r in pov]),
        "interval_p10_s_pov": agg([get(r, "cadence.interval_s.p10") for r in pov]),
        "interval_p90_s_pov": agg([get(r, "cadence.interval_s.p90") for r in pov]),
        "interval_min_s_pov": agg([get(r, "cadence.interval_s.min") for r in pov]),
        "interval_max_s_pov": agg([get(r, "cadence.interval_s.max") for r in pov]),
        "interval_cv_pov": agg([r["cadence"]["interval_cv"] for r in pov]),
        "stroke_width_mean_s_pov": agg([get(r, "cadence.stroke_width_s.mean") for r in pov]),
        "stroke_width_p50_s_pov": agg([get(r, "cadence.stroke_width_s.p50") for r in pov]),
        "downtime_mean_s_pov": agg([get(r, "cadence.downtime_s.mean") for r in pov]),
        "downtime_p50_s_pov": agg([get(r, "cadence.downtime_s.p50") for r in pov]),
        "alternation_pov": {
            "strict_alternating_frac": agg([get(r, "cadence.alternation.strict_alternating_frac") for r in pov]),
            "same_hand_repeat_frac": agg([get(r, "cadence.alternation.same_hand_repeat_frac") for r in pov]),
            "double_hand_frac": agg([get(r, "cadence.alternation.double_hand_frac") for r in pov]),
        },
        "rate_hz_all_per_video": {r["id"]: r["cadence"]["rate_hz"] for r in per_video},
    },
    "reach_pov": {
        "hand_reach_h_p95": agg([get(r, "reach.L.reach_h_p95") for r in pov] + [get(r, "reach.R.reach_h_p95") for r in pov]),
        "hand_pull_h_p05": agg([get(r, "reach.L.pull_h_p05") for r in pov] + [get(r, "reach.R.pull_h_p05") for r in pov]),
        "hand_x_mean": agg([get(r, "reach.L.x_mean") for r in pov] + [get(r, "reach.R.x_mean") for r in pov]),
        "idle_hand_std": agg([get(r, "reach.idle_hand_std") for r in pov]),
    },
    "trajectory": {
        "rise_frac": agg([get(r, "body_trajectory.rise_frac") for r in per_video]),
        "fall_frac": agg([get(r, "body_trajectory.fall_frac") for r in per_video]),
        "arc_parabola_r2_mean": agg([get(r, "body_trajectory.arc_parabola_r2_mean") for r in per_video]),
        "falls_detected": {r["id"]: r["body_trajectory"]["falls_detected"] for r in per_video},
        "vy_bh_per_s_p10_p50_p90_median_across_videos": {
            "p10": agg([get(r, "body_trajectory.vy_bh_per_s.p10") for r in per_video]),
            "p50": agg([get(r, "body_trajectory.vy_bh_per_s.p50") for r in per_video]),
            "p90": agg([get(r, "body_trajectory.vy_bh_per_s.p90") for r in per_video]),
        },
    },
    "camera_flow": {
        "ascent_frac_flow": agg([get(r, "camera.ascent_frac_flow") for r in per_video]),
        "descent_frac_flow": agg([get(r, "camera.descent_frac_flow") for r in per_video]),
        "flow_mag_mean_px": agg([get(r, "camera.flow_mag_mean_px") for r in per_video]),
    },
    "gaze": {
        "lead_s": agg([get(r, "gaze.lead_s") for r in per_video]),
        "corr": agg([get(r, "gaze.corr") for r in per_video]),
    },
    "chain": {
        "long_gaps_gt_0.55s_total": sum(r["chain"]["long_gaps_gt_0.55s"] for r in per_video),
        "rescue_strokes_0.55_1.1s_total": sum(r["chain"]["rescue_strokes_0.55_1.1s"] for r in per_video),
        "correction_strokes_lt_0.30s_total": sum(r["chain"]["correction_strokes_lt_0.30s"] for r in per_video),
        "long_gap_share_of_intervals_pov": agg([r["chain"]["long_gaps_gt_0.55s"] / max(1, get(r, "cadence.interval_s.n", 1)) for r in pov]),
    },
    "montage": {
        "scene_cuts": {r["id"]: r["scene_cuts"] for r in per_video},
        "clip_len_s_mean": agg([get(r, "clip_len_s.mean") for r in per_video]),
    },
}

out = {"_about": {
    "purpose": "Reference kinematics of expert Gorilla Tag branching players extracted from 7 YouTube videos for the auto-branch bot animation model.",
    "scale_units": "Screen-space fractions (h = fraction of frame height from bottom; x = fraction of frame width). Vertical body travel in body-heights (bh) = tracked bbox height. No metric world units exist in video.",
    "footage_modes": "third_person = spectator/edited footage where the coloured blob is the whole gorilla (clips 1,2,3); pov = the player's own coloured hands at the bottom of the frame (clips 4,5,6,7).",
    "confidence": "HIGH = directly measured in pixels; MEDIUM = measured proxy with known confounds (camera follow, occlusion, edits); LOW = indirect proxy; VISUAL = read from contact sheets.",
    "methods": METHODS},
    "per_video": per_video,
    "aggregate": aggregate}

with open(os.path.join(HERE, "reference_kinematics.json"), "w", encoding="utf-8") as fh:
    json.dump(out, fh, indent=2)

# console summary for report writing
print("=== SUMMARY ===")
for r in per_video:
    c = r["cadence"]
    print(f"{r['index']} {r['id']} {r['slug']:22s} {r['footage_mode']:12s} col={r['player_color']:11s} dur={r['duration_analyzed_s']:6.1f}s "
          f"sig={c['signal_used']:6s} per={c['periodicity']['chosen']} strokes={c['strokes']:4d} rate={c['rate_hz']} "
          f"itv mean/p50/p10/p90={get(r,'cadence.interval_s.mean')}/{get(r,'cadence.interval_s.p50')}/{get(r,'cadence.interval_s.p10')}/{get(r,'cadence.interval_s.p90')} "
          f"cv={c['interval_cv']} width_mean={get(r,'cadence.stroke_width_s.mean')} cuts={r['scene_cuts']} cutslen={get(r,'clip_len_s.mean')}")
    print(f"     alt={c['alternation']} reachL={get(r,'reach.L')} reachR={get(r,'reach.R')} idle={get(r,'reach.idle_hand_std')}")
    print(f"     traj rise={get(r,'body_trajectory.rise_frac')} fall={get(r,'body_trajectory.fall_frac')} r2={get(r,'body_trajectory.arc_parabola_r2_mean')} "
          f"d_bh={get(r,'body_trajectory.delta_bh_per_stroke.mean')} falls={r['body_trajectory']['falls_detected']} chain={r['chain']} gaze={r['gaze']}")
print("=== AGG ===")
print(json.dumps({k: aggregate[k] for k in ("pooled", "cadence", "reach_pov", "trajectory", "camera_flow", "gaze", "chain", "montage")}, indent=1))
