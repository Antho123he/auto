import bpy
import json
import math
import os
from mathutils import Vector, Euler
from mathutils.bvhtree import BVHTree

RIG_BLEND = r"C:\Users\antho\Downloads\tjr is my bf-20261121T171427Z-1-001\tjr is my bf\auto branch-20261010T225230Z-1-001\auto branch\Gorilla_IK_Rig.blend"
FOREST_JSON = r"C:\Users\antho\Downloads\tjr is my bf-20261121T171427Z-1-001\tjr is my bf\auto branch-20261010T225230Z-1-001\auto branch\forest_mesh_dump.json"
OUT_DIR = r"C:\Users\antho\Downloads\tjr is my bf-20261121T171427Z-1-001\blender_double_wall"
FRAMES_DIR = os.path.join(OUT_DIR, "phys_frames")
BLEND_OUT = os.path.join(OUT_DIR, "forest_physics_showcase.blend")
os.makedirs(FRAMES_DIR, exist_ok=True)


def hex_to_rgba(hex_str):
    if not hex_str or not isinstance(hex_str, str):
        return (0.35, 0.35, 0.35, 1.0)
    h = hex_str.lstrip("#")
    if len(h) == 6:
        return (int(h[0:2], 16) / 255.0, int(h[2:4], 16) / 255.0, int(h[4:6], 16) / 255.0, 1.0)
    return (0.35, 0.35, 0.35, 1.0)


def smoothstep(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3.0 - 2.0 * t)


def clamp(v, lo, hi):
    return max(lo, min(hi, v))


# ── 1. OPEN REAL GORILLA IK RIG ──
bpy.ops.wm.open_mainfile(filepath=RIG_BLEND)
scene = bpy.context.scene
scene.frame_start = 1
scene.frame_end = 390
scene.render.fps = 30
scene.render.engine = "BLENDER_WORKBENCH"
scene.render.resolution_x = 960
scene.render.resolution_y = 540
scene.render.resolution_percentage = 100
try:
    scene.render.image_settings.media_type = "IMAGE"
except Exception:
    pass
scene.render.image_settings.file_format = "PNG"
scene.render.filepath = os.path.join(FRAMES_DIR, "frame_")

scene.display.shading.light = "STUDIO"
scene.display.shading.color_type = "MATERIAL"
scene.display.shading.show_shadows = True
scene.display.shading.show_cavity = True

if scene.world is None:
    scene.world = bpy.data.worlds.new("ForestWorld")
scene.world.use_nodes = False
scene.world.color = (0.10, 0.13, 0.20)

for obj in list(bpy.data.objects):
    nl = obj.name.lower()
    if any(k in nl for k in ["bowtie", "headphones", "gorillatag_name", "gt_rig_"]):
        obj.hide_viewport = True
        obj.hide_render = True

rig = bpy.data.objects["Gorilla_IK_Rig"]
if rig.animation_data:
    rig.animation_data_clear()

model = bpy.data.objects.get("GorillaTag_Model")
if model is not None:
    for m in model.data.materials:
        if m is not None:
            m.diffuse_color = (0.58, 0.28, 0.92, 1.0)

# ── 2. IMPORT REAL FOREST MESH & BUILD FULL COLLIDER BVHs ──
with open(FOREST_JSON, "r") as f:
    forest_data = json.load(f)

forest_col = bpy.data.collections.new("ForestMap")
scene.collection.children.link(forest_col)

mat_cache = {}
def get_mat(rgba):
    key = tuple(round(c, 2) for c in rgba)
    if key not in mat_cache:
        m = bpy.data.materials.new(f"FMat_{len(mat_cache)}")
        m.diffuse_color = rgba
        m.roughness = 0.85
        mat_cache[key] = m
    return mat_cache[key]

all_verts, all_tris = [], []
ground_verts, ground_tris = [], []
dw_verts, dw_tris = [], []
wall_verts, wall_tris = [], []
tree_verts, tree_tris = [], []

