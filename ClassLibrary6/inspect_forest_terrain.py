import json

dump_path = 'c:/Users/awilk/RiderProjects/ClassLibrary6/forest_mesh_dump.json'
with open(dump_path, 'r', encoding='utf-8', errors='ignore') as f:
    data = json.load(f)

forest_objs = []
for obj in data:
    path = obj.get('path', '')
    if '/Forest/' in path or '/ForestTo' in path:
        forest_objs.append(obj)

print(f"Total Forest objects: {len(forest_objs)}")
for obj in forest_objs:
    name = obj.get('name', '')
    path = obj.get('path', '')
    verts = obj.get('vertices', [])
    num_verts = len(verts) // 3
    if any(k in path.lower() for k in ['slide', 'treehouse', 'campground', 'gazebo', 'terrain', 'stump', 'ramp', 'bridge', 'platform', 'tree']):
        # Compute bounding box
        xs = verts[0::3]
        ys = verts[1::3]
        zs = verts[2::3]
        if xs:
            min_x, max_x = min(xs), max(xs)
            min_y, max_y = min(ys), max(ys)
            min_z, max_z = min(zs), max(zs)
            center_x = (min_x + max_x) / 2.0
            center_y = (min_y + max_y) / 2.0
            center_z = (min_z + max_z) / 2.0
            print(f"[{name}] (verts: {num_verts}) -> {path}")
            print(f"   Center: ({center_x:.2f}, {center_y:.2f}, {center_z:.2f}) | Bounds: X:[{min_x:.2f}, {max_x:.2f}], Y:[{min_y:.2f}, {max_y:.2f}], Z:[{min_z:.2f}, {max_z:.2f}]")
