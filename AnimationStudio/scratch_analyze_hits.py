import json, math

with open('AnimationStudio/wwwroot/player_clips/recording_20260905_002332.json', 'r') as f:
    rec = json.load(f)
frames = rec['Frames']

def analyze_segment(name, s, e):
    sub = frames[s:e]
    print(f"\n--- {name} (F{s}..F{e}, {(e-s)/72:.2f}s) ---")
    pushes = []
    for i in range(1, len(sub)-1):
        f0 = sub[i-1]
        f1 = sub[i]
        f2 = sub[i+1]
        dt = (f2['TimeOffset'] - f0['TimeOffset']) / 2.0
        if dt <= 0: dt = 1/72.0
        # velocity
        v0x = (f1['HeadPos']['x'] - f0['HeadPos']['x']) / (1/72.0)
        v0y = (f1['HeadPos']['y'] - f0['HeadPos']['y']) / (1/72.0)
        v0z = (f1['HeadPos']['z'] - f0['HeadPos']['z']) / (1/72.0)
        v1x = (f2['HeadPos']['x'] - f1['HeadPos']['x']) / (1/72.0)
        v1y = (f2['HeadPos']['y'] - f1['HeadPos']['y']) / (1/72.0)
        v1z = (f2['HeadPos']['z'] - f1['HeadPos']['z']) / (1/72.0)
        ax = (v1x - v0x) / (1/72.0)
        ay = (v1y - v0y) / (1/72.0)
        az = (v1z - v0z) / (1/72.0)
        accel = math.sqrt(ax*ax + ay*ay + az*az)
        spd = math.sqrt(v1x*v1x + v1y*v1y + v1z*v1z)
        if accel > 50 and spd > 5.0:
            pushes.append((s + i, f1['HeadPos'], spd))
    
    # filter consecutive push frames to single hit events
    hit_events = []
    for p in pushes:
        if not hit_events or (p[0] - hit_events[-1][0] > 15):
            hit_events.append(p)
    
    print(f"Total distinct branch push/contact events: {len(hit_events)}")
    for idx, (f_num, pos, spd) in enumerate(hit_events):
        print(f"  Branch Hit {idx+1} @ Frame {f_num}: Head=({pos['x']:.2f}, {pos['y']:.2f}, {pos['z']:.2f}), Speed after push={spd:.1f} m/s")

analyze_segment('Canopy Chain Run 1 (Branch-to-Branch Climb & Swings)', 620, 1100)
analyze_segment('Canopy Apex Chain (High Canopy Traversal)', 8426, 9169)
analyze_segment('Canopy Fast Chain 13', 20702, 21137)