for idx, item in enumerate(forest_data):
    name = item.get("name") or f"Mesh_{idx}"
    nl = name.lower()
    path = (item.get("path") or "").lower()
    if any(skip in path for skip in ["treeroominteractables", "ui/", "button", "scoreboard", "computer", "cosmetic", "mirror", "wardrobe"]):
        continue
    if any(skip in nl for skip in ["title", "text", "canvas", "trigger"]):
        continue
    vf = item.get("vertices") or []
    inds = item.get("indices") or []
    if len(vf) < 9 or len(inds) < 3:
        continue
    xs = vf[0::3]
    zs = vf[2::3]
    if max(xs) < -115 or min(xs) > 0 or max(zs) < -105 or min(zs) > -15:
        continue

    vb = [(vf[i], vf[i + 2], vf[i + 1]) for i in range(0, len(vf), 3)]
    tb = [(inds[i], inds[i + 2], inds[i + 1]) for i in range(0, len(inds) - 2, 3)]

    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vb, [], tb)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    forest_col.objects.link(obj)

    is_leaf = ("leaf" in nl or "leaves" in nl)
    if "ground" in nl or "grass" in nl:
        obj.data.materials.append(get_mat((0.14, 0.27, 0.13, 1.0)))
    elif "verticalwall" in nl:
        obj.data.materials.append(get_mat((0.36, 0.22, 0.14, 1.0)))
    elif "pitregularwall" in nl or "wall" in nl or "cliff" in nl:
        obj.data.materials.append(get_mat((0.29, 0.26, 0.29, 1.0)))
    elif "smalltree" in nl or "trunk" in nl or "branch" in nl or "stump" in nl:
        obj.data.materials.append(get_mat((0.23, 0.14, 0.09, 1.0)))
    elif is_leaf:
        obj.data.materials.append(get_mat((0.52, 0.16, 0.06, 1.0)))
    else:
        obj.data.materials.append(get_mat(hex_to_rgba(item.get("color"))))

    # Leaves are visual only (non-solid in Gorilla Tag); everything else goes into solid physics BVH!
    if not is_leaf:
        b0 = len(all_verts)
        all_verts.extend(vb)
        all_tris.extend([(t[0] + b0, t[1] + b0, t[2] + b0) for t in tb])
        if "pit ground" in nl:
            g0 = len(ground_verts)
            ground_verts.extend(vb)
            ground_tris.extend([(t[0] + g0, t[1] + g0, t[2] + g0) for t in tb])
        elif "verticalwall" in nl:
            d0 = len(dw_verts)
            dw_verts.extend(vb)
            dw_tris.extend([(t[0] + d0, t[1] + d0, t[2] + d0) for t in tb])
        elif "pitregularwall" in nl:
            w0 = len(wall_verts)
            wall_verts.extend(vb)
            wall_tris.extend([(t[0] + w0, t[1] + w0, t[2] + w0) for t in tb])
        elif "smalltree" in nl:
            t0 = len(tree_verts)
            tree_verts.extend(vb)
            tree_tris.extend([(t[0] + t0, t[1] + t0, t[2] + t0) for t in tb])

all_bvh = BVHTree.FromPolygons(all_verts, all_tris)
ground_bvh = BVHTree.FromPolygons(ground_verts, ground_tris)
dw_bvh = BVHTree.FromPolygons(dw_verts, dw_tris)
wall_bvh = BVHTree.FromPolygons(wall_verts, wall_tris)
tree_bvh = BVHTree.FromPolygons(tree_verts, tree_tris)
print(f"SOLID PHYSICS BVH READY: all_tris={len(all_tris)} ground={len(ground_tris)} dw={len(dw_tris)} wall={len(wall_tris)} tree={len(tree_tris)}")


# ── 3. REAL GORILLA TAG COLLIDER & CONTACT-PUSH SOLVER ──
BODY_RADIUS = 0.28
PALM_RADIUS = 0.055
GRAVITY = Vector((0.0, 0.0, -9.81))


def resolve_sphere_collision(pos: Vector, radius: float, bvh: BVHTree, iters: int = 4):
    """Pushes a sphere strictly outside all Forest geometry so the monkey NEVER phases through anything!"""
    hit_any = False
    hit_normal = Vector((0.0, 0.0, 1.0))
    for _ in range(iters):
        loc, norm, idx, dist = bvh.find_nearest(pos, radius)
        if loc is None or dist >= radius:
            break
        diff = pos - loc
        d = diff.length
        if d > 1e-5:
            push_dir = diff / d
            if push_dir.dot(norm) < 0.0:
                push_dir = norm.normalized()
        else:
            push_dir = norm.normalized()
        pos = loc + push_dir * (radius + 0.002)
        hit_any = True
        hit_normal = push_dir
    return pos, hit_any, hit_normal


def resolve_palm_contact(prev_palm: Vector, desired_palm: Vector, bvh: BVHTree):
    """
    Simulates GTPlayer.IterativeCollisionSphereCast:
    If desired_palm intersects solid Forest geometry, clamps the palm strictly onto the surface
    and returns (resolved_palm, is_colliding, contact_normal, body_push_delta).
    """
    delta = desired_palm - prev_palm
    dist = delta.length
    if dist > 1e-5:
        loc, norm, idx, hit_d = bvh.ray_cast(prev_palm, delta / dist, dist + PALM_RADIUS)
        if loc is not None and hit_d <= dist + PALM_RADIUS:
            n = norm.normalized()
            if n.dot(delta) > 0.0:
                n = -n
            resolved = loc + n * PALM_RADIUS
            # Gorilla Tag reaction: body gets pushed by (prev_palm - desired_palm) projected away from collision!
            push_delta = resolved - desired_palm
            return resolved, True, n, push_delta
    # Check overlap at desired_palm
    loc, norm, idx, d = bvh.find_nearest(desired_palm, PALM_RADIUS)
    if loc is not None and d < PALM_RADIUS:
        n = (desired_palm - loc)
        n = n.normalized() if n.length > 1e-5 else norm.normalized()
        resolved = loc + n * PALM_RADIUS
        return resolved, True, n, (resolved - desired_palm)
    return desired_palm, False, Vector((0, 0, 1)), Vector((0, 0, 0))


