import json
import math
import os

with open('scratch_waypoints.json') as f:
    data = json.load(f)

wpts1 = data['wpts1'] # 53 waypoints for Batman run
wpts2 = data['wpts2'] # 32 waypoints for Videoplayback run

wpts_gazebo = [
  { 'gx': -60.917, 'gy': 3.745, 'gz': -62.115, 'name': 'Gazebo Stepladder' },
  { 'gx': -62.144, 'gy': 7.309, 'gz': -62.332, 'name': 'Gazebo Roof Plank' },
  { 'gx': -58.959, 'gy': 7.875, 'gz': -51.739, 'name': 'Double Tree Low Branch' },
  { 'gx': -44.306, 'gy': 3.220, 'gz': -66.115, 'name': 'Campfire Low Bough' },
  { 'gx': -41.687, 'gy': 5.250, 'gz': -71.489, 'name': 'Campfire Tree Mid Branch' },
  { 'gx': -44.625, 'gy': 7.422, 'gz': -66.967, 'name': 'Center Forest Bough' },
  { 'gx': -51.776, 'gy': 6.238, 'gz': -73.457, 'name': 'Big Tree Approach Branch' },
  { 'gx': -68.029, 'gy': 5.387, 'gz': -61.585, 'name': 'West Clearing Return Branch' }
]

wpts_big_tree = [
  { 'gx': -54.468, 'gy': 12.873, 'gz': -70.886, 'name': 'Big Tree North Canopy' },
  { 'gx': -45.645, 'gy': 15.704, 'gz': -77.463, 'name': 'High Canyon Deck / Platform' },
  { 'gx': -52.119, 'gy': 15.674, 'gz': -73.190, 'name': 'Canyon Rim High Bough' },
  { 'gx': -67.395, 'gy': 11.268, 'gz': -79.600, 'name': 'Big Stump Canopy Overhang' },
  { 'gx': -72.976, 'gy': 14.223, 'gz': -64.980, 'name': 'West Canopy High Branch' },
  { 'gx': -67.434, 'gy': 12.801, 'gz': -63.139, 'name': 'Tall Tree Mid Bough' },
  { 'gx': -48.881, 'gy': 13.508, 'gz': -64.177, 'name': 'Central Canopy Suspension Deck' }
]

wpts_under_branch = [
  { 'gx': -60.097, 'gy': 11.318, 'gz': -53.038, 'name': 'Double Tree Mid Bough' },
  { 'gx': -55.854, 'gy': 4.842, 'gz': -53.442, 'name': 'Slide Top Entry Branch' },
  { 'gx': -44.625, 'gy': 7.422, 'gz': -66.967, 'name': 'Mid Canopy Low Curve' },
  { 'gx': -55.684, 'gy': 8.290, 'gz': -76.727, 'name': 'Pit Rim Tree Branch' },
  { 'gx': -73.671, 'gy': 7.588, 'gz': -61.322, 'name': 'West Forest Low Bough' },
  { 'gx': -80.967, 'gy': 11.948, 'gz': -46.709, 'name': 'Far West Canopy Apex' },
  { 'gx': -63.051, 'gy': 12.254, 'gz': -48.129, 'name': 'Treehouse Approach Bough' }
]

fcX = -118.50
fcZ = -155.43

def convert_gt_to_scene(wpts):
    return [{'x': -(w['gx'] - fcX), 'y': w['gy'], 'z': w['gz'] - fcZ, 'name': w.get('name', 'Branch')} for w in wpts]

