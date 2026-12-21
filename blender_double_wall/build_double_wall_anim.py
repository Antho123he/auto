import bpy
import math
import os
from mathutils import Vector, Euler

OUT_DIR = r"C:\Users\antho\Downloads\tjr is my bf-20261121T171427Z-1-001\blender_double_wall"
os.makedirs(OUT_DIR, exist_ok=True)
BLEND_PATH = os.path.join(OUT_DIR, "double_wall_climb.blend")
FRAMES_DIR = os.path.join(OUT_DIR, "render_frames")
os.makedirs(FRAMES_DIR, exist_ok=True)

# ── 1. CLEAN SCENE ──
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.frame_start = 1
scene.frame_end = 180
scene.render.fps = 30

# Use Blender 5.3 Workbench for fast, crisp shaded animation render
scene.render.engine = "BLENDER_WORKBENCH"

scene.render.resolution_x = 960
scene.render.resolution_y = 540
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = "PNG"
scene.render.filepath = os.path.join(FRAMES_DIR, "frame_")

if scene.render.engine == "BLENDER_WORKBENCH":
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "MATERIAL"
    scene.display.shading.show_shadows = True
    scene.display.shading.show_cavity = True

# World background (Forest twilight sky)
world = bpy.data.worlds.new("ForestWorld")
scene.world = world
world.use_nodes = False
world.color = (0.09, 0.11, 0.17)


def make_mat(name, rgba, rough=0.75):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = rgba
    mat.roughness = rough
    return mat


mat_ground = make_mat("ForestGround", (0.14, 0.24, 0.12, 1.0), 0.9)
mat_wall_a = make_mat("DoubleWall_Left", (0.28, 0.20, 0.15, 1.0), 0.85)
mat_wall_b = make_mat("DoubleWall_Right", (0.24, 0.17, 0.13, 1.0), 0.85)
mat_trunk = make_mat("TreeTrunk", (0.18, 0.12, 0.09, 1.0), 0.9)
mat_leaves = make_mat("AutumnLeaves", (0.45, 0.14, 0.07, 1.0), 0.85)
mat_fur = make_mat("GorillaFur", (0.55, 0.30, 0.88, 1.0), 0.7)
mat_face = make_mat("GorillaFace", (0.18, 0.14, 0.22, 1.0), 0.6)
mat_palm = make_mat("GorillaPalm", (0.85, 0.72, 0.96, 1.0), 0.5)
mat_marker = make_mat("ContactFlash", (0.20, 0.95, 0.55, 1.0), 0.2)


def add_box(name, loc, scale, mat, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = scale
    obj.data.materials.append(mat)
    return obj


def add_cyl(name, loc, radius, depth, mat, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=radius, depth=depth, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = name
    obj.data.materials.append(mat)
    return obj


# ── 2. STAND-IN FOREST DOUBLE-WALL ENVIRONMENT ──
# Blender uses Z-up! Corridor runs along Y (approach from Y = -5.5 -> Y = 0),
# opposing double walls sit at X = -1.45m and X = +1.45m (exact 2.90m Forest gap!).
add_box("Forest_Floor", (0.0, 0.0, -0.25), (26.0, 26.0, 0.5), mat_ground)

# Two tall opposing double walls (height 15m, gap 2.90m)
WALL_HALF_GAP = 1.45
add_box("DoubleWall_Left", (-WALL_HALF_GAP - 0.35, 1.5, 7.5), (0.7, 7.5, 15.0), mat_wall_a)
add_box("DoubleWall_Right", (WALL_HALF_GAP + 0.35, 1.5, 7.5), (0.7, 7.5, 15.0), mat_wall_b)

# Top ledge platform so the monkey tops out cleanly
add_box("DoubleWall_TopLedge", (-WALL_HALF_GAP - 1.5, 1.5, 15.0), (3.0, 7.5, 0.4), mat_wall_a)

# Background Forest trees for depth/scale
for idx, (tx, ty, th) in enumerate([(-6.5, 5.0, 12.0), (6.2, 4.0, 13.0), (-5.8, -4.5, 10.0), (5.5, -5.0, 11.0)]):
    add_cyl(f"ForestTree_{idx}", (tx, ty, th * 0.5), 0.55, th, mat_trunk)
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=2.4, location=(tx, ty, th + 0.5))
    canopy = bpy.context.active_object
    canopy.name = f"ForestCanopy_{idx}"
    canopy.data.materials.append(mat_leaves)

# ── 3. STAND-IN GORILLA TAG MONKEY RIG (TORSO, HEAD, 2-SEGMENT ARMS) ──
rig_root = bpy.data.objects.new("GorillaRig_Root", None)
scene.collection.objects.link(rig_root)

torso = add_box("Gorilla_Torso", (0, 0, 0), (0.52, 0.38, 0.62), mat_fur)
torso.parent = rig_root

bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=0.26, location=(0, 0.04, 0.48))
head = bpy.context.active_object
head.name = "Gorilla_Head"
head.data.materials.append(mat_fur)
head.parent = rig_root