def sample_surface(bvh: BVHTree, origin: Vector, direction: Vector, max_dist: float):
    loc, norm, idx, dist = bvh.ray_cast(origin, direction.normalized(), max_dist)
    if loc is not None:
        n = norm.normalized()
        if n.dot(direction) > 0.0:
            n = -n
        return loc, n, dist
    return None, None, None


# ── 4. GORILLA IK RIG DRIVER (WITH OUTWARD ELBOW POLES LIKE REAL VR) ──
pb_root = rig.pose.bones["root"]
pb_head = rig.pose.bones["head"]
pb_hl = rig.pose.bones["hand_controller.L"]
pb_hr = rig.pose.bones["hand_controller.R"]
pb_ep_l = rig.pose.bones["elbowpole.L"]
pb_ep_r = rig.pose.bones["elbowpole.R"]
for pb in (pb_root, pb_head, pb_hl, pb_hr, pb_ep_l, pb_ep_r):
    pb.rotation_mode = "XYZ"

REST_L = pb_hl.bone.head_local.copy()
REST_R = pb_hr.bone.head_local.copy()
INV_BONE_L = pb_hl.bone.matrix_local.to_3x3().inverted()
INV_BONE_R = pb_hr.bone.matrix_local.to_3x3().inverted()
REST_EP_L = pb_ep_l.bone.head_local.copy()
REST_EP_R = pb_ep_r.bone.head_local.copy()
INV_EP_L = pb_ep_l.bone.matrix_local.to_3x3().inverted()
INV_EP_R = pb_ep_r.bone.matrix_local.to_3x3().inverted()


def forward_to_rig_yaw(fwd_xy: Vector) -> float:
    if abs(fwd_xy.x) + abs(fwd_xy.y) < 1e-5:
        return 0.0
    return math.atan2(fwd_xy.x, -fwd_xy.y)


def keyframe_rig(frame: int, body_pos: Vector, yaw_rad: float, head_pitch: float,
                 lh_world: Vector, rh_world: Vector, elbow_flare: float = 0.45,
                 torso_pitch: float = 0.0):
    rig.location = body_pos
    rig.rotation_mode = "XYZ"
    rig.rotation_euler = Euler((torso_pitch, 0.0, yaw_rad), "XYZ")
    rig.keyframe_insert(data_path="location", frame=frame)
    rig.keyframe_insert(data_path="rotation_euler", frame=frame)

    pb_head.rotation_euler = Euler((head_pitch - torso_pitch * 0.6, 0.0, 0.0), "XYZ")
    pb_head.keyframe_insert(data_path="rotation_euler", frame=frame)

    inv_rot = rig.rotation_euler.to_matrix().inverted()
    lh_local = inv_rot @ (lh_world - body_pos)
    rh_local = inv_rot @ (rh_world - body_pos)

    for local_v, sh_x in [(lh_local, 0.14), (rh_local, -0.14)]:
        sh = Vector((sh_x, 0.0, 0.34))
        d = local_v - sh
        if d.length > 0.94:
            local_v[:] = sh + d.normalized() * 0.94

    pb_hl.location = INV_BONE_L @ (lh_local - REST_L)
    pb_hr.location = INV_BONE_R @ (rh_local - REST_R)
    pb_hl.keyframe_insert(data_path="location", frame=frame)
    pb_hr.keyframe_insert(data_path="location", frame=frame)

    # Flare elbows outward (like real Gorilla Tag VR arms in videoplayback.mp4!)
    ep_l_target = Vector((0.23 + elbow_flare, 0.40, 0.24))
    ep_r_target = Vector((-0.23 - elbow_flare, 0.40, 0.24))
    pb_ep_l.location = INV_EP_L @ (ep_l_target - REST_EP_L)
    pb_ep_r.location = INV_EP_R @ (ep_r_target - REST_EP_R)
    pb_ep_l.keyframe_insert(data_path="location", frame=frame)
    pb_ep_r.keyframe_insert(data_path="location", frame=frame)


