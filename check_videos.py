import cv2
import numpy as np
import json
import os

batman_path = r"c:\Users\awilk\RiderProjects\ClassLibrary6\branch_clips\batman.mp4"
video_path = r"c:\Users\awilk\RiderProjects\ClassLibrary6\branch_clips\videoplayback.mp4"

print("Checking video files:")
for path in [batman_path, video_path]:
    cap = cv2.VideoCapture(path)
    fps = cap.get(cv2.CAP_PROP_FPS)
    count = int(cap.get(cv2.CAP_PROP_FRAME_COUNT))
    w = int(cap.get(cv2.CAP_PROP_FRAME_WIDTH))
    h = int(cap.get(cv2.CAP_PROP_FRAME_HEIGHT))
    dur = count / fps if fps > 0 else 0
    print(f"File: {os.path.basename(path)} | Resolution: {w}x{h} | FPS: {fps} | Frames: {count} | Duration: {dur:.2f}s")
    cap.release()