def synthesize_human_branch_hop(from_pose, target_branch, hand='right', speed=6.0, fps=72):
    push_hand = hand
    reach_hand = 'left' if push_hand == 'right' else 'right'
    
    H0 = from_pose['head']
    B1 = target_branch
    
    dx = B1['x'] - H0['x']
    dz = B1['z'] - H0['z']
    D = math.hypot(dx, dz)
    ux = dx / D if D > 0.001 else 0.0
    uz = dz / D if D > 0.001 else 1.0
    heading = math.atan2(ux, uz)
    
    H1 = {
        'x': B1['x'] - ux * 0.08,
        'y': B1['y'] + 0.95,
        'z': B1['z'] - uz * 0.08
    }
    
    T = max(0.32, min(0.60, D / speed))
    F = max(22, int(round(T * fps)))
    
    dy = H1['y'] - H0['y']
    perpX = -uz
    perpZ = ux
    
    lateral_offset = perpX * dx + perpZ * dz
    if dy > 0.35:
        move_style = 'overhead_hook'
    elif dy < -0.45:
        move_style = 'dive_push'
    elif abs(lateral_offset) > 0.65:
        move_style = 'side_wrap'
    elif D >= 2.4:
        move_style = 'apex_leap'
    else:
        move_style = 'lateral_flick'
        
    frames = []
    side_sign_push = 1.0 if push_hand == 'right' else -1.0
    side_sign_reach = 1.0 if reach_hand == 'right' else -1.0
    
    for i in range(F + 1):
        tau = i / F
        hx = H0['x'] + (H1['x'] - H0['x']) * tau
        hz = H0['z'] + (H1['z'] - H0['z']) * tau
        base_elevation = H0['y'] + (H1['y'] - H0['y']) * tau
        arc_height = max(0.12, min(0.32, D * 0.08))
        hy = base_elevation + math.sin(math.pi * tau) * arc_height
        
        pitch = -0.08
        if move_style == 'overhead_hook':
            pitch = 0.28 + 0.14 * math.sin(math.pi * tau)
            if tau < 0.36:
                rT = tau / 0.36
                sT = math.sin(math.pi * 0.5 * rT)
                reach_rel = {'x': side_sign_reach * (0.24 + 0.08 * sT), 'y': -0.10 + 0.40 * sT, 'z': 0.30 + 0.32 * sT}
            elif tau < 0.72:
                rT = (tau - 0.36) / 0.36
                sT = math.sin(math.pi * 0.5 * rT)
                reach_rel = {'x': side_sign_reach * (0.32 - 0.06 * sT), 'y': 0.30 - 0.75 * sT, 'z': 0.62 - 0.35 * sT}
            else:
                rT = (tau - 0.72) / 0.28
                reach_rel = {'x': side_sign_reach * 0.26, 'y': -0.45 - 0.10 * rT, 'z': 0.27 + 0.08 * rT}
                
            if tau < 0.32:
                pT = tau / 0.32
                push_rel = {'x': side_sign_push * 0.32, 'y': -0.52 - 0.18 * pT, 'z': 0.18 - 0.42 * pT}
            else:
                pT = (tau - 0.32) / 0.68
                sT = math.sin(math.pi * pT)
                push_rel = {'x': side_sign_push * (0.32 - 0.08 * sT), 'y': -0.70 + 0.28 * pT, 'z': -0.24 + 0.45 * pT}
        elif move_style == 'dive_push':
            pitch = -0.32 - 0.12 * math.sin(math.pi * tau)
            if tau < 0.45:
                pT = tau / 0.45
                sT = math.sin(math.pi * 0.5 * pT)
                push_rel = {'x': side_sign_push * (0.28 + 0.14 * sT), 'y': -0.48 + 0.32 * sT, 'z': 0.15 - 0.55 * sT}
            else:
                pT = (tau - 0.45) / 0.55
                push_rel = {'x': side_sign_push * (0.42 - 0.12 * pT), 'y': -0.16 - 0.32 * pT, 'z': -0.40 + 0.50 * pT}
            if tau < 0.50:
                rT = tau / 0.50
                sT = math.sin(math.pi * 0.5 * rT)
                reach_rel = {'x': side_sign_reach * 0.32, 'y': -0.38 - 0.30 * sT, 'z': 0.35 + 0.30 * sT}
            else:
                rT = (tau - 0.50) / 0.50
                reach_rel = {'x': side_sign_reach * 0.32, 'y': -0.68 + 0.15 * math.sin(math.pi * rT), 'z': 0.65 - 0.15 * rT}
        elif move_style == 'side_wrap':
            pitch = -0.06
            wT = math.sin(math.pi * tau)
            reach_rel = {'x': side_sign_reach * (0.46 + 0.24 * wT), 'y': -0.42 + 0.18 * wT, 'z': 0.25 + 0.38 * tau}
            push_rel = {'x': side_sign_push * 0.22, 'y': -0.50 + 0.15 * math.sin(math.pi * tau), 'z': 0.15 - 0.40 * tau}
        elif move_style == 'apex_leap':
            pitch = -0.15 - 0.08 * math.sin(math.pi * tau)
            if tau < 0.40:
                pT = tau / 0.40
                push_rel = {'x': side_sign_push * 0.34, 'y': -0.45 - 0.22 * pT, 'z': 0.25 - 0.65 * pT}
            else:
                pT = (tau - 0.40) / 0.60
                push_rel = {'x': side_sign_push * (0.34 - 0.08 * pT), 'y': -0.67 + 0.25 * pT, 'z': -0.40 + 0.55 * pT}
            fT = min(1.0, tau * 1.5)
            reach_rel = {'x': side_sign_reach * 0.28, 'y': -0.32 + 0.10 * math.sin(math.pi * tau) - 0.25 * max(0.0, (tau - 0.65) / 0.35), 'z': 0.35 + 0.38 * fT}
        else: # lateral_flick
            pitch = -0.08
            reach_rel = {'x': side_sign_reach * 0.30, 'y': -0.42 - 0.20 * math.sin(math.pi * 0.8 * tau), 'z': 0.28 + 0.34 * math.sin(math.pi * tau)}
            push_rel = {'x': side_sign_push * 0.32, 'y': -0.50 + 0.18 * math.sin(math.pi * tau), 'z': 0.18 - 0.48 * tau}
            
        def calc_world_hand(rel):
            return {
                'x': hx + (perpX * rel['x'] + ux * rel['z']),
                'y': hy + rel['y'],
                'z': hz + (perpZ * rel['x'] + uz * rel['z'])
            }
            
        lHand = calc_world_hand(push_rel) if push_hand == 'left' else calc_world_hand(reach_rel)
        rHand = calc_world_hand(push_rel) if push_hand == 'right' else calc_world_hand(reach_rel)
        
        # Grounding on branch bark contact
        if tau > 0.70:
            landP = (tau - 0.70) / 0.30
            smoothLand = landP * landP * (3.0 - 2.0 * landP)
            targetContactX = B1['x'] + perpX * (side_sign_reach * 0.12)
            targetContactY = B1['y'] + 0.04
            targetContactZ = B1['z'] + perpZ * (side_sign_reach * 0.12)
            if reach_hand == 'left':
                lHand['x'] = lHand['x'] * (1.0 - smoothLand) + targetContactX * smoothLand
                lHand['y'] = lHand['y'] * (1.0 - smoothLand) + targetContactY * smoothLand
                lHand['z'] = lHand['z'] * (1.0 - smoothLand) + targetContactZ * smoothLand
            else:
                rHand['x'] = rHand['x'] * (1.0 - smoothLand) + targetContactX * smoothLand
                rHand['y'] = rHand['y'] * (1.0 - smoothLand) + targetContactY * smoothLand
                rHand['z'] = rHand['z'] * (1.0 - smoothLand) + targetContactZ * smoothLand
                
        # Start blend
        blendW = max(0.0, 1.0 - (tau / 0.25))
        smoothW = blendW * blendW * (3.0 - 2.0 * blendW)
        if 'left' in from_pose and smoothW > 0.0001:
            lHand['x'] = lHand['x'] * (1.0 - smoothW) + from_pose['left']['x'] * smoothW
            lHand['y'] = lHand['y'] * (1.0 - smoothW) + from_pose['left']['y'] * smoothW
            lHand['z'] = lHand['z'] * (1.0 - smoothW) + from_pose['left']['z'] * smoothW
        if 'right' in from_pose and smoothW > 0.0001:
            rHand['x'] = rHand['x'] * (1.0 - smoothW) + from_pose['right']['x'] * smoothW
            rHand['y'] = rHand['y'] * (1.0 - smoothW) + from_pose['right']['y'] * smoothW
            rHand['z'] = rHand['z'] * (1.0 - smoothW) + from_pose['right']['z'] * smoothW
            
        targetLookX = math.sin(heading) * math.cos(pitch)
        targetLookY = pitch
        targetLookZ = math.cos(heading) * math.cos(pitch)
        
        frames.append({
            'head': {'x': hx, 'y': hy, 'z': hz},
            'left': lHand,
            'right': rHand,
            'lookDir': {'x': targetLookX, 'y': targetLookY, 'z': targetLookZ}
        })
        
    return frames