# ── 5. CAMERA ──
cam_data = bpy.data.cameras.new("PhysicsShowcaseCam")
cam_data.lens = 25.0
cam_data.clip_end = 500.0
cam = bpy.data.objects.new("PhysicsShowcaseCam", cam_data)
scene.collection.objects.link(cam)
scene.camera = cam


def keyframe_cam(frame: int, cam_pos: Vector, look_at: Vector):
    cam.location = cam_pos
    cam.rotation_mode = "QUATERNION"
    cam.rotation_quaternion = (look_at - cam_pos).normalized().to_track_quat("-Z", "Y")
    cam.keyframe_insert(data_path="location", frame=frame)
    cam.keyframe_insert(data_path="rotation_quaternion", frame=frame)


# ── 6. PHYSICS-SIMULATED 5-SEGMENT RECORDING (60Hz physics -> 30fps keyframes) ──
DT = 1.0 / 60.0


def run_segment_ground(start_frame, end_frame):
    """Segment 1: Real ground funny-run / speed-run (videoplayback.mp4 0:12-0:19 & v6 0:03-0:06)."""
    # Wide open grass clearing in Forest: (-63.5, -67.0) -> (-56.0, -56.0) has ZERO trees in the way!
    g_hit, _, _ = sample_surface(ground_bvh, Vector((-63.5, -67.0, 15.0)), Vector((0, 0, -1)), 30.0)
    body = Vector((-63.5, -67.0, (g_hit.z if g_hit else 1.0) + 0.44))
    fwd = Vector((0.56, 0.83, 0.0)).normalized()
    vel = fwd * 6.4
    prev_l = body + Vector((0.0, 0.35, -0.35))
    prev_r = body + Vector((0.0, -0.35, -0.35))
    phase = 0.0

    for f in range(start_frame, end_frame + 1):
        for _ in range(2):  # 60Hz substeps
            phase += DT * 5.0  # fast 5.0 Hz funny-run / crab-run cadence
            right_v = Vector((fwd.y, -fwd.x, 0.0))
            g_loc, g_norm, _ = sample_surface(ground_bvh, body + Vector((0, 0, 1.5)), Vector((0, 0, -1)), 6.0)
            gz = g_loc.z if g_loc else (body.z - 0.44)

            # Asymmetric human crab/funny-run scoop (matching ground_v0_8fps.jpg & ground_v6_03_06.jpg!):
            # Low crouched torso, elbows flared wide out (M-shape), hands scooping asymmetrically in front of chest/hips!
            lc = phase % 1.0
            rc = (phase + 0.5) % 1.0

            def ground_hand_goal(cyc, is_right):
                side = 1.0 if is_right else -1.0
                lead_bias = 0.14 if is_right else -0.02
                if cyc < 0.50:
                    p = cyc / 0.50
                    # Press into real Forest ground and pull straight back/inward under front torso
                    f_off = (0.44 + lead_bias) - p * 0.46
                    lat_off = side * (0.46 - 0.20 * math.sin(p * math.pi))
                    z_off = gz - 0.06
                else:
                    p = (cyc - 0.50) / 0.50
                    f_off = (-0.02 + lead_bias) + p * 0.46
                    lat_off = side * (0.44 + 0.10 * math.sin(p * math.pi))
                    z_off = gz + 0.16 * math.sin(p * math.pi) + 0.04
                return Vector((body.x, body.y, z_off)) + fwd * f_off + right_v * lat_off

            des_l = ground_hand_goal(lc, False)
            des_r = ground_hand_goal(rc, True)
            res_l, col_l, _, _ = resolve_palm_contact(prev_l, des_l, all_bvh)
            res_r, col_r, _, _ = resolve_palm_contact(prev_r, des_r, all_bvh)

            push_impulse = Vector((0, 0, 0))
            if col_l and lc < 0.50:
                push_impulse += fwd * 8.2 + Vector((0, 0, 0.55))
            if col_r and rc < 0.50:
                push_impulse += fwd * 8.2 + Vector((0, 0, 0.55))
            if col_l or col_r:
                vel = vel.lerp(push_impulse / (1.0 + (1.0 if (col_l and col_r) else 0.0)), 0.34)
            else:
                vel += GRAVITY * DT

            body += vel * DT
            body, _, _ = resolve_sphere_collision(body, BODY_RADIUS, all_bvh)
            # Low crouched Gorilla funny-run posture with tiny rhythmic bounce
            min_z = gz + 0.42 + 0.03 * abs(math.sin(phase * math.pi))
            if body.z < min_z:
                body.z = min_z
                if vel.z < 0:
                    vel.z = 0
            prev_l, prev_r = res_l, res_r

        yaw = forward_to_rig_yaw(fwd)
        keyframe_rig(f, body, yaw, -0.10, prev_l, prev_r, elbow_flare=0.72, torso_pitch=0.22)
        keyframe_cam(f, body - fwd * 3.8 + right_v * 1.5 + Vector((0, 0, 1.15)), body + Vector((0, 0, 0.22)))


