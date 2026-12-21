import json, math

with open('AnimationStudio/wwwroot/player_clips/recording_20260905_002332.json', 'r') as f:
    data = json.load(f)
frames = data['Frames']

xs = [f['HeadPos']['x'] for f in frames]
ys = [f['HeadPos']['y'] for f in frames]
zs = [f['HeadPos']['z'] for f in frames]

print(f"Total frames: {len(frames)}")
print(f"X bounds: {min(xs):.2f} to {max(xs):.2f} (span: {max(xs)-min(xs):.2f}m)")
print(f"Y bounds: {min(ys):.2f} to {max(ys):.2f} (span: {max(ys)-min(ys):.2f}m)")
print(f"Z bounds: {min(zs):.2f} to {max(zs):.2f} (span: {max(zs)-min(zs):.2f}m)")

# Check how many distinct locations around the map the player visited
# Let's cluster into zones or identify runs in different areas:
# e.g. Gazebo/Stump, Big Tree, Tall Tree, Canyon/Mines entrance area, Low Canopy, High Canopy, Ground Paths
zones = {
    'Treehouse / Stump': [],
    'Big Tree Canopy': [],
    'High Branches': [],
    'Ground Trails': [],
    'Campground / Gazebo': []
}

for i in range(0, len(frames), 72): # sample every 1s
    f = frames[i]
    x, y, z = f['HeadPos']['x'], f['HeadPos']['y'], f['HeadPos']['z']
    if y > 15.0:
        zones['High Branches'].append(i)
    elif y > 8.0:
        zones['Big Tree Canopy'].append(i)
    elif y < 3.0:
        zones['Ground Trails'].append(i)
    elif x < -65:
        zones['Treehouse / Stump'].append(i)
    else:
        zones['Campground / Gazebo'].append(i)

for zname, flist in zones.items():
    print(f"Zone '{zname}': {len(flist)} seconds of movement ({len(flist)*72} frames)")