def generate_full_route_frames(gt_wpts, speed=6.0, fps=72):
    branch_list = convert_gt_to_scene(gt_wpts)
    startB = branch_list[0]
    curr_pose = {
        'head': {'x': startB['x'], 'y': startB['y'] + 0.95, 'z': startB['z']},
        'left': {'x': startB['x'] - 0.35, 'y': startB['y'], 'z': startB['z']},
        'right': {'x': startB['x'] + 0.35, 'y': startB['y'], 'z': startB['z']},
        'lookDir': {'x': 0.0, 'y': -0.1, 'z': 1.0}
    }
    
    all_frames = []
    cur_hand = 'right'
    for b in range(1, len(branch_list)):
        targetB = branch_list[b]
        hop_frames = synthesize_human_branch_hop(curr_pose, targetB, hand=cur_hand, speed=speed, fps=fps)
        if len(all_frames) == 0:
            all_frames.extend(hop_frames)
        else:
            all_frames.extend(hop_frames[1:])
        curr_pose = hop_frames[-1]
        cur_hand = 'left' if cur_hand == 'right' else 'right'
        
    lastF = all_frames[-1]
    for pad in range(15):
        all_frames.append({
            'head': dict(lastF['head']),
            'left': dict(lastF['left']),
            'right': dict(lastF['right']),
            'lookDir': dict(lastF['lookDir'])
        })
        
    return all_frames