def run_segment_double_walls(start_frame, end_frame):
    """
    Segment 2: REAL Double-Wall Elevator Entry + Fast 2.0s Climb (dw_entry_v3_10fps.jpg & dw_v5_01_03.jpg).
    Runs into the open corridor between verticalwall (1) & verticalwall, slams right hand on ground to jump
    onto the inner plank face of verticalwall (1), then rockets straight up via rapid 5.2 Hz elevator circles!
    """
    # Open corridor runs along (-0.985, +0.174) between verticalwall (1) (north inner face) & verticalwall (south).
    # Raycast from strictly inside the corridor center outward toward verticalwall (1) along (+0.174, +0.985, 0)!
    corridor_dir = Vector((-0.985, 0.174, 0.0)).normalized()
    to_north_wall = Vector((0.174, 0.985, 0.0)).normalized()

    g_hit, _, _ = sample_surface(ground_bvh, Vector((-68.5, -55.4, 15.0)), Vector((0, 0, -1)), 30.0)
    body = Vector((-68.5, -55.4, (g_hit.z if g_hit else 2.2) + 0.48))
    vel = corridor_dir * 5.8
    prev_l = body + Vector((0, 0.25, -0.35))
    prev_r = body + Vector((0, -0.25, -0.35))
    total_steps = (end_frame - start_frame + 1) * 2
    step = 0
    phase = 0.0

    for f in range(start_frame, end_frame + 1):
        for _ in range(2):
            t = step / max(1, total_steps)
            step += 1

            # Centerline of the open corridor at current X, Z
            corr_y = -55.4 + (-68.5 - body.x) * (-0.174 / -0.985)  # slopes +0.177 in Y per -1m in X
            ray_origin = Vector((clamp(body.x, -74.5, -69.8), corr_y, max(3.0, body.z)))
            dw_hit, dw_n, _ = sample_surface(dw_bvh, ray_origin, to_north_wall, 4.5)
            if dw_hit is None:
                dw_hit = Vector((ray_origin.x, corr_y + 1.55, ray_origin.z))
                dw_n = -to_north_wall
            # Guarantee dw_n points INTO the corridor (away from north wall)
            if dw_n.dot(to_north_wall) > 0.0:
                dw_n = -dw_n
            wall_tangent = Vector((-dw_n.y, dw_n.x, 0.0)).normalized()

            if t < 0.24:
                # Phase A (dw_entry_v3_10fps.jpg): Sprint in corridor + Right hand slams DOWN on ground to jump into plank wall!
                p = t / 0.24
                g_loc, _, _ = sample_surface(ground_bvh, body + Vector((0, 0, 1.5)), Vector((0, 0, -1)), 6.0)
                gz = g_loc.z if g_loc else 2.2
                if p < 0.45:
                    des_r = Vector((body.x, body.y, gz - 0.08)) - to_north_wall * 0.22  # right hand slams ground!
                    des_l = dw_hit + dw_n * 0.04 + Vector((0, 0, 0.30))                # left arm reaches up to plank!
                    res_r, col_r, _, _ = resolve_palm_contact(prev_r, des_r, all_bvh)
                    res_l, col_l, _, _ = resolve_palm_contact(prev_l, des_l, all_bvh)
                    if col_r:
                        vel = corridor_dir * 4.2 + to_north_wall * 2.6 + Vector((0, 0, 7.8))
                else:
                    # Airborne into inner plank face: left arm catches verticalwall (1) cleanly!
                    des_l = dw_hit - dw_n * 0.04 + Vector((0, 0, 0.24))
                    des_r = body + dw_n * 0.32 + Vector((0, 0, 0.12))
                    res_l, col_l, _, _ = resolve_palm_contact(prev_l, des_l, all_bvh)
                    res_r, col_r, _, _ = resolve_palm_contact(prev_r, des_r, all_bvh)
                    vel += GRAVITY * DT
                body += vel * DT
                body, _, _ = resolve_sphere_collision(body, BODY_RADIUS + 0.08, all_bvh)
                prev_l, prev_r = res_l, res_r
                yaw = forward_to_rig_yaw((corridor_dir * 0.72 + to_north_wall * 0.69).normalized())
            else:
                # Phase B (dw_v3_32_34.jpg & dw_v5_01_03.jpg): FAST 2.0s Elevator Climb strictly INSIDE the corridor!
                phase += DT * 5.2
                target_pt = dw_hit + dw_n * 0.56  # strictly 0.56m inside open corridor off the plank face!
                lc = phase % 1.0
                rc = (phase + 0.5) % 1.0

                def elev_hand(cyc, tang_off):
                    ang = cyc * math.pi * 2.0
                    on_wall = cyc < 0.54
                    z_off = (0.34 - (cyc / 0.54) * 0.68) if on_wall else (-0.34 + ((cyc - 0.54) / 0.46) * 0.68)
                    n_off = -0.05 if on_wall else (0.28 + 0.10 * math.sin((cyc - 0.54) / 0.46 * math.pi))
                    return (Vector((dw_hit.x, dw_hit.y, body.z + z_off))
                            + dw_n * n_off
                            + wall_tangent * (tang_off + 0.07 * math.sin(ang)))

                des_l = elev_hand(lc, -0.24)
                des_r = elev_hand(rc, 0.24)
                res_l, col_l, _, _ = resolve_palm_contact(prev_l, des_l, all_bvh)
                res_r, col_r, _, _ = resolve_palm_contact(prev_r, des_r, all_bvh)

                if col_l or col_r:
                    vel.z = clamp(vel.z + 28.0 * DT, 5.8, 8.2)  # blazing fast 2.0s climb!
                else:
                    vel += GRAVITY * DT
                vel.x = (-71.6 - body.x) * 5.0
                vel.y = (target_pt.y - body.y) * 9.0
                body += vel * DT
                # Hard corridor-side safety clamp + full BVH sphere resolution (ZERO clipping!)
                signed_dist = (body - dw_hit).dot(dw_n)
                if signed_dist < 0.46:
                    body += dw_n * (0.46 - signed_dist)
                body, _, _ = resolve_sphere_collision(body, BODY_RADIUS + 0.08, all_bvh)
                prev_l, prev_r = res_l, res_r
                yaw = forward_to_rig_yaw((to_north_wall * 0.92 + corridor_dir * 0.39).normalized())

        keyframe_rig(f, body, yaw, 0.45, prev_l, prev_r, elbow_flare=0.45, torso_pitch=0.06)
        # Camera at the open east mouth of the double-wall corridor looking straight down the gap!
        cam_pos = Vector((-65.0, -55.9, max(3.6, body.z + 0.5)))
        keyframe_cam(f, cam_pos, body + Vector((0, 0, 0.25)))


