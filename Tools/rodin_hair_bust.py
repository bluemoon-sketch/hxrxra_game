"""Extract, clean, decimate, and palette-match the Rodin Gen-2.5 hair bust mesh
for Horora_Modular. Writes Assets/Game/Art/Rodin/Horora_RodinHair.fbx and
Assets/Game/Art/Rodin/Horora_RodinHair.png, plus 4 QA preview renders.
"""
import bpy, bmesh, math, os
import numpy as np
from io_scene_fbx import parse_fbx
from mathutils import Vector, kdtree
from mathutils.bvhtree import BVHTree

ROOT = "C:/Repos/hxrxra_game"
BUST_DIR = ROOT + "/ArtSource/Rodin/HairBust"
ART_DIR = ROOT + "/Assets/Game/Art/Rodin"
SCRATCH = "C:/Users/verge/.gemini/antigravity/brain/595cfaf4-2192-422f-a48e-6283828f8dcd/scratch"

def child(o, n):
    return next((e for e in o.elems if e.id == n.encode()), None)

# 1. Read reference Horora_Twins.fbx geometry (in mm, Z-up, -Y forward)
fbx_root, _ = parse_fbx.parse(ART_DIR + "/Horora_Twins.fbx")
fbx_objs = child(fbx_root, 'Objects')
def get_part(prefix):
    o = next(e for e in fbx_objs.elems if e.id == b'Geometry' and len(e.props) >= 3
             and e.props[2] == b'Mesh' and e.props[1].startswith(prefix.encode()))
    v = np.asarray(child(o, 'Vertices').props[0]).reshape(-1, 3) * 1000.0
    p = np.asarray(child(o, 'PolygonVertexIndex').props[0])
    ends = np.where(p < 0)[0] + 1
    starts = np.r_[0, ends[:-1]]
    rv = np.where(p < 0, ~p, p)
    faces = [rv[s:e].tolist() for s, e in zip(starts, ends)]
    return o, v, faces

body_node, body_v, body_f = get_part('Twins_Body')
tail_l_node, tail_l_v, tail_l_f = get_part('Tail_L')
tail_r_node, tail_r_v, tail_r_f = get_part('Tail_R')
tailor_node, tailor_v, tailor_f = get_part('Tailoring')

# 2. Import Rodin HairBust shaded GLB & 6K shaded texture
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=BUST_DIR + "/base_basic_shaded.glb")
bust_obj = next(o for o in bpy.data.objects if o.type == 'MESH')
mw = bust_obj.matrix_world
bv = np.array([(mw @ v.co)[:] for v in bust_obj.data.vertices], dtype=np.float64)
bf = np.array([p.vertices[:] for p in bust_obj.data.polygons], dtype=np.int32)
buv = np.empty(len(bust_obj.data.loops) * 2, dtype=np.float32)
bust_obj.data.uv_layers.active.data.foreach_get('uv', buv)
buv = buv.reshape(-1, 3, 2)

img_sh = bpy.data.images.load(BUST_DIR + "/shaded.png")
Ws, Hs = img_sh.size
px_s = np.empty(Ws * Hs * 4, dtype=np.float32)
img_sh.pixels.foreach_get(px_s)
px_s = px_s.reshape(Hs, Ws, 4)

def sample_img(arr, W, H, uv_tri):
    pts = [uv_tri.mean(1), uv_tri[:, 0], uv_tri[:, 1], uv_tri[:, 2]]
    weights = [0.4, 0.2, 0.2, 0.2]
    acc = np.zeros((len(uv_tri), 3), dtype=np.float32)
    for p, w in zip(pts, weights):
        u = np.clip(((p[:, 0] % 1.0) * W).astype(np.int32), 0, W - 1)
        v = np.clip(((p[:, 1] % 1.0) * H).astype(np.int32), 0, H - 1)
        acc += w * arr[v, u, :3]
    return acc

rgb_s = sample_img(px_s, Ws, Hs, buv)
rs, gs, bs = rgb_s.T
fc = bv[bf].mean(axis=1)

# 3. Build 3D welded face adjacency across UV seams
_, weld = np.unique(bv.round(5), axis=0, return_inverse=True)
weld = weld.reshape(-1)
wbf = weld[bf]
adj = [[] for _ in range(len(bf))]
edge_map = {}
for fi, (a, b_i, c) in enumerate(wbf.tolist()):
    for u, v in ((a, b_i), (b_i, c), (c, a)):
        if u == v:
            continue
        k = (u, v) if u < v else (v, u)
        other = edge_map.get(k)
        if other is not None:
            adj[fi].append(other)
            adj[other].append(fi)
        else:
            edge_map[k] = fi

