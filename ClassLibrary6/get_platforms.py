import json

dump_path = 'c:/Users/awilk/RiderProjects/ClassLibrary6/forest_mesh_dump.json'
with open(dump_path, 'r', encoding='utf-8', errors='ignore') as f:
    data = json.load(f)

targets = ['slide', 'treehouse', 'campgroundstructure', 'flatpanel', 'ramp', 'bridge', 'stump']

print("=== DETAILED PLATFORM & STRUCTURE NODES ===")
found_nodes = []

for obj in data:
    path = obj.get('path', '')
    name = obj.get('name', '')
    if any(t in path.lower() for t in targets):
        verts = obj.get('vertices', [])
        if not verts: continue
        xs = verts[0::3]
        ys = verts[1::3]
        zs = verts[2::3]
        min_x, max_x = min(xs), max(xs)
        min_y, max_y = min(ys), max(ys)
        min_z, max_z = min(zs), max(zs)
        cx, cy, cz = (min_x+max_x)/2, (min_y+max_y)/2, (min_z+max_z)/2
        
        # Also top surface center (average of vertices near max_y)
        top_verts = [(xs[i], ys[i], zs[i]) for i in range(len(ys)) if ys[i] >= max_y - 0.25]
        if top_verts:
            top_x = sum(v[0] for v in top_verts) / len(top_verts)
            top_y = sum(v[1] for v in top_verts) / len(top_verts)
            top_z = sum(v[2] for v in top_verts) / len(top_verts)
        else:
            top_x, top_y, top_z = cx, max_y, cz

        print(f"[{name}] {path}")
        print(f"   Top: ({top_x:.3f}, {top_y:.3f}, {top_z:.3f}) | Bounds Y: [{min_y:.2f}, {max_y:.2f}]")
        found_nodes.append((name, top_x, top_y, top_z))
