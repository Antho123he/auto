import json
import numpy as np

for clip_name in ["clip_batman_spectator_swings.json", "clip_videoplayback_tech_branching.json"]:
    path = rf"c:\Users\awilk\RiderProjects\ClassLibrary6\animations from player\{clip_name}"
    with open(path, "r", encoding="utf-8") as f:
        data = json.load(f)
    frames = data["Frames"]
    print(f"\nAnalyzing {clip_name}: {len(frames)} frames")
    
    # Analyze arm velocity & detect strokes
    vels_L = []
    vels_R = []
    for i in range(1, len(frames)):
        dt = frames[i]["TimeOffset"] - frames[i-1]["TimeOffset"]
        if dt <= 0: dt = 0.0333
        p1L = np.array([frames[i-1]["LeftHandPos"]["x"], frames[i-1]["LeftHandPos"]["y"], frames[i-1]["LeftHandPos"]["z"]])
        p2L = np.array([frames[i]["LeftHandPos"]["x"], frames[i]["LeftHandPos"]["y"], frames[i]["LeftHandPos"]["z"]])
        vL = np.linalg.norm(p2L - p1L) / dt
        vels_L.append(vL)
        
        p1R = np.array([frames[i-1]["RightHandPos"]["x"], frames[i-1]["RightHandPos"]["y"], frames[i-1]["RightHandPos"]["z"]])
        p2R = np.array([frames[i]["RightHandPos"]["x"], frames[i]["RightHandPos"]["y"], frames[i]["RightHandPos"]["z"]])
        vR = np.linalg.norm(p2R - p1R) / dt
        vels_R.append(vR)

    print(f"  Left hand  avg vel: {np.mean(vels_L):.2f} m/s, max: {np.max(vels_L):.2f} m/s")
    print(f"  Right hand avg vel: {np.mean(vels_R):.2f} m/s, max: {np.max(vels_R):.2f} m/s")