def export_clip_json(all_frames, clip_name, fps, out_path):
    clip_frames = []
    for i, f in enumerate(all_frames):
        t_offset = round(i / fps, 4)
        sh = f['head']
        sl = f['left']
        sr = f['right']
        sld = f['lookDir']
        
        gx_h = fcX - sh['x']
        gy_h = sh['y']
        gz_h = fcZ + sh['z']
        
        gx_l = fcX - sl['x']
        gy_l = sl['y']
        gz_l = fcZ + sl['z']
        
        gx_r = fcX - sr['x']
        gy_r = sr['y']
        gz_r = fcZ + sr['z']
        
        look_gx = -sld['x']
        look_gy = sld['y']
        look_gz = sld['z']
        
        rel_lx = -(sl['x'] - sh['x'])
        rel_ly = sl['y'] - sh['y']
        rel_lz = sl['z'] - sh['z']
        
        rel_rx = -(sr['x'] - sh['x'])
        rel_ry = sr['y'] - sh['y']
        rel_rz = sr['z'] - sh['z']
        
        clip_frames.append({
            'TimeOffset': t_offset,
            'HeadPos': {'x': round(gx_h, 4), 'y': round(gy_h, 4), 'z': round(gz_h, 4)},
            'LookDir': {'x': round(look_gx, 4), 'y': round(look_gy, 4), 'z': round(look_gz, 4)},
            'LeftHandPos': {'x': round(gx_l, 4), 'y': round(gy_l, 4), 'z': round(gz_l, 4)},
            'RightHandPos': {'x': round(gx_r, 4), 'y': round(gy_r, 4), 'z': round(gz_r, 4)},
            'LeftHandRelHead': {'x': round(rel_lx, 4), 'y': round(rel_ly, 4), 'z': round(rel_lz, 4)},
            'RightHandRelHead': {'x': round(rel_rx, 4), 'y': round(rel_ry, 4), 'z': round(rel_rz, 4)}
        })
        
    duration = round(len(all_frames) / fps, 2)
    clip_obj = {
        'ClipName': clip_name,
        'RecordedAt': '2026-09-08T00:00:00',
        'Duration': duration,
        'FPS': fps,
        'Frames': clip_frames
    }
    
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    with open(out_path, 'w') as f_out:
        json.dump(clip_obj, f_out)
    print(f'Exported {clip_name}: {len(clip_frames)} frames ({duration}s @ {fps}fps) -> {out_path}')