snout = add_box("Gorilla_Face", (0, 0.24, 0.44), (0.28, 0.14, 0.18), mat_face)
snout.parent = head

# Build procedural 2-segment arms (upper arm + forearm + palm) driven by hand world targets
def make_arm_parts(side):
    u = add_cyl(f"UpperArm_{side}", (0, 0, 0), 0.085, 1.0, mat_fur)
    f = add_cyl(f"Forearm_{side}", (0, 0, 0), 0.072, 1.0, mat_fur)
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=0.10, location=(0, 0, 0))
    p = bpy.context.active_object
    p.name = f"Palm_{side}"
    p.data.materials.append(mat_palm)
    return u, f, p


u_l, f_l, p_l = make_arm_parts("L")
u_r, f_r, p_r = make_arm_parts("R")


def solve_two_bone_ik(shoulder: Vector, target: Vector, upper_len: float, lower_len: float, pole: Vector):
    delta = target - shoulder
    dist = delta.length
    max_d = upper_len + lower_len - 0.01
    min_d = abs(upper_len - lower_len) + 0.02
    if dist < 1e-4:
        return shoulder + pole.normalized() * upper_len, target
    d_clamped = max(min_d, min(max_d, dist))
    dir_v = delta / dist
    # Law of cosines for elbow bend
    cos_a = max(-1.0, min(1.0, (upper_len * upper_len + d_clamped * d_clamped - lower_len * lower_len) / (2.0 * upper_len * d_clamped)))
    sin_a = math.sqrt(max(0.0, 1.0 - cos_a * cos_a))
    bend_dir = pole - dir_v * pole.dot(dir_v)
    if bend_dir.length < 1e-4:
        bend_dir = Vector((0, -1, 0))
    bend_dir.normalize()
    elbow = shoulder + dir_v * (upper_len * cos_a) + bend_dir * (upper_len * sin_a)
    clamped_target = shoulder + dir_v * d_clamped
    return elbow, clamped_target


def place_segment(obj, a: Vector, b: Vector):
    mid = (a + b) * 0.5
    diff = b - a
    length = max(0.05, diff.length)
    obj.location = mid
    obj.scale = (1.0, 1.0, length)
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = diff.normalized().to_track_quat("Z", "Y")


# ── 4. KEYFRAMED 3-PHASE HUMAN DOUBLE-WALL CLIMB TRAJECTORY ──
# Gorilla Tag arm length: upper=0.52m, lower=0.54m (~1.06m reach per side from shoulder)
UPPER_LEN = 0.54
LOWER_LEN = 0.56


def smoothstep(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3.0 - 2.0 * t)


