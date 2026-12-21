"""Mocap / telemetry human-motion statistics for the auto-branch audit.

Two data classes live in `animations from player/`:
  * rec_human_branching_*.json - live in-game human telemetry: head pos, look dir,
    hand positions, per-frame LeftTouchingWood/RightTouchingWood flags, Velocity.
  * clip_*.json - reference clips reconstructed by the root scripts
    (generate_grounded_video_clips.py, replicate_branch_clips.py,
    process_branch_clips.py, replicate_video_mocap.py). No contact flags.

Units: metres, seconds, m/s, degrees. Hands are expressed in a head-yaw frame
built from LookDir: forward = horizontal LookDir, right = cross(up, forward),
so local = (lateral_right, vertical, forward).
Wrist orientation (pitch/roll) is NOT recorded in either file class; the
elevation/azimuth of the hand relative to the head is reported as a proxy.
"""
import json, os, hashlib, math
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


def r(x, n=3):
    if x is None:
        return None
    try:
        v = float(x)
    except Exception:
        return None
    return round(v, n) if math.isfinite(v) else None


def stats(a, n=3):
    a = np.asarray(a, dtype=float)
    a = a[np.isfinite(a)]
    if a.size == 0:
        return None
    return dict(n=int(a.size), mean=r(a.mean(), n), sd=r(a.std(), n), min=r(a.min(), n),
                p10=r(np.percentile(a, 10), n), p50=r(np.percentile(a, 50), n),
                p90=r(np.percentile(a, 90), n), p95=r(np.percentile(a, 95), n), max=r(a.max(), n))


def cv(a):
    a = np.asarray(a, dtype=float)
    a = a[np.isfinite(a)]
    if a.size < 3 or abs(a.mean()) < 1e-9:
        return None
    return r(a.std() / abs(a.mean()), 3)


def vec(fr, key):
    return np.array([[x[key]["x"], x[key]["y"], x[key]["z"]] for x in fr], dtype=float)


def load(name):
    with open(os.path.join(ANIM, name), "r", encoding="utf-8") as f:
        d = json.load(f)
    fr = d["Frames"]
    t = np.array([x["TimeOffset"] for x in fr], dtype=float)
    out = dict(meta=d, t=t, head=vec(fr, "HeadPos"), look=vec(fr, "LookDir"),
               L=vec(fr, "LeftHandPos"), R=vec(fr, "RightHandPos"))
    for k in ("LeftTouchingWood", "RightTouchingWood"):
        if k in fr[0]:
            out[k] = np.array([bool(x.get(k, False)) for x in fr])
    for k in ("Velocity", "NearestBranchPos"):
        if k in fr[0] and isinstance(fr[0][k], dict):
            out[k] = vec(fr, k)
    return out


def clean_series(a, min_step, factor=6.0, win=15):
    """Linear-interpolate frames whose step exceeds factor x local median step.

    Hand speed changes with playback rate (synthetic clips run ~29 m/s), so the
    glitch threshold scales with the local step distribution instead of a fixed
    metre cut-off. Runs longer than 12 frames are treated as real travel.
    """
    a = a.copy()
    n = len(a)
    if n < 5:
        return a, 0
    step = np.zeros(n)
    step[1:] = np.linalg.norm(np.diff(a, axis=0), axis=1)
    half = win // 2
    med = np.array([np.median(step[max(1, i - half):min(n, i + half + 1)]) for i in range(n)])
    thr = np.maximum(min_step, factor * med)
    bad = step > thr
    bad[0] = False
    glitch = int(bad.sum())
    if not bad.any():
        return a, 0
    idx = np.where(bad)[0]
    runs_ = []
    s = idx[0]; p = idx[0]
    for i in idx[1:]:
        if i == p + 1:
            p = i
        else:
            runs_.append((s, p)); s = p = i
    runs_.append((s, p))
    for s, e in runs_:
        if e - s + 1 > 12:
            continue
        lo = s - 1
        hi = e + 1 if e + 1 < n else e
        if lo < 0:
            a[s:e + 1] = a[hi]
            continue
        for j in range(s, e + 1):
            u = (j - lo) / max(1, (hi - lo))
            a[j] = a[lo] * (1 - u) + a[hi] * u
    return a, glitch


def smooth(a, win):
    n = len(a)
    win = int(min(win, n - (1 - n % 2)))
    if win < 5:
        return a.copy()
    if win % 2 == 0:
        win -= 1
    if savgol_filter is not None and n >= win + 2:
        return savgol_filter(a, win, 2, axis=0, mode="interp")
    k = np.ones(win) / win
    pad = win // 2
    ap = np.pad(a, ((pad, pad), (0, 0)), mode="edge")
    return np.stack([np.convolve(ap[:, i], k, mode="valid") for i in range(a.shape[1])], axis=1)


def runs(mask, gap=2, minlen=3):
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


def basis(look):
    ld = look / np.maximum(np.linalg.norm(look, axis=1, keepdims=True), 1e-9)
    f = ld.copy(); f[:, 1] = 0.0
    fl = np.linalg.norm(f, axis=1, keepdims=True)
    f = np.where(fl > 1e-3, f / np.maximum(fl, 1e-9), np.array([0.0, 0.0, 1.0]))
    rt = np.cross(UP, f)
    return ld, f, rt


