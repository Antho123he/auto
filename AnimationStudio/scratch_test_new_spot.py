import json, math

with open('AnimationStudio/wwwroot/player_clips/recording_20260905_002332.json', 'r') as f:
    rec = json.load(f)
rawFrames = rec['Frames']

# Test retargeting live capture segment across new spot waypoints
def retarget_between_points(subRaw, pStart, pEnd):
    h0 = subRaw[0]['HeadPos']
    hEnd = subRaw[-1]['HeadPos']
    origDx = -(hEnd['x'] - h0['x'])
    origDz = hEnd['z'] - h0['z']
    origDy = hEnd['y'] - h0['y']
    origHoriz = math.hypot(origDx, origDz)
    origAngle = math.atan2(origDz, origDx)
    
    tgtDx = pEnd['x'] - pStart['x']
    tgtDz = pEnd['z'] - pStart['z']
    tgtDy = pEnd['y'] - pStart['y']
    tgtHoriz = math.hypot(tgtDx, tgtDz)
    tgtAngle = math.atan2(tgtDz, tgtDx)
    
    dTheta = tgtAngle - origAngle
    cosT = math.cos(dTheta)
    sinT = math.sin(dTheta)
    scale = tgtHoriz / origHoriz if origHoriz > 0.05 else 1.0
    scale = max(0.2, min(3.5, scale))
    
    frames = []
    N = len(subRaw)
    for i, f in enumerate(subRaw):
        t = i / (N - 1) if N > 1 else 0
        curDx = -(f['HeadPos']['x'] - h0['x'])
        curDz = f['HeadPos']['z'] - h0['z']
        curDy = f['HeadPos']['y'] - h0['y']
        
        rx = (curDx * cosT - curDz * sinT) * scale
        rz = (curDx * sinT + curDz * cosT) * scale
        arcY = curDy - origDy * t
        ry = tgtDy * t + arcY
        
        hx = pStart['x'] + rx
        hy = pStart['y'] + ry
        hz = pStart['z'] + rz
        
        lh = f.get('LeftHandRelHead') or {'x': 0.3, 'y': -0.5, 'z': 0}
        rh = f.get('RightHandRelHead') or {'x': -0.3, 'y': -0.5, 'z': 0}
        ld = f.get('LookDir') or {'x': 0, 'y': 0, 'z': 1}
        
        # Local relative vectors in scene: (-lh.x, lh.y, lh.z)
        relLx = -lh['x']
        relLz = lh['z']
        rotLx = relLx * cosT - relLz * sinT
        rotLz = relLx * sinT + relLz * cosT
        
        relRx = -rh['x']
        relRz = rh['z']
        rotRx = relRx * cosT - relRz * sinT
        rotRz = relRx * sinT + relRz * cosT
        
        lookX = -ld['x']
        lookZ = ld['z']
        rotLookX = lookX * cosT - lookZ * sinT
        rotLookZ = lookX * sinT + lookZ * cosT
        
        frames.append({
            'head': {'x': round(hx, 3), 'y': round(hy, 3), 'z': round(hz, 3)},
            'left': {'x': round(hx + rotLx, 3), 'y': round(hy + lh['y'], 3), 'z': round(hz + rotLz, 3)},
            'right': {'x': round(hx + rotRx, 3), 'y': round(hy + rh['y'], 3), 'z': round(hz + rotRz, 3)},
            'lookDir': {'x': round(rotLookX, 3), 'y': round(ld['y'], 3), 'z': round(rotLookZ, 3)}
        })
    return frames

# Spot: North-West Platform Run waypoints
nw_waypoints = [
    {'x': -72.85, 'y': 15.70, 'z': 77.97},
    {'x': -78.52, 'y': 13.50, 'z': 86.90},
    {'x': -83.81, 'y': 13.20, 'z': 86.44},
    {'x': -88.98, 'y': 14.50, 'z': 91.34},
    {'x': -83.84, 'y': 14.80, 'z': 95.22}
]

# Use authentic hop slices from live capture:
# e.g. Frames 2335..2425 (Vault push & leap) and Frames 9070..9180 (Canopy swing & latch)
hop1 = retarget_between_points(rawFrames[2335:2425], nw_waypoints[0], nw_waypoints[1])
hop2 = retarget_between_points(rawFrames[9070:9180], nw_waypoints[1], nw_waypoints[2])
hop3 = retarget_between_points(rawFrames[2335:2425], nw_waypoints[2], nw_waypoints[3])
hop4 = retarget_between_points(rawFrames[9070:9180], nw_waypoints[3], nw_waypoints[4])

all_nw = hop1 + hop2 + hop3 + hop4
print(f"Generated North-West Platform Run: {len(all_nw)} frames")
print(f"Start: {all_nw[0]['head']}")
print(f"End: {all_nw[-1]['head']}")
