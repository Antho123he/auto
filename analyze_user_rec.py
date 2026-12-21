import json
import math

path = r"animations from player/rec_human_branching_20260921_202809.json"
print("Loading recording:", path)
with open(path, "r") as f:
    data = json.load(f)

frames = data.get("Frames", [])
duration = data.get("Duration", 0)
print(f"Total Frames: {len(frames)}, Duration: {duration:.2f}s")

# Detect branch vaulting episodes where distance to branch is close (< 1.2m)
branch_events = []
for i, fr in enumerate(frames):
    b_dist = fr.get("BranchDist", 999)
    v = fr.get("Velocity", {})
    spd = math.sqrt(v.get("x",0)**2 + v.get("y",0)**2 + v.get("z",0)**2)
    if b_dist < 1.1 and spd > 1.8:
        branch_events.append((i, fr))

episodes = []
curr = []
for idx, fr in branch_events:
    if not curr or idx == curr[-1][0] + 1:
        curr.append((idx, fr))
    else:
        if len(curr) >= 8:
            episodes.append(curr)
        curr = [(idx, fr)]
if len(curr) >= 8:
    episodes.append(curr)

print(f"Found {len(episodes)} continuous human branch/vault episodes!")

all_l_reaches = []
all_r_reaches = []
all_stroke_durations = []
arm_swing_arcs = []

for ep in episodes:
    dur = ep[-1][1]["TimeOffset"] - ep[0][1]["TimeOffset"]
    all_stroke_durations.append(dur)
    
    l_rels = [f[1]["LeftHandRelHead"] for f in ep]
    r_rels = [f[1]["RightHandRelHead"] for f in ep]
    
    for p in l_rels:
        all_l_reaches.append(math.sqrt(p["x"]**2 + p["y"]**2 + p["z"]**2))
    for p in r_rels:
        all_r_reaches.append(math.sqrt(p["x"]**2 + p["y"]**2 + p["z"]**2))
        
    # Calculate hand movement arc (vertical displacement down during vault)
    r_dy = r_rels[-1]["y"] - r_rels[0]["y"]
    l_dy = l_rels[-1]["y"] - l_rels[0]["y"]
    arm_swing_arcs.append((l_dy, r_dy))

print("\n--- HUMAN MOTION PROFILE EXTRACTED FROM YOUR RECORDING ---")
print(f"Average Branch Vault Duration: {sum(all_stroke_durations)/len(all_stroke_durations)*1000:.1f} ms")
print(f"Min Vault Duration: {min(all_stroke_durations)*1000:.1f} ms | Max: {max(all_stroke_durations)*1000:.1f} ms")
print(f"Left Hand Reach Range: {min(all_l_reaches):.2f}m to {max(all_l_reaches):.2f}m (Average: {sum(all_l_reaches)/len(all_l_reaches):.2f}m)")
print(f"Right Hand Reach Range: {min(all_r_reaches):.2f}m to {max(all_r_reaches):.2f}m (Average: {sum(all_r_reaches)/len(all_r_reaches):.2f}m)")

# Look at specific episodes
for i in range(min(6, len(episodes))):
    ep = episodes[i]
    dur = ep[-1][1]["TimeOffset"] - ep[0][1]["TimeOffset"]
    b_name = ep[0][1]["NearestBranchName"]
    b_pos = ep[0][1]["NearestBranchPos"]
    v_start = ep[0][1]["Velocity"]
    v_end = ep[-1][1]["Velocity"]
    spd_start = math.sqrt(v_start["x"]**2 + v_start["y"]**2 + v_start["z"]**2)
    spd_end = math.sqrt(v_end["x"]**2 + v_end["y"]**2 + v_end["z"]**2)
    print(f"Episode #{i+1} @ {b_name} ({b_pos['x']:.1f}, {b_pos['y']:.1f}, {b_pos['z']:.1f}): Duration={dur*1000:.0f}ms, Speed: {spd_start:.1f} -> {spd_end:.1f} m/s")