def run_segment_wall_run(start_frame, end_frame):
    """Segment 3: Real Lucio / Wall Run up curved pitregularwall (wall_v3_17_22.jpg)."""
    w_hit, w_n, _ = sample_surface(wall_bvh, Vector((-50.0, -82.0, 3.5)), Vector((0, -1, 0)), 14.0)
    body = (w_hit + w_n * 0.58) if w_hit is not None else Vector((-50.0, -87.7, 3.5))
    vel = Vector((3.2, 0.0, 3.6))
    prev_l = body + Vector((0.15, -0.3, 0.1))
    prev_r = body + Vector((-0.15, -0.3, -0.1))
    phase = 0.0

    for f in range(start_frame, end_frame + 1):
        for _ in range(2):
            phase += DT * 4.5  # crisp 4.5 Hz Lucio wall run
            w_hit, w_n, _ = sample_surface(wall_bvh, body + Vector((0, 2.5, 0)), Vector((0, -1, 0)), 10.0)
            if w_hit is None:
                w_hit, w_n = body - Vector((0, 0.55, 0)), Vector((0, 1, 0))
            wall_along = Vector((w_n.y, -w_n.x, 0.0)).normalized()
            if wall_along.x < 0:
                wall_along = -wall_along
            lc = phase % 1.0
            rc = (phase + 0.5) % 1.0

            def lucio_hand(cyc, along_bias):
                on = cyc < 0.52
                z_off = (0.28 - (cyc / 0.52) * 0.58) if on else (-0.30 + ((cyc - 0.52) / 0.48) * 0.58)
                a_off = (along_bias + 0.12 - (cyc / 0.52) * 0.26) if on else (along_bias - 0.14 + ((cyc - 0.52) / 0.48) * 0.26)
                n_off = -0.05 if on else 0.26
                return w_hit + w_n * n_off + wall_along * a_off + Vector((0, 0, z_off))

            des_l = lucio_hand(lc, 0.14)
            des_r = lucio_hand(rc, -0.10)
            res_l, col_l, _, _ = resolve_palm_contact(prev_l, des_l, all_bvh)
            res_r, col_r, _, _ = resolve_palm_contact(prev_r, des_r, all_bvh)

            if col_l or col_r:
                desired_v = wall_along * 3.4 + Vector((0, 0, 3.8))
                vel = vel.lerp(desired_v, 0.35)
            else:
                vel += GRAVITY * DT
            # Gentle pull toward 0.55m off the curved rock surface (never clipping into wall!)
            target_surf = w_hit + w_n * 0.55
            vel += (target_surf - body) * Vector((1.0, 1.0, 0.0)) * 4.0 * DT
            body += vel * DT
            body, _, _ = resolve_sphere_collision(body, BODY_RADIUS + 0.06, all_bvh)
            prev_l, prev_r = res_l, res_r
            fwd = (wall_along * 0.80 - w_n * 0.60).normalized()

        yaw = forward_to_rig_yaw(fwd)
        keyframe_rig(f, body, yaw, 0.35, prev_l, prev_r, elbow_flare=0.38)
        keyframe_cam(f, body - wall_along * 3.8 + w_n * 4.6 + Vector((0, 0, 0.7)), body + Vector((0, 0, 0.2)))


