"""Compute measured human-motion statistics from the mocap reference JSONs.

Writes mocap_stats.json next to this script. Units: metres, seconds, m/s, degrees.
Frame coordinates: world positions from the clip JSON; hands are re-expressed in a
head-yaw frame: forward = horizontal component of LookDir, right = cross(up, forward).
No wrist orientation channel exists in these files (only head position, look dir,
left/right hand position), so wrist orientation is not measured from data.
"""
import json, os
import numpy as np

try:
    from scipy.signal import savgol_filter
except Exception:
    savgol_filter = None

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
ANIM = os.path.join(ROOT, "animations from player")
OUT = os.path.join(HERE, "mocap_stats.json")
UP = np.array([0.0, 1.0, 0.0])


def r3(x):
    return round(float(x), 3)


def stats(a):
    a = np.asarray(a, dtype=float)
    a = a[np.isfinite(a)]
    if a.size == 0:
        return None
    return dict(mean=r3(a.mean()), sd=r3(a.std()), p10=r3(np.percentile(a, 10)), p50=r3(np.percentile(a, 50)),
                p90=r3(np.percentile(a, 90)), p95=r3(np.percentile(a, 95)), max=r3(a.max()), min=r3(a.min()), n=int(a.size))


def load(name):
    with open(os.path.join(ANIM, name), "r", encoding="utf-8") as f:
        d = json.load(f)
    fr = d["Frames"]
    def vec(k):
        return np.array([[x[k]["x"], x[k]["y"], x[k]["z"]] for x in fr], dtype=float)
    t = np.array([x["TimeOffset"] for x in fr], dtype=float)
    return d, t, vec("HeadPos"), vec("LookDir"), vec("LeftHandPos"), vec("RightHandPos")


def clean_series(a, max_step):
    a = a.copy()
    n = len(a)
    step = np.linalg.norm(np.diff(a, axis=0), axis=1)
    idx = np.where(step > max_step)[0] + 1
    glitches = int(idx.size)
    for i in idx:
        if i >= n - 1:
            a[i] = a[i - 1]
        elif np.linalg.norm(a[i + 1] - a[i - 1]) < max_step * 0.6:
            a[i] = 0.5 * (a[i - 1] + a[i + 1])
        else:
            a[i - 1] = a[i]
    return a, glitches