def eval_animation(frame: int):
    """Returns (body_pos, body_yaw, head_pitch, left_hand_world, right_hand_world)."""
    # Phase 1 (frames 1..38): Ground Approach Sprint from Y=-6.0 to Y=-1.1 (low compact arms!)
    if frame <= 38:
        t = (frame - 1) / 37.0
        y = -6.0 + 4.9 * t
        x = -0.20 * math.sin(t * math.pi)  # slight veer toward left wall entry
        stride = t * 4.5 * math.pi * 2.0
        z = 0.72 + abs(math.sin(stride * 0.5)) * 0.14
        body = Vector((x, y, z))
        # Compact front-hip ground strokes (no arms behind the back!)
        l_cyc = (t * 4.5) % 1.0
        r_cyc = (t * 4.5 + 0.5) % 1.0
        lh = body + Vector((-0.26, 0.34 - l_cyc * 0.44 if l_cyc < 0.55 else -0.10 + (l_cyc - 0.55) / 0.45 * 0.44, -0.68 if l_cyc < 0.55 else -0.52))
        rh = body + Vector((0.26, 0.34 - r_cyc * 0.44 if r_cyc < 0.55 else -0.10 + (r_cyc - 0.55) / 0.45 * 0.44, -0.68 if r_cyc < 0.55 else -0.52))
        return body, 0.0, 0.18 + 0.25 * t, lh, rh

    # Phase 2 (frames 39..62): Ground-to-Double-Wall Entry Jump onto Left Wall!
    if frame <= 62:
        t = (frame - 38) / 24.0
        s = smoothstep(t)
        # Parabolic jump into the corridor toward Left Wall (X = -0.62, Y = 0.4, Z = 2.65)
        x = -0.62 * s
        y = -1.1 + 1.5 * s
        z = 0.72 + 2.35 * t + 1.15 * math.sin(t * math.pi) * (1.0 - 0.35 * t)
        body = Vector((x, y, z))
        if t < 0.28:
            # Right hand slams DOWN into the ground to launch; Left hand throws UP & OUT toward Left Wall!
            p = t / 0.28
            rh = Vector((body.x + 0.22, body.y - 0.12 * p, max(0.05, 0.28 - 0.25 * p)))
            lh = body + Vector((-0.68 * p - 0.22, 0.32, 0.45 * p))
        else:
            # Airborne entry: Left hand commits solidly onto Left Wall (X = -1.45), Right hand stays wide/athletic!
            p = (t - 0.28) / 0.72
            lh_target = Vector((-WALL_HALF_GAP + 0.08, body.y + 0.15, body.z + 0.28))
            lh = (body + Vector((-0.75, 0.30, 0.35))).lerp(lh_target, smoothstep(p))
            rh = body + Vector((0.46, 0.34, 0.05 + 0.18 * math.sin(p * math.pi)))
        return body, 0.08 * s, 0.55, lh, rh

    # Phase 3 (frames 63..166): Human Double-Wall Alternating Elevator / Wall-Bounce Climb!
    # 6 crisp wall-to-wall bounces (L -> R -> L -> R -> L -> R), climbing from Z=2.65m to Z=13.8m
    if frame <= 166:
        climb_t = (frame - 62) / 104.0
        num_bounces = 6
        seg_f = climb_t * num_bounces
        seg_idx = min(num_bounces - 1, int(seg_f))
        u = seg_f - seg_idx  # 0..1 within one bounce
        pushing_left = (seg_idx % 2 == 0)

        z_start = 2.65 + seg_idx * 1.88
        z_end = z_start + 1.88
        # Smooth upward arc per bounce
        z = z_start + 1.88 * u + 0.32 * math.sin(u * math.pi)
        # Lateral bounce across the 2.90m corridor (-0.64m <-> +0.64m)
        x_from = -0.64 if pushing_left else 0.64
        x_to = 0.64 if pushing_left else -0.64
        x = x_from + (x_to - x_from) * smoothstep(u)
        y = 0.4 + 0.55 * math.sin(climb_t * math.pi)
        body = Vector((x, y, z))

        # Subtle human torso/head turn toward the wall being caught
        yaw = (-0.18 if pushing_left else 0.18) * (1.0 - 2.0 * u)

        # Active wall-pushing hand: plants on wall for u in [0..0.42], pulls straight DOWN & slightly forward,
        # then whips out cleanly in a circular recovery arc!
        wall_x_push = -WALL_HALF_GAP + 0.08 if pushing_left else WALL_HALF_GAP - 0.08
        wall_x_catch = WALL_HALF_GAP - 0.08 if pushing_left else -WALL_HALF_GAP + 0.08
        push_sign = -1.0 if pushing_left else 1.0
        catch_sign = -push_sign

        if u < 0.42:
            p = u / 0.42
            # Downward push stroke along the wall face (+0.28m -> -0.34m relative to head)
            h_push = Vector((wall_x_push, body.y + 0.16 - 0.06 * p, body.z + 0.28 - 0.62 * smoothstep(p)))
        else:
            p = (u - 0.42) / 0.58
            # Full circular follow-through off the wall into athletic ready stance
            release_pt = Vector((wall_x_push, body.y + 0.10, body.z - 0.34))
            ready_pt = body + Vector((push_sign * 0.44, 0.36, 0.06))
            h_push = release_pt.lerp(ready_pt, smoothstep(p)) + Vector((-push_sign * 0.16 * math.sin(p * math.pi), 0.12 * math.sin(p * math.pi), 0.0))

        # Receiving hand: opens wide/athletic during mid-air, then reaches out decisively to catch opposing wall!
        if u < 0.48:
            p = u / 0.48
            h_catch = body + Vector((catch_sign * (0.42 + 0.18 * p), 0.36, 0.04 + 0.20 * p))
        else:
            p = (u - 0.48) / 0.52
            mid_air = body + Vector((catch_sign * 0.60, 0.34, 0.24))
            wall_grab = Vector((wall_x_catch, body.y + 0.16, body.z + 0.28))
            h_catch = mid_air.lerp(wall_grab, smoothstep(p))

        lh, rh = (h_push, h_catch) if pushing_left else (h_catch, h_push)
        return body, yaw, 0.42, lh, rh

    # Phase 4 (frames 167..180): Top-out over Left Wall lip onto the top ledge!
    t = (frame - 166) / 14.0
    s = smoothstep(t)
    body = Vector((-0.64 - 1.45 * s, 0.4 + 0.4 * s, 13.93 + 1.85 * s))
    lh = Vector((-WALL_HALF_GAP - 0.20, body.y + 0.20, 15.22))
    rh = body + Vector((0.36, 0.36, -0.10))
    return body, 0.25 * s, 0.10, lh, rh


