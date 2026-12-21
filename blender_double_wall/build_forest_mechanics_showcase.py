import bpy
import bmesh
import json
import math
import os
from mathutils import Vector, Euler, Matrix
from mathutils.bvhtree import BVHTree

RIG_BLEND = r"C:\Users\antho\Downloads\tjr is my bf-20261121T171427Z-1-001\tjr is my bf\auto branch-20261010T225230Z-1-001\auto branch\Gorilla_IK_Rig.blend"
FOREST_JSON = r"C:\Users\antho\Downloads\tjr is my bf-20261121T171427Z-1-001\tjr is my bf\auto branch-20261010T225230Z-1-001\auto branch\forest_mesh_dump.json"
OUT_DIR = r"C:\Users\antho\Downloads\tjr is my bf-20261121T171427Z-1-001\blender_double_wall"
FRAMES_DIR = os.path.join(OUT_DIR, "forest_frames")
BLEND_OUT = os.path.join(OUT_DIR, "forest_all_mechanics.blend")
os.makedirs(FRAMES_DIR, exist_ok=True)


def hex_to_rgba(hex_str):
    if not hex_str or not isinstance(hex_str, str):
        return (0.35, 0.35, 0.35, 1.0)
    h = hex_str.lstrip("#")
    if len(h) == 6:
        return (int(h[0:2], 16) / 255.0, int(h[2:4], 16) / 255.0, int(h[4:6], 16) / 255.0, 1.0)
    return (0.35, 0.35, 0.35, 1.0)


def u2b(x, y, z):
    """Unity (X, Y-up, Z) -> Blender (X, Y=Z, Z=Y)."""
    return Vector((x, z, y))


def smoothstep(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3.0 - 2.0 * t)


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
scene.world.color = (0.11, 0.14, 0.22)

# Hide unused cosmetic/helper objects that clutter the rig
for obj in list(bpy.data.objects):
    nl = obj.name.lower()
    if any(k in nl for k in ["bowtie", "headphones", "gorillatag_name", "gt_rig_"]):
        obj.hide_viewport = True
        obj.hide_render = True

rig = bpy.data.objects.get("Gorilla_IK_Rig")
if rig is None:
    raise RuntimeError("Gorilla_IK_Rig armature not found in Gorilla_IK_Rig.blend")

# Clear any pre-existing animation on the rig
if rig.animation_data:
    rig.animation_data_clear()

# Give GorillaTag_Model a clean vibrant purple fur material in Workbench
model = bpy.data.objects.get("GorillaTag_Model")
if model is not None:
    for m in model.data.materials:
        if m is not None:
            m.diffuse_color = (0.58, 0.30, 0.92, 1.0)

# ── 2. IMPORT REAL FOREST MESH FROM forest_mesh_dump.json ──
print("Loading Forest mesh dump...")
with open(FOREST_JSON, "r") as f:
    forest_data = json.load(f)

forest_col = bpy.data.collections.new("ForestMap")
scene.collection.children.link(forest_col)

mat_cache = {}
def get_color_mat(hex_str, fallback_rgba):
    key = hex_str or str(fallback_rgba)
    if key not in mat_cache:
        mat = bpy.data.materials.new(f"ForestMat_{len(mat_cache)}")
        mat.diffuse_color = hex_to_rgba(hex_str) if hex_str else fallback_rgba
        mat.roughness = 0.85
        mat_cache[key] = mat
    return mat_cache[key]