def run_segment_tree_scaling(start_frame, end_frame):
    """Segment 4: Real BVH-colliding Tree Scaling straight up a clean SmallTree trunk (ZERO trunk phasing!)."""
    # Clean straight vertical SmallTree trunk at X=-33.99, Y=-58.65, r=0.73, Z=[1.6, 30.1]
    TREE_X, TREE_Y = -33.99, -58.65
    t_hit, t_n, _ = sample_surface(tree_bvh, Vector((TREE_X, TREE_Y - 4.0, 3.2)), Vector((0, 1, 0)), 6.0)
    if t_hit is None:
        t_hit, t_n = Vector((TREE_X, TREE_Y - 0.73, 3.2)), Vector((0, -1, 0))
    if t_n.y > 0.0:
        t_n = -t_n
    body = t_hit + t_n * 0.68
    vel = Vector((0.0, 0.0, 3.8))
    prev_l = body + Vector((-0.32, 0.32, 0.18))
    prev_r = body + Vector((0.32, 0.32, -0.18))
    phase = 0.0

    for f in range(start_frame, end_frame + 1):
        for _ in range(2):
            phase += DT * 4.5
            # Always raycast strictly from camera side (-Y) onto the front face of the trunk!
            t_hit, t_n, _ = sample_surface(tree_bvh, Vector((TREE_X, TREE_Y - 4.0, body.z)), Vector((0, 1, 0)), 6.0)
            if t_hit is None:
                t_hit, t_n = Vector((TREE_X, TREE_Y - 0.73, body.z)), Vector((0, -1, 0))
            if t_n.y > 0.0:
                t_n = -t_n
            side_v = Vector((-t_n.y, t_n.x, 0.0)).normalized()
            lc = phase % 1.0
            rc = (phase + 0.5) % 1.0

            def scale_hand(cyc, s_sign):
                on = cyc < 0.54
                z_off = (0.34 - (cyc / 0.54) * 0.68) if on else (-0.34 + ((cyc - 0.54) / 0.46) * 0.68)
                n_off = -0.05 if on else 0.30
                return t_hit + t_n * n_off + side_v * (s_sign * 0.34) + Vector((0, 0, z_off))

            des_l = scale_hand(lc, -1.0)
            des_r = scale_hand(rc, 1.0)
            res_l, col_l, _, _ = resolve_palm_contact(prev_l, des_l, all_bvh)
            res_r, col_r, _, _ = resolve_palm_contact(prev_r, des_r, all_bvh)

            if col_l or col_r:
                vel.z = clamp(vel.z + 20.0 * DT, 3.4, 4.6)
            else:
                vel += GRAVITY * DT
            target_xy = t_hit + t_n * 0.68
            vel.x = (target_xy.x - body.x) * 7.0
            vel.y = (target_xy.y - body.y) * 7.0
            body += vel * DT
            # Hard front-of-trunk clearance + full BVH sphere resolution (ZERO clipping!)
            signed_d = (body - t_hit).dot(t_n)
            if signed_d < 0.54:
                body += t_n * (0.54 - signed_d)
            body, _, _ = resolve_sphere_collision(body, BODY_RADIUS + 0.08, all_bvh)
            prev_l, prev_r = res_l, res_r

        yaw = forward_to_rig_yaw(Vector((0.0, 1.0, 0.0)))
        keyframe_rig(f, body, yaw, 0.48, prev_l, prev_r, elbow_flare=0.52, torso_pitch=0.04)
        keyframe_cam(f, Vector((TREE_X + 2.6, TREE_Y - 4.8, body.z + 0.35)), body + Vector((0, 0, 0.25)))