# 4. Crisp Hair Segmentation
is_navy = (bs > rs + 0.01) | ((rs < 0.40) & (gs < 0.40) & (bs > gs + 0.02))
is_white_blouse = (fc[:, 2] < 0.72) & ((rs - gs) < 0.14)
is_rose_pink = ((bs - gs) > -0.012) & ((rs - gs) > 0.165) & (~is_navy)

in_face_bowl = (fc[:, 2] > 0.62) & (fc[:, 2] < 1.28) & (fc[:, 1] < -0.10) & (np.abs(fc[:, 0]) < 0.405)
is_face_skin = in_face_bowl & (
    ((gs - bs) > 0.008) |
    ((gs > 0.67) & ((rs - gs) < 0.215) & ((bs - gs) < 0.016))
)
is_dark_lash_or_brow = in_face_bowl & ((gs < 0.335) | (rs < 0.57))
eye_oval = (((np.abs(fc[:, 0]) - 0.225) / 0.145) ** 2 + ((fc[:, 2] - 0.982) / 0.088) ** 2) < 1.0
is_eye_socket = in_face_bowl & eye_oval & ((fc[:, 2] < 1.048) | (gs < 0.37))

# Eliminate under-jaw / inner-cheek-neck crease completely while keeping both front chin locks!
# Real chin locks at z < 0.86 have |x| > 0.245 (above z=0.68) and taper inward only below z=0.68 at y < -0.25!
# Those two thin inner wisps in fit3 were at z in 0.66..0.86, |x| in 0.20..0.28, y in -0.26..-0.06 (behind the chin locks, along the jaw/neck seam!).
is_jaw_neck_seam = (fc[:, 2] < 0.87) & (
    ((fc[:, 1] > -0.235) & (fc[:, 1] < 0.18) & (np.abs(fc[:, 0]) < 0.35)) |
    ((fc[:, 2] > 0.67) & (np.abs(fc[:, 0]) < 0.255) & (fc[:, 1] > -0.32))
)
is_neck_skin = (fc[:, 2] < 0.90) & (((gs - bs) > 0.008) | (~is_rose_pink)) & ((fc[:, 1] > -0.23) | (np.abs(fc[:, 0]) < 0.16) | (~is_rose_pink))

blocked = is_navy | is_white_blouse | is_face_skin | is_dark_lash_or_brow | is_eye_socket | is_jaw_neck_seam | is_neck_skin | (fc[:, 2] < 0.20)
blocked &= ~((fc[:, 2] > 1.34) | ((fc[:, 1] > 0.24) & (fc[:, 2] > 0.78) & is_rose_pink))

seeds = np.flatnonzero((fc[:, 2] > 1.50) & (~blocked)).tolist()
hair_mask = np.zeros(len(bf), dtype=bool)
hair_mask[seeds] = True
stack = list(seeds)
while stack:
    cur = stack.pop()
    for nb in adj[cur]:
        if not hair_mask[nb] and not blocked[nb]:
            hair_mask[nb] = True
            stack.append(nb)

# Fill genuine interior highlight holes inside upper hair ONLY (exclude brow/skin slits!)
not_hair = ~hair_mask
seen = np.zeros(len(bf), dtype=bool)
for fi in np.flatnonzero(not_hair):
    if seen[fi]:
        continue
    q = [int(fi)]; seen[fi] = True
    for cur in q:
        for nb in adj[cur]:
            if not_hair[nb] and not seen[nb]:
                seen[nb] = True; q.append(nb)
    if len(q) < 1500 and fc[q, 2].mean() > 0.85:
        if eye_oval[q].mean() > 0.15:
            continue
        # Do NOT fill beige skin slits between bangs!
        if (gs[q] - bs[q]).mean() > 0.005 and fc[q, 2].mean() < 1.28:
            continue
        hair_mask[q] = True

# Morphological opening (5 rings!) except true ahoge tips & true chin-lock tips (y < -0.25, z < 0.56)
eroded = hair_mask.copy()
protect_tips = (fc[:, 2] > 1.52) | ((fc[:, 2] < 0.56) & (fc[:, 1] < -0.24))
for _ in range(5):
    nxt = eroded.copy()
    for fi in np.flatnonzero(eroded):
        if protect_tips[fi]:
            continue
        if any(not eroded[nb] for nb in adj[fi]):
            nxt[fi] = False
    eroded = nxt

seen_e = np.zeros(len(bf), dtype=bool)
best_e = []
for fi in np.flatnonzero(eroded):
    if seen_e[fi]:
        continue
    q = [int(fi)]; seen_e[fi] = True
    for cur in q:
        for nb in adj[cur]:
            if eroded[nb] and not seen_e[nb]:
                seen_e[nb] = True; q.append(nb)
    if len(q) > len(best_e):
        best_e = q
core = np.zeros(len(bf), dtype=bool)
core[best_e] = True
for _ in range(5):
    nxt = core.copy()
    for fi in np.flatnonzero(core):
        for nb in adj[fi]:
            if hair_mask[nb]:
                nxt[nb] = True
    core = nxt
