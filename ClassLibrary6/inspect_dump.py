import json
import re

dump_path = 'c:/Users/awilk/RiderProjects/ClassLibrary6/forest_mesh_dump.json'
with open(dump_path, 'r', encoding='utf-8', errors='ignore') as f:
    try:
        content = json.load(f)
    except Exception as e:
        print('JSON load error:', e)
        content = None

if content:
    print('Type:', type(content))
    if isinstance(content, list):
        print('Total elements:', len(content))
        matching = []
        for item in content:
            name = ''
            if isinstance(item, dict):
                name = item.get('name', '') or item.get('objectName', '') or ''
            elif isinstance(item, str):
                name = item
            if re.search(r'stump|platform|slide|ramp|gazebo|treehouse|house|bridge|deck', name, re.IGNORECASE):
                matching.append(item)
        print('Matching items count:', len(matching))
        for m in matching[:30]:
            print(m)
    elif isinstance(content, dict):
        print('Keys:', list(content.keys())[:30])
        for k in content.keys():
            if re.search(r'stump|platform|slide|ramp|gazebo|treehouse|house|bridge|deck', k, re.IGNORECASE):
                print('Key match:', k, content[k])
