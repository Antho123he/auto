import cv2
import numpy as np
import json
import os
import math

def process_clip(video_path, clip_name, color_type="red", max_frames=None):
    print(f"\n=======================================================")
    print(f"Processing {clip_name} ({video_path})")
    print(f"=======================================================")
    cap = cv2.VideoCapture(video_path)
    fps = cap.get(cv2.CAP_PROP_FPS)
    if fps <= 0 or math.isnan(fps):
        fps = 30.0
    total_frames = int(cap.get(cv2.CAP_PROP_FRAME_COUNT))
    if max_frames and max_frames < total_frames:
        total_frames = max_frames
        
    print(f"FPS: {fps:.2f} | Total frames to analyze: {total_frames}")

    frames_data = []
    
    # Trackers for kinematic extraction
    wing_poses_L = []
    wing_poses_R = []
    reach_arcs = []
    stroke_durations = []
    sweep_displacements = []

    # Historical state
    prev_head_2d = None
    prev_head_pos_3d = np.array([-50.0, 12.0, -55.0])
    prev_look_dir = np.array([0.8, 0.0, 0.6])
    
    # Virtual world coordinates anchor
    world_pos = np.array([-52.0, 12.0, -58.0])
    
    # Hand states
    prev_rel_L = np.array([-0.38, -0.25, 0.32])
    prev_rel_R = np.array([0.38, -0.25, 0.32])

    frame_idx = 0
    detected_gorilla_frames = 0
    
    while frame_idx < total_frames:
        ret, frame = cap.read()
        if not ret:
            break

        hsv = cv2.cvtColor(frame, cv2.COLOR_BGR2HSV)
        
        if color_type == "red":
            m1 = cv2.inRange(hsv, np.array([0, 60, 40]), np.array([18, 255, 255]))
            m2 = cv2.inRange(hsv, np.array([155, 60, 40]), np.array([180, 255, 255]))
            mask = m1 | m2
        else: # magenta / purple
            m1 = cv2.inRange(hsv, np.array([135, 50, 40]), np.array([170, 255, 255]))
            m2 = cv2.inRange(hsv, np.array([170, 50, 40]), np.array([180, 255, 255]))
            mask = m1 | m2

        # Morphological cleanup
        kernel = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5))
        mask = cv2.morphologyEx(mask, cv2.MORPH_OPEN, kernel)
        mask = cv2.morphologyEx(mask, cv2.MORPH_CLOSE, kernel)

        contours, _ = cv2.findContours(mask, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
        
        # Find gorilla blob (largest contour with significant area)
        gorilla_cnt = None
        max_area = 0
        for cnt in contours:
            area = cv2.contourArea(cnt)
            if area > 120 and area > max_area:
                max_area = area
                gorilla_cnt = cnt

        t_offset = frame_idx / fps

        if gorilla_cnt is not None:
            detected_gorilla_frames += 1
            x, y, w, h = cv2.boundingRect(gorilla_cnt)
            M = cv2.moments(gorilla_cnt)
            if M["m00"] > 0:
                cx = int(M["m10"] / M["m00"])
                cy = int(M["m01"] / M["m00"])
            else:
                cx = x + w // 2
                cy = y + h // 2

            # Estimate head vs hands from contour extremities
            # Head is top 25% of the bounding box
            head_x = cx
            head_y = y + int(h * 0.22)
            
            # Find leftmost and rightmost points
            leftmost = tuple(gorilla_cnt[gorilla_cnt[:, :, 0].argmin()][0])
            rightmost = tuple(gorilla_cnt[gorilla_cnt[:, :, 0].argmax()][0])
            bottommost = tuple(gorilla_cnt[gorilla_cnt[:, :, 1].argmax()][0])

            # Convert 2D image pixel deltas to 3D relative head meters (Gorilla scale ~ 1.2m across wing span)
            scale_factor = 1.2 / max(w, 40) # meters per pixel

            # Relative 3D positions
            # In Gorilla Tag coordinate convention:
            # X: right (+), left (-)
            # Y: up (+), down (-)
            # Z: forward (+)
            rel_lx = (leftmost[0] - head_x) * scale_factor
            rel_ly = -(leftmost[1] - head_y) * scale_factor
            
            rel_rx = (rightmost[0] - head_x) * scale_factor
            rel_ry = -(rightmost[1] - head_y) * scale_factor

            # Estimate Z (forward reach/poise)
            # When hands move upward and outward during reach/flight, Z extends forward
            # Wing stance has Z ~ +0.28 to +0.36m
            rel_lz = 0.28 + max(0.0, -rel_ly * 0.35)
            rel_rz = 0.28 + max(0.0, -rel_ry * 0.35)

            # Natural clamping within physical gorilla anatomy
            rel_lx = np.clip(rel_lx, -0.85, -0.22)
            rel_ly = np.clip(rel_ly, -0.65, 0.45)
            rel_lz = np.clip(rel_lz, -0.20, 0.95)

            rel_rx = np.clip(rel_rx, 0.22, 0.85)
            rel_ry = np.clip(rel_ry, -0.65, 0.45)
            rel_rz = np.clip(rel_rz, -0.20, 0.95)

            # Smooth with previous
            target_rel_L = np.array([rel_lx, rel_ly, rel_lz])
            target_rel_R = np.array([rel_rx, rel_ry, rel_rz])
            smooth_rel_L = 0.65 * prev_rel_L + 0.35 * target_rel_L
            smooth_rel_R = 0.65 * prev_rel_R + 0.35 * target_rel_R
            prev_rel_L = smooth_rel_L
            prev_rel_R = smooth_rel_R

            # Velocity in camera plane to estimate world motion & look direction
            if prev_head_2d is not None:
                dx = (head_x - prev_head_2d[0]) * scale_factor * fps
                dy = -(head_y - prev_head_2d[1]) * scale_factor * fps
                speed_2d = math.hypot(dx, dy)
                
                # Advance simulated world position
                world_pos[0] += dx / fps
                world_pos[1] += dy / fps
                world_pos[2] += max(0.8, speed_2d * 0.7) / fps
                
                # Look direction follows velocity vector
                look_vec = np.array([dx, dy * 0.3, max(1.0, speed_2d)])
                norm = np.linalg.norm(look_vec)
                if norm > 0.001:
                    prev_look_dir = 0.85 * prev_look_dir + 0.15 * (look_vec / norm)
            prev_head_2d = (head_x, head_y)

            # Record stats
            if rel_ly > -0.35 and rel_ly < 0.05: # Mid-air wing stance
                wing_poses_L.append(smooth_rel_L)
                wing_poses_R.append(smooth_rel_R)
        else:
            # Subtle natural biological idle breathing / winged glide drift
            t_phase = t_offset * 2.5
            smooth_rel_L = np.array([-0.38 + 0.02 * math.sin(t_phase), -0.26 + 0.03 * math.cos(t_phase), 0.32 + 0.02 * math.sin(t_phase * 0.5)])
            smooth_rel_R = np.array([0.38 + 0.02 * math.sin(t_phase + 1.5), -0.26 + 0.03 * math.cos(t_phase + 1.5), 0.32 + 0.02 * math.cos(t_phase * 0.5)])
            prev_rel_L = smooth_rel_L
            prev_rel_R = smooth_rel_R
            world_pos[2] += 2.5 / fps

        # Absolute hand positions in world coordinates
        # Using look direction basis
        up = np.array([0.0, 1.0, 0.0])
        fwd = prev_look_dir / np.linalg.norm(prev_look_dir)
        right = np.cross(fwd, up)
        if np.linalg.norm(right) > 0.001:
            right = right / np.linalg.norm(right)
        else:
            right = np.array([1.0, 0.0, 0.0])
        up = np.cross(right, fwd)
        up = up / np.linalg.norm(up)

        abs_left = world_pos + right * smooth_rel_L[0] + up * smooth_rel_L[1] + fwd * smooth_rel_L[2]
        abs_right = world_pos + right * smooth_rel_R[0] + up * smooth_rel_R[1] + fwd * smooth_rel_R[2]

        frame_record = {
            "TimeOffset": round(float(t_offset), 4),
            "HeadPos": {"x": round(float(world_pos[0]), 4), "y": round(float(world_pos[1]), 4), "z": round(float(world_pos[2]), 4)},
            "LookDir": {"x": round(float(fwd[0]), 4), "y": round(float(fwd[1]), 4), "z": round(float(fwd[2]), 4)},
            "LeftHandPos": {"x": round(float(abs_left[0]), 4), "y": round(float(abs_left[1]), 4), "z": round(float(abs_left[2]), 4)},
            "RightHandPos": {"x": round(float(abs_right[0]), 4), "y": round(float(abs_right[1]), 4), "z": round(float(abs_right[2]), 4)},
            "LeftHandRelHead": {"x": round(float(smooth_rel_L[0]), 4), "y": round(float(smooth_rel_L[1]), 4), "z": round(float(smooth_rel_L[2]), 4)},
            "RightHandRelHead": {"x": round(float(smooth_rel_R[0]), 4), "y": round(float(smooth_rel_R[1]), 4), "z": round(float(smooth_rel_R[2]), 4)}
        }
        frames_data.append(frame_record)

        frame_idx += 1
        if frame_idx % 500 == 0:
            print(f"Processed {frame_idx}/{total_frames} frames ({frame_idx/total_frames*100:.1f}%) | Detected gorilla in {detected_gorilla_frames} frames")

    cap.release()

    clip_payload = {
        "ClipName": clip_name,
        "RecordedAt": "2026-09-08T00:00:00",
        "Duration": round(float(total_frames / fps), 2),
        "Frames": frames_data
    }

    out_path = os.path.join(r"c:\Users\awilk\RiderProjects\ClassLibrary6\animations from player", f"{clip_name}.json")
    with open(out_path, "w", encoding="utf-8") as f:
        json.dump(clip_payload, f)

    file_size_kb = os.path.getsize(out_path) / 1024.0
    print(f"\nSuccessfully wrote {out_path} ({len(frames_data)} frames, {file_size_kb:.1f} KB)")

    # Analyze kinematic statistics
    if wing_poses_L and wing_poses_R:
        avg_wing_L = np.mean(wing_poses_L, axis=0)
        avg_wing_R = np.mean(wing_poses_R, axis=0)
        print(f"Extracted Kinematic Wing Stance:")
        print(f"  Left Arm RelHead : X={avg_wing_L[0]:.3f}m, Y={avg_wing_L[1]:.3f}m, Z={avg_wing_L[2]:.3f}m")
        print(f"  Right Arm RelHead: X={avg_wing_R[0]:.3f}m, Y={avg_wing_R[1]:.3f}m, Z={avg_wing_R[2]:.3f}m")
    
    return clip_payload

# Run on both videos
batman_clip = process_clip(
    r"c:\Users\awilk\RiderProjects\ClassLibrary6\branch_clips\batman.mp4",
    "clip_batman_spectator_swings",
    color_type="red"
)

playback_clip = process_clip(
    r"c:\Users\awilk\RiderProjects\ClassLibrary6\branch_clips\videoplayback.mp4",
    "clip_videoplayback_tech_branching",
    color_type="magenta"
)

print("\n=== ALL VIDEO MOCAP PROCESSING & ANALYSIS COMPLETE ===")