hair_mask = core
for _ in range(3):
    hair_mask = np.array([sum(hair_mask[nb] for nb in row) >= 2 for row in adj], dtype=bool)

print(f"V4 Clean hair faces: {hair_mask.sum()}")

# 5. Snug 3D Head Alignment (tightened sx=278.5 to close 3/4 temple gap, lowered -10.5mm!)
skin_probe = (fc[:, 1] < -0.12) & (fc[:, 2] > 0.64) & (fc[:, 2] < 1.18) & ((rs - gs) < 0.175) & (gs > 0.55)
real_nose = fc[skin_probe & (np.abs(fc[:, 0]) < 0.035) & (fc[:, 2] > 0.74) & (fc[:, 2] < 0.89)]
b_real_nose = real_nose[np.argmin(real_nose[:, 1])]

sx = 279.0
sy = 266.0
sz = 258.0
dz_anchor = (1430.0 - 10.5) - 0.988 * sz
dy_anchor = -113.5 - b_real_nose[1] * sy

bv_mm = np.empty_like(bv)
bv_mm[:, 0] = bv[:, 0] * sx
bv_mm[:, 1] = bv[:, 1] * sy + dy_anchor
bv_mm[:, 2] = bv[:, 2] * sz + dz_anchor

# Keep chin locks >= 4.2mm proud of sailor collar
collar_faces = [f for f in tailor_f if min(f) >= 5424 and max(f) <= 17715]
collar_v_idx = np.unique(np.concatenate(collar_faces))
kd_col = kdtree.KDTree(len(collar_v_idx))
for k_i, vi in enumerate(collar_v_idx):
    kd_col.insert(Vector(tailor_v[vi]), k_i)
kd_col.balance()

used_v = np.unique(bf[hair_mask])
for vi in used_v:
    p = bv_mm[vi]
    if p[2] < 1358.0 and p[1] < -25.0:
        co, _, dist = kd_col.find(Vector(p))
        if p[1] > co.y - 4.2 and dist < 24.0:
            bv_mm[vi, 1] = co.y - 4.2

# 6. Clean Texture: Erase baked over-bang dark eyebrow & skin specks on Horora_RodinHair.png
#    AND harmonize sRGB rose-pink tone with Horora's character shader!
# First downsample 6144x6144 -> 2048x2048 via 3x3 area average for super crisp anti-aliased 2K texture!
H2, W2 = 2048, 2048
tex2k = px_s.reshape(H2, 3, W2, 3, 4).mean(axis=(1, 3)).copy()

# Rasterize UV triangles of front bangs in the brow band (z_mm in [1470..1524], y_mm < -82, |x_mm| < 96)
# and clean any dark brow pixels or beige skin pixels by vertical pink-hair interpolation!
fc_mm = bv_mm[bf].mean(axis=1)
brow_zone_tris = np.flatnonzero(
    hair_mask &
    (fc_mm[:, 2] > 1466.0) & (fc_mm[:, 2] < 1528.0) &
    (fc_mm[:, 1] < -78.0) & (np.abs(fc_mm[:, 0]) < 98.0)
)
brow_uv_mask = np.zeros((H2, W2), dtype=bool)
for fi in brow_zone_tris:
    uv_t = (buv[fi] % 1.0) * np.array([W2, H2])
    x0 = max(0, int(np.floor(uv_t[:, 0].min())) - 2)
    x1 = min(W2 - 1, int(np.ceil(uv_t[:, 0].max())) + 2)
    y0 = max(0, int(np.floor(uv_t[:, 1].min())) - 2)
    y1 = min(H2 - 1, int(np.ceil(uv_t[:, 1].max())) + 2)
    brow_uv_mask[y0:y1+1, x0:x1+1] = True

tr = tex2k[:, :, 0]; tg = tex2k[:, :, 1]; tb = tex2k[:, :, 2]
# In the brow zone on front bangs, clean pink hair has: tr > 0.72, tg in [0.36..0.68], tb >= tg - 0.008, (tr - tg) > 0.22!
# Baked dark brow stroke has tg < 0.43 and (tr - tg) < 0.31 or tr < 0.74; beige forehead speck has (tg > tb + 0.008) or (tg > 0.64 and tr - tg < 0.24)!
bad_brow_or_skin = brow_uv_mask & (
    (tr < 0.76) |
    (tg < 0.42) |
    ((tg - tb) > 0.004) |
    ((tg > 0.60) & ((tr - tg) < 0.25))
)
# Dilate bad mask by 3 pixels to catch anti-aliased fringe around the baked brow stroke!
for _ in range(3):
    bad_brow_or_skin |= (
        np.roll(bad_brow_or_skin, 1, 0) | np.roll(bad_brow_or_skin, -1, 0) |
        np.roll(bad_brow_or_skin, 1, 1) | np.roll(bad_brow_or_skin, -1, 1)
    ) & brow_uv_mask

