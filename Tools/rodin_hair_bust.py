"""Extract, clean, decimate, and palette-match the Rodin Gen-2.5 hair bust mesh
for Horora_Modular. Writes Assets/Game/Art/Rodin/Horora_RodinHair.fbx and
Assets/Game/Art/Rodin/Horora_RodinHair.png, plus 4 QA preview renders.
"""
import bpy, bmesh, math, os
import numpy as np
from io_scene_fbx import parse_fbx
from mathutils import Vector, kdtree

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
    ((gs - bs) > 0.006) |
    ((gs > 0.66) & ((rs - gs) < 0.22) & ((bs - gs) < 0.018))
)
is_dark_lash = in_face_bowl & (fc[:, 2] < 1.12) & ((gs < 0.335) | (rs < 0.57))
eye_oval = (((np.abs(fc[:, 0]) - 0.225) / 0.145) ** 2 + ((fc[:, 2] - 0.982) / 0.088) ** 2) < 1.0
is_eye_socket = in_face_bowl & eye_oval & ((fc[:, 2] < 1.05) | (gs < 0.38))

# Block under-jaw / ear-neck seam strictly behind y > -0.18 (real chin-lock roots at z~0.75..0.86 sit around y = -0.19..-0.24, |x| ~ 0.33..0.38!)
is_jaw_neck_seam = (fc[:, 2] < 0.86) & (fc[:, 1] > -0.165) & (fc[:, 1] < 0.11) & (np.abs(fc[:, 0]) < 0.34)
is_neck_skin = (fc[:, 2] < 0.90) & (((gs - bs) > 0.008) | (~is_rose_pink)) & ((fc[:, 1] > -0.23) | (np.abs(fc[:, 0]) < 0.16) | (~is_rose_pink))

blocked = is_navy | is_white_blouse | is_face_skin | is_dark_lash | is_eye_socket | is_jaw_neck_seam | is_neck_skin | (fc[:, 2] < 0.20)
# Never block upper crown or full back-of-head hair dome (y > 0.14 & z > 0.66 & pink)!
blocked &= ~((fc[:, 2] > 1.34) | ((fc[:, 1] > 0.16) & (fc[:, 2] > 0.66) & is_rose_pink))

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
        if (gs[q] - bs[q]).mean() > 0.004 and fc[q, 2].mean() < 1.28:
            continue
        hair_mask[q] = True

# Morphological opening (5 rings), protecting ahoges, back-hair pointed tips (y > 0.16), and true front chin-lock tips (y < -0.24, z < 0.56)
eroded = hair_mask.copy()
protect_tips = (fc[:, 2] > 1.52) | ((fc[:, 2] < 0.56) & (fc[:, 1] < -0.24)) | ((fc[:, 1] > 0.16) & (fc[:, 2] < 0.80))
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

# 5. Snug 3D Head Alignment
skin_probe = (fc[:, 1] < -0.12) & (fc[:, 2] > 0.64) & (fc[:, 2] < 1.18) & ((rs - gs) < 0.175) & (gs > 0.55)
real_nose = fc[skin_probe & (np.abs(fc[:, 0]) < 0.035) & (fc[:, 2] > 0.74) & (fc[:, 2] < 0.89)]
b_real_nose = real_nose[np.argmin(real_nose[:, 1])]

sx = 281.0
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

# 6. Texture Refinement WITHOUT UV-island bleeding!
#    - Keep Rodin's razor-sharp front bangs & graceful see-through anime brow arch intact!
#    - ONLY tint any stray peach/beige skin texels (G > B + 0.012) that sit on hair UVs into clean rose-pink,
#      AND lift pitch-black inner-undercut AO texels (R < 0.55) into soft anime cel-shaded rose shadow so 3/4 inner hair never looks muddy black!
H2, W2 = 2048, 2048
tex2k = px_s.reshape(H2, 3, W2, 3, 4).mean(axis=(1, 3)).copy()

def rose_ramp(val):
    # Analytical Horora rose-pink ramp matching RodinSurfaceBake.Rose()
    val = np.clip(val, 0.0, 1.0)
    t1 = np.clip((val - 0.23) / 0.52, 0.0, 1.0)
    t2 = np.clip((val - 0.75) * 4.0, 0.0, 1.0)
    c_low = np.array([0.75, 0.269, 0.361])[None, :] + t1[:, None] * (np.array([0.987, 0.581, 0.637]) - np.array([0.75, 0.269, 0.361]))[None, :]
    c_hi  = np.array([0.987, 0.581, 0.637])[None, :] + t2[:, None] * (np.array([1.0, 0.824, 0.825]) - np.array([0.987, 0.581, 0.637]))[None, :]
    return np.where((val < 0.75)[:, None], c_low, c_hi)

