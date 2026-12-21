import json

with open('forest_mesh_dump.json', 'r') as f:
    forest = json.load(f)

centerX = -118.50
centerZ = -155.43

trees = []
for obj in forest:
    n = (obj.get('name') or '').lower()
    p = (obj.get('path') or '').lower()
    verts = obj.get('vertices', [])
    if len(verts) >= 9:
        xs = [verts[i] - centerX for i in range(0, len(verts), 3)]
        ys = [verts[i+1] for i in range(0, len(verts), 3)]
        zs = [verts[i+2] - centerZ for i in range(0, len(verts), 3)]
        # sceneX = -((minX+maxX)/2)
        sx = -((min(xs) + max(xs)) / 2)
        sy = (min(ys) + max(ys)) / 2
        sz = (min(zs) + max(zs)) / 2
        
        if 'smalltree' in n or 'treebranch' in n or 'shorterbranch' in n or 'flatplatform' in n or 'roofwood' in n or 'slide' in n:
            trees.append({
                'name': obj.get('name'),
                'sceneX': round(sx, 2),
                'sceneY': round(sy, 2),
                'sceneZ': round(sz, 2),
                'minY': round(min(ys), 2),
                'maxY': round(max(ys), 2),
                'spanX': round(max(xs)-min(xs), 2),
                'spanZ': round(max(zs)-min(zs), 2)
            })

print(f"Found {len(trees)} tree/platform/branch objects in scene coordinates:")
for t in trees:
    print(f"  {t['name']} @ Scene=({t['sceneX']}, {t['sceneY']}, {t['sceneZ']}), Y=[{t['minY']}..{t['maxY']}]")