def to_local(rel, f, rt):
    return np.stack([np.einsum("ij,ij->i", rel, rt), rel[:, 1], np.einsum("ij,ij->i", rel, f)], axis=1)


def gaze_metrics(t, dt, ld, head, vel=None):
    yaw = np.degrees(np.arctan2(ld[:, 0], ld[:, 2]))
    yaw_u = np.degrees(np.unwrap(np.radians(yaw)))
    pitch = np.degrees(np.arcsin(np.clip(ld[:, 1], -1.0, 1.0)))
    yaw_rate = np.gradient(yaw_u) / dt
    pitch_rate = np.gradient(pitch) / dt
    ang_rate = np.zeros(len(t))
    ang_rate[1:] = np.degrees(np.arccos(np.clip(np.sum(ld[:-1] * ld[1:], axis=1), -1.0, 1.0))) / dt[1:]
    # heading from velocity if available else from head displacement
    if vel is not None:
        hx, hz = vel[:, 0], vel[:, 2]
    else:
        hv = np.gradient(head, axis=0) / dt[:, None]
        hx, hz = hv[:, 0], hv[:, 2]
    hspd = np.hypot(hx, hz)
    heading = np.degrees(np.unwrap(np.radians(np.degrees(np.arctan2(hx, hz)))))
    head_rate = np.gradient(heading) / dt
    mask = hspd > np.maximum(1.0, np.percentile(hspd, 35))
    # gaze-rate minus heading rate = head-turn relative to travel direction; also raw yaw-rate lead
    best_lag, best_corr, zero_corr = None, None, None
    a = yaw_rate[mask] - np.mean(yaw_rate[mask]); b = head_rate[mask] - np.mean(head_rate[mask])
    if a.size > 40 and a.std() > 1e-6 and b.std() > 1e-6:
        maxlag = int(round(0.35 / np.median(dt)))
        for lag in range(-maxlag, maxlag + 1, max(1, int(round(0.014 / np.median(dt))))):
            if lag >= 0:
                aa = a[:a.size - lag] if lag else a
                bb = b[lag:]
            else:
                aa = a[-lag:]
                bb = b[:b.size + lag]
            if aa.size < 30:
                continue
            c = float(np.corrcoef(aa, bb)[0, 1])
            if lag == 0:
                zero_corr = r(c, 3)
            if best_corr is None or c > best_corr:
                best_corr = r(c, 3); best_lag = r(lag * float(np.median(dt)), 3)
    return dict(yaw_range_deg=r(yaw_u.max() - yaw_u.min(), 1), yaw_sd_deg=r(yaw_u.std(), 1),
                pitch_min_deg=r(pitch.min(), 1), pitch_max_deg=r(pitch.max(), 1),
                pitch_range_deg=r(pitch.max() - pitch.min(), 1), pitch_sd_deg=r(pitch.std(), 1),
                angular_rate_dps=stats(ang_rate), yaw_rate_dps=stats(np.abs(yaw_rate)),
                pitch_rate_dps=stats(np.abs(pitch_rate)),
                yaw_vs_heading_lag_s=best_lag, yaw_vs_heading_corr=best_corr, yaw_vs_heading_corr_lag0=zero_corr,
                heading_rate_dps=stats(np.abs(head_rate)))


def lag_scan(a_rate, b_rate, dt, max_lag_s=0.35, min_corr_n=40):
    m = np.isfinite(a_rate) & np.isfinite(b_rate)
    a = a_rate[m]; b = b_rate[m]
    if a.size < min_corr_n or a.std() < 1e-6 or b.std() < 1e-6:
        return None, None
    a = a - a.mean(); b = b - b.mean()
    md = float(np.median(dt))
    step = max(1, int(round(0.014 / md)))
    ml = int(round(max_lag_s / md))
    best_lag, best_corr = None, None
    for lag in range(-ml, ml + 1, step):
        if lag >= 0:
            aa = a[:a.size - lag] if lag else a; bb = b[lag:]
        else:
            aa = a[-lag:]; bb = b[:b.size + lag]
        if aa.size < 30:
            continue
        c = float(np.corrcoef(aa, bb)[0, 1])
        if best_corr is None or c > best_corr:
            best_corr, best_lag = c, lag * md
    return r(best_lag, 3), r(best_corr, 3)


def wrist_proxy(loc, reach):
    elev = np.degrees(np.arcsin(np.clip(loc[:, 1] / np.maximum(reach, 1e-6), -1, 1)))
    azim = np.degrees(np.arctan2(loc[:, 0], loc[:, 2]))
    return elev, azim