def smooth(a, win):
    win = min(win, (len(a) // 2) * 2 - 1)
    if win < 5:
        return a.copy()
    if savgol_filter is not None and len(a) >= win + 2:
        return savgol_filter(a, win, 2, axis=0, mode="interp")
    k = np.ones(win) / win
    pad = win // 2
    ap = np.pad(a, ((pad, pad), (0, 0)), mode="edge")
    return np.stack([np.convolve(ap[:, i], k, mode="valid") for i in range(a.shape[1])], axis=1)


def runs(mask, gap=3, minlen=4):
    idx = np.where(mask)[0]
    if idx.size == 0:
        return []
    segs = [[int(idx[0]), int(idx[0])]]
    for i in idx[1:]:
        if i - segs[-1][1] <= gap:
            segs[-1][1] = int(i)
        else:
            segs.append([int(i), int(i)])
    return [(a, b) for a, b in segs if b - a + 1 >= minlen]


def analyze(name, kind):
    d, t, head, look, L, R = load(name)
    n = len(t)
    dur = float(t[-1] - t[0])
    fps = float(d.get("FPS", 72))
    dt = np.clip(np.gradient(t), 1e-4, 0.25)
    f = look.copy(); f[:, 1] = 0.0
    fl = np.linalg.norm(f, axis=1, keepdims=True)
    f = np.where(fl > 1e-3, f / np.maximum(fl, 1e-9), np.array([0.0, 0.0, 1.0]))
    r = np.cross(UP, f)

    out = dict(file=name, kind=kind, frames=int(n), duration_s=round(dur, 2), fps=fps,
               clip_name=d.get("ClipName", name), recorded_at=d.get("RecordedAt"))

    head_c, head_gl = clean_series(head, 0.9 if kind == "clip" else 0.6)
    hs = np.linalg.norm(np.gradient(head_c, axis=0) / dt[:, None], axis=1)
    out["head_speed_world"] = stats(hs)
    out["head_glitch_frames"] = head_gl

    ld = look / np.maximum(np.linalg.norm(look, axis=1, keepdims=True), 1e-9)
    yaw = np.degrees(np.arctan2(ld[:, 0], ld[:, 2]))
    pitch = np.degrees(np.arcsin(np.clip(ld[:, 1], -1, 1)))
    yaw_u = np.degrees(np.unwrap(np.radians(yaw)))
    yaw_rate = np.abs(np.gradient(yaw_u) / dt)
    pitch_rate = np.abs(np.gradient(pitch) / dt)
    ang_step = np.degrees(np.arccos(np.clip(np.sum(ld[:-1] * ld[1:], axis=1), -1.0, 1.0)))
    ang_rate = np.zeros(n); ang_rate[1:] = ang_step / dt[1:]
    out["gaze"] = dict(yaw_range_deg=round(float(yaw_u.max() - yaw_u.min()), 1),
                       yaw_sd_deg=round(float(yaw_u.std()), 1),
                       pitch_min_deg=round(float(pitch.min()), 1), pitch_max_deg=round(float(pitch.max()), 1),
                       pitch_sd_deg=round(float(pitch.std()), 1),
                       yaw_rate_dps=stats(yaw_rate), pitch_rate_dps=stats(pitch_rate),
                       angular_rate_dps=stats(ang_rate))

    hand_step = 0.45 if kind == "clip" else 0.30
    series = {}
    ev_all = []
    res = {}
    for side, W in (("L", L), ("R", R)):
        Wc, gl = clean_series(W, hand_step)
        rel = Wc - head_c
        loc = np.stack([np.einsum("ij,ij->i", rel, r), rel[:, 1], np.einsum("ij,ij->i", rel, f)], axis=1)
        loc_s = smooth(loc, 9)
        vel = np.gradient(loc_s, axis=0) / dt[:, None]
        spd = np.linalg.norm(vel, axis=1)
        uz = vel[:, 2]
        reach = np.linalg.norm(loc_s, axis=1)
        wvel = np.linalg.norm(np.gradient(Wc, axis=0) / dt[:, None], axis=1)
        series[side] = dict(loc=loc_s, spd=spd, uz=uz, wvel=wvel, reach=reach, glitch=gl)
        durs, drops, peaks, paths, skews, prof, starts, ends, meanspd, pk_speed = [], [], [], [], [], [], [], [], [], []
        for a, b in runs(uz < -0.8):
            dz = float(loc_s[a, 2] - loc_s[b, 2])
            if dz < 0.10:
                continue
            seg_spd = spd[a:b + 1]
            pk = float(seg_spd.max())
            pk_uz = float((-uz[a:b + 1]).max())
            m = len(seg_spd)
            def at(fr):
                return float(seg_spd[min(m - 1, max(0, int(round(fr * (m - 1)))))] / max(pk, 1e-6))
            durs.append(float(t[b] - t[a])); drops.append(dz); peaks.append(pk_uz); pk_speed.append(pk)
            paths.append(float(np.sum(np.linalg.norm(np.diff(loc_s[a:b + 1], axis=0), axis=1))))
            skews.append(float(np.argmax(seg_spd)) / max(1, m - 1))
            prof.append([at(0.15), at(0.35), at(0.5), at(0.65), at(0.85)])
            starts.append(loc_s[a].tolist()); ends.append(loc_s[b].tolist()); meanspd.append(float(seg_spd.mean()))
            ev_all.append(dict(side=side, t0=float(t[a]), t1=float(t[b]), dur=float(t[b] - t[a]), drop=dz,
                               peak_uz=pk_uz, peak_speed=pk, start=loc_s[a].tolist(), end=loc_s[b].tolist(),
                               world_start=Wc[a].tolist(), ia=int(a), ib=int(b)))
        ev_side = [e for e in ev_all if e["side"] == side]
        s2s = np.diff([e["t0"] for e in ev_side]) if len(ev_side) > 1 else np.array([])
        free = [ev_side[i + 1]["t0"] - ev_side[i]["t1"] for i in range(len(ev_side) - 1)]
        res[side] = dict(
            glitch_frames=gl,
            reach=dict(p50=r3(np.median(reach)), p95=r3(np.percentile(reach, 95)), max=r3(reach.max())),
            local_z=stats(loc_s[:, 2]), local_y=stats(loc_s[:, 1]), local_x=stats(loc_s[:, 0]),
            rel_speed=stats(spd), world_speed=stats(wvel), uz=stats(uz),
            n_pulls=len(durs),
            pull_rate_hz=round(len(durs) / dur, 2) if dur > 0 else None,
            pull_duration_s=stats(durs), pull_drop_m=stats(drops), pull_peak_uz=stats(peaks),
            pull_peak_speed=stats(pk_speed), pull_mean_rel_speed=stats(meanspd), pull_path_m=stats(paths),
            pull_peak_time_frac=stats(skews),
            pull_profile_mean=[round(float(np.nanmean([p[i] for p in prof])), 3) for i in range(5)] if prof else None,
            pull_start_local_mean=[round(float(np.mean([s[i] for s in starts])), 3) for i in range(3)] if starts else None,
            pull_end_local_mean=[round(float(np.mean([e[i] for e in ends])), 3) for i in range(3)] if ends else None,
            same_hand_start_interval_s=stats(s2s), free_between_pulls_s=stats(free),
            planted_fraction=round(float(sum(durs)) / dur, 3) if dur > 0 else None,
        )

    ev_all.sort(key=lambda e: e["t0"])
    n_ev = len(ev_all)
    out["events_total"] = n_ev
    if n_ev > 0:
        altern = sum(1 for i in range(1, n_ev) if ev_all[i]["side"] != ev_all[i - 1]["side"])
        out["alternation_switch_fraction"] = round(altern / max(1, n_ev - 1), 3)
        overl = 0.0
        for i, a in enumerate(ev_all):
            for b in ev_all[i + 1:]:
                if b["t0"] >= a["t1"]:
                    break
                if b["side"] != a["side"]:
                    overl += max(0.0, min(a["t1"], b["t1"]) - max(a["t0"], b["t0"]))
        out["both_hands_pulling_fraction"] = round(overl / dur, 3) if dur > 0 else None
        out["pull_rate_total_hz"] = round(n_ev / dur, 2) if dur > 0 else None
        out["event_start_interval_s"] = stats(np.diff([e["t0"] for e in ev_all])) if n_ev > 1 else None

        idle_spd, idle_loc, idle_peak = [], [], []
        for e in ev_all:
            other = series["R" if e["side"] == "L" else "L"]
            ia, ib = e["ia"], e["ib"]
            lo = ia + max(0, (ib - ia) // 5)
            hi = max(lo + 1, ib - max(0, (ib - ia) // 5) + 1)
            idle_spd.append(float(other["spd"][lo:hi].mean()))
            idle_peak.append(float(other["spd"][lo:hi].max()))
            idle_loc.append(other["loc"][lo:hi].mean(axis=0).tolist())
        out["idle_hand_rel_speed_during_pull"] = stats(idle_spd)
        out["idle_hand_peak_rel_speed_during_pull"] = stats(idle_peak) if idle_peak else None
        if idle_loc:
            il = np.array(idle_loc)
            out["idle_hand_local_mean_during_pull"] = [r3(il[:, 0].mean()), r3(il[:, 1].mean()), r3(il[:, 2].mean())]
            out["idle_hand_local_sd_during_pull"] = [r3(il[:, 0].std()), r3(il[:, 1].std()), r3(il[:, 2].std())]

        lead_list, align_plant, align_pull = [], [], []
        for e in ev_all:
            ia, ib = e["ia"], e["ib"]
            P = np.array(e["world_start"])
            dirs = P - head_c
            dn = np.maximum(np.linalg.norm(dirs, axis=1, keepdims=True), 1e-6)
            ang = np.degrees(np.arccos(np.clip(np.sum((dirs / dn) * ld, axis=1), -1.0, 1.0)))
            align_plant.append(float(ang[ia]))
            align_pull.append(float(ang[ia:ib + 1].mean()))
            j = ia
            while j > 0 and t[ia] - t[j - 1] <= 0.45 and ang[j - 1] <= 25.0:
                j -= 1
            lead_list.append(float(t[ia] - t[j]))
        out["gaze_angle_to_plant_point_at_plant_deg"] = stats(align_plant)
        out["gaze_angle_to_plant_point_during_pull_deg"] = stats(align_pull)
        out["gaze_lead_time_s"] = stats(lead_list)

        # plant-point world position relative to head at plant: local coords of the start of the pull
        starts_all = np.array([e["start"] for e in ev_all])
        ends_all = np.array([e["end"] for e in ev_all])
        out["pull_start_local_mean_all"] = [r3(starts_all[:, i].mean()) for i in range(3)]
        out["pull_end_local_mean_all"] = [r3(ends_all[:, i].mean()) for i in range(3)]
        out["pull_delta_local_mean_all"] = [r3((ends_all - starts_all)[:, i].mean()) for i in range(3)]
        out["pull_delta_abs_mean_all"] = [r3(np.abs((ends_all - starts_all)[:, i]).mean()) for i in range(3)]

    Lh, Rh = res["L"], res["R"]
    out["hand_asymmetry"] = dict(
        L_peak_speed_p50=Lh["pull_peak_speed"]["p50"] if Lh["pull_peak_speed"] else None,
        R_peak_speed_p50=Rh["pull_peak_speed"]["p50"] if Rh["pull_peak_speed"] else None,
        L_dur_p50=Lh["pull_duration_s"]["p50"] if Lh["pull_duration_s"] else None,
        R_dur_p50=Rh["pull_duration_s"]["p50"] if Rh["pull_duration_s"] else None,
        L_drop_p50=Lh["pull_drop_m"]["p50"] if Lh["pull_drop_m"] else None,
        R_drop_p50=Rh["pull_drop_m"]["p50"] if Rh["pull_drop_m"] else None,
        L_reach_p50=Lh["reach"]["p50"], R_reach_p50=Rh["reach"]["p50"],
        L_reach_p95=Lh["reach"]["p95"], R_reach_p95=Rh["reach"]["p95"],
        L_planted_fraction=Lh["planted_fraction"], R_planted_fraction=Rh["planted_fraction"],
    )
    out["hands"] = res
    return out


def main():
    clips = sorted(f for f in os.listdir(ANIM) if f.startswith("clip_") and f.endswith(".json"))
    recs = sorted(f for f in os.listdir(ANIM) if f.startswith("rec_human_branching_") and f.endswith(".json")
                  and os.path.getsize(os.path.join(ANIM, f)) < 15_000_000)
    all_stats = {
        "units": "metres, seconds, m/s, degrees; hands in head-yaw frame (forward = horizontal LookDir, right = cross(up, forward)); speeds relative to head unless named world",
        "method": "clean 1-2 frame teleports -> 9-frame Savitzky-Golay -> pull = relative backward sweep uz < -0.8 m/s, gap<=3f, min 4f, drop>=0.10 m",
        "clips": {}, "rec_human": {}}
    for f in clips:
        try:
            s = analyze(f, "clip"); all_stats["clips"][f] = s
            print("clip", f, "ev", s.get("events_total"), "rate", s.get("pull_rate_total_hz"), "Lduty", s["hands"]["L"]["planted_fraction"], "Rduty", s["hands"]["R"]["planted_fraction"])
        except Exception as ex:
            print("FAIL clip", f, repr(ex))
    for f in recs:
        try:
            s = analyze(f, "rec"); all_stats["rec_human"][f] = s
            print("rec ", f, "ev", s.get("events_total"), "rate", s.get("pull_rate_total_hz"), "Lduty", s["hands"]["L"]["planted_fraction"], "Rduty", s["hands"]["R"]["planted_fraction"])
        except Exception as ex:
            print("FAIL rec", f, repr(ex))

    def agg(group):
        src = list(all_stats["clips"].values()) if group == "clips" else list(all_stats["rec_human"].values())
        if not src:
            return None
        def med(fn):
            vals = []
            for s in src:
                try:
                    v = fn(s)
                    if v is not None and np.isfinite(v):
                        vals.append(v)
                except Exception:
                    pass
            return stats(vals)
        A = dict(n_files=len(src), total_duration_s=round(sum(s["duration_s"] for s in src), 1),
                 total_frames=int(sum(s["frames"] for s in src)), total_events=int(sum(s.get("events_total", 0) for s in src)))
        A["pull_rate_total_hz"] = med(lambda s: s.get("pull_rate_total_hz"))
        A["alternation_switch_fraction"] = med(lambda s: s.get("alternation_switch_fraction"))
        A["both_hands_pulling_fraction"] = med(lambda s: s.get("both_hands_pulling_fraction"))
        A["gaze_angular_rate_p50_dps"] = med(lambda s: s["gaze"]["angular_rate_dps"]["p50"])
        A["gaze_angular_rate_p95_dps"] = med(lambda s: s["gaze"]["angular_rate_dps"]["p95"])
        A["gaze_yaw_range_deg"] = med(lambda s: s["gaze"]["yaw_range_deg"])
        A["gaze_pitch_sd_deg"] = med(lambda s: s["gaze"]["pitch_sd_deg"])
        A["gaze_angle_to_plant_at_plant_p50_deg"] = med(lambda s: s.get("gaze_angle_to_plant_point_at_plant_deg", {}).get("p50"))
        A["gaze_angle_to_plant_during_pull_p50_deg"] = med(lambda s: s.get("gaze_angle_to_plant_point_during_pull_deg", {}).get("p50"))
        A["gaze_lead_time_p50_s"] = med(lambda s: s.get("gaze_lead_time_s", {}).get("p50"))
        A["idle_hand_rel_speed_p50"] = med(lambda s: s.get("idle_hand_rel_speed_during_pull", {}).get("p50"))
        A["idle_hand_rel_speed_p95"] = med(lambda s: s.get("idle_hand_rel_speed_during_pull", {}).get("p95"))
        for hand in ("L", "R"):
            def h(fn, k=hand):
                return lambda s: fn(s["hands"][k])
            A[f"{hand}_reach_p50"] = med(h(lambda x: x["reach"]["p50"]))
            A[f"{hand}_reach_p95"] = med(h(lambda x: x["reach"]["p95"]))
            A[f"{hand}_z_p50"] = med(h(lambda x: x["local_z"]["p50"]))
            A[f"{hand}_z_p95"] = med(h(lambda x: x["local_z"]["p95"]))
            A[f"{hand}_z_max"] = med(h(lambda x: x["local_z"]["max"]))
            A[f"{hand}_z_min"] = med(h(lambda x: x["local_z"]["min"]))
            A[f"{hand}_y_p50"] = med(h(lambda x: x["local_y"]["p50"]))
            A[f"{hand}_y_min"] = med(h(lambda x: x["local_y"]["min"]))
            A[f"{hand}_x_p10"] = med(h(lambda x: x["local_x"]["p10"]))
            A[f"{hand}_x_p90"] = med(h(lambda x: x["local_x"]["p90"]))
            A[f"{hand}_pull_duration_p50_s"] = med(h(lambda x: x["pull_duration_s"]["p50"] if x["pull_duration_s"] else None))
            A[f"{hand}_pull_duration_p90_s"] = med(h(lambda x: x["pull_duration_s"]["p90"] if x["pull_duration_s"] else None))
            A[f"{hand}_pull_drop_p50"] = med(h(lambda x: x["pull_drop_m"]["p50"] if x["pull_drop_m"] else None))
            A[f"{hand}_pull_peak_speed_p50"] = med(h(lambda x: x["pull_peak_speed"]["p50"] if x["pull_peak_speed"] else None))
            A[f"{hand}_pull_peak_speed_p95"] = med(h(lambda x: x["pull_peak_speed"]["p95"] if x["pull_peak_speed"] else None))
            A[f"{hand}_pull_peak_uz_p50"] = med(h(lambda x: x["pull_peak_uz"]["p50"] if x["pull_peak_uz"] else None))
            A[f"{hand}_pull_peak_time_frac_p50"] = med(h(lambda x: x["pull_peak_time_frac"]["p50"] if x["pull_peak_time_frac"] else None))
            A[f"{hand}_pull_rate_hz"] = med(h(lambda x: x["pull_rate_hz"]))
            A[f"{hand}_planted_fraction"] = med(h(lambda x: x["planted_fraction"]))
            A[f"{hand}_world_speed_p50"] = med(h(lambda x: x["world_speed"]["p50"]))
            A[f"{hand}_world_speed_p95"] = med(h(lambda x: x["world_speed"]["p95"]))
            A[f"{hand}_rel_speed_p50"] = med(h(lambda x: x["rel_speed"]["p50"]))
        # pooled event-level distributions across all files of the group (weighted by events, not clips)
        raw = []
        if group == "clips":
            for s in src:
                raw.append(s)
        else:
            for s in src:
                raw.append(s)
        return A

    all_stats["aggregate_clips"] = agg("clips")
    all_stats["aggregate_rec_human"] = agg("rec_human")
    with open(OUT, "w", encoding="utf-8") as f:
        json.dump(all_stats, f, indent=1)
    print("wrote", OUT, os.path.getsize(OUT), "bytes")
    for k in ("aggregate_clips", "aggregate_rec_human"):
        print("=====", k)
        A = all_stats[k]
        for key in A:
            v = A[key]
            if isinstance(v, dict):
                print(f"  {key}: p50={v['p50']} p90={v['p90']} min={v['min']} max={v['max']} n={v['n']}")
            else:
                print(f"  {key}: {v}")


if __name__ == "__main__":
    main()