# Mark texels strictly inside active hair UV triangles (padded by 2px for bilinear filtering gutter)
hair_uv_mask = np.zeros((H2, W2), dtype=bool)
for fi in np.flatnonzero(hair_mask):
    uv_t = (buv[fi] % 1.0) * np.array([W2, H2])
    x0 = max(0, int(np.floor(uv_t[:, 0].min())) - 2)
    x1 = min(W2 - 1, int(np.ceil(uv_t[:, 0].max())) + 2)
    y0 = max(0, int(np.floor(uv_t[:, 1].min())) - 2)
    y1 = min(H2 - 1, int(np.ceil(uv_t[:, 1].max())) + 2)
    hair_uv_mask[y0:y1+1, x0:x1+1] = True

# Exclude the graceful see-through brow line on front bangs from lightening so it stays crisp!
fc_mm = bv_mm[bf].mean(axis=1)
front_brow_uv = np.zeros((H2, W2), dtype=bool)
for fi in np.flatnonzero(hair_mask & (fc_mm[:, 2] > 1482.0) & (fc_mm[:, 2] < 1518.0) & (fc_mm[:, 1] < -92.0) & (np.abs(fc_mm[:, 0]) < 88.0)):
    uv_t = (buv[fi] % 1.0) * np.array([W2, H2])
    x0 = max(0, int(np.floor(uv_t[:, 0].min())) - 1)
    x1 = min(W2 - 1, int(np.ceil(uv_t[:, 0].max())) + 1)
    y0 = max(0, int(np.floor(uv_t[:, 1].min())) - 1)
    y1 = min(H2 - 1, int(np.ceil(uv_t[:, 1].max())) + 1)
    front_brow_uv[y0:y1+1, x0:x1+1] = True

clean_tex = tex2k.copy()
tr = clean_tex[:, :, 0]; tg = clean_tex[:, :, 1]; tb = clean_tex[:, :, 2]

# A) Convert any stray warm beige skin-bleed pixels (G > B + 0.010 and bright G > 0.52) on hair UVs smoothly to rose-pink!
skin_bleed = hair_uv_mask & ((tg - tb) > 0.008) & (tg > 0.48)
if skin_bleed.any():
    lum = 0.45 + 0.30 * np.clip((tg[skin_bleed] - 0.48) / 0.45, 0.0, 1.0)
    clean_tex[skin_bleed, :3] = rose_ramp(lum)
    print(f"Converted {int(skin_bleed.sum())} beige skin-bleed texels on hair rim to rose-pink.")

# B) Lift muddy dark inner-cavity AO texels (outside the front see-through brow line!) to soft cel-shaded rose shadow!
dark_ao = hair_uv_mask & (~front_brow_uv) & (tr < 0.68)
if dark_ao.any():
    t_lift = np.clip((0.68 - tr[dark_ao]) / 0.40, 0.0, 1.0)
    soft_shadow = rose_ramp(0.36 + 0.24 * np.clip(tr[dark_ao] / 0.68, 0.0, 1.0))
    clean_tex[dark_ao, :3] = clean_tex[dark_ao, :3] * (1.0 - 0.78 * t_lift[:, None]) + soft_shadow * (0.78 * t_lift[:, None])
    print(f"Lifted {int(dark_ao.sum())} dark inner-undercut AO texels to cel-shaded rose.")

# Palette harmony with Horora_Locks.png
locks_orig_path = ART_DIR + "/Backup_BeforeHairTransplant/Horora_Locks.png"
if not os.path.exists(locks_orig_path):
    locks_orig_path = ART_DIR + "/Horora_Locks.png"
locks_im = bpy.data.images.load(locks_orig_path)
Wl, Hl = locks_im.size
lp = np.empty(Wl * Hl * 4, dtype=np.float32)
locks_im.pixels.foreach_get(lp)
lp = lp.reshape(Hl, Wl, 4)

