import json

with open('forest_mesh_dump.json', 'r') as f:
    forest = json.load(f)

v_xs, v_ys, v_zs = [], [], []
for obj in forest:
    verts = obj.get('vertices', [])
    for i in range(0, len(verts), 3):
        v_xs.append(verts[i])
        v_ys.append(verts[i+1])
        v_zs.append(verts[i+2])

print(f"Forest Vertices ({len(v_xs)} total vertices):")
print(f"  X: min={min(v_xs):.2f}, max={max(v_xs):.2f}, center={(min(v_xs)+max(v_xs))/2:.2f}")
print(f"  Y: min={min(v_ys):.2f}, max={max(v_ys):.2f}")
print(f"  Z: min={min(v_zs):.2f}, max={max(v_zs):.2f}, center={(min(v_zs)+max(v_zs))/2:.2f}")

with open('AnimationStudio/wwwroot/player_clips/recording_20260905_002332.json', 'r') as f:
    rec = json.load(f)
r_frames = rec['Frames']
r_xs = [f['HeadPos']['x'] for f in r_frames]
r_ys = [f['HeadPos']['y'] for f in r_frames]
r_zs = [f['HeadPos']['z'] for f in r_frames]
print(f"\nRecording HeadPos ({len(r_frames)} frames):")
print(f"  X: min={min(r_xs):.2f}, max={max(r_xs):.2f}, center={(min(r_xs)+max(r_xs))/2:.2f}")
print(f"  Y: min={min(r_ys):.2f}, max={max(r_ys):.2f}")
print(f"  Z: min={min(r_zs):.2f}, max={max(r_zs):.2f}, center={(min(r_zs)+max(r_zs))/2:.2f}")

with open('branch_offsets.json', 'r') as f:
    bo = json.load(f)
b_xs = [p['position']['x'] if 'position' in p else p.get('x',0) for p in bo]
b_ys = [p['position']['y'] if 'position' in p else p.get('y',0) for p in bo]
b_zs = [p['position']['z'] if 'position' in p else p.get('z',0) for p in bo]
print(f"\nBranch Offsets ({len(bo)} points):")
print(f"  X: min={min(b_xs):.2f}, max={max(b_xs):.2f}, center={(min(b_xs)+max(b_xs))/2:.2f}")
print(f"  Y: min={min(b_ys):.2f}, max={max(b_ys):.2f}")
print(f"  Z: min={min(b_zs):.2f}, max={max(b_zs):.2f}, center={(min(b_zs)+max(b_zs))/2:.2f}")