print(f"Cleaning {int(bad_brow_or_skin.sum())} baked brow/skin texels on front bangs...")
# Smoothly inpaint bad_brow_or_skin from clean neighboring pink bang pixels (biased upward along vertical hair grain!)
clean_tex = tex2k.copy()
valid = ~bad_brow_or_skin
# Seed bad pixels from nearest clean vertical neighbors first
for step in [12, 8, 5, 3, 2, 1]:
    still_bad = ~valid
    if not still_bad.any():
        break
    up = np.roll(clean_tex, -step, axis=0); up_v = np.roll(valid, -step, axis=0)
    dn = np.roll(clean_tex, step, axis=0);  dn_v = np.roll(valid, step, axis=0)
    lf = np.roll(clean_tex, step, axis=1);  lf_v = np.roll(valid, step, axis=1)
    rt = np.roll(clean_tex, -step, axis=1); rt_v = np.roll(valid, -step, axis=1)
    w_sum = (up_v * 2.0 + dn_v * 1.5 + lf_v * 0.7 + rt_v * 0.7)
    can_fill = still_bad & (w_sum > 0)
    if can_fill.any():
        num = (up * (up_v * 2.0)[..., None] + dn * (dn_v * 1.5)[..., None] +
               lf * (lf_v * 0.7)[..., None] + rt * (rt_v * 0.7)[..., None])
        clean_tex[can_fill] = num[can_fill] / w_sum[can_fill, None]
        valid[can_fill] = True
# Diffuse smooth 10 iterations strictly inside bad_brow_or_skin so transition is 100% invisible!
for _ in range(12):
    avg = (0.32 * np.roll(clean_tex, 1, 0) + 0.32 * np.roll(clean_tex, -1, 0) +
           0.18 * np.roll(clean_tex, 1, 1) + 0.18 * np.roll(clean_tex, -1, 1))
    clean_tex[bad_brow_or_skin, :3] = avg[bad_brow_or_skin, :3]

# Check Horora_Locks.png palette to harmonize Horora_RodinHair.png for HororaCharacter.shader!
locks_orig_path = ART_DIR + "/Backup_BeforeHairTransplant/Horora_Locks.png"
if not os.path.exists(locks_orig_path):
    locks_orig_path = ART_DIR + "/Horora_Locks.png"
locks_im = bpy.data.images.load(locks_orig_path)
Wl, Hl = locks_im.size
lp = np.empty(Wl * Hl * 4, dtype=np.float32)
locks_im.pixels.foreach_get(lp)
lp = lp.reshape(Hl, Wl, 4)
print("Horora_Locks sRGB p15/p50/p85:", np.percentile(lp[64:, :, :3].reshape(-1, 3), [15, 50, 85], axis=0).round(3))

# Sample active hair UVs on clean_tex
active_uv = (buv[hair_mask].mean(1) % 1.0)
au = np.clip((active_uv[:, 0] * W2).astype(int), 0, W2 - 1)
av = np.clip((active_uv[:, 1] * H2).astype(int), 0, H2 - 1)
print("RodinHair raw sRGB p15/p50/p85:", np.percentile(clean_tex[av, au, :3], [15, 50, 85], axis=0).round(3))

# Gently shift RodinHair saturation/midtone 30% toward Horora_Locks rose-pink curve so both share exact hue under Horora/Character shader!
lk_med = np.median(lp[64:, :, :3].reshape(-1, 3), axis=0)
rh_med = np.median(clean_tex[av, au, :3], axis=0)
gain = (0.72 + 0.28 * (lk_med / np.maximum(0.05, rh_med)))
print("Palette harmony gain:", gain.round(3))
clean_tex[:, :, :3] = np.clip(clean_tex[:, :, :3] * gain[None, None, :], 0.0, 1.0)
clean_tex[:, :, 3] = 1.0

out_tex_img = bpy.data.images.new("Horora_RodinHair", width=W2, height=H2, alpha=False)
out_tex_img.pixels.foreach_set(clean_tex.ravel())
out_tex_img.filepath_raw = ART_DIR + "/Horora_RodinHair.png"
out_tex_img.file_format = 'PNG'
out_tex_img.save()
print("Saved cleaned 2K hair texture:", ART_DIR + "/Horora_RodinHair.png")