def analyze_rec(name):
    d = load(name)
    t, head, look = d["t"], d["head"], d["look"]
    n = len(t)
    dur = float(t[-1] - t[0])
    fps = float(d["meta"].get("FPS", 72) or 72)
    dt = np.clip(np.gradient(t), 1e-4, 0.25)
    ld, f, rt = basis(look)
    head_c, hgl = clean_series(head, 0.35, 6.0)
    out = dict(file=name, kind="rec_human", frames=int(n), duration_s=r(dur, 2), fps=fps,
               clip_name=d["meta"].get("ClipName", name), recorded_at=d["meta"].get("RecordedAt"),
               head_glitch_frames=int(hgl),
               head_speed_world=stats(np.linalg.norm(np.gradient(head_c, axis=0) / dt[:, None], axis=1)))
    out["gaze"] = gaze_metrics(t, dt, ld, head_c, d.get("Velocity"))

    hands = {}
    events = []
    series = {}
    swings_all = []
    for side in ("L", "R"):
        Wc, gl = clean_series(d[side], 0.12, 6.0)
        rel = Wc - head_c
        loc_raw = to_local(rel, f, rt)
        loc = smooth(loc_raw, 9)
        wvel = np.linalg.norm(np.gradient(Wc, axis=0) / dt[:, None], axis=1)
        wacc = np.linalg.norm(np.gradient(np.gradient(smooth(Wc, 7), axis=0) / dt[:, None], axis=0) / dt[:, None], axis=1)
        rvel = np.linalg.norm(np.gradient(loc, axis=0) / dt[:, None], axis=1)
        reach = np.linalg.norm(rel, axis=1)
        elev, azim = wrist_proxy(loc, reach)
        series[side] = dict(loc=loc, wvel=wvel, rvel=rvel, reach=reach, elev=elev, azim=azim)
        contact = d.get("LeftTouchingWood" if side == "L" else "RightTouchingWood")
        h = dict(glitch_frames=int(gl), touching_fraction=None,
                 reach=dict(p50=r(np.median(reach)), p90=r(np.percentile(reach, 90)), p95=r(np.percentile(reach, 95)), max=r(reach.max())),
                 local_x=stats(loc[:, 0]), local_y=stats(loc[:, 1]), local_z=stats(loc[:, 2]),
                 world_speed=stats(wvel), rel_speed=stats(rvel),
                 elevation_deg=stats(elev), azimuth_deg=stats(azim))
        # swing/pull events: relative backward sweep (works with or without touch flags)
        vl = np.gradient(loc, axis=0) / dt[:, None]
        spd = np.linalg.norm(vl, axis=1)
        uz = vl[:, 2]
        sw_dur, sw_drop, sw_pk, sw_pkuz, sw_skew, sw_prof, sw_t0, sw_t1, sw_touch = ([] for _ in range(9))
        contact_side = d.get("LeftTouchingWood" if side == "L" else "RightTouchingWood")
        for a, b in runs(uz < -0.8, gap=3, minlen=4):
            dz = float(loc[a, 2] - loc[b, 2])
            if dz < 0.10:
                continue
            seg = spd[a:b + 1]; pk = float(seg.max()); m = len(seg)
            sw_dur.append(float(t[b] - t[a])); sw_drop.append(dz); sw_pk.append(pk); sw_pkuz.append(float((-uz[a:b + 1]).max()))
            sw_skew.append(float(np.argmax(seg)) / max(1, m - 1))
            sw_prof.append([float(seg[min(m - 1, int(round(q * (m - 1))))]) / max(pk, 1e-6) for q in (0.15, 0.35, 0.5, 0.65, 0.85)])
            sw_t0.append(float(t[a])); sw_t1.append(float(t[b]))
            if contact_side is not None:
                sw_touch.append(bool(contact_side[a:b + 1].any()))
            swings_all.append(dict(side=side, t0=float(t[a]), t1=float(t[b])))
        h["swing_stats"] = dict(
            n_swings=len(sw_dur), swings_per_min=r(len(sw_dur) / dur * 60.0, 2) if dur > 0 else None,
            swing_duration_s=stats(sw_dur), swing_duration_cv=cv(sw_dur), swing_drop_m=stats(sw_drop),
            swing_peak_rel_speed=stats(sw_pk), swing_peak_uz=stats(sw_pkuz), swing_peak_time_frac=stats(sw_skew),
            swing_profile_at_15_35_50_65_85pct=[r(np.mean([p[i] for p in sw_prof])) for i in range(5)] if sw_prof else None,
            swing_start_interval_s=stats(np.diff(sw_t0)) if len(sw_t0) > 1 else None,
            swing_with_touch_fraction=r(np.mean(sw_touch), 3) if sw_touch else None,
        )
        if contact is not None and contact.any():
            h["touching_fraction"] = r(contact.mean(), 3)
            cruns = runs(contact, gap=2, minlen=3)
            c_dur, c_reach_plant, c_apex_reach, c_pos_start, c_pos_end, c_pull, c_world, c_rel, c_y, c_el, c_az = ([] for _ in range(11))
            c_fwd_start, c_fwd_end, c_lat, c_wacc, c_path = [], [], [], [], []
            for a, b in cruns:
                if b - a < 1:
                    continue
                ia = max(0, a - int(round(0.22 * fps)))
                apex = reach[ia:a + 1].max() if a > 0 else reach[a]
                c_dur.append(t[b] - t[a]); c_reach_plant.append(reach[a]); c_apex_reach.append(apex)
                c_pos_start.append(loc[a].tolist()); c_pos_end.append(loc[b].tolist())
                c_pull.append((loc[b] - loc[a]).tolist())
                c_world.append(float(wvel[a:b + 1].mean())); c_rel.append(float(rvel[a:b + 1].mean()))
                c_y.append(float(loc[a:b + 1, 1].mean())); c_lat.append(float(loc[a:b + 1, 0].mean()))
                c_fwd_start.append(float(loc[a, 2])); c_fwd_end.append(float(loc[b, 2]))
                c_el.append(elev[a]); c_az.append(azim[a])
                c_wacc.append(float(wacc[a:b + 1].max()))
                c_path.append(float(np.sum(np.linalg.norm(np.diff(Wc[a:b + 1], axis=0), axis=1))))
                events.append(dict(side=side, t0=float(t[a]), t1=float(t[b]), dur=float(t[b] - t[a]), ia=int(a), ib=int(b),
                                   reach=float(reach[a]), apex=float(apex), loc0=loc[a].tolist(), loc1=loc[b].tolist(),
                                   world_speed=float(wvel[a:b + 1].mean())))
            # free intervals between consecutive contacts on this hand
            free_dur, free_peak_w, free_peak_r, free_mean_r, free_path, free_peak_frac, free_prof = ([] for _ in range(7))
            free_t0, free_t1 = [], []
            for i in range(len(cruns) - 1):
                a, b = cruns[i][1], cruns[i + 1][0]
                if b - a < 3:
                    continue
                sp = wvel[a:b + 1]; sp2 = rvel[a:b + 1]
                free_dur.append(t[b] - t[a]); free_peak_w.append(float(sp.max())); free_peak_r.append(float(sp2.max()))
                free_mean_r.append(float(sp2.mean())); free_path.append(float(np.sum(np.linalg.norm(np.diff(Wc[a:b + 1], axis=0), axis=1))))
                m = len(sp); pk = max(float(sp.max()), 1e-6)
                free_peak_frac.append(float(np.argmax(sp)) / max(1, m - 1))
                free_prof.append([float(sp[min(m - 1, int(round(q * (m - 1))))]) / pk for q in (0.1, 0.3, 0.5, 0.7, 0.9)])
                free_t0.append(float(t[a])); free_t1.append(float(t[b]))
            start_int = np.diff([e["t0"] for e in events if e["side"] == side]) if sum(1 for e in events if e["side"] == side) > 1 else np.array([])
            est = dict(
                n_contacts=len(cruns), contacts_per_min=r(len(cruns) / dur * 60.0, 2) if dur > 0 else None,
                contact_duration_s=stats(c_dur), contact_duration_cv=cv(c_dur),
                reach_at_plant=stats(c_reach_plant), apex_reach_before_plant=stats(c_apex_reach),
                contact_local_y=stats(c_y), contact_local_x=stats(c_lat),
                contact_forward_start=stats(c_fwd_start), contact_forward_end=stats(c_fwd_end),
                pull_vector_local_mean=[r(np.mean([p[i] for p in c_pull])) for i in range(3)] if c_pull else None,
                pull_backward_m=stats([p[2] for p in c_pull]),
                contact_world_speed=stats(c_world), contact_rel_speed=stats(c_rel),
                contact_world_accel_peak=stats(c_wacc), contact_world_path=stats(c_path),
                contact_elevation_deg=stats(c_el), contact_azimuth_deg=stats(c_az),
                free_duration_s=stats(free_dur), free_duration_cv=cv(free_dur),
                free_peak_world_speed=stats(free_peak_w), free_peak_world_speed_cv=cv(free_peak_w),
                free_peak_rel_speed=stats(free_peak_r), free_mean_rel_speed=stats(free_mean_r),
                free_path=stats(free_path), free_peak_speed_time_frac=stats(free_peak_frac),
                free_norm_speed_profile_at_10_30_50_70_90pct=[r(np.mean([p[i] for p in free_prof])) for i in range(5)] if free_prof else None,
                same_hand_start_interval_s=stats(start_int),
            )
            h.update(est)
        hands[side] = h

    out["hands"] = hands
    swings_all.sort(key=lambda e: e["t0"])
    if len(swings_all) > 1:
        nsw = len(swings_all)
        alt_sw = sum(1 for i in range(1, nsw) if swings_all[i]["side"] != swings_all[i - 1]["side"])
        out["swings_total"] = nsw
        out["swing_rate_total_hz"] = r(nsw / dur, 2) if dur > 0 else None
        out["swing_alternation_switch_fraction"] = r(alt_sw / max(1, nsw - 1), 3)
        out["swing_start_interval_s"] = stats(np.diff([e["t0"] for e in swings_all]))
        out["swing_start_interval_cv"] = cv(np.diff([e["t0"] for e in swings_all]))
    events.sort(key=lambda e: e["t0"])
    nev = len(events)
    out["events_total"] = nev
    out["both_touch_time_fraction"] = r(float((d["LeftTouchingWood"] & d["RightTouchingWood"]).mean()), 3) if d.get("LeftTouchingWood") is not None else None
    out["any_touch_time_fraction"] = r(float((d["LeftTouchingWood"] | d["RightTouchingWood"]).mean()), 3) if d.get("LeftTouchingWood") is not None else None
    if nev > 0:
        altern = sum(1 for i in range(1, nev) if events[i]["side"] != events[i - 1]["side"])
        out["alternation_switch_fraction"] = r(altern / max(1, nev - 1), 3)
        out["contact_rate_total_per_min"] = r(nev / dur * 60.0, 2) if dur > 0 else None
        overl = 0.0
        for i, a in enumerate(events):
            for b in events[i + 1:]:
                if b["t0"] >= a["t1"]:
                    break
                if b["side"] != a["side"]:
                    overl += max(0.0, min(a["t1"], b["t1"]) - max(a["t0"], b["t0"]))
        out["both_hands_contact_overlap_fraction_of_time"] = r(overl / dur, 3) if dur > 0 else None
        iv = np.diff([e["t0"] for e in events])
        out["contact_start_interval_s"] = stats(iv)
        out["contact_start_interval_cv"] = cv(iv)
        # idle-hand (other hand while this hand is in contact, excluding frames the other hand also touches)
        idle_spd, idle_loc, idle_elev = [], [], []
        for e in events:
            o = "R" if e["side"] == "L" else "L"
            oth = d.get("LeftTouchingWood" if o == "L" else "RightTouchingWood")
            s = series[o]
            ia, ib = e["ia"], e["ib"]
            idx = np.arange(ia, ib + 1)
            if oth is not None:
                idx = idx[~oth[idx]]
            if idx.size < 2:
                continue
            idle_spd.append(float(s["wvel"][idx].mean()))
            idle_loc.append(s["loc"][idx].mean(axis=0).tolist())
            idle_elev.append(float(s["elev"][idx].mean()))
        if idle_loc:
            il = np.array(idle_loc)
            out["idle_hand_during_active_contact"] = dict(
                n=int(len(idle_loc)), world_speed_mean=stats(idle_spd),
                local_mean=[r(il[:, 0].mean()), r(il[:, 1].mean()), r(il[:, 2].mean())],
                local_sd=[r(il[:, 0].std()), r(il[:, 1].std()), r(il[:, 2].std())],
                elevation_deg_mean=r(np.mean(idle_elev), 1))
        # asymmetry
        Lh, Rh = hands["L"], hands["R"]
        def g(h, *ks):
            for k in ks:
                if k in h and isinstance(h[k], dict) and "p50" in h[k]:
                    return h[k]["p50"]
                if k in h and not isinstance(h[k], dict):
                    return h[k]
            return None
        out["asymmetry"] = dict(
            L_contact_dur_p50=g(Lh, "contact_duration_s"), R_contact_dur_p50=g(Rh, "contact_duration_s"),
            L_free_dur_p50=g(Lh, "free_duration_s"), R_free_dur_p50=g(Rh, "free_duration_s"),
            L_free_peak_speed_p50=g(Lh, "free_peak_world_speed"), R_free_peak_speed_p50=g(Rh, "free_peak_world_speed"),
            L_reach_p95=g(Lh, "reach", "p95"), R_reach_p95=g(Rh, "reach", "p95"),
            L_touch_fraction=Lh.get("touching_fraction"), R_touch_fraction=Rh.get("touching_fraction"),
            L_contacts=Lh.get("n_contacts"), R_contacts=Rh.get("n_contacts"),
            L_apex_reach_p50=g(Lh, "apex_reach_before_plant"), R_apex_reach_p50=g(Rh, "apex_reach_before_plant"),
        )
    out["wrist_orientation_measured"] = False
    out["wrist_note"] = "telemetry has no hand-rotation channel; elevation/azimuth of the hand relative to the head are the only orientation proxies"
    return out


