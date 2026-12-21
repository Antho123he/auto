import json, math

with open('AnimationStudio/wwwroot/player_clips/recording_20260905_002332.json', 'r') as f:
    rec = json.load(f)
frames = rec['Frames']

# Look for actual hand impulse events (pushes/slaps):
# In Gorilla Tag, a push occurs when:
# 1. A hand moves downward/backward rapidly relative to head,
# 2. Immediately causing the player's body to accelerate forward/upward!
pushes = []
for i in range(1, len(frames)-1):
    f_prev = frames[i-1]
    f_curr = frames[i]
    f_next = frames[i+1]
    
    # Body velocity
    dt = f_next['TimeOffset'] - f_curr['TimeOffset']
    if dt <= 0: dt = 1/72.0
    vx = (f_next['HeadPos']['x'] - f_curr['HeadPos']['x']) / dt
    vy = (f_next['HeadPos']['y'] - f_curr['HeadPos']['y']) / dt
    vz = (f_next['HeadPos']['z'] - f_curr['HeadPos']['z']) / dt
    spd = math.sqrt(vx*vx + vy*vy + vz*vz)
    
    # Accel
    dt_prev = f_curr['TimeOffset'] - f_prev['TimeOffset']
    if dt_prev <= 0: dt_prev = 1/72.0
    vx_prev = (f_curr['HeadPos']['x'] - f_prev['HeadPos']['x']) / dt_prev
    vy_prev = (f_curr['HeadPos']['y'] - f_prev['HeadPos']['y']) / dt_prev
    vz_prev = (f_curr['HeadPos']['z'] - f_prev['HeadPos']['z']) / dt_prev
    
    ax = (vx - vx_prev) / dt
    ay = (vy - vy_prev) / dt
    az = (vz - vz_prev) / dt
    accel = math.sqrt(ax*ax + ay*ay + az*az)
    
    if accel > 45.0 and spd > 6.0: # strong impulse push!
        # check which hand is pushing
        lh = f_curr.get('LeftHandRelHead', {})
        rh = f_curr.get('RightHandRelHead', {})
        pushes.append({
            'frame': i,
            'time': f_curr['TimeOffset'],
            'pos': f_curr['HeadPos'],
            'spd': spd,
            'accel': accel
        })

print(f"Detected {len(pushes)} genuine surface push-off impulses in recording!")

# Group into connected parkour sequences
sequences = []
if pushes:
    cur_seq = [pushes[0]]
    for p in pushes[1:]:
        if p['frame'] - cur_seq[-1]['frame'] < 150: # within ~2 seconds
            cur_seq.append(p)
        else:
            if len(cur_seq) >= 3:
                sequences.append(cur_seq)
            cur_seq = [p]
    if len(cur_seq) >= 3:
        sequences.append(cur_seq)

print(f"Found {len(sequences)} multi-push parkour routes across the map!")
for idx, seq in enumerate(sequences[:12]):
    start_f = max(0, seq[0]['frame'] - 15)
    end_f = min(len(frames)-1, seq[-1]['frame'] + 30)
    dur = (end_f - start_f) / 72.0
    y_vals = [frames[k]['HeadPos']['y'] for k in range(start_f, end_f)]
    x_vals = [frames[k]['HeadPos']['x'] for k in range(start_f, end_f)]
    z_vals = [frames[k]['HeadPos']['z'] for k in range(start_f, end_f)]
    avg_y = sum(y_vals) / len(y_vals)
    print(f"Route {idx+1}: Frames {start_f}..{end_f} ({dur:.2f}s, {len(seq)} hits) | Y: {min(y_vals):.1f}..{max(y_vals):.1f}m | X: {min(x_vals):.1f}..{max(x_vals):.1f} | Z: {min(z_vals):.1f}..{max(z_vals):.1f}")