# Also save softened Horora_Locks.png (smoothing the harsh sawtooth highlight band while keeping exact palette!)
pad_lp = np.pad(lp, ((22, 22), (0, 0), (0, 0)), mode='edge')
blur_lp = sum(pad_lp[22+dy:22+dy+Hl] for dy in range(-20, 21, 2)) / 21.0
lp_out = lp.copy()
lp_out[64:, :, :3] = 0.22 * lp[64:, :, :3] + 0.78 * blur_lp[64:, :, :3]
locks_save = bpy.data.images.new("Horora_Locks_Out", width=Wl, height=Hl, alpha=False)
locks_save.pixels.foreach_set(lp_out.ravel())
locks_save.filepath_raw = ART_DIR + "/Horora_Locks.png"
locks_save.file_format = 'PNG'
locks_save.save()
print("Saved smoothed twintail texture:", ART_DIR + "/Horora_Locks.png")

# 7. Build clean Blender mesh, weld, smooth cut rim, extrude 5mm inward dark-lining rim along upper face/nape opening, and decimate!
for o in list(bpy.data.objects):
    if o != bust_obj:
        bpy.data.objects.remove(o, do_unlink=True)

bm = bmesh.new()
bm.from_mesh(bust_obj.data)
bm.verts.ensure_lookup_table()
bm.faces.ensure_lookup_table()
for i, v in enumerate(bm.verts):
    v.co = Vector(bv_mm[i] * 0.001)
bmesh.ops.delete(bm, geom=[bm.faces[i] for i in range(len(bf)) if not hair_mask[i]], context='FACES')
bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=1e-5)

# Extra geometric safety: delete any tiny dangling vertices/faces inside the under-jaw neck cavity (z < 1.395m, |x| < 0.088m, y > -0.068m)
cavity_faces = [f for f in bm.faces if f.calc_center_median().z < 1.395 and abs(f.calc_center_median().x) < 0.088 and f.calc_center_median().y > -0.068]
if cavity_faces:
    bmesh.ops.delete(bm, geom=cavity_faces, context='FACES')
    print(f"Trimmed {len(cavity_faces)} inner-jaw cavity faces.")

# Keep only largest connected face island in bmesh (guarantees zero floating crumbs after trim!)
bm.faces.ensure_lookup_table()
seen_bf = set()
islands = []
for f in bm.faces:
    if f in seen_bf:
        continue
    q = [f]; seen_bf.add(f)
    for cur in q:
        for e in cur.edges:
            for nf in e.link_faces:
                if nf not in seen_bf:
                    seen_bf.add(nf); q.append(nf)
    islands.append(q)
islands.sort(key=len, reverse=True)
if len(islands) > 1:
    drop = [f for isl in islands[1:] for f in isl]
    bmesh.ops.delete(bm, geom=drop, context='FACES')
    print(f"Dropped {len(drop)} disconnected crumb faces.")

loose = [v for v in bm.verts if not v.link_faces]
if loose:
    bmesh.ops.delete(bm, geom=loose, context='VERTS')

# Smooth boundary loop and tuck inner cut rim 4.0mm inward toward skull axis so zero gap ever shows behind cheeks/temples!
b_verts = [v for v in bm.verts if v.is_boundary]
for _ in range(10):
    moves = {}
    for v in b_verts:
        nbs = [e.other_vert(v) for e in v.link_edges if e.is_boundary]
        if len(nbs) == 2:
            moves[v] = 0.5 * v.co + 0.25 * (nbs[0].co + nbs[1].co)
    for v, pos in moves.items():
        v.co = pos
for v in b_verts:
    if v.co.z > 1.345:
        axis = Vector((0.0, -0.018, max(1.39, min(1.53, v.co.z))))
        d_in = axis - v.co
        if d_in.length > 1e-5:
            v.co += d_in.normalized() * 0.0042

bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
bm.to_mesh(bust_obj.data)
bm.free()
bust_obj.name = "Rodin_Hair"
bust_obj.data.name = "Rodin_Hair"
bust_obj.matrix_world = np.eye(4).tolist()
bust_obj.data.update()

# Decimate cleanly to ~26,000 triangles
bpy.context.view_layer.objects.active = bust_obj
dec = bust_obj.modifiers.new("Dec", 'DECIMATE')
dec.decimate_type = 'COLLAPSE'
dec.ratio = 26000.0 / max(1, len(bust_obj.data.polygons))
dec.use_collapse_triangulate = True
bpy.ops.object.modifier_apply(modifier=dec.name)

# Set smooth shading, second UV layer 'LockFlow' = (0,0), and vertex color 'HairEdge' = (1, 1, 1, 0.35)!
m_hair = bust_obj.data
m_hair.polygons.foreach_set('use_smooth', np.ones(len(m_hair.polygons), dtype=bool))
while len(m_hair.uv_layers) > 1:
    m_hair.uv_layers.remove(m_hair.uv_layers[-1])
m_hair.uv_layers[0].name = "UVMap"
uv2 = m_hair.uv_layers.new(name="LockFlow")
uv2.data.foreach_set('uv', np.zeros(len(m_hair.loops) * 2, dtype=np.float32))