# ── 5. CAMERA & LIGHTING ──
bpy.ops.object.camera_add(location=(0.0, -9.5, 4.0))
cam = bpy.context.active_object
cam.name = "ChaseCamera"
scene.camera = cam
cam.data.lens = 28.0

bpy.ops.object.light_add(type="SUN", location=(5.0, -8.0, 18.0))
sun = bpy.context.active_object
sun.data.energy = 2.2
sun.rotation_euler = (math.radians(45), math.radians(15), math.radians(-25))

# ── 6. BAKE ALL 180 FRAMES ──
for f in range(1, 181):
    scene.frame_set(f)
    body, yaw, pitch, lh_w, rh_w = eval_animation(f)

    rig_root.location = body
    rig_root.rotation_euler = Euler((0.0, 0.0, yaw), "XYZ")
    rig_root.keyframe_insert(data_path="location", frame=f)
    rig_root.keyframe_insert(data_path="rotation_euler", frame=f)

    head.rotation_euler = Euler((pitch, 0.0, 0.0), "XYZ")
    head.keyframe_insert(data_path="rotation_euler", frame=f)

    # World-space shoulders
    rot_m = Euler((0.0, 0.0, yaw), "XYZ").to_matrix()
    sh_l = body + rot_m @ Vector((-0.26, 0.02, 0.22))
    sh_r = body + rot_m @ Vector((0.26, 0.02, 0.22))

    el_l, pl_c = solve_two_bone_ik(sh_l, lh_w, UPPER_LEN, LOWER_LEN, rot_m @ Vector((-0.6, -0.8, -0.2)))
    el_r, pr_c = solve_two_bone_ik(sh_r, rh_w, UPPER_LEN, LOWER_LEN, rot_m @ Vector((0.6, -0.8, -0.2)))

    for seg, a, b in [(u_l, sh_l, el_l), (f_l, el_l, pl_c), (u_r, sh_r, el_r), (f_r, el_r, pr_c)]:
        place_segment(seg, a, b)
        seg.keyframe_insert(data_path="location", frame=f)
        seg.keyframe_insert(data_path="rotation_quaternion", frame=f)
        seg.keyframe_insert(data_path="scale", frame=f)

    p_l.location = pl_c
    p_l.keyframe_insert(data_path="location", frame=f)
    p_r.location = pr_c
    p_r.keyframe_insert(data_path="location", frame=f)

    # Smooth third-person chase camera tracking the monkey up the double walls
    cam_pos = Vector((body.x * 0.35 + 0.85, body.y - 6.8, max(2.2, body.z + 1.1)))
    cam.location = cam_pos
    look_vec = (body + Vector((0.0, 0.0, 0.35))) - cam_pos
    cam.rotation_mode = "QUATERNION"
    cam.rotation_quaternion = look_vec.normalized().to_track_quat("-Z", "Y")
    cam.keyframe_insert(data_path="location", frame=f)
    cam.keyframe_insert(data_path="rotation_quaternion", frame=f)

bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
print("SAVED_BLEND:", BLEND_PATH)

# Render animation frames
bpy.ops.render.render(animation=True)
print("RENDER_DONE:", FRAMES_DIR)