def analyze_clip(name):
    d = load(name)
    t, head, look = d["t"], d["head"], d["look"]
    n = len(t)
    dur = float(t[-1] - t[0])
    fps = float(d["meta"].get("FPS", 72) or 72)
    dt = np.clip(np.gradient(t), 1e-4, 0.25)
    ld, f, rt = basis(look)
    head_c, hgl = clean_series(head, 0.35, 6.0)
    out = dict(file=name, kind="clip", frames=int(n), duration_s=r(dur, 2), fps=fps,
               clip_name=d["meta"].get("ClipName", name), recorded_at=d["meta"].get("RecordedAt"),
               frame_hash=hashlib.sha1(json.dumps([round(x["HeadPos"]["x"], 3) for x in d["meta"]["Frames"][::7]]).encode()).hexdigest()[:12],
               head_glitch_frames=int(hgl),
               head_speed_world=stats(np.linalg.norm(np.gradient(head_c, axis=0) / dt[:, None], axis=1)))
    out["gaze"] = gaze_metrics(t, dt, ld, head_c, None)
    events = []
    series = {}
    for side in ("L", "R"):
        Wc, gl = clean_series(d[side], 0.18, 6.0)
        rel = Wc - head_c
        loc = smooth(to_local(rel, f, rt), 9)
        wvel = np.linalg.norm(np.gradient(Wc, axis=0) / dt[:, None], axis=1)
        vel = np.gradient(loc, axis=0) / dt[:, None]
        spd = np.linalg.norm(vel, axis=1)
        uz = vel[:, 2]
        reach = np.linalg.norm(loc, axis=1)
        elev, azim = wrist_proxy(loc, reach)
        series[side] = dict(loc=loc, spd=spd, wvel=wvel)
        durs, drops, pks, pk_uz, paths, skew, prof, starts, ends, startsw = [], [], [], [], [], [], [], [], [], []
        for a, b in runs(uz < -0.8, gap=3, minlen=4):
            dz = float(loc[a, 2] - loc[b, 2])
            if dz < 0.10:
                continue
            seg = spd[a:b + 1]; pk = float(seg.max()); m = len(seg)
            durs.append(float(t[b] - t[a])); drops.append(dz); pks.append(pk); pk_uz.append(float((-uz[a:b + 1]).max()))
            paths.append(float(np.sum(np.linalg.norm(np.diff(loc[a:b + 1], axis=0), axis=1))))
            skew.append(float(np.argmax(seg)) / max(1, m - 1))
            prof.append([float(seg[min(m - 1, int(round(q * (m - 1))))]) / max(pk, 1e-6) for q in (0.15, 0.35, 0.5, 0.65, 0.85)])
            starts.append(loc[a].tolist()); ends.append(loc[b].tolist()); startsw.append(Wc[a].tolist())
            events.append(dict(side=side, t0=float(t[a]), t1=float(t[b]), dur=float(t[b] - t[a]), ia=int(a), ib=int(b)))
        out.setdefault("hands", {})[side] = dict(
            glitch_frames=int(gl), touching_measured=False,
            reach=dict(p50=r(np.median(reach)), p90=r(np.percentile(reach, 90)), p95=r(np.percentile(reach, 95)), max=r(reach.max())),
            local_x=stats(loc[:, 0]), local_y=stats(loc[:, 1]), local_z=stats(loc[:, 2]),
            world_speed=stats(wvel), rel_speed=stats(spd), elevation_deg=stats(elev), azimuth_deg=stats(azim),
            n_pulls=len(durs), pull_rate_hz=r(len(durs) / dur, 2) if dur > 0 else None,
            pull_duration_s=stats(durs), pull_duration_cv=cv(durs), pull_drop_m=stats(drops),
            pull_peak_rel_speed=stats(pks), pull_peak_uz=stats(pk_uz), pull_path=stats(paths),
            pull_peak_time_frac=stats(skew),
            pull_profile_at_15_35_50_65_85pct=[r(np.mean([p[i] for p in prof])) for i in range(5)] if prof else None,
            pull_start_local_mean=[r(np.mean([s[i] for s in starts])) for i in range(3)] if starts else None,
            pull_end_local_mean=[r(np.mean([e[i] for e in ends])) for i in range(3)] if ends else None,
            planted_fraction_proxy=r(sum(durs) / dur, 3) if dur > 0 else None,
        )
        if len(durs) > 1:
            ev_s = [e for e in events if e["side"] == side]
            out["hands"][side]["same_hand_start_interval_s"] = stats(np.diff([e["t0"] for e in ev_s]))
    events.sort(key=lambda e: e["t0"])
    nev = len(events)
    out["events_total"] = nev
    out["geometry_valid"] = bool(out["hands"]["L"]["reach"]["p95"] < 3.0 and out["hands"]["R"]["reach"]["p95"] < 3.0)
    if nev > 0:
        altern = sum(1 for i in range(1, nev) if events[i]["side"] != events[i - 1]["side"])
        out["alternation_switch_fraction"] = r(altern / max(1, nev - 1), 3)
        out["pull_rate_total_hz"] = r(nev / dur, 2) if dur > 0 else None
        out["pull_rate_total_per_min"] = r(nev / dur * 60.0, 2) if dur > 0 else None
        overl = 0.0
        for i, a in enumerate(events):
            for b in events[i + 1:]:
                if b["t0"] >= a["t1"]:
                    break
                if b["side"] != a["side"]:
                    overl += max(0.0, min(a["t1"], b["t1"]) - max(a["t0"], b["t0"]))
        out["both_hands_pulling_fraction"] = r(overl / dur, 3) if dur > 0 else None
        iv = np.diff([e["t0"] for e in events])
        out["pull_start_interval_s"] = stats(iv); out["pull_start_interval_cv"] = cv(iv)
        idle_spd, idle_loc = [], []
        for e in events:
            o = "R" if e["side"] == "L" else "L"
            s = series[o]; ia, ib = e["ia"], e["ib"]
            lo = ia + max(0, (ib - ia) // 5); hi = max(lo + 1, ib - max(0, (ib - ia) // 5) + 1)
            idle_spd.append(float(s["spd"][lo:hi].mean())); idle_loc.append(s["loc"][lo:hi].mean(axis=0).tolist())
        il = np.array(idle_loc)
        out["idle_hand_during_pull"] = dict(world_speed_mean=stats(idle_spd),
                                            local_mean=[r(il[:, 0].mean()), r(il[:, 1].mean()), r(il[:, 2].mean())],
                                            local_sd=[r(il[:, 0].std()), r(il[:, 1].std()), r(il[:, 2].std())])
    out["wrist_orientation_measured"] = False
    return out


def main():
    files = sorted(f for f in os.listdir(ANIM) if f.endswith(".json"))
    clips = [f for f in files if f.startswith("clip_")]
    recs = [f for f in files if f.startswith("rec_human_branching_") or f.startswith("recording_")]
    out = {
        "units": "metres, seconds, m/s, degrees",
        "normalization": "hands re-expressed per frame in a head-yaw frame: forward = horizontal LookDir, right = cross(up, forward), vertical = world y. local = (lateral_right, vertical, forward); reach = |hand - head|. Speeds are head-relative (local derivative) unless 'world'.",
        "method": {
            "rec_human": "contact run = LeftTouchingWood/RightTouchingWood True, gaps<=2 frames merged, runs>=3 frames; reach/apex = |hand-head|; free interval = between consecutive contacts on same hand; glitch frames (>0.30 m hand / >0.60 m head step) replaced by hold/interp before 9-frame Savitzky-Golay (poly 2) differentiation",
            "clips": "pull = head-relative backward sweep uz < -0.8 m/s, gaps<=3 frames merged, runs>=4 frames, forward drop >= 0.10 m; same cleaning + smoothing; no contact flags exist in clip files so planted/free is a proxy",
            "wrist": "no hand-rotation channel exists in any JSON; elevation/azimuth of hand relative to head are reported as proxies; wrist pitch/roll ranges are not measured here",
            "gaze": "yaw/pitch from LookDir; yaw_vs_heading_lag_s = lag of yaw rate vs travel-heading rate maximising correlation (positive = gaze rate leads heading rate)",
        },
        "provenance": {
            "clip_*": "generated reference clips from project scripts (generate_grounded_video_clips.py waypoint synthesis; replicate_branch_clips.py procedural; process_branch_clips.py waypoint; replicate_video_mocap.py 2D-video tracking) - NOT raw human mocap; 2 exact duplicates; 5 download_* clips have non-head-attached hands (reach p95 4.7-26 m)",
            "rec_human_branching_*": "live in-game human telemetry with contact flags; 20260925_155309 is the principal branching session (135.6 s, 99 touch contacts, 393 backward swings); 20260921_202809 is 600 s idle with zero wood contact; small files 0.3-1.5 s each",
            "recording_20260905_002332.json": "live human telemetry without contact flags (512.6 s, 36860 frames) - secondary sample for reach/speed/gaze/swing stats",
        },
        "clips": {}, "rec_human": {},
    }
    for f in clips:
        try:
            out["clips"][f] = analyze_clip(f)
            print("clip", f, "events", out["clips"][f]["events_total"], "geom_valid", out["clips"][f]["geometry_valid"])
        except Exception as ex:
            print("FAIL clip", f, repr(ex))
    for f in recs:
        try:
            out["rec_human"][f] = analyze_rec(f)
            print("rec ", f, "events", out["rec_human"][f]["events_total"])
        except Exception as ex:
            print("FAIL rec", f, repr(ex))

    def agg(group_names, label):
        src = [out["rec_human"][f] if f.startswith("rec") else out["clips"][f] for f in group_names]
        src = [s for s in src if s]
        if not src:
            return None
        A = dict(label=label, n_files=len(src), total_duration_s=r(sum(s["duration_s"] for s in src), 1),
                 total_frames=int(sum(s["frames"] for s in src)), total_events=int(sum(s.get("events_total", 0) for s in src)))

        def pool_hand(key_path, hand):
            vals = []
            for s in src:
                h = s.get("hands", {}).get(hand)
                if not h:
                    continue
                v = h
                ok = True
                for k in key_path.split("."):
                    if isinstance(v, dict) and k in v and v[k] is not None:
                        v = v[k]
                    else:
                        ok = False; break
                if ok and isinstance(v, (int, float)):
                    vals.append(v)
            return stats(vals)

        A["per_file_medians"] = {}
        keys = ["events_total", "alternation_switch_fraction", "gaze.pitch_sd_deg", "gaze.yaw_range_deg",
                "gaze.angular_rate_dps.p50", "gaze.yaw_vs_heading_lag_s"]
        for k in keys:
            vals = []
            for s in src:
                v = s; ok = True
                for kk in k.split("."):
                    if isinstance(v, dict) and kk in v and v[kk] is not None:
                        v = v[kk]
                    else:
                        ok = False; break
                if ok and isinstance(v, (int, float)):
                    vals.append(v)
            A["per_file_medians"][k] = stats(vals)
        A["per_hand"] = {}
        for hand in ("L", "R"):
            hk = {}
            for k in ["reach.p50", "reach.p95", "reach.max", "local_x.p50", "local_y.p50", "local_y.p10", "local_z.p50", "local_z.p90",
                      "world_speed.p50", "world_speed.p95", "rel_speed.p50", "rel_speed.p95",
                      "elevation_deg.p10", "elevation_deg.p50", "elevation_deg.p90", "azimuth_deg.p10", "azimuth_deg.p90"]:
                hk[k] = pool_hand(k, hand)
            for k in ["contact_duration_s.p50", "contact_duration_s.p90", "contact_duration_cv", "contacts_per_min",
                      "reach_at_plant.p50", "apex_reach_before_plant.p50", "apex_reach_before_plant.p90",
                      "contact_local_y.p50", "contact_local_x.p50", "contact_forward_start.p50", "contact_forward_end.p50",
                      "pull_backward_m.p50", "contact_world_speed.p50", "contact_rel_speed.p50",
                      "contact_world_accel_peak.p90", "contact_elevation_deg.p10", "contact_elevation_deg.p50", "contact_elevation_deg.p90",
                      "contact_azimuth_deg.p10", "contact_azimuth_deg.p90",
                      "free_duration_s.p50", "free_duration_s.p90", "free_duration_cv",
                      "free_peak_world_speed.p50", "free_peak_world_speed.p90", "free_peak_world_speed_cv",
                      "free_peak_rel_speed.p50", "free_peak_rel_speed.p90", "free_peak_speed_time_frac.p50",
                      "same_hand_start_interval_s.p50", "same_hand_start_interval_s.p90",
                      "touching_fraction", "n_contacts", "planted_fraction_proxy",
                      "pull_duration_s.p50", "pull_duration_cv", "pull_drop_m.p50", "pull_peak_rel_speed.p50", "pull_peak_rel_speed.p95",
                      "pull_peak_time_frac.p50", "pull_rate_hz",
                      "swing_stats.n_swings", "swing_stats.swings_per_min", "swing_stats.swing_duration_s.p50",
                      "swing_stats.swing_duration_s.p90", "swing_stats.swing_duration_cv", "swing_stats.swing_drop_m.p50",
                      "swing_stats.swing_peak_rel_speed.p50", "swing_stats.swing_peak_rel_speed.p95",
                      "swing_stats.swing_peak_uz.p50", "swing_stats.swing_peak_time_frac.p50",
                      "swing_stats.swing_start_interval_s.p50", "swing_stats.swing_start_interval_s.p90",
                      "swing_stats.swing_with_touch_fraction"]:
                hk[k] = pool_hand(k, hand)
            A["per_hand"][hand] = hk
        # event-level pooled distributions (pool raw per-event values recomputed cheaply from per-file series is not stored; use per-file medians pooled already)
        for k in ["contact_rate_total_per_min", "pull_rate_total_hz", "both_hands_contact_overlap_fraction_of_time",
                  "both_hands_pulling_fraction", "contact_start_interval_s.p50", "pull_start_interval_s.p50",
                  "idle_hand_during_active_contact.world_speed_mean.p50", "idle_hand_during_active_contact.local_mean",
                  "idle_hand_during_pull.world_speed_mean.p50", "idle_hand_during_pull.local_mean",
                  "swings_total", "swing_rate_total_hz", "swing_alternation_switch_fraction", "swing_start_interval_cv",
                  "any_touch_time_fraction", "both_touch_time_fraction", "head_speed_world.p50", "head_speed_world.p95",
                  "gaze.angular_rate_dps.p95", "gaze.pitch_min_deg", "gaze.pitch_max_deg", "gaze.yaw_sd_deg",
                  "gaze.yaw_vs_heading_corr"]:
            vals = []
            for s in src:
                v = s; ok = True
                for kk in k.split("."):
                    if isinstance(v, dict) and kk in v and v[kk] is not None:
                        v = v[kk]
                    else:
                        ok = False; break
                if ok and isinstance(v, (int, float)):
                    vals.append(v)
            A["per_file_medians"][k] = stats(vals)
        return A

    unique_clip_names = []
    seen = set()
    dup = {}
    for f, s in out["clips"].items():
        h = s["frame_hash"]
        if h in seen:
            dup[f] = s["frame_hash"]; continue
        seen.add(h); unique_clip_names.append(f)
    out["clip_duplicates"] = dup
    out["clips_geometry_ok"] = [f for f, s in out["clips"].items() if s["geometry_valid"]]
    out["clips_geometry_invalid"] = [f for f, s in out["clips"].items() if not s["geometry_valid"]]

    out["aggregates"] = {
        "clips_all_12": agg(list(out["clips"].keys()), "all clip_* files"),
        "clips_geometry_valid_unique": agg([f for f in unique_clip_names if out["clips"][f]["geometry_valid"]], "unique clips with head-attached hands (reach p95<3m)"),
        "rec_human_principal_20260925": agg(["rec_human_branching_20260925_155309.json"], "principal human session (135.6 s, 99 touch contacts, 400 swings)"),
        "rec_human_plain_20260905": agg(["recording_20260905_002332.json"], "human telemetry without contact flags (512.6 s)"),
        "rec_human_principal_plus_plain": agg(["rec_human_branching_20260925_155309.json", "recording_20260905_002332.json"], "two substantive human sessions"),
        "rec_human_all_short_plus_principal_nonzero": agg([f for f, s in out["rec_human"].items() if s["events_total"] > 0], "human sessions with >=1 contact"),
        "rec_human_all": agg(list(out["rec_human"].keys()), "all human recording files incl. idle/long"),
    }
    with open(OUT, "w", encoding="utf-8") as f:
        json.dump(out, f, indent=1)
    print("wrote", OUT, os.path.getsize(OUT))
    # console summary
    for k in ("clips_geometry_valid_unique", "clips_all_12", "rec_human_principal_20260925"):
        A = out["aggregates"][k]
        if A is None:
            print("=" * 30, k, "EMPTY")
            continue
        print("=" * 30, k, "files", A["n_files"], "dur", A["total_duration_s"], "events", A["total_events"])
        for kk, v in A["per_file_medians"].items():
            if v:
                print(f"  {kk}: p50={v['p50']} p10={v['p10']} p90={v['p90']} n={v['n']}")
        for hand in ("L", "R"):
            print("  --", hand)
            for kk, v in A["per_hand"][hand].items():
                if v:
                    print(f"    {kk}: p50={v['p50']} p10={v['p10']} p90={v['p90']} min={v['min']} max={v['max']} n={v['n']}")


if __name__ == "__main__":
    main()