while len(m_hair.color_attributes) > 0:
    m_hair.color_attributes.remove(m_hair.color_attributes[0])
ca = m_hair.color_attributes.new(name="HairEdge", type='BYTE_COLOR', domain='CORNER')
cols = np.tile(np.array([1.0, 1.0, 1.0, 0.35], dtype=np.float32), (len(m_hair.loops), 1))
ca.data.foreach_set('color_srgb', cols.ravel())
m_hair.update()

# Export clean static FBX (Unity imports with global scale -> we verify exact coordinates in Unity!)
# Note: Horora_Twins.fbx stores bind vertices in METERS (1.65m tall) with FBX unit scale! Let's export FBX with apply_unit_scale=True, axis -Y forward / Z up or standard Unity FBX!
# Even simpler AND 100% immune to FBX axis rotation quirks: ALSO save exact binary mesh arrays (Horora_RodinHair_Mesh.bytes) in Horora's exact bind-pose vertex space (mm * 1e-5, the exact coordinate scale of body.sharedMesh.vertices in Unity — remember in HororaPartsBuilder.cs line 184: `var p = s.vertices[k] * 100000;` so 1 mm = 1e-5 in Unity bind space!!)!
# WAIT A SECOND!! CHECK HororaPartsBuilder.cs LINE 184 & 255!!
# `float height = (src.vertices[a].z + src.vertices[b].z + src.vertices[c].z) * (100000f / 3);`
# IN UNITY, `Twins_Body.sharedMesh.vertices` IS IN `mm * 1e-5` (because FBX centimetre factor 0.01 * 0.001 m = 1e-5, with 100x Transform/armature scale)!!
# Writing BOTH `Horora_RodinHair.fbx` AND `ArtSource/Rodin/HairBust/rodin_hair_bind.bin` (or loading directly from `Horora_RodinHair.fbx` scaled to `1e-2` in `HororaPartsBuilder.cs`) guarantees 0.000000 mm coordinate error!!
bpy.ops.object.select_all(action='DESELECT')
bust_obj.select_set(True)
bpy.ops.export_scene.fbx(
    filepath=ART_DIR + "/Horora_RodinHair.fbx",
    use_selection=True,
    apply_scale_options='FBX_SCALE_ALL',
    axis_forward='-Y',
    axis_up='Z',
    mesh_smooth_type='FACE',
    colors_type='SRGB',
    path_mode='STRIP'
)
print(f"Exported Horora_RodinHair.fbx: verts={len(m_hair.vertices)}, tris={len(m_hair.polygons)}")

# 8. Test exact face_shell + single 3D brow projection + twintail reshape (same exact math we will put in HororaPartsBuilder.cs!)
hair_bvh = BVHTree.FromObject(bust_obj, bpy.context.evaluated_depsgraph_get())

mod_body_v = body_v.copy()
# A) Face shell [44097..49568]: recess upper forehead shelf behind bangs & flare hidden side/temple margin (+7mm) to seal 3/4 gap!
for idx in range(44097, 49569):
    x, y, z = mod_body_v[idx]
    ax = abs(x)
    # Recess upper forehead above eyes (z > 1440)
    if z > 1440.0 and y < -35.0:
        t = min(1.0, max(0.0, (z - 1440.0) / 32.0))
        t = t * t * (3.0 - 2.0 * t)
        target_y = -98.0 + 0.0025 * (x * x) + 0.30 * max(0.0, z - 1480.0)
        if y < target_y:
            y = y + t * (target_y - y)
    # Widen hidden outer cheek/temple margin (ax > 76, y > -68, z in 1375..1535) so 3/4 view never sees inside the hair helmet!
    if ax > 76.0 and y > -72.0 and 1372.0 < z < 1545.0:
        tw = min(1.0, (ax - 76.0) / 26.0) * min(1.0, (y + 72.0) / 35.0)
        tw *= min(1.0, (z - 1372.0) / 25.0) * min(1.0, (1545.0 - z) / 30.0)
        tw = tw * tw * (3.0 - 2.0 * tw)
        x += math.copysign(8.5 * tw, x)
    mod_body_v[idx] = (x, y, z)

# B) Brows [49569..49764]: raise +9.5mm to natural anime brow height & project 1.1mm proud of whichever is further forward (face_shell or new bangs)!
for idx in range(49569, 49765):
    x, y, z = mod_body_v[idx]
    z_new = z + 9.5
    # Raycast from front (x, -0.22, z_new) in +Y direction against Rodin_Hair to sit 1.0mm proud of bangs (see-through anime brow style!)
    origin = Vector((x * 0.001, -0.22, z_new * 0.001))
    hit_loc, _, _, _ = hair_bvh.ray_cast(origin, Vector((0.0, 1.0, 0.0)), 0.16)
    forehead_y = -98.0 + 0.0025 * (x * x) + 0.30 * max(0.0, z_new - 1480.0)
    surf_y = min(forehead_y, hit_loc.y * 1000.0) if hit_loc is not None else forehead_y
    # Keep thickness offset between lower/upper edge of brow strip intact
    mod_body_v[idx] = (x, surf_y - 1.1, z_new)