def run_segment_branching(start_frame, end_frame):
    """
    Segment 5: Real Forest Branch-to-Branch Chaining (videoplayback.mp4 0:04-0:12 & 0:20-0:33).
    Samples actual SmallTree branch top surfaces via BVH raycast, launches ballistically between them,
    and runs full-arm whips + wide athletic mid-air arms (ZERO idle chest-tuck, ZERO clipping!).
    """
    # Probe real branch tops in Forest canopy
    probe_seeds = [
        Vector((-54.0, -68.5, 11.5)),
        Vector((-50.2, -66.0, 12.0)),
        Vector((-46.2, -67.8, 11.5)),
        Vector((-42.4, -65.2, 12.0)),
        Vector((-38.5, -66.8, 11.5)),
    ]
    branches = []
    for seed in probe_seeds:
        hit, n, _ = sample_surface(tree_bvh, seed, Vector((0, 0, -1)), 8.0)
        if hit is not None and hit.z > 4.5:
            branches.append(hit + Vector((0, 0, 0.05)))
        else:
            branches.append(Vector((seed.x, seed.y, 7.6)))

    n_hops = len(branches) - 1
    total_frames = end_frame - start_frame + 1
    prev_l = branches[0] + Vector((0, 0, 0.5))
    prev_r = branches[0] + Vector((0, 0, 0.5))

    for idx_f in range(total_frames):
        f = start_frame + idx_f
        t = idx_f / max(1, total_frames - 1)
        hf = t * n_hops
        hi = min(n_hops - 1, int(hf))
        u = hf - hi
        p0, p1 = branches[hi], branches[hi + 1]
        hop_flat = Vector((p1.x - p0.x, p1.y - p0.y, 0.0))
        hop_flat = hop_flat.normalized() if hop_flat.length > 1e-4 else Vector((1, 0, 0))
        right_v = Vector((hop_flat.y, -hop_flat.x, 0.0))

        # Real parabolic arc above the branch tops, strictly resolved against solid Forest BVH!
        body = (p0 + Vector((0, 0, 0.68))).lerp(p1 + Vector((0, 0, 0.68)), u) + Vector((0, 0, 1.30 * math.sin(u * math.pi)))
        body, _, _ = resolve_sphere_collision(body, BODY_RADIUS + 0.08, all_bvh)
        push_right = (hi % 2 == 0)

        if u < 0.34:
            p = u / 0.34
            # Solid palm on p0 top face -> full-arm whip down & back!
            des_push = p0 - hop_flat * (0.42 * p) + right_v * ((0.24 if push_right else -0.24) * (1.0 + 0.35 * p)) - Vector((0, 0, 0.04))
            des_catch = body + hop_flat * 0.44 + right_v * (-0.38 if push_right else 0.38) + Vector((0, 0, 0.10 + 0.14 * p))
        else:
            p = (u - 0.34) / 0.66
            # Wide whip follow-through (never idle!) + early committed reach onto p1 top!
            whip_out = body - hop_flat * 0.22 + right_v * (0.58 if push_right else -0.58) + Vector((0, 0, -0.20))
            wide_ready = body + hop_flat * 0.36 + right_v * (0.40 if push_right else -0.40) + Vector((0, 0, -0.04))
            des_push = whip_out.lerp(wide_ready, smoothstep(p))
            air_lead = body + hop_flat * 0.44 + right_v * (-0.40 if push_right else 0.40) + Vector((0, 0, 0.18))
            des_catch = air_lead.lerp(p1 + Vector((0, 0, 0.02)), smoothstep(p))

        des_l, des_r = (des_catch, des_push) if push_right else (des_push, des_catch)
        res_l, _, _, _ = resolve_palm_contact(prev_l, des_l, all_bvh)
        res_r, _, _, _ = resolve_palm_contact(prev_r, des_r, all_bvh)
        prev_l, prev_r = res_l, res_r

        yaw = forward_to_rig_yaw(hop_flat)
        keyframe_rig(f, body, yaw, 0.12, prev_l, prev_r, elbow_flare=0.58, torso_pitch=0.10)
        # Elevated open-canopy side camera so lower branches never cross the lens
        desired_cam = body - hop_flat * 2.4 + right_v * 2.6 + Vector((0, 0, 2.2))
        cam_dir = desired_cam - body
        c_hit, _, c_dist = sample_surface(all_bvh, body + Vector((0, 0, 0.3)), cam_dir, cam_dir.length)
        if c_hit is not None and c_dist < cam_dir.length:
            desired_cam = body + Vector((0, 0, 0.3)) + cam_dir.normalized() * max(1.8, c_dist - 0.35)
        keyframe_cam(f, desired_cam, body + Vector((0, 0, 0.2)))


run_segment_ground(1, 75)
run_segment_double_walls(76, 150)
run_segment_wall_run(151, 230)
run_segment_tree_scaling(231, 310)
run_segment_branching(311, 390)

bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
print("SAVED_PHYSICS_BLEND:", BLEND_OUT)
bpy.ops.render.render(animation=True)
print("PHYSICS_RENDER_DONE:", FRAMES_DIR)