active_uv = (buv[hair_mask].mean(1) % 1.0)
au = np.clip((active_uv[:, 0] * W2).astype(int), 0, W2 - 1)
av = np.clip((active_uv[:, 1] * H2).astype(int), 0, H2 - 1)
lk_med = np.median(lp[64:, :, :3].reshape(-1, 3), axis=0)
rh_med = np.median(clean_tex[av, au, :3], axis=0)
gain = (0.72 + 0.28 * (lk_med / np.maximum(0.05, rh_med)))
clean_tex[:, :, :3] = np.clip(clean_tex[:, :, :3] * gain[None, None, :], 0.0, 1.0)
clean_tex[:, :, 3] = 1.0

out_tex_img = bpy.data.images.new("Horora_RodinHair", width=W2, height=H2, alpha=False)
out_tex_img.pixels.foreach_set(clean_tex.ravel())
out_tex_img.filepath_raw = ART_DIR + "/Horora_RodinHair.png"
out_tex_img.file_format = 'PNG'
out_tex_img.save()

pad_lp = np.pad(lp, ((22, 22), (0, 0), (0, 0)), mode='edge')
blur_lp = sum(pad_lp[22+dy:22+dy+Hl] for dy in range(-20, 21, 2)) / 21.0
lp_out = lp.copy()
lp_out[64:, :, :3] = 0.22 * lp[64:, :, :3] + 0.78 * blur_lp[64:, :, :3]
locks_save = bpy.data.images.new("Horora_Locks_Out", width=Wl, height=Hl, alpha=False)
locks_save.pixels.foreach_set(lp_out.ravel())
locks_save.filepath_raw = ART_DIR + "/Horora_Locks.png"
locks_save.file_format = 'PNG'
locks_save.save()

# 7. Build clean Blender mesh, trim ONLY the mid-jaw zone (-0.062 < y < +0.035, z < 1.398m) so back hair tips stay 100% intact!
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

# Pure topological cleanup: iteratively prune any 1-triangle-wide open boundary peninsula/thread below z=1.42m!
# Closed 3D locks (chin locks & back hair tips) have 0 boundary edges, whereas skin-seam threads have >=2 boundary edges!
pruned = 0
for _ in range(25):
    thin = [f for f in bm.faces if f.calc_center_median().z < 1.42 and sum(1 for e in f.edges if e.is_boundary) >= 2]
    if not thin:
        break
    pruned += len(thin)
    bmesh.ops.delete(bm, geom=thin, context='FACES')
print(f"Topologically pruned {pruned} thin boundary-thread faces (closed 3D chin locks 100% preserved).")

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
    # Only tuck inner cut rims (NOT back hair outer tips where y > 0.08 and z < 1.38, and NOT chin lock tips!)
    if v.co.z > 1.365 and not (v.co.y > 0.075 and v.co.z < 1.395):
        axis = Vector((0.0, -0.018, max(1.39, min(1.53, v.co.z))))
        d_in = axis - v.co
        if d_in.length > 1e-5:
            v.co += d_in.normalized() * 0.0038

bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
bm.to_mesh(bust_obj.data)
bm.free()
bust_obj.name = "Rodin_Hair"
bust_obj.data.name = "Rodin_Hair"
bust_obj.matrix_world = np.eye(4).tolist()
bust_obj.data.update()

bpy.context.view_layer.objects.active = bust_obj
dec = bust_obj.modifiers.new("Dec", 'DECIMATE')
dec.decimate_type = 'COLLAPSE'
dec.ratio = 26000.0 / max(1, len(bust_obj.data.polygons))
dec.use_collapse_triangulate = True
bpy.ops.object.modifier_apply(modifier=dec.name)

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

# 8. Face shell + single eyebrow alignment + twintail reshape preview
mod_body_v = body_v.copy()
for idx in range(44097, 49569):
    x, y, z = mod_body_v[idx]
    ax = abs(x)
    # Recess upper forehead above eyes (z > 1442) behind bangs
    if z > 1442.0 and y < -35.0:
        t = min(1.0, max(0.0, (z - 1442.0) / 32.0))
        t = t * t * (3.0 - 2.0 * t)
        target_y = -98.5 + 0.0024 * (x * x) + 0.30 * max(0.0, z - 1480.0)
        if y < target_y:
            y = y + t * (target_y - y)
    # Bring outer cheek/temple margin (ax > 74, z in 1375..1535) slightly forward (-Y) and outward (+-X) to seal 3/4 outer-eye pocket!
    if ax > 74.0 and y > -88.0 and 1375.0 < z < 1535.0:
        tw = min(1.0, (ax - 74.0) / 26.0) * min(1.0, (y + 88.0) / 35.0)
        tw *= min(1.0, (z - 1375.0) / 25.0) * min(1.0, (1535.0 - z) / 30.0)
        tw = tw * tw * (3.0 - 2.0 * tw)
        x += math.copysign(9.5 * tw, x)
        y -= 9.5 * tw  # pull forward (-Y) to meet inner side-hair wall!
    mod_body_v[idx] = (x, y, z)

