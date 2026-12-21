import json

with open('forest_mesh_dump.json', 'r') as f:
    forest = json.load(f)

print(f"Total objects in dump: {len(forest)}")
names = {}
for obj in forest:
    n = obj.get('name', 'unnamed')
    verts = len(obj.get('vertices', [])) // 3
    names[n] = names.get(n, 0) + 1

# Sort by count
sorted_names = sorted(names.items(), key=lambda x: x[1], reverse=True)
print("Top 30 object names in forest mesh dump:")
for n, c in sorted_names[:30]:
    print(f"  {n}: {c} instances")
