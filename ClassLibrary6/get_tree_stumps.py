import json

dump_path = 'c:/Users/awilk/RiderProjects/ClassLibrary6/forest_mesh_dump.json'
with open(dump_path, 'r', encoding='utf-8', errors='ignore') as f:
    data = json.load(f)

print("=== ALL TREE TRUNKS & BASES IN FOREST ===")
tree_bases = []

for obj in data:
    path = obj.get('path', '')
    name = obj.get('name', '')
    if '/Forest/Terrain/' in path and 'tree' in path.lower():
        verts = obj.get('vertices', [])
        if not verts: continue
        xs = verts[0::3]
        ys = verts[1::3]
        zs = verts[2::3]
        min_y, max_y = min(ys), max(ys)
        
        # Ground root / stump level (near min_y)
        root_verts = [(xs[i], ys[i], zs[i]) for i in range(len(ys)) if ys[i] <= min_y + 1.8]
        if root_verts:
            rx = sum(v[0] for v in root_verts) / len(root_verts)
            ry = min_y + 0.85 # Gorilla hand slap height on trunk/root base
            rz = sum(v[2] for v in root_verts) / len(root_verts)
            print(f"[{name}] {path}")
            print(f"   Root Stump: ({rx:.3f}, {ry:.3f}, {rz:.3f}) | Height span: [{min_y:.1f}, {max_y:.1f}]")
            tree_bases.append((name, rx, ry, rz))

print(f"Found {len(tree_bases)} tree bases")
