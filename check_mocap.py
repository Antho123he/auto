import json
data = json.load(open(r'C:\Users\awilk\RiderProjects\ClassLibrary6\AnimationStudio\wwwroot\BranchMocapDatabase.json'))
clips = data.get('Clips', [])
print(f"Total clips: {len(clips)}")
c = clips[0]
bi = c.get("BranchIndex")
dur = c.get("Duration")
frames = c.get("Frames", [])
print(f"Clip 0: BranchIndex={bi}, Duration={dur}, Frames={len(frames)}")
print(f"Direction: {c.get('LookDirection')}")
if frames:
    f = frames[0]
    print(f"Frame 0 keys: {list(f.keys())}")
    hp = f.get('HeadPos', {})
    lh = f.get('LeftHandPos', {})
    rh = f.get('RightHandPos', {})
    print(f"Head: x={hp.get('x',0):.3f} y={hp.get('y',0):.3f} z={hp.get('z',0):.3f}")
    print(f"LHand: x={lh.get('x',0):.3f} y={lh.get('y',0):.3f} z={lh.get('z',0):.3f}")
    print(f"RHand: x={rh.get('x',0):.3f} y={rh.get('y',0):.3f} z={rh.get('z',0):.3f}")
    hxs = [ff['HeadPos']['x'] for ff in frames if 'HeadPos' in ff]
    hys = [ff['HeadPos']['y'] for ff in frames if 'HeadPos' in ff]
    hzs = [ff['HeadPos']['z'] for ff in frames if 'HeadPos' in ff]
    lxs = [ff['LeftHandPos']['x'] for ff in frames if 'LeftHandPos' in ff]
    lys = [ff['LeftHandPos']['y'] for ff in frames if 'LeftHandPos' in ff]
    lzs = [ff['LeftHandPos']['z'] for ff in frames if 'LeftHandPos' in ff]
    rxs = [ff['RightHandPos']['x'] for ff in frames if 'RightHandPos' in ff]
    rys = [ff['RightHandPos']['y'] for ff in frames if 'RightHandPos' in ff]
    rzs = [ff['RightHandPos']['z'] for ff in frames if 'RightHandPos' in ff]
    print(f"Head  X:{min(hxs):.3f}..{max(hxs):.3f}  Y:{min(hys):.3f}..{max(hys):.3f}  Z:{min(hzs):.3f}..{max(hzs):.3f}")
    print(f"LHand X:{min(lxs):.3f}..{max(lxs):.3f}  Y:{min(lys):.3f}..{max(lys):.3f}  Z:{min(lzs):.3f}..{max(lzs):.3f}")
    print(f"RHand X:{min(rxs):.3f}..{max(rxs):.3f}  Y:{min(rys):.3f}..{max(rys):.3f}  Z:{min(rzs):.3f}..{max(rzs):.3f}")
    # Try another clip with different direction
    for cc in clips[1:5]:
        bi2 = cc.get("BranchIndex")
        dur2 = cc.get("Duration")
        frames2 = cc.get("Frames", [])
        print(f"\nBranchIndex={bi2} Duration={dur2:.3f} Frames={len(frames2)} Dir={cc.get('LookDirection')}")
        if frames2:
            f2 = frames2[0]
            hp2 = f2.get('HeadPos',{})
            lh2 = f2.get('LeftHandPos',{})
            rh2 = f2.get('RightHandPos',{})
            print(f"  Head: x={hp2.get('x',0):.3f} y={hp2.get('y',0):.3f} z={hp2.get('z',0):.3f}")
            print(f"  LHand: x={lh2.get('x',0):.3f} y={lh2.get('y',0):.3f} z={lh2.get('z',0):.3f}")
            print(f"  RHand: x={rh2.get('x',0):.3f} y={rh2.get('y',0):.3f} z={rh2.get('z',0):.3f}")
