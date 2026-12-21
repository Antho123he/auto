import json

with open('wwwroot/player_clips/recording_20260905_002332.json') as f:
    d = json.load(f)
frames = d['Frames']

segments = []
in_seg = False
start_idx = 0

for i, f in enumerate(frames):
    y = f['HeadPos']['y']
    on_branch = (y >= 12.3)
    if on_branch and not in_seg:
        in_seg = True
        start_idx = i
    elif not on_branch and in_seg:
        in_seg = False
        if (i - start_idx) >= 50:
            segments.append((start_idx, i, i - start_idx))

if in_seg and (len(frames) - start_idx) >= 50:
    segments.append((start_idx, len(frames), len(frames) - start_idx))

print('Total branch segments found:', len(segments))
for s in segments[:20]:
    start, end, l = s
    f_start = frames[start]['HeadPos']
    f_end = frames[end-1]['HeadPos']
    dx = f_end['x'] - f_start['x']
    dz = f_end['z'] - f_start['z']
    dist = (dx*dx + dz*dz)**0.5
    print(f"Frames {start}..{end} ({l}f, {l/72:.1f}s): start=({f_start['x']:.1f}, {f_start['y']:.1f}, {f_start['z']:.1f}) -> end=({f_end['x']:.1f}, {f_end['y']:.1f}, {f_end['z']:.1f}) dist={dist:.1f}m")
