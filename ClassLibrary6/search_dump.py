import json

dump_path = 'c:/Users/awilk/RiderProjects/ClassLibrary6/forest_mesh_dump.json'
with open(dump_path, 'r', encoding='utf-8', errors='ignore') as f:
    data = json.load(f)

print(f"Total objects in dump: {len(data)}")

# Let's inspect unique paths and names
names_and_paths = []
for obj in data:
    name = obj.get('name', '')
    path = obj.get('path', '')
    names_and_paths.append((name, path))

# Find objects related to forest, tree, stump, platform, slide, ramp, gazebo
keywords = ['stump', 'platform', 'slide', 'ramp', 'gazebo', 'treeroom', 'forest', 'treehouse', 'wood', 'table', 'bridge']
matched = {}
for name, path in names_and_paths:
    for kw in keywords:
        if kw in name.lower() or kw in path.lower():
            matched.setdefault(kw, set()).add((name, path))

for kw, items in matched.items():
    print(f"\n=== KEYWORD: {kw} (Count: {len(items)}) ===")
    for name, path in sorted(list(items))[:15]:
        print(f"  [{name}] -> {path}")