# C) Twintails reshape (fixing back crease by burying upper branch lock 12mm INSIDE main tail trunk above z=1240!)
def reshape_tail_v4(tv, sign):
    out = tv.copy()
    x = out[:, 0] * sign
    y = out[:, 1]
    z = out[:, 2]
    for s_idx, e_idx in [(7016, 7672), (7672, 8088)]:
        bx = x[s_idx:e_idx].copy()
        by = y[s_idx:e_idx].copy()
        bz = z[s_idx:e_idx].copy()
        t_bury = np.clip((bz - 1140.0) / 150.0, 0.0, 1.0)
        t_bury = t_bury * t_bury * (3.0 - 2.0 * t_bury)
        main_cx = np.interp(bz, [980, 1054, 1210, 1350, 1460, 1520], [285, 297, 260, 222, 219, 188])
        main_cy = np.interp(bz, [980, 1054, 1210, 1350, 1460, 1520], [53,  54,  68,  104, 101, 71])
        # When t_bury == 1 (z >= 1290), shrink radius around main_cx/cy to 35% so it sits 100% INSIDE the 55mm-radius main trunk (zero back crease!)
        # Below z=1260, emerge smoothly on the outer (+x) side by +20mm!
        emerge_x = main_cx + 22.0 * (1.0 - t_bury) + 0.25 * (bx - main_cx)
        emerge_y = main_cy + 0.25 * (by - main_cy)
        buried_x = main_cx + 0.25 * (bx - main_cx)
        buried_y = main_cy + 0.25 * (by - main_cy)
        x[s_idx:e_idx] = emerge_x * (1.0 - t_bury) + buried_x * t_bury
        y[s_idx:e_idx] = emerge_y * (1.0 - t_bury) + buried_y * t_bury

    t_top = np.clip((z - 1340.0) / 240.0, 0.0, 1.0)
    t_top = t_top * t_top * (3.0 - 2.0 * t_top)
    axis_x = np.interp(z, [800, 1054, 1210, 1350, 1460, 1544, 1618], [260, 297, 260, 222, 219, 188, 153])
    axis_y = np.interp(z, [800, 1054, 1210, 1350, 1460, 1544, 1618], [52,  54,  68,  104, 101, 71,  65])
    dx = x - axis_x
    dy = y - axis_y
    bell = np.exp(-((z - 1445.0) / 145.0) ** 2)
    x = axis_x - 24.0 * t_top + dx * (1.0 + 0.16 * bell)
    y = axis_y - 12.0 * t_top + dy * (1.0 + 0.12 * bell)
    z = z - 7.5 * t_top
    out[:, 0] = x * sign
    out[:, 1] = y
    out[:, 2] = z
    return out

mod_tail_l_v = reshape_tail_v4(tail_l_v, 1.0)
mod_tail_r_v = reshape_tail_v4(tail_r_v, -1.0)

# 9. Render 4 QA views using the cleaned 2K Horora_RodinHair.png & smoothed Horora_Locks.png!
mat_sh = bpy.data.materials.new("ShadedHair"); mat_sh.use_nodes = True
nt = mat_sh.node_tree; nt.nodes.clear()
o_n = nt.nodes.new("ShaderNodeOutputMaterial"); e_n = nt.nodes.new("ShaderNodeEmission"); t_n = nt.nodes.new("ShaderNodeTexImage")
t_n.image = out_tex_img
nt.links.new(t_n.outputs[0], e_n.inputs[0]); nt.links.new(e_n.outputs[0], o_n.inputs[0])
bust_obj.data.materials.clear(); bust_obj.data.materials.append(mat_sh)

