import json

with open('wwwroot/player_clips/recording_20260905_002332.json') as f:
    d = json.load(f)
frames = d['Frames']

# Look for segments where speed is active (> 2 m/s) and height > 11.0 (above ground)
# Print out distinct routes in the recording
routes = []
fcX = -118.50
fcZ = -155.43

# Find all branch sequences where player is on tree branches (Y > 12.0)
curr_start = None
for i in range(1, len(frames)):
    y = frames[i]['HeadPos']['y']
    if y >= 12.0:
        if curr_start is None:
            curr_start = i
    else:
        if curr_start is not None:
            if (i - curr_start) >= 40: # at least ~0.55s
                routes.append((curr_start, i))
            curr_start = None

print(f"Total elevated branch segments: {len(routes)}")
for idx, (s, e) in enumerate(routes):
    sf = frames[s]['HeadPos']
    ef = frames[e-1]['HeadPos']
    # convert to studio coords
    sx = -(sf['x'] - fcX); sy = sf['y']; sz = sf['z'] - fcZ
    ex = -(ef['x'] - fcX); ey = ef['y']; ez = ef['z'] - fcZ
    dist = ((ex-sx)**2 + (ez-sz)**2)**0.5
    print(f"Route #{idx+1}: frames {s}..{e} ({e-s}f, {(e-s)/72:.1f}s) | start=({sx:.1f}, {sy:.1f}, {sz:.1f}) -> end=({ex:.1f}, {ey:.1f}, {ez:.1f}) | 2D dist={dist:.1f}m")