# Generate and export Batman video clip
frames1 = generate_full_route_frames(wpts1, speed=6.2, fps=72)
export_clip_json(frames1, 'clip_batman_spectator_swings', 72, 'AnimationStudio/wwwroot/player_clips/clip_batman_spectator_swings.json')
export_clip_json(frames1, 'clip_batman_spectator_swings', 72, 'animations from player/clip_batman_spectator_swings.json')

# Generate and export Videoplayback tech clip
frames2 = generate_full_route_frames(wpts2, speed=6.5, fps=72)
export_clip_json(frames2, 'clip_videoplayback_tech_branching', 72, 'AnimationStudio/wwwroot/player_clips/clip_videoplayback_tech_branching.json')
export_clip_json(frames2, 'clip_videoplayback_tech_branching', 72, 'animations from player/clip_videoplayback_tech_branching.json')

# Under branch run: Alex plat & DC Yoshi
frames_under = generate_full_route_frames(wpts_under_branch, speed=6.5, fps=72)
export_clip_json(frames_under, 'clip_alex_plat_tech_branching', 72, 'AnimationStudio/wwwroot/player_clips/clip_alex_plat_tech_branching.json')
export_clip_json(frames_under, 'clip_alex_plat_tech_branching', 72, 'animations from player/clip_alex_plat_tech_branching.json')
export_clip_json(frames_under, 'clip_dc_branching_yoshi', 72, 'AnimationStudio/wwwroot/player_clips/clip_dc_branching_yoshi.json')
export_clip_json(frames_under, 'clip_dc_branching_yoshi', 72, 'animations from player/clip_dc_branching_yoshi.json')

# Big tree circuit: The Real TVR & TT Glof
frames_big_tree = generate_full_route_frames(wpts_big_tree, speed=6.2, fps=72)
export_clip_json(frames_big_tree, 'clip_the_real_tvr_fast_branching', 72, 'AnimationStudio/wwwroot/player_clips/clip_the_real_tvr_fast_branching.json')
export_clip_json(frames_big_tree, 'clip_the_real_tvr_fast_branching', 72, 'animations from player/clip_the_real_tvr_fast_branching.json')
export_clip_json(frames_big_tree, 'clip_tt_glof_momentum_swings', 72, 'AnimationStudio/wwwroot/player_clips/clip_tt_glof_momentum_swings.json')
export_clip_json(frames_big_tree, 'clip_tt_glof_momentum_swings', 72, 'animations from player/clip_tt_glof_momentum_swings.json')

# Gazebo practice: Lava Chase
frames_gazebo = generate_full_route_frames(wpts_gazebo, speed=5.8, fps=72)
export_clip_json(frames_gazebo, 'clip_lava_chase_dive_branching', 72, 'AnimationStudio/wwwroot/player_clips/clip_lava_chase_dive_branching.json')
export_clip_json(frames_gazebo, 'clip_lava_chase_dive_branching', 72, 'animations from player/clip_lava_chase_dive_branching.json')

print('All 7 preset player clips regenerated with 100% grounded physical branch routes!')
