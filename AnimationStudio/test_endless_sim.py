import json
import math
import random

with open('wwwroot/player_clips/recording_20260905_002332.json') as f:
    d = json.load(f)
frames = d['Frames']
fcX = -118.50
fcZ = -155.43

CATALOG = [
  {"id": "canopy_5branch", "name": "Real 5-Branch Canopy", "start": 720, "end": 980, "zone": "Canopy Central"},
  {"id": "nw_platforms", "name": "NW Platform Colony", "start": 980, "end": 1145, "zone": "NW Platforms"},
  {"id": "platform_vault", "name": "Platform Wood Vault", "start": 1145, "end": 1260, "zone": "NW Platforms"},
  {"id": "canopy_descent", "name": "Canopy Descent Hop", "start": 3565, "end": 3703, "zone": "Campsite Hop"},
  {"id": "mid_forest_slalom", "name": "Mid-Forest Slalom", "start": 4102, "end": 4380, "zone": "Central Forest"},
  {"id": "east_forest_rebound", "name": "East Forest Rebound", "start": 4380, "end": 4779, "zone": "East Forest"},
  {"id": "campsite_approach", "name": "Campsite Run", "start": 6741, "end": 7020, "zone": "Campsite"},
  {"id": "canopy_ascent", "name": "Canopy Ascent Weave", "start": 7020, "end": 7342, "zone": "Mid Canopy"},
  {"id": "apex_traverse", "name": "Sky Apex Platforms", "start": 8448, "end": 8800, "zone": "Sky Apex"},
  {"id": "apex_drop", "name": "Apex Drop Vault", "start": 8800, "end": 9139, "zone": "Central Drop"},
  {"id": "low_branch_slalom", "name": "Lower Branch Slalom", "start": 9428, "end": 9493, "zone": "Low Branches"},
  {"id": "treehouse_approach", "name": "Treehouse Approach", "start": 18680, "end": 18950, "zone": "Treehouse Path"},
  {"id": "treehouse_skybridge", "name": "Treehouse Skybridge", "start": 18950, "end": 19225, "zone": "Treehouse Sky"},
  {"id": "gazebo_ridge_vault", "name": "Gazebo Ridge Vault", "start": 20765, "end": 21097, "zone": "Gazebo Ridge"},
  {"id": "south_platform_drop", "name": "South Platform Drop", "start": 21313, "end": 21559, "zone": "South Platforms"},
  {"id": "gazebo_branch_rebound", "name": "Gazebo Branch Rebound", "start": 21691, "end": 21999, "zone": "Gazebo Area"},
  {"id": "central_trunk_pop", "name": "Central Trunk Pop", "start": 22000, "end": 22076, "zone": "Central Trunk"},
  {"id": "west_canopy_vault", "name": "West Canopy Vault", "start": 23331, "end": 23465, "zone": "West Canopy"},
  {"id": "north_skyline_run", "name": "North Skyline Run 1", "start": 23929, "end": 24500, "zone": "North Canopy"},
  {"id": "north_skyline_run2", "name": "North Skyline Run 2", "start": 24500, "end": 25117, "zone": "North Canopy"},
  {"id": "upper_limb_traverse", "name": "Upper Limb Traverse", "start": 25878, "end": 26150, "zone": "Upper Limbs"},
  {"id": "north_canopy_hang", "name": "North Canopy Hang", "start": 26640, "end": 26833, "zone": "North Canopy"},
  {"id": "high_branch_sling", "name": "High Branch Sling", "start": 27269, "end": 27362, "zone": "High Canopy"},
  {"id": "low_canopy_fast", "name": "Low Canopy Fast Weave", "start": 30498, "end": 30974, "zone": "Low Canopy"},
]

for r in CATALOG:
    sf = frames[r["start"]]["HeadPos"]
    ef = frames[r["end"]-1]["HeadPos"]
    r["sx"] = -(sf["x"] - fcX); r["sy"] = sf["y"]; r["sz"] = sf["z"] - fcZ
    r["ex"] = -(ef["x"] - fcX); r["ey"] = ef["y"]; r["ez"] = ef["z"] - fcZ

# Simulate 100 consecutive branch jumps in Endless Mode
random.seed(42)
curr = CATALOG[0]
recent = [curr["id"]]
total_hops = 100
max_gap = 0
gaps = []

print(f"Start: {curr['name']}")
for hop in range(total_hops):
    candidates = []
    for other in CATALOG:
        if other["id"] == curr["id"] or other["id"] in recent[-4:]:
            continue
        dx = other["sx"] - curr["ex"]
        dy = other["sy"] - curr["ey"]
        dz = other["sz"] - curr["ez"]
        gap = math.hypot(dx, dz)
        dY = abs(dy)
        score = 100 - gap * 3.0 - dY * 2.0
        candidates.append((score, gap, dY, other))
    candidates.sort(key=lambda x: x[0], reverse=True)
    if not candidates:
        recent = [curr["id"]]
        for other in CATALOG:
            if other["id"] == curr["id"]: continue
            dx = other["sx"] - curr["ex"]
            dy = other["sy"] - curr["ey"]
            dz = other["sz"] - curr["ez"]
            gap = math.hypot(dx, dz)
            dY = abs(dy)
            score = 100 - gap * 3.0 - dY * 2.0
            candidates.append((score, gap, dY, other))
        candidates.sort(key=lambda x: x[0], reverse=True)
    
    # Pick from top 2
    pick = candidates[random.randint(0, min(1, len(candidates)-1))]
    score, gap, dY, next_r = pick
    gaps.append(gap)
    max_gap = max(max_gap, gap)
    if hop < 10 or hop > 90:
        print(f"Hop #{hop+1}: {curr['name']} -> {next_r['name']} (gap={gap:.1f}m, dY={dY:.1f}m)")
    curr = next_r
    recent.append(curr["id"])

print(f"\nCompleted {total_hops} hops! Average gap: {sum(gaps)/len(gaps):.2f}m, Max gap: {max_gap:.2f}m")
