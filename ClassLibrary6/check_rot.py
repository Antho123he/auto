with open('plugin.cs', 'r', encoding='utf-8') as f:
    for idx, line in enumerate(f):
        low = line.lower()
        if 'angularvelocity' in low or 'transform.rotation' in low or 'turn' in low or 'rotat' in low:
            if 'quaternion' not in low or 'transform' in low:
                print(f"{idx+1}: {line.strip()}")
