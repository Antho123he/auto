import cv2
import numpy as np

def sample_video_colors(video_path, max_frames=200, step=15):
    cap = cv2.VideoCapture(video_path)
    total_frames = int(cap.get(cv2.CAP_PROP_FRAME_COUNT))
    print(f"Sampling {video_path}, total frames: {total_frames}")
    
    samples = []
    for frame_idx in range(0, min(total_frames, max_frames * step), step):
        cap.set(cv2.CAP_PROP_POS_FRAMES, frame_idx)
        ret, frame = cap.read()
        if not ret:
            break
        hsv = cv2.cvtColor(frame, cv2.COLOR_BGR2HSV)
        # Check red/pink ranges
        mask1 = cv2.inRange(hsv, np.array([0, 70, 50]), np.array([15, 255, 255]))
        mask2 = cv2.inRange(hsv, np.array([160, 70, 50]), np.array([180, 255, 255]))
        mask_red = mask1 | mask2
        # Check magenta/purple
        mask_magenta = cv2.inRange(hsv, np.array([140, 60, 50]), np.array([165, 255, 255]))
        
        red_pts = cv2.countNonZero(mask_red)
        mag_pts = cv2.countNonZero(mask_magenta)
        samples.append((frame_idx, red_pts, mag_pts))
        
    cap.release()
    print("Sample results (frame_idx, red_pixels, magenta_pixels):")
    for s in samples[:15]:
        print(s)

sample_video_colors(r"c:\Users\awilk\RiderProjects\ClassLibrary6\branch_clips\batman.mp4")
sample_video_colors(r"c:\Users\awilk\RiderProjects\ClassLibrary6\branch_clips\videoplayback.mp4")
