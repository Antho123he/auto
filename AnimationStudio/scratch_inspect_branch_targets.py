import json, math

with open('forest_mesh_dump.json', 'r') as f:
    forest = json.load(f)

centerX = -118.50
centerZ = -155.43

branch_targets = []
for obj in forest:
    verts = obj.get('vertices', [])
    if len(verts) < 9: continue
    n = (obj.get('name') or '').lower()
    if 'branch' in n or 'shorterbranch' in n:
        xs = [verts[i] - centerX for i in range(0, len(verts), 3)]
        ys = [verts[i+1] for i in range(0, len(verts), 3)]
        zs = [verts[i+2] - centerZ for i in range(0, len(verts), 3)]
        
        # sceneX = -((minX + maxX)/2)
        sx = -((min(xs) + max(xs)) / 2)
        sy = (min(ys) + max(ys)) / 2
        sz = (min(zs) + max(zs)) / 2
        
        branch_targets.append({
            'name': obj.get('name'),
            'sceneX': sx,
            'sceneY': sy,
            'sceneZ': sz,
            'minY': min(ys),
            'maxY': max(ys),
            'spanX': max(xs) - min(xs),
            'spanY': max(ys) - min(ys),
            'spanZ': max(zs) - min(zs)
        })

print(f"Total actual branch mesh targets in scene: {len(branch_targets)}")
for b in branch_targets[:10]:
    print(f"  {b['name']}: Scene=({b['sceneX']:.2f}, {b['sceneY']:.2f}, {b['sceneZ']:.2f}), Y=[{b['minY']:.2f}..{b['maxY']:.2f}]")