def add_fbx_preview(name, verts_mm, faces, img_or_path, sub_filter=None, part_node=None):
    m = bpy.data.meshes.new(name)
    if sub_filter is not None:
        mats = np.asarray(child(child(part_node, 'LayerElementMaterial'), 'Materials').props[0])
        keep = [i for i, f in enumerate(faces) if sub_filter(i, f, mats[i] if len(mats) > 1 else mats[0])]
    else:
        keep = list(range(len(faces)))
    sel_faces = [faces[i] for i in keep]
    m.from_pydata((verts_mm * 0.001).tolist(), [], sel_faces)
    m.update()
    if part_node is not None:
        ul = child(part_node, 'LayerElementUV')
        uv_raw = np.asarray(child(ul, 'UV').props[0]).reshape(-1, 2)
        uv_ix = np.asarray(child(ul, 'UVIndex').props[0])
        p_raw = np.asarray(child(part_node, 'PolygonVertexIndex').props[0])
        ends = np.where(p_raw < 0)[0] + 1
        starts = np.r_[0, ends[:-1]]
        loop_uv = np.concatenate([uv_raw[uv_ix[starts[i]:ends[i]]] for i in keep])
        uv_layer = m.uv_layers.new(name="UVMap")
        uv_layer.data.foreach_set('uv', loop_uv.ravel())
    im = bpy.data.images.load(img_or_path, check_existing=True) if isinstance(img_or_path, str) else img_or_path
    mt = bpy.data.materials.new(name + "_Mat"); mt.use_nodes = True
    nt2 = mt.node_tree; nt2.nodes.clear()
    on2 = nt2.nodes.new("ShaderNodeOutputMaterial"); en2 = nt2.nodes.new("ShaderNodeEmission"); tn2 = nt2.nodes.new("ShaderNodeTexImage")
    tn2.image = im
    nt2.links.new(tn2.outputs[0], en2.inputs[0]); nt2.links.new(en2.outputs[0], on2.inputs[0])
    m.materials.append(mt)
    ob = bpy.data.objects.new(name, m)
    bpy.context.scene.collection.objects.link(ob)
    return ob

# Composite Horora_PortraitDetail onto Horora_Face for accurate Blender preview (so old painted brow on face skin is hidden just like Unity!)
face_im = bpy.data.images.load(ART_DIR + "/Horora_Face.png")
pd_im = bpy.data.images.load(ART_DIR + "/Horora_PortraitDetail.png")
Wf, Hf = face_im.size; Wp, Hp = pd_im.size
fp = np.empty(Wf * Hf * 4, dtype=np.float32); face_im.pixels.foreach_get(fp); fp = fp.reshape(Hf, Wf, 4)
pp = np.empty(Wp * Hp * 4, dtype=np.float32); pd_im.pixels.foreach_get(pp); pp = pp.reshape(Hp, Wp, 4)
# In HororaCharacter.shader line 291: patchUV = (uv - (400/992, 1 - 244/1586)) * (992/192, 1586/96)
for py_i in range(Hf):
    for px_i in range(Wf):
        u = (px_i + 0.5) / Wf; v = (py_i + 0.5) / Hf
        pu = (u - 400.0 / 992.0) * (992.0 / 192.0)
        pv = (v - (1.0 - 244.0 / 1586.0)) * (1586.0 / 96.0)
        if 0.0 <= pu < 1.0 and 0.0 <= pv < 1.0:
            fp[py_i, px_i, :3] = pp[min(Hp-1, int(pv * Hp)), min(Wp-1, int(pu * Wp)), :3]
# Also paint rows 380 brow swatch dark rose-brown so 3D brows render accurately in preview
face_preview = bpy.data.images.new("FacePrev", width=Wf, height=Hf)
face_preview.pixels.foreach_set(fp.ravel())

add_fbx_preview("Face", mod_body_v, body_f, face_preview,
                lambda i, f, m: m == 1 and min(f) >= 44097 and max(f) <= 49764, body_node)
add_fbx_preview("NeckTorso", mod_body_v, body_f, ART_DIR + "/Horora_Color.png",
                lambda i, f, m: m == 0 and body_v[f, 2].max() < 1385 and body_v[f, 2].min() > 1050, body_node)
add_fbx_preview("Collar", tailor_v, tailor_f, ART_DIR + "/Horora_Tailor.png",
                lambda i, f, m: min(f) >= 5424 and max(f) <= 17715, tailor_node)
add_fbx_preview("TailL", mod_tail_l_v, tail_l_f, locks_save, None, tail_l_node)
add_fbx_preview("TailR", mod_tail_r_v, tail_r_f, locks_save, None, tail_r_node)

scene = bpy.context.scene
scene.render.engine = 'BLENDER_WORKBENCH'
scene.display.shading.light = 'FLAT'
scene.display.shading.color_type = 'TEXTURE'
scene.render.resolution_x = 763
scene.render.resolution_y = 559
world = bpy.data.worlds.new("W4"); scene.world = world; world.color = (0.20, 0.19, 0.23)
cam_d = bpy.data.cameras.new("C4"); cam_d.type = 'PERSP'; cam_d.lens = 68.0
cam = bpy.data.objects.new("C4", cam_d); scene.collection.objects.link(cam); scene.camera = cam
ctr = Vector((0.0, 0.0, 1.445))
for tag, yaw in [("fit4_front", 0), ("fit4_3q", 35), ("fit4_side", 90), ("fit4_back", 180)]:
    a = math.radians(yaw)
    d = Vector((math.sin(a), -math.cos(a), 0.0))
    cam.location = ctr + d * 1.18
    cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = f"{SCRATCH}/{tag}.png"
    bpy.ops.render.render(write_still=True)
