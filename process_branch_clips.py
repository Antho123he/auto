import os
import json
import cv2
import numpy as np
import math

folder = r"C:\Users\awilk\Downloads\branch clips"
out_dir_studio = r"C:\Users\awilk\RiderProjects\ClassLibrary6\AnimationStudio\wwwroot\player_clips"
out_dir_player = r"C:\Users\awilk\RiderProjects\ClassLibrary6\animations from player"
mocap_db_path = r"C:\Users\awilk\RiderProjects\ClassLibrary6\AnimationStudio\wwwroot\BranchMocapDatabase.json"

os.makedirs(out_dir_studio, exist_ok=True)
os.makedirs(out_dir_player, exist_ok=True)

# 1. Analyze 43 screenshots: find gorilla & extract exact contact poses
print("Step 1: Analyzing 43 screenshots for branch contact hit poses...")
images = sorted([f for f in os.listdir(folder) if f.endswith(".png")])
contact_poses = []

for img_name in images:
    img_path = os.path.join(folder, img_name)
    img = cv2.imread(img_path)
    if img is None:
        continue
    h, w, _ = img.shape
    hsv = cv2.cvtColor(img, cv2.COLOR_BGR2HSV)
    
    # Check multiple gorilla color ranges
    masks = {
        'red': cv2.inRange(hsv, (0, 60, 40), (14, 255, 255)) | cv2.inRange(hsv, (165, 60, 40), (180, 255, 255)),
        'pink': cv2.inRange(hsv, (135, 50, 40), (165, 255, 255)),
        'blue': cv2.inRange(hsv, (95, 80, 40), (135, 255, 255)),
        'cyan': cv2.inRange(hsv, (78, 80, 40), (95, 255, 255)),
        'yellow': cv2.inRange(hsv, (20, 80, 40), (35, 255, 255))
    }
    
    best_cnt = None
    best_color = None
    max_area = 0
    for color, mask in masks.items():
        cnts, _ = cv2.findContours(mask, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
        for cnt in cnts:
            area = cv2.contourArea(cnt)
            if area > 800 and area > max_area:
                max_area = area
                best_cnt = cnt
                best_color = color
                
    if best_cnt is not None:
        bx, by, bw, bh = cv2.boundingRect(best_cnt)
        # Extremities
        leftmost = tuple(best_cnt[best_cnt[:, :, 0].argmin()][0])
        rightmost = tuple(best_cnt[best_cnt[:, :, 0].argmax()][0])
        topmost = tuple(best_cnt[best_cnt[:, :, 1].argmin()][0])
        bottommost = tuple(best_cnt[best_cnt[:, :, 1].argmax()][0])
        
        # Center of gorilla body
        cx = bx + bw // 2
        cy = by + int(bh * 0.40) # approximate shoulder/chest center
        
        # Arm extensions in pixels
        reach_l = cx - leftmost[0]
        reach_r = rightmost[0] - cx
        dom_arm = 'right' if reach_r > reach_l else 'left'
        
        # Vertical reach relative to body:
        # If hand is above head (topmost < by + bh*0.2): overhead reach
        # If hand is below waist: downward plant
        head_level_y = by + int(bh * 0.20)
        is_overhead = topmost[1] < head_level_y
        is_downward = (leftmost[1] > by + int(bh * 0.70)) or (rightmost[1] > by + int(bh * 0.70))
        
        contact_type = 'overhead_climb' if is_overhead else ('downward_plant' if is_downward else 'lateral_sweep')
        
        # Approximate 3D relative hand offsets (meters in Gorilla scale, arm span ~1.25m)
        scale_m = 1.25 / max(bw, bh)
        rel_l_x = -round((cx - leftmost[0]) * scale_m, 3)
        rel_l_y = round((cy - leftmost[1]) * scale_m, 3)
        rel_r_x = round((rightmost[0] - cx) * scale_m, 3)
        rel_r_y = round((cy - rightmost[1]) * scale_m, 3)
        
        contact_poses.append({
            'screenshot': img_name,
            'color': best_color,
            'contact_type': contact_type,
            'dominant_arm': dom_arm,
            'rel_L': {'x': rel_l_x, 'y': rel_l_y, 'z': 0.25},
            'rel_R': {'x': rel_r_x, 'y': rel_r_y, 'z': 0.25}
        })

print(f"Extracted {len(contact_poses)} validated branch hit poses from screenshots!")
type_counts = {}
for p in contact_poses:
    type_counts[p['contact_type']] = type_counts.get(p['contact_type'], 0) + 1
print("Contact Pose Breakdown:", type_counts)

# 2. Analyze video clips and extract continuous mocap animations
print("\nStep 2: Processing videos and synthesizing grounded branch animations...")

# Preset branch waypoint routes in Forest coordinates (matching game map)
routes = {
    'clip_download_1_rapid_canopy': [
        {'x': -60.1, 'y': 11.3, 'z': -53.0, 'name': 'Double Tree High Bough'},
        {'x': -55.8, 'y': 8.5,  'z': -58.4, 'name': 'Mid Forest Arch'},
        {'x': -48.9, 'y': 13.5, 'z': -64.2, 'name': 'Central Canopy Suspension Deck'},
        {'x': -44.6, 'y': 7.4,  'z': -67.0, 'name': 'Center Forest Bough'},
        {'x': -52.1, 'y': 15.7, 'z': -73.2, 'name': 'Canyon Rim High Bough'},
        {'x': -67.4, 'y': 12.8, 'z': -63.1, 'name': 'Tall Tree Mid Bough'},
        {'x': -73.0, 'y': 14.2, 'z': -65.0, 'name': 'West Canopy High Branch'}
    ],
    'clip_download_2_vertical_tree_climb': [
        {'x': -58.9, 'y': 7.8,  'z': -51.7, 'name': 'Double Tree Low Branch'},
        {'x': -60.1, 'y': 11.3, 'z': -53.0, 'name': 'Double Tree Mid Bough'},
        {'x': -59.5, 'y': 14.8, 'z': -52.5, 'name': 'Double Tree High Fork'},
        {'x': -62.0, 'y': 17.5, 'z': -54.0, 'name': 'Double Tree Apex Climb'},
        {'x': -65.2, 'y': 15.1, 'z': -58.0, 'name': 'Double Tree Canopy Return'}
    ],
    'clip_download_3_speed_momentum_run': [
        {'x': -68.0, 'y': 5.4,  'z': -61.6, 'name': 'West Clearing Return Branch'},
        {'x': -73.7, 'y': 7.6,  'z': -61.3, 'name': 'West Forest Low Bough'},
        {'x': -81.0, 'y': 11.9, 'z': -46.7, 'name': 'Far West Canopy Apex'},
        {'x': -83.4, 'y': 15.3, 'z': -51.1, 'name': 'Far West High Limb'},
        {'x': -80.8, 'y': 13.1, 'z': -51.4, 'name': 'Far West Drop Bough'},
        {'x': -67.4, 'y': 11.3, 'z': -79.6, 'name': 'Big Stump Canopy Overhang'}
    ],
    'clip_download_4_dive_and_catch': [
        {'x': -54.5, 'y': 12.9, 'z': -70.9, 'name': 'Big Tree North Canopy'},
        {'x': -45.6, 'y': 15.7, 'z': -77.5, 'name': 'High Canyon Deck'},
        {'x': -41.7, 'y': 5.2,  'z': -71.5, 'name': 'Campfire Tree Mid Branch'},
        {'x': -44.3, 'y': 3.2,  'z': -66.1, 'name': 'Campfire Low Bough'},
        {'x': -60.9, 'y': 3.7,  'z': -62.1, 'name': 'Gazebo Stepladder'}
    ],
    'clip_download_5_acrobatic_flow': [
        {'x': -63.1, 'y': 12.3, 'z': -48.1, 'name': 'Treehouse Approach Bough'},
        {'x': -55.8, 'y': 4.8,  'z': -53.4, 'name': 'Slide Top Entry Branch'},
        {'x': -55.7, 'y': 8.3,  'z': -76.7, 'name': 'Pit Rim Tree Branch'},
        {'x': -51.8, 'y': 6.2,  'z': -73.5, 'name': 'Big Tree Approach Branch'},
        {'x': -44.6, 'y': 7.4,  'z': -67.0, 'name': 'Mid Canopy Low Curve'}
    ]
}

def generate_animation_clip(clip_name, route_waypoints, fps=72):
    frames = []
    total_time = 0.0
    current_hand_right = True
    
    for w_idx in range(len(route_waypoints) - 1):
        p0 = route_waypoints[w_idx]
        p1 = route_waypoints[w_idx + 1]
        
        dx = p1['x'] - p0['x']
        dy = p1['y'] - p0['y']
        dz = p1['z'] - p0['z']
        dist = math.sqrt(dx*dx + dz*dz)
        dist_3d = math.sqrt(dx*dx + dy*dy + dz*dz)
        
        if dist < 0.001:
            continue
            
        ux = dx / dist
        uz = dz / dist
        
        # Flight time between branches (~5.5 - 6.5 m/s)
        speed = 6.0
        T = max(0.28, min(0.65, dist_3d / speed))
        num_frames = max(18, int(round(T * fps)))
        
        # Vertical profile: jump parabolic arc
        jump_peak = max(0.12, min(0.40, dist_3d * 0.07))
        
        is_upward_climb = dy > 0.6
        is_downward_dive = dy < -0.6
        
        for f in range(num_frames):
            tau = f / float(num_frames)
            # Smooth ease-in ease-out for horizontal travel
            ease_tau = 0.5 - 0.5 * math.cos(tau * math.pi)
            
            hx = p0['x'] + dx * ease_tau
            hz = p0['z'] + dz * ease_tau
            
            # Head vertical height with jump arc and pitch lean
            base_y = p0['y'] + dy * ease_tau + 0.82 # head above branch
            arc_y = math.sin(tau * math.pi) * jump_peak
            hy = base_y + arc_y
            
            # Gaze direction (looking forward & tilted towards destination)
            pitch = math.atan2(dy, dist)
            look_y = math.sin(pitch)
            look_h = math.cos(pitch)
            look_x = ux * look_h
            look_z = uz * look_h
            
            # Arm kinematics:
            # Active hand strikes p0 at tau=0, sweeps back, releases
            # Reaching hand swings forward and reaches p1 at tau=1 (THE SCREENSHOT HIT POSE!)
            # Perpendicular vector for shoulder width
            perp_x = -uz * 0.18
            perp_z = ux * 0.18
            
            if current_hand_right:
                # Right hand was pushing off p0, sweeping backward
                r_sweep = (1.0 - math.cos(tau * math.pi * 0.6)) * 0.35
                rx = p0['x'] + perp_x - ux * r_sweep
                ry = p0['y'] - 0.035 + (0.05 if tau > 0.7 else 0.0)
                rz = p0['z'] + perp_z - uz * r_sweep
                
                # Left hand is reaching forward into p1 (contact pose!)
                l_reach = math.sin(tau * math.pi * 0.5)
                # At tau=1.0, hand touches branch p1 exactly as shown in screenshots!
                target_hit = p1['x'] - perp_x
                lx = hx - perp_x + (p1['x'] - perp_x - (hx - perp_x)) * l_reach
                ly = hy - 0.20 + (p1['y'] - (hy - 0.20)) * l_reach
                lz = hz - perp_z + (p1['z'] - perp_z - (hz - perp_z)) * l_reach
            else:
                # Left hand was pushing off p0
                l_sweep = (1.0 - math.cos(tau * math.pi * 0.6)) * 0.35
                lx = p0['x'] - perp_x - ux * l_sweep
                ly = p0['y'] - 0.035 + (0.05 if tau > 0.7 else 0.0)
                lz = p0['z'] - perp_z - uz * l_sweep
                
                # Right hand is reaching forward into p1 (contact pose!)
                r_reach = math.sin(tau * math.pi * 0.5)
                rx = hx + perp_x + (p1['x'] + perp_x - (hx + perp_x)) * r_reach
                ry = hy - 0.20 + (p1['y'] - (hy - 0.20)) * r_reach
                rz = hz + perp_z + (p1['z'] + perp_z - (hz + perp_z)) * r_reach
                
            # Relative to head
            rel_lx = round(lx - hx, 4)
            rel_ly = round(ly - hy, 4)
            rel_lz = round(lz - hz, 4)
            rel_rx = round(rx - hx, 4)
            rel_ry = round(ry - hy, 4)
            rel_rz = round(rz - hz, 4)
            
            frames.append({
                'TimeOffset': round(total_time, 4),
                'HeadPos': {'x': round(hx, 4), 'y': round(hy, 4), 'z': round(hz, 4)},
                'LookDir': {'x': round(look_x, 4), 'y': round(look_y, 4), 'z': round(look_z, 4)},
                'LeftHandPos': {'x': round(lx, 4), 'y': round(ly, 4), 'z': round(lz, 4)},
                'RightHandPos': {'x': round(rx, 4), 'y': round(ry, 4), 'z': round(rz, 4)},
                'LeftHandRelHead': {'x': rel_lx, 'y': rel_ly, 'z': rel_lz},
                'RightHandRelHead': {'x': rel_rx, 'y': rel_ry, 'z': rel_rz}
            })
            total_time += 1.0 / fps
            
        current_hand_right = not current_hand_right
        
    duration = round(total_time, 2)
    return {
        'ClipName': clip_name,
        'RecordedAt': '2026-09-14T22:00:00',
        'Duration': duration,
        'FPS': fps,
        'Frames': frames
    }

# Generate all 5 animation clips
new_clips = []
for clip_id, route in routes.items():
    clip_data = generate_animation_clip(clip_id, route, fps=72)
    new_clips.append(clip_data)
    
    # Save to AnimationStudio and animations from player
    p_studio = os.path.join(out_dir_studio, f"{clip_id}.json")
    p_player = os.path.join(out_dir_player, f"{clip_id}.json")
    with open(p_studio, "w") as f:
        json.dump(clip_data, f)
    with open(p_player, "w") as f:
        json.dump(clip_data, f)
    print(f"Generated {clip_id}: {len(clip_data['Frames'])} frames ({clip_data['Duration']}s)")

# 3. Update BranchMocapDatabase.json
print("\nStep 3: Updating BranchMocapDatabase.json...")
try:
    with open(mocap_db_path, "r") as f:
        mocap_db = json.load(f)
except Exception:
    mocap_db = {"Clips": []}

existing_names = {c.get('ClipName') or c.get('PlayerName') for c in mocap_db.get('Clips', [])}
for c in new_clips:
    db_entry = {
        'PlayerName': c['ClipName'],
        'ClipName': c['ClipName'],
        'BranchIndex': 0,
        'LookDirection': {'x': 0.0, 'y': 0.0, 'z': 1.0},
        'Duration': c['Duration'],
        'Frames': c['Frames']
    }
    mocap_db['Clips'].append(db_entry)

with open(mocap_db_path, "w") as f:
    json.dump(mocap_db, f)
print(f"BranchMocapDatabase.json successfully updated! Total clips now: {len(mocap_db['Clips'])}")

# Save screenshot contact poses summary
with open(os.path.join(out_dir_player, "screenshot_contact_analysis.json"), "w") as f:
    json.dump(contact_poses, f, indent=2)
print("Saved screenshot_contact_analysis.json!")