# Build BVHs for ground, pit wall, and trees so our animation hugs REAL curved Forest surfaces with zero clipping!
ground_verts, ground_tris = [], []
wall_verts, wall_tris = [], []
imported_count = 0
for idx, item in enumerate(forest_data):
    name = item.get("name") or f"Mesh_{idx}"
    nl = name.lower()
    path = (item.get("path") or "").lower()
    # Skip UI, text, triggers, tiny buttons, skybox
    if any(skip in path for skip in ["treeroominteractables", "ui/", "button", "scoreboard", "computer", "cosmetic", "mirror", "wardrobe"]):
        continue
    if any(skip in nl for skip in ["title", "text", "canvas", "trigger", "collider_only"]):
        continue
    verts_flat = item.get("vertices") or []
    indices = item.get("indices") or []
    if len(verts_flat) < 9 or len(indices) < 3:
        continue
    # Only import meshes inside the Forest play region (X: -115..0, Z: -105..-15)
    xs = verts_flat[0::3]
    zs = verts_flat[2::3]
    if max(xs) < -115 or min(xs) > 0 or max(zs) < -105 or min(zs) > -15:
        continue

    verts_b = [(verts_flat[i], verts_flat[i + 2], verts_flat[i + 1]) for i in range(0, len(verts_flat), 3)]
    tris = [(indices[i], indices[i + 2], indices[i + 1]) for i in range(0, len(indices) - 2, 3)]

    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts_b, [], tris)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    forest_col.objects.link(obj)

    # Color nicely by surface type if JSON color is default white/grey
    col_hex = item.get("color")
    if "ground" in nl or "grass" in nl:
        mat = get_color_mat(None, (0.14, 0.28, 0.13, 1.0))
    elif "verticalwall" in nl:
        mat = get_color_mat(None, (0.34, 0.22, 0.14, 1.0))
    elif "pitregularwall" in nl or "wall" in nl or "cliff" in nl:
        mat = get_color_mat(None, (0.28, 0.25, 0.28, 1.0))
    elif "smalltree" in nl or "trunk" in nl or "branch" in nl or "stump" in nl:
        mat = get_color_mat(None, (0.22, 0.14, 0.09, 1.0))
    elif "leaf" in nl or "leaves" in nl:
        mat = get_color_mat(None, (0.50, 0.16, 0.06, 1.0))
    else:
        mat = get_color_mat(col_hex, (0.28, 0.28, 0.30, 1.0))
    obj.data.materials.append(mat)
    imported_count += 1

    if "pit ground" in nl:
        base_i = len(ground_verts)
        ground_verts.extend(verts_b)
        ground_tris.extend([(t[0] + base_i, t[1] + base_i, t[2] + base_i) for t in tris])
    elif "pitregularwall" in nl:
        base_i = len(wall_verts)
        wall_verts.extend(verts_b)
        wall_tris.extend([(t[0] + base_i, t[1] + base_i, t[2] + base_i) for t in tris])

print(f"Imported {imported_count} Forest meshes! Ground tris={len(ground_tris)} Wall tris={len(wall_tris)}")
ground_bvh = BVHTree.FromPolygons(ground_verts, ground_tris) if ground_tris else None
wall_bvh = BVHTree.FromPolygons(wall_verts, wall_tris) if wall_tris else None


def sample_ground_z(bx, by, fallback_z=1.0):
    if ground_bvh is None:
        return fallback_z
    loc, norm, idx, dist = ground_bvh.ray_cast(Vector((bx, by, 20.0)), Vector((0.0, 0.0, -1.0)), 40.0)
    return loc.z if loc is not None else fallback_z


def sample_wall_hit(bx, bz, fallback_y=-88.3):
    if wall_bvh is None:
        return Vector((bx, fallback_y, bz)), Vector((0.0, 1.0, 0.0))
    loc, norm, idx, dist = wall_bvh.ray_cast(Vector((bx, -82.0, bz)), Vector((0.0, -1.0, 0.0)), 14.0)
    if loc is not None:
        if norm.y < 0.0:
            norm = -norm
        return loc, norm.normalized()
    return Vector((bx, fallback_y, bz)), Vector((0.0, 1.0, 0.0))


# ── 3. RIG POSE HELPER ──
# In Gorilla_IK_Rig:
# - Armature forward is -Y (head faces -Y, Left is +X, Right is -X, Up is +Z)
# - hand_controller.L rest head = (+0.27, +0.03, -0.40)
# - hand_controller.R rest head = (-0.27, +0.03, -0.40)
# - root rest head = (0, 0, 0)
pb_root = rig.pose.bones["root"]
pb_head = rig.pose.bones["head"]
pb_hl = rig.pose.bones["hand_controller.L"]
pb_hr = rig.pose.bones["hand_controller.R"]
for pb in (pb_root, pb_head, pb_hl, pb_hr):
    pb.rotation_mode = "XYZ"