# Align 3D `brows` [49569..49764] right onto the forehead skin (+1.2mm proud of forehead skin, BEHIND the bangs!)
# at the EXACT arch height (z + 18.5mm -> peak z ~ 1505mm) of Rodin's baked over-bang eyebrow so it bridges ONLY the skin slits seamlessly!
for idx in range(49569, 49765):
    x, y, z = mod_body_v[idx]
    z_new = z + 18.5
    forehead_y = -98.5 + 0.0024 * (x * x) + 0.30 * max(0.0, z_new - 1480.0)
    mod_body_v[idx] = (x, forehead_y - 1.2, z_new)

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
    x = axis_x - 23.0 * t_top + dx * (1.0 + 0.16 * bell)
    y = axis_y - 12.0 * t_top + dy * (1.0 + 0.12 * bell)
    z = z - 7.5 * t_top
    out[:, 0] = x * sign
    out[:, 1] = y
    out[:, 2] = z
    return out

mod_tail_l_v = reshape_tail_v4(tail_l_v, 1.0)
mod_tail_r_v = reshape_tail_v4(tail_r_v, -1.0)

# Fast vectorized PortraitDetail composite for preview!
face_im = bpy.data.images.load(ART_DIR + "/Horora_Face.png")
pd_im = bpy.data.images.load(ART_DIR + "/Horora_PortraitDetail.png")
Wf, Hf = face_im.size; Wp, Hp = pd_im.size
fp = np.empty(Wf * Hf * 4, dtype=np.float32); face_im.pixels.foreach_get(fp); fp = fp.reshape(Hf, Wf, 4)
pp = np.empty(Wp * Hp * 4, dtype=np.float32); pd_im.pixels.foreach_get(pp); pp = pp.reshape(Hp, Wp, 4)
yy, xx = np.mgrid[0:Hf, 0:Wf]
pu = ((xx + 0.5) / Wf - 400.0 / 992.0) * (992.0 / 192.0)
pv = ((yy + 0.5) / Hf - (1.0 - 244.0 / 1586.0)) * (1586.0 / 96.0)
in_pd = (pu >= 0.0) & (pu < 1.0) & (pv >= 0.0) & (pv < 1.0)
fp[in_pd, :3] = pp[np.clip((pv[in_pd] * Hp).astype(int), 0, Hp - 1), np.clip((pu[in_pd] * Wp).astype(int), 0, Wp - 1), :3]
face_preview = bpy.data.images.new("FacePrev", width=Wf, height=Hf)
face_preview.pixels.foreach_set(fp.ravel())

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

add_fbx_preview("Face", mod_body_v, body_f, face_preview,
                lambda i, f, m: m == 1 and min(f) >= 44097 and max(f) <= 49764, body_node)
# Trim back-of-neck old painted pink hairline above z=1352 where y > 24 so neck skin is 100% clean porcelain!
add_fbx_preview("NeckTorso", mod_body_v, body_f, ART_DIR + "/Horora_Color.png",
                lambda i, f, m: m == 0 and body_v[f, 2].max() < 1380 and not (body_v[f, 2].mean() > 1348 and body_v[f, 1].mean() > 22) and body_v[f, 2].min() > 1050, body_node)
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
world = bpy.data.worlds.new("W5"); scene.world = world; world.color = (0.20, 0.19, 0.23)
cam_d = bpy.data.cameras.new("C5"); cam_d.type = 'PERSP'; cam_d.lens = 68.0
cam = bpy.data.objects.new("C5", cam_d); scene.collection.objects.link(cam); scene.camera = cam
ctr = Vector((0.0, 0.0, 1.445))
for tag, yaw in [("fit5_front", 0), ("fit5_3q", 35), ("fit5_side", 90), ("fit5_back", 180)]:
    a = math.radians(yaw)
    d = Vector((math.sin(a), -math.cos(a), 0.0))
    cam.location = ctr + d * 1.18
    cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = f"{SCRATCH}/{tag}.png"
    bpy.ops.render.render(write_still=True)
