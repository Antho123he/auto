import json

with open('forest_mesh_dump.json', 'r') as f:
    forest = json.load(f)

# Let's inspect the positions of objects in forest_mesh_dump.json
f_xs = []
f_ys = []
f_zs = []
names = []

for obj in forest:
    pos = obj.get('pos', {})
    if pos:
        f_xs.append(pos.get('x', 0))
        f_ys.append(pos.get('y', 0))
        f_zs.append(pos.get('z', 0))
        name = obj.get('name', '')
        if 'tree' in name.lower() or 'branch' in name.lower() or 'gazebo' in name.lower() or 'stump' in name.lower():
            names.append((name, pos.get('x'), pos.get('y'), pos.get('z')))

print(f"Total forest objects: {len(forest)}")
print(f"Forest X bounds: {min(f_xs):.2f} to {max(f_xs):.2f}")
print(f"Forest Y bounds: {min(f_ys):.2f} to {max(f_ys):.2f}")
print(f"Forest Z bounds: {min(f_zs):.2f} to {max(f_zs):.2f}")

print("\nSample notable objects in forest mesh:")
for n, x, y, z in names[:15]:
    print(f"  {n}: ({x:.2f}, {y:.2f}, {z:.2f})")