REST_L = pb_hl.bone.head_local.copy()
REST_R = pb_hr.bone.head_local.copy()
INV_BONE_L = pb_hl.bone.matrix_local.to_3x3().inverted()
INV_BONE_R = pb_hr.bone.matrix_local.to_3x3().inverted()


def set_rig_world_pose(frame: int, body_pos: Vector, yaw_rad: float, head_pitch_rad: float,
                       lh_world: Vector, rh_world: Vector):
    """
    Moves Gorilla_IK_Rig object to body_pos with facing yaw_rad (0 = facing -Y),
    and places hand_controller.L / hand_controller.R in exact world coordinates
    by transforming offsets into each bone's local rest-matrix frame!
    """
    rig.location = body_pos
    rig.rotation_mode = "XYZ"
    rig.rotation_euler = Euler((0.0, 0.0, yaw_rad), "XYZ")
    rig.keyframe_insert(data_path="location", frame=frame)
    rig.keyframe_insert(data_path="rotation_euler", frame=frame)

    pb_head.rotation_euler = Euler((head_pitch_rad, 0.0, 0.0), "XYZ")
    pb_head.keyframe_insert(data_path="rotation_euler", frame=frame)

    # Convert world hand positions into rig-local space, then into each hand_controller's bone-local space!
    inv_rot = Euler((0.0, 0.0, -yaw_rad), "XYZ").to_matrix()
    lh_local = inv_rot @ (lh_world - body_pos)
    rh_local = inv_rot @ (rh_world - body_pos)

    for local_v, sh_x in [(lh_local, 0.14), (rh_local, -0.14)]:
        sh = Vector((sh_x, 0.0, 0.34))
        d = local_v - sh
        if d.length > 0.96:
            local_v[:] = sh + d.normalized() * 0.96

    pb_hl.location = INV_BONE_L @ (lh_local - REST_L)
    pb_hr.location = INV_BONE_R @ (rh_local - REST_R)
    pb_hl.keyframe_insert(data_path="location", frame=frame)
    pb_hr.keyframe_insert(data_path="location", frame=frame)


def forward_to_rig_yaw(fwd_xy: Vector) -> float:
    """Returns Z-rotation so rig's -Y forward aligns with fwd_xy."""
    fx, fy = fwd_xy.x, fwd_xy.y
    if abs(fx) + abs(fy) < 1e-5:
        return 0.0
    # When yaw=0, local -Y is (0, -1). Rotated by yaw: (sin(yaw), -cos(yaw)).
    return math.atan2(fx, -fy)


# ── 4. SETUP CAMERA ──
cam_data = bpy.data.cameras.new("ShowcaseCam")
cam_data.lens = 26.0
cam_data.clip_end = 500.0
cam = bpy.data.objects.new("ShowcaseCam", cam_data)
scene.collection.objects.link(cam)
scene.camera = cam

# ── 5. ANIMATE ALL 5 MECHANICS ON REAL FOREST GEOMETRY ──
# Remember: u2b(unity_x, unity_y, unity_z) = Blender (x, z, y)

