import json, math

with open('AnimationStudio/wwwroot/player_clips/recording_20260905_002332.json', 'r') as f:
    rec = json.load(f)
frames = rec['Frames']

# Look for canopy branch chains (height Y between 8m and 22m)
# where the player hops from branch to branch
canopy_runs = []
run_start = None

for i in range(1, len(frames)):
    y = frames[i]['HeadPos']['y']
    if 8.0 <= y <= 24.0:
        if run_start is None:
            run_start = i
    else:
        if run_start is not None:
            if (i - run_start) > 180: # at least 2.5 seconds in canopy
                canopy_runs.append((run_start, i))
            run_start = None

print(f"Found {len(canopy_runs)} continuous canopy traversal runs in recording!")
for idx, (s, e) in enumerate(canopy_runs[:15]):
    dur = (e - s) / 72.0
    ys = [frames[k]['HeadPos']['y'] for k in range(s, e)]
    # count pushes in this segment
    sub_pushes = 0
    for k in range(s+1, e-1):
        # hand acceleration
        f0 = frames[k-1]
        f1 = frames[k]
        dt = f1['TimeOffset'] - f0['TimeOffset']
        if dt <= 0: dt = 1/72.0
        v = math.hypot(f1['HeadPos']['x']-f0['HeadPos']['x'], f1['HeadPos']['z']-f0['HeadPos']['z']) / dt
        if v > 10.0:
            sub_pushes += 1
    print(f"Canopy Run {idx+1}: Frames {s}..{e} ({dur:.2f}s, {e-s}f) | Y: {min(ys):.1f}..{max(ys):.1f}m | High-speed frames: {sub_pushes}")
