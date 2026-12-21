import json

with open('forest_mesh_dump.json', 'r') as f:
    forest = json.load(f)

tree_objs = []
for obj in forest:
    n = (obj.get('name') or '').lower()
    p = (obj.get('path') or '').lower()
    if 'tree' in n or 'branch' in n or 'treeroot' in n or 'bigtree' in n or 'treeroom' in p:
        verts = obj.get('vertices', [])
        if len(verts) >= 9:
            xs = [verts[i] for i in range(0, len(verts), 3)]
            ys = [verts[i+1] for i in range(0, len(verts), 3)]
            zs = [verts[i+2] for i in range(0, len(verts), 3)]
            tree_objs.append({
                'name': obj.get('name'),
                'path': obj.get('path'),
                'x': (min(xs)+max(xs))/2,
                'y': (min(ys)+max(ys))/2,
                'z': (min(zs)+max(zs))/2,
                'min_y': min(ys),
                'max_y': max(ys),
                'count': len(verts)//3
            })

print(f"Found {len(tree_objs)} tree/branch objects in forest_mesh_dump.json")
t_xs = [t['x'] for t in tree_objs]
t_ys = [t['y'] for t in tree_objs]
t_zs = [t['z'] for t in tree_objs]

print(f"Tree/Branch objects bounds in Gorilla Tag world coords:")
print(f"  X: {min(t_xs):.2f} to {max(t_xs):.2f} (center: {(min(t_xs)+max(t_xs))/2:.2f})")
print(f"  Y: {min(t_ys):.2f} to {max(t_ys):.2f} (center: {(min(t_ys)+max(t_ys))/2:.2f})")
print(f"  Z: {min(t_zs):.2f} to {max(t_zs):.2f} (center: {(min(t_zs)+max(t_zs))/2:.2f})")

print("\nSample tree objects:")
for t in tree_objs[:10]:
    print(f"  {t['name']} @ ({t['x']:.2f}, {t['y']:.2f}, {t['z']:.2f}), Y range: [{t['min_y']:.1f}..{t['max_y']:.1f}]")