for f in range(1, 391):
    scene.frame_set(f)

    # ── SEGMENT 1 (1..75): GROUND RUNNING (videoplayback.mp4 0:12-0:19 & v6 0:03-0:06) ──
    # Fast low funny-run across real Forest pit ground: X=-62 -> -46, Y(UnityZ)=-68 -> -64
    if f <= 75:
        t = (f - 1) / 74.0
        bx = -62.0 + 16.5 * t
        by = -68.0 + 4.0 * math.sin(t * math.pi * 0.8)
        gz = sample_ground_z(bx, by, 1.0)
        # Fast 5.2 Hz cadence, low hunched body (+0.62m above ground)
        cyc = (t * 2.5 * 5.2)
        bz = gz + 0.62 + abs(math.sin(cyc * math.pi)) * 0.09
        body = Vector((bx, by, bz))
        fwd = Vector((16.5, 4.0 * math.pi * 0.8 * math.cos(t * math.pi * 0.8), 0.0)).normalized()
        right_v = Vector((fwd.y, -fwd.x, 0.0))
        yaw = forward_to_rig_yaw(fwd)

        # Compact front-hip strokes (M-shaped bent elbows, NEVER trailing behind back!)
        lc = cyc % 1.0
        rc = (cyc + 0.5) % 1.0
        l_fwd = (0.34 - lc / 0.55 * 0.42) if lc < 0.55 else (-0.08 + (lc - 0.55) / 0.45 * 0.42)
        r_fwd = (0.34 - rc / 0.55 * 0.42) if rc < 0.55 else (-0.08 + (rc - 0.55) / 0.45 * 0.42)
        l_z = gz + (0.04 if lc < 0.55 else 0.18 * math.sin((lc - 0.55) / 0.45 * math.pi) + 0.05)
        r_z = gz + (0.04 if rc < 0.55 else 0.18 * math.sin((rc - 0.55) / 0.45 * math.pi) + 0.05)
        lh = Vector((bx, by, l_z)) + fwd * l_fwd - right_v * 0.28
        rh = Vector((bx, by, r_z)) + fwd * r_fwd + right_v * 0.28

        set_rig_world_pose(f, body, yaw, -0.15, lh, rh)
        cam_pos = body - fwd * 4.4 + right_v * 1.4 + Vector((0, 0, 1.45))

    # ── SEGMENT 2 (76..150): FAST DOUBLE WALLS (v3 0:32-0:34 & v5 0:01-0:03) ──
    # Real Forest Double Walls: verticalwall (1) at Blender Y=-53.7, verticalwall at Blender Y=-56.6, X=-72.0!
    elif f <= 150:
        t = (f - 76) / 74.0
        # 0..0.22: rapid ground approach & entry jump into corridor; 0.22..1.0: FAST 2.0s rocket climb Z=2.6 -> 17.5m!
        wall_north_y = -53.85  # verticalwall (1) inner face
        wall_south_y = -56.45  # verticalwall inner face
        if t < 0.22:
            p = t / 0.22
            s = smoothstep(p)
            bx = -68.8 - 3.2 * s
            by = -55.15 - 0.60 * s
            gz = sample_ground_z(bx, by, 2.0)
            bz = gz + 0.65 + 2.4 * s + 0.65 * math.sin(p * math.pi)
            body = Vector((bx, by, bz))
            fwd = Vector((-1.0, 0.0, 0.0))
            yaw = forward_to_rig_yaw(fwd)
            if p < 0.35:
                # Right hand slams ground; left hand throws up onto south double wall
                rh = Vector((bx, by + 0.25, gz + 0.04))
                lh = Vector((bx - 0.15, wall_south_y + 0.08, bz + 0.35))
            else:
                lh = Vector((bx - 0.12, wall_south_y + 0.08, bz + 0.22))
                rh = body + Vector((-0.25, 0.45, 0.15))
        else:
            # FAST 7.5 m/s alternating double-wall elevator/bounce climb (6 rapid hits in ~1.95 seconds!)
            ct = (t - 0.22) / 0.78
            n_hits = 6
            sf = ct * n_hits
            idx = min(n_hits - 1, int(sf))
            u = sf - idx
            push_south = (idx % 2 == 0)

            bx = -72.0 - 0.25 * math.sin(ct * math.pi)
            y_from = -55.75 if push_south else -54.55
            y_to = -54.55 if push_south else -55.75
            by = y_from + (y_to - y_from) * smoothstep(u)
            bz = 3.2 + ct * 14.5 + 0.22 * math.sin(u * math.pi)
            body = Vector((bx, by, bz))
            fwd = Vector((-1.0, 0.0, 0.0))
            yaw = forward_to_rig_yaw(fwd) + (0.16 if push_south else -0.16) * (1.0 - 2.0 * u)

            if push_south:
                # Left hand on south wall (-56.45) pulls hard straight DOWN; right hand reaches across to north wall (-53.85)
                lh = Vector((bx - 0.10, wall_south_y + 0.08, bz + 0.28 - 0.62 * smoothstep(min(1.0, u / 0.48)))) if u < 0.48 \
                    else body + Vector((-0.24, -0.45, -0.10 + 0.30 * (u - 0.48) / 0.52))
                rh = (body + Vector((-0.22, 0.42, 0.10))).lerp(Vector((bx - 0.10, wall_north_y - 0.08, bz + 0.28)), smoothstep(max(0.0, (u - 0.35) / 0.65)))
            else:
                rh = Vector((bx - 0.10, wall_north_y - 0.08, bz + 0.28 - 0.62 * smoothstep(min(1.0, u / 0.48)))) if u < 0.48 \
                    else body + Vector((-0.24, 0.45, -0.10 + 0.30 * (u - 0.48) / 0.52))
                lh = (body + Vector((-0.22, -0.42, 0.10))).lerp(Vector((bx - 0.10, wall_south_y + 0.08, bz + 0.28)), smoothstep(max(0.0, (u - 0.35) / 0.65)))

        set_rig_world_pose(f, body, yaw, 0.42, lh, rh)
        cam_pos = Vector((body.x + 6.2, -55.15, max(3.5, body.z + 1.0)))

    # ── SEGMENT 3 (151..230): WALL RUNNING / LUCIO CLIMB (v3 0:17-0:22) ──
    # Raycast REAL curved Forest pitregularwall at every frame so monkey hugs the rock face with zero clipping!
    elif f <= 230:
        t = (f - 151) / 79.0
        bx = -50.0 + 7.5 * t
        bz = 3.2 + 8.5 * t
        wall_hit, wall_norm = sample_wall_hit(bx, bz, -88.3)
        cyc = t * 2.65 * 4.4  # fast Lucio 4.4 Hz alternating vertical-diagonal wall strokes
        body = wall_hit + wall_norm * (0.58 + 0.04 * math.sin(cyc * math.pi * 2.0))
        wall_along = Vector((wall_norm.y, -wall_norm.x, 0.0)).normalized()
        if wall_along.x < 0:
            wall_along = -wall_along
        fwd = (wall_along * 0.85 - wall_norm * 0.52).normalized()
        yaw = forward_to_rig_yaw(fwd)

        lc = cyc % 1.0
        rc = (cyc + 0.5) % 1.0
        l_on = lc < 0.52
        r_on = rc < 0.52
        lh = wall_hit + wall_norm * (0.08 if l_on else 0.28) + wall_along * (0.24 - (lc / 0.52) * 0.30 if l_on else -0.06 + ((lc - 0.52) / 0.48) * 0.30) + Vector((0, 0, 0.28 - (lc / 0.52) * 0.58 if l_on else -0.30 + ((lc - 0.52) / 0.48) * 0.58))
        rh = wall_hit + wall_norm * (0.08 if r_on else 0.28) + wall_along * (0.04 - (rc / 0.52) * 0.30 if r_on else -0.26 + ((rc - 0.52) / 0.48) * 0.30) + Vector((0, 0, 0.26 - (rc / 0.52) * 0.56 if r_on else -0.30 + ((rc - 0.52) / 0.48) * 0.56))

        set_rig_world_pose(f, body, yaw, 0.35, lh, rh)
        cam_pos = body - wall_along * 3.8 + wall_norm * 4.8 + Vector((0, 0, 0.8))

    # ── SEGMENT 4 (231..310): TREE SCALING (Real SmallTree trunk @ X=-50.4, Y=-50.1) ──
    elif f <= 310:
        t = (f - 231) / 79.0
        tree_x, tree_y = -50.4, -50.1
        bx = tree_x
        by = tree_y - 1.05
        bz = 2.6 + 9.2 * t
        cyc = t * 2.65 * 4.2
        body = Vector((bx, by, bz))
        fwd = Vector((0.0, 1.0, 0.0))  # facing trunk (+Y)
        yaw = forward_to_rig_yaw(fwd)

        lc = cyc % 1.0
        rc = (cyc + 0.5) % 1.0
        l_on = lc < 0.52
        r_on = rc < 0.52
        # Alternating trunk-hug circular pull strokes straight up the bark
        lh = Vector((tree_x - 0.38,
                     tree_y - (0.58 if l_on else 0.78),
                     bz + (0.34 - (lc / 0.52) * 0.66 if l_on else -0.32 + ((lc - 0.52) / 0.48) * 0.66)))
        rh = Vector((tree_x + 0.38,
                     tree_y - (0.58 if r_on else 0.78),
                     bz + (0.34 - (rc / 0.52) * 0.66 if r_on else -0.32 + ((rc - 0.52) / 0.48) * 0.66)))

        set_rig_world_pose(f, body, yaw, 0.55, lh, rh)
        cam_pos = Vector((tree_x + 3.4, tree_y - 4.8, body.z + 0.6))

    # ── SEGMENT 5 (311..390): BRANCHING (Full-arm whip swings, ZERO idle arms!) ──
    else:
        t = (f - 311) / 79.0
        # 4 real canopy branch hops across Forest SmallTrees (X=-52 -> -40, Y=-66 -> -62, Z=6.5..9.8m)
        nodes = [
            Vector((-53.5, -67.5, 6.8)),
            Vector((-49.6, -65.2, 8.1)),
            Vector((-45.4, -67.0, 7.6)),
            Vector((-41.5, -64.6, 9.2)),
            Vector((-37.8, -66.0, 8.6)),
        ]
        n_hops = len(nodes) - 1
        hf = t * n_hops
        hi = min(n_hops - 1, int(hf))
        u = hf - hi
        p0, p1 = nodes[hi], nodes[hi + 1]
        hop_dir = (p1 - p0)
        hop_flat = Vector((hop_dir.x, hop_dir.y, 0.0)).normalized()
        right_v = Vector((hop_flat.y, -hop_flat.x, 0.0))

        # Crisp ballistic arc between branches
        body = p0.lerp(p1, u) + Vector((0.0, 0.0, 1.35 * math.sin(u * math.pi)))
        yaw = forward_to_rig_yaw(hop_flat)
        push_right = (hi % 2 == 0)

        # Full-arm whip push off p0 for u in [0..0.34], wide athletic follow-through & early reach to p1 (ZERO idle!)
        if u < 0.34:
            p = u / 0.34
            push_h = p0 + Vector((0, 0, -0.25)) - hop_flat * (0.45 * p) + right_v * ((0.22 if push_right else -0.22) * (1.0 + 0.4 * p))
            catch_h = body + hop_flat * 0.42 + right_v * (-0.36 if push_right else 0.36) + Vector((0, 0, 0.08 + 0.14 * p))
        else:
            p = (u - 0.34) / 0.66
            # Whipping arm opens wide and flows smoothly forward (never tucks to chest!)
            whip_out = body - hop_flat * 0.25 + right_v * (0.58 if push_right else -0.58) + Vector((0, 0, -0.22))
            ready_wide = body + hop_flat * 0.36 + right_v * (0.38 if push_right else -0.38) + Vector((0, 0, -0.05))
            push_h = whip_out.lerp(ready_wide, smoothstep(p))
            # Receiving arm leads early and commits decisively onto the TOP of p1!
            air_lead = body + hop_flat * 0.45 + right_v * (-0.38 if push_right else 0.38) + Vector((0, 0, 0.18))
            land_top = p1 + Vector((0, 0, 0.05))
            catch_h = air_lead.lerp(land_top, smoothstep(p))

        lh, rh = (catch_h, push_h) if push_right else (push_h, catch_h)
        set_rig_world_pose(f, body, yaw, 0.12, lh, rh)
        cam_pos = body - hop_flat * 5.2 + right_v * 1.8 + Vector((0, 0, 1.6))

    # Keyframe smooth chase camera
    cam.location = cam_pos
    look_vec = (body + Vector((0, 0, 0.25))) - cam_pos
    cam.rotation_mode = "QUATERNION"
    cam.rotation_quaternion = look_vec.normalized().to_track_quat("-Z", "Y")
    cam.keyframe_insert(data_path="location", frame=f)
    cam.keyframe_insert(data_path="rotation_quaternion", frame=f)

bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
print("SAVED_BLEND:", BLEND_OUT)
bpy.ops.render.render(animation=True)
print("RENDER_DONE:", FRAMES_DIR)
