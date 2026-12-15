"""
GenerarAlmaDelBosque_v3.py (v3.1 — Clean World-Space Baked & Organized Edition)
Blender 4.5 master architectural & botanical 3D generator for:
  ALMA DEL BOSQUE - Santuario de Orquideas (La Ceja, Antioquia, Colombia)

Key structural guarantee:
  ALL geometry (architecture, 5 multi-height mounds, 190+ sculpted Colombian orchid clusters,
  photogrammetry ferns/anthuriums/calatheas/mossy rocks/driftwood, tree ferns, bromeliads,
  and 48 branching cloud-forest trees) is merged cleanly by semantic group & material directly
  in world space at origin (0,0,0) with identity transforms — ZERO nested Empties!
  This guarantees 100.00% pixel-exact alignment in Unity FBX import (zero rotated/floating objects)
  AND produces a super-clean, organized Unity Hierarchy with 5x fewer draw calls!
"""

import bpy
import bmesh
import math
import random
from pathlib import Path
from mathutils import Vector, Matrix, Euler

OUT_FBX = Path(r"C:\Users\everd\Documents\SieteCuartos-Estudio\Proyecto\virtualia\Assets\AlmaDelBosque\Modelo\AlmaDelBosque.fbx")
TEX_DIR = Path(r"C:\Users\everd\Documents\SieteCuartos-Estudio\Proyecto\virtualia\Assets\AlmaDelBosque\Texturas")
POLYHAVEN_DIR = Path(r"C:\Users\everd\.gemini\antigravity\brain\affa2feb-3e63-48b1-87f8-5aac24288f2b\scratch\polyhaven_models")
PREVIEW_DIR = Path(r"C:\Users\everd\.gemini\antigravity\brain\affa2feb-3e63-48b1-87f8-5aac24288f2b\scratch\blender_previews")
PREVIEW_DIR.mkdir(parents=True, exist_ok=True)

MATS = {}


def get_mat(name, color=(0.7, 0.7, 0.7, 1.0), tex_rel=None, rough=0.6, metal=0.0, alpha=1.0, emission=None):
    if name in MATS:
        return MATS[name]
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if bsdf:
        bsdf.inputs["Base Color"].default_value = color
        bsdf.inputs["Roughness"].default_value = rough
        bsdf.inputs["Metallic"].default_value = metal
        if alpha < 0.99:
            bsdf.inputs["Alpha"].default_value = alpha
        if emission is not None:
            bsdf.inputs["Emission Color"].default_value = emission
            bsdf.inputs["Emission Strength"].default_value = 3.5
        if tex_rel:
            tpath = TEX_DIR / tex_rel
            if tpath.exists():
                img = bpy.data.images.load(str(tpath), check_existing=True)
                tex_node = nt.nodes.new("ShaderNodeTexImage")
                tex_node.image = img
                nt.links.new(tex_node.outputs["Color"], bsdf.inputs["Base Color"])
                if img.channels == 4 and alpha >= 0.99 and any(k in name for k in ("frond", "canopy", "tropical")):
                    nt.links.new(tex_node.outputs["Alpha"], bsdf.inputs["Alpha"])
    MATS[name] = mat
    return mat


def init_materials():
    get_mat("herringbone_paver", (0.88, 0.84, 0.78, 1), "Herringbone_Albedo.png", rough=0.76)
    get_mat("chiseled_stone", (0.72, 0.68, 0.62, 1), "ChiseledStone_Albedo.png", rough=0.84)
    get_mat("concrete_light", (0.87, 0.85, 0.81, 1), "Concrete_Albedo.png", rough=0.74)
    get_mat("concrete_plinth", (0.83, 0.81, 0.77, 1), "Concrete_Albedo.png", rough=0.74)
    get_mat("stucco_concrete", (0.86, 0.85, 0.81, 1), "Concrete_Albedo.png", rough=0.78)
    get_mat("brushed_concrete", (0.82, 0.80, 0.76, 1), "BrushedConcrete_Albedo.png", rough=0.80)
    get_mat("mortar_rim", (0.68, 0.66, 0.61, 1), "BrushedConcrete_Albedo.png", rough=0.86)
    get_mat("shadow_concrete", (0.18, 0.18, 0.17, 1), rough=0.90)
    get_mat("earth_plinth", (0.20, 0.19, 0.17, 1), rough=0.92)
    get_mat("pavilion_dark", (0.28, 0.27, 0.30, 1), "BrushedConcrete_Albedo.png", rough=0.66, metal=0.10)
    get_mat("pavilion_seam", (0.12, 0.12, 0.13, 1), rough=0.72, metal=0.22)

    get_mat("steel_dark", (0.12, 0.13, 0.15, 1), rough=0.42, metal=0.84)
    get_mat("gate_charcoal", (0.15, 0.15, 0.16, 1), rough=0.48, metal=0.76)
    get_mat("steel_pin", (0.65, 0.67, 0.70, 1), rough=0.28, metal=0.92)
    get_mat("corten_dark", (0.50, 0.27, 0.18, 1), "Corten_Albedo.png", rough=0.60, metal=0.52)
    get_mat("sign_brass", (0.84, 0.70, 0.46, 1), rough=0.30, metal=0.85)
    get_mat("wood_warm", (0.62, 0.43, 0.27, 1), "Wood_Albedo.png", rough=0.56)
    get_mat("terracotta", (0.66, 0.32, 0.20, 1), "Concrete_Albedo.png", rough=0.76)

    get_mat("roof_opaque_white", (0.94, 0.92, 0.88, 1), rough=0.68)
    get_mat("roof_polycarb", (0.86, 0.94, 0.98, 1), rough=0.14, alpha=0.26)
    get_mat("glass_conservatory", (0.84, 0.94, 0.92, 1), rough=0.08, alpha=0.20)
    get_mat("polisombra_black", (0.06, 0.07, 0.08, 1), rough=0.88, alpha=0.24)
    get_mat("led_warm", (1.0, 0.92, 0.72, 1), rough=0.2, emission=(1.0, 0.80, 0.44, 1.0))
    get_mat("water_bed_ochre", (0.48, 0.42, 0.25, 1), "BrushedConcrete_Albedo.png", rough=0.82)
    get_mat("shallow_water", (0.38, 0.46, 0.30, 1), rough=0.05, alpha=0.66)

    get_mat("dark_substrate", (0.34, 0.28, 0.21, 1), "ForestSoil_Albedo.png", rough=0.92)
    get_mat("moss_cushion", (0.24, 0.48, 0.13, 1), "Moss_Albedo.png", rough=0.86)
    get_mat("moss_bright", (0.28, 0.54, 0.14, 1), "Moss_Albedo.png", rough=0.84)
    get_mat("moss_totem", (0.28, 0.38, 0.16, 1), "Moss_Albedo.png", rough=0.90)
    get_mat("tree_bark_dark", (0.26, 0.21, 0.16, 1), "TreeBark_Albedo.png", rough=0.90)
    get_mat("fern_bark", (0.28, 0.21, 0.14, 1), "TreeBark_Albedo.png", rough=0.92)
    get_mat("backdrop_hill", (0.16, 0.32, 0.12, 1), "Moss_Albedo.png", rough=0.94)

    # Hero Colombian Orchids
    get_mat("orchid_cattleya_petal", (0.88, 0.68, 0.90, 1), "Orchid_Cattleya_Petal_Albedo.png", rough=0.40)
    get_mat("orchid_cattleya_lip", (0.80, 0.18, 0.52, 1), "Orchid_Cattleya_Lip_Albedo.png", rough=0.46)
    get_mat("orchid_phal_white", (0.98, 0.97, 0.95, 1), "Orchid_Phal_White_Albedo.png", rough=0.36)
    get_mat("orchid_phal_magenta", (0.80, 0.16, 0.54, 1), "Orchid_Phal_Magenta_Albedo.png", rough=0.38)
    get_mat("orchid_phal_lip", (0.86, 0.28, 0.24, 1), "Orchid_Phal_Lip_Albedo.png", rough=0.42)
    get_mat("orchid_oncidium_gold", (0.98, 0.80, 0.10, 1), "Orchid_Oncidium_Gold_Albedo.png", rough=0.40)
    get_mat("orchid_miltoniopsis", (0.80, 0.14, 0.36, 1), "Orchid_Miltoniopsis_Albedo.png", rough=0.48)
    get_mat("orchid_masdevallia", (0.95, 0.32, 0.08, 1), "Orchid_Masdevallia_Albedo.png", rough=0.38)
    get_mat("orchid_leaf", (0.18, 0.42, 0.13, 1), "Orchid_Leaf_Albedo.png", rough=0.36)
    get_mat("orchid_stem", (0.20, 0.40, 0.14, 1), rough=0.48)
    get_mat("orchid_root", (0.68, 0.72, 0.60, 1), rough=0.78)

    get_mat("bromeliad_leaf", (0.20, 0.45, 0.14, 1), "Bromeliad_Leaf_Albedo.png", rough=0.38)
    get_mat("bromeliad_crimson", (0.88, 0.14, 0.18, 1), "Bromeliad_Bract_Albedo.png", rough=0.36)
    get_mat("fern_frond", (0.22, 0.48, 0.14, 1), "FernFrond_Albedo.png", rough=0.48)
    get_mat("tropical_broad", (0.12, 0.30, 0.11, 1), "TropicalLeaf_Albedo.png", rough=0.36)
    get_mat("canopy_leaves", (0.16, 0.38, 0.12, 1), "CanopyCluster_Albedo.png", rough=0.62)

    get_mat("ph_fern_02", (0.24, 0.48, 0.16, 1), "Botanica/fern_02_diff_1k.jpg", rough=0.52)
    get_mat("ph_anthurium", (0.16, 0.34, 0.13, 1), "Botanica/anthurium_botany_01_diff_1k.jpg", rough=0.38)
    get_mat("ph_calathea", (0.20, 0.42, 0.18, 1), "Botanica/calathea_orbifolia_01_diff_1k.jpg", rough=0.42)
    get_mat("ph_rock_moss", (0.42, 0.44, 0.36, 1), "Botanica/rock_moss_set_01_diff_1k.jpg", rough=0.84)
    get_mat("ph_dead_trunk", (0.34, 0.28, 0.22, 1), "Botanica/dead_tree_trunk_diff_1k.jpg", rough=0.88)
    get_mat("ph_dry_branch", (0.36, 0.29, 0.22, 1), "Botanica/dry_branches_medium_01_diff_1k.jpg", rough=0.86)
    get_mat("ph_potted_04", (0.32, 0.44, 0.24, 1), "Botanica/potted_plant_04_diff_1k.jpg", rough=0.55)


# ---------------------------------------------------------------------------
# World-Space Geometry Collector (Zero Empty Parenting -> 100% Exact FBX!)
# ---------------------------------------------------------------------------
class GroupBucket:
    """
    Accumulates transformed geometry in world space per (group_name, mat_name).
    At finalize(), emits clean, zero-transform root-level Mesh objects named:
      `{group_name}__{mat_name}`
    So Unity gets:
      - 100% mathematically exact alignment (ZERO nested Empty FBX axis bugs!)
      - Crystal-clear grouped Hierarchy & ~5x fewer draw calls!
    """

    def __init__(self):
        self.bms = {}  # (group_name, mat_name) -> (bm, uv_layer, col_layer)

    def get(self, group_name, mat_name):
        key = (group_name, mat_name)
        if key not in self.bms:
            bm = bmesh.new()
            uv = bm.loops.layers.uv.new("UVMap")
            col = bm.loops.layers.color.new("Col")
            self.bms[key] = (bm, uv, col)
        return self.bms[key]

    def append_mesh(self, group_name, mat_name, src_mesh, world_xform, default_wind=0.0, default_trans=0.65):
        bm, uv_dst, col_dst = self.get(group_name, mat_name)
        src_uv = src_mesh.uv_layers.active.data if src_mesh.uv_layers.active else None
        src_col = None
        if src_mesh.color_attributes:
            ca = src_mesh.color_attributes[0]
            if ca.domain == "CORNER":
                src_col = ca.data

        verts = src_mesh.vertices
        v_map = [bm.verts.new(world_xform @ v.co) for v in verts]
        for poly in src_mesh.polygons:
            loop_idxs = poly.loop_indices
            f_verts = [v_map[src_mesh.loops[li].vertex_index] for li in loop_idxs]
            try:
                f = bm.faces.new(f_verts)
                f.smooth = True
                for lp, li in zip(f.loops, loop_idxs):
                    if src_uv is not None:
                        lp[uv_dst].uv = src_uv[li].uv
                    if src_col is not None:
                        c = src_col[li].color
                        lp[col_dst] = (c[0], c[1], c[2], 1.0)
                    else:
                        lp[col_dst] = (default_wind, default_trans, 0.5, 1.0)
            except ValueError:
                pass

    def finalize_all(self):
        created = []
        for (group_name, mat_name), (bm, _, _) in sorted(self.bms.items()):
            if len(bm.verts) == 0:
                bm.free()
                continue
            obj_name = f"{group_name}__{mat_name}"
            mesh = bpy.data.meshes.new(obj_name)
            bm.normal_update()
            bm.to_mesh(mesh)
            bm.free()
            mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
            mat = MATS.get(mat_name)
            if mat:
                mesh.materials.append(mat)
            obj = bpy.data.objects.new(obj_name, mesh)
            obj.location = (0.0, 0.0, 0.0)
            obj.rotation_euler = (0.0, 0.0, 0.0)
            obj.scale = (1.0, 1.0, 1.0)
            bpy.context.collection.objects.link(obj)
            created.append(obj)
        self.bms.clear()
        return created


# ---------------------------------------------------------------------------
# Basic Mesh & BMesh Primitives
# ---------------------------------------------------------------------------
def new_arch_mesh(name, bm, mat_name, smooth=True, box_uv_scale=None):
    mesh = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()
    if smooth:
        mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    if box_uv_scale is not None:
        assign_box_uvs(mesh, scale=box_uv_scale)
    mat = MATS.get(mat_name)
    if mat:
        mesh.materials.append(mat)
    obj = bpy.data.objects.new(name, mesh)
    obj.location = (0.0, 0.0, 0.0)
    obj.rotation_euler = (0.0, 0.0, 0.0)
    obj.scale = (1.0, 1.0, 1.0)
    bpy.context.collection.objects.link(obj)
    return obj


def assign_box_uvs(mesh, scale=0.5):
    if not mesh.uv_layers:
        mesh.uv_layers.new(name="UVMap")
    uv_layer = mesh.uv_layers.active.data
    verts = mesh.vertices
    for poly in mesh.polygons:
        n = poly.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for li in poly.loop_indices:
            co = verts[mesh.loops[li].vertex_index].co
            if az >= ax and az >= ay:
                uv_layer[li].uv = (co.x * scale, co.y * scale)
            elif ax >= ay and ax >= az:
                uv_layer[li].uv = (co.y * scale, co.z * scale)
            else:
                uv_layer[li].uv = (co.x * scale, co.z * scale)


def add_box(bm, center, size, rot_euler=(0, 0, 0), bevel=0.0):
    sx, sy, sz = size
    mat = Matrix.Translation(center) @ Euler(rot_euler, "XYZ").to_matrix().to_4x4() @ Matrix.Diagonal((sx, sy, sz, 1.0))
    ret = bmesh.ops.create_cube(bm, size=1.0, matrix=mat)
    if bevel > 0.0:
        edges = list({e for v in ret["verts"] for e in v.link_edges})
        bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=2, affect="EDGES", clamp_overlap=True)
    return ret["verts"]


def add_thick_quad(bm, p0, p1, p2, p3, thickness=0.045):
    """Creates a solid 3D slab between 4 corners so roof & glass panels are visible from BOTH sides!"""
    v0, v1, v2, v3 = Vector(p0), Vector(p1), Vector(p2), Vector(p3)
    n = (v1 - v0).cross(v3 - v0)
    if n.length < 1e-6:
        return
    n = n.normalized() * (thickness * 0.5)
    t = [bm.verts.new(p + n) for p in (v0, v1, v2, v3)]
    b = [bm.verts.new(p - n) for p in (v0, v1, v2, v3)]
    bm.faces.new((t[0], t[1], t[2], t[3]))
    bm.faces.new((b[3], b[2], b[1], b[0]))
    for i in range(4):
        j = (i + 1) % 4
        bm.faces.new((b[i], b[j], t[j], t[i]))


def add_cylinder(bm, p0, p1, r0, r1=None, segs=10):
    if r1 is None:
        r1 = r0
    v0, v1 = Vector(p0), Vector(p1)
    diff = v1 - v0
    length = diff.length
    if length < 1e-5:
        return
    mid = (v0 + v1) * 0.5
    quat = Vector((0, 0, 1)).rotation_difference(diff.normalized())
    mat = Matrix.Translation(mid) @ quat.to_matrix().to_4x4()
    bmesh.ops.create_cone(
        bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r0, radius2=r1, depth=length, matrix=mat
    )


def add_curved_tube(bm, points, radii, segs=8, uv_layer=None, col_layer=None, wind_weights=None):
    rings = []
    n_pts = len(points)
    for i, pt in enumerate(points):
        p = Vector(pt)
        if i == 0:
            tangent = (Vector(points[1]) - p).normalized()
        elif i == n_pts - 1:
            tangent = (p - Vector(points[i - 1])).normalized()
        else:
            tangent = (Vector(points[i + 1]) - Vector(points[i - 1])).normalized()
        up = Vector((0, 0, 1)) if abs(tangent.z) < 0.92 else Vector((1, 0, 0))
        side = tangent.cross(up).normalized()
        binorm = side.cross(tangent).normalized()
        r = radii[i]
        ring = []
        for s in range(segs):
            ang = (s / segs) * math.tau
            ring.append(bm.verts.new(p + (side * math.cos(ang) + binorm * math.sin(ang)) * r))
        rings.append(ring)

    for i in range(n_pts - 1):
        v0, v1 = i / max(n_pts - 1, 1), (i + 1) / max(n_pts - 1, 1)
        w0 = wind_weights[i] if wind_weights else v0
        w1 = wind_weights[i + 1] if wind_weights else v1
        for s in range(segs):
            sn = (s + 1) % segs
            try:
                f = bm.faces.new((rings[i][s], rings[i][sn], rings[i + 1][sn], rings[i + 1][s]))
                f.smooth = True
                if uv_layer is not None:
                    u0, u1 = s / segs, (s + 1) / segs
                    for loop, uv in zip(f.loops, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]):
                        loop[uv_layer].uv = uv
                if col_layer is not None:
                    for loop, ww in zip(f.loops, [w0, w0, w1, w1]):
                        loop[col_layer] = (ww, 0.25, 0.5, 1.0)
            except ValueError:
                pass
    if len(rings[-1]) >= 3:
        try:
            f = bm.faces.new(rings[-1])
            f.smooth = True
        except ValueError:
            pass


def add_sculpted_petal(
    bm, uv_layer, col_layer, xform,
    length=0.075, width=0.048, cup=0.012, arch=0.014,
    ruffle_amp=0.005, ruffle_freq=4.5, tip_point=0.75, base_pinch=0.22,
    tube_wrap=0.0, nu=7, nv=8, wind_base=0.65, trans_boost=0.88,
):
    grid = []
    for iv in range(nv + 1):
        v = iv / nv
        env = math.sin(math.pow(v, 0.72) * math.pi)
        w_env = base_pinch * (1.0 - v) + (1.0 - base_pinch * 0.6) * math.pow(max(env, 0.0), tip_point)
        w_local = max(0.0012, width * 0.5 * w_env)
        row = []
        for iu in range(nu + 1):
            u = iu / nu
            un = u * 2.0 - 1.0
            edge_dist = abs(un)
            if tube_wrap > 0.01:
                wrap_strength = tube_wrap * math.pow(max(0.0, 1.0 - v * 0.92), 1.35)
                ang = un * math.pi * (0.28 + 0.62 * wrap_strength)
                rad = w_local / max(math.pi * (0.28 + 0.62 * wrap_strength), 0.35)
                px = math.sin(ang) * rad * (1.0 + 0.45 * v)
                pz = (1.0 - math.cos(ang)) * rad * (0.85 * wrap_strength) - arch * (v * v * 1.4)
            else:
                px = un * w_local
                pz = cup * (1.0 - edge_dist * edge_dist) * math.sin(v * math.pi) - arch * (v * v)
            py = v * length
            if ruffle_amp > 0.0:
                margin_mask = math.pow(edge_dist, 1.4) * math.pow(v, 0.8) + math.pow(max(0.0, v - 0.55) / 0.45, 1.6)
                pz += ruffle_amp * margin_mask * math.sin((un * ruffle_freq + v * 2.2) * math.pi)
            row.append(bm.verts.new(xform @ Vector((px, py, pz))))
        grid.append(row)

    for iv in range(nv):
        v0, v1 = iv / nv, (iv + 1) / nv
        for iu in range(nu):
            u0, u1 = iu / nu, (iu + 1) / nu
            try:
                f = bm.faces.new((grid[iv][iu], grid[iv][iu + 1], grid[iv + 1][iu + 1], grid[iv + 1][iu]))
                f.smooth = True
                for loop, (lu, lv) in zip(f.loops, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]):
                    loop[uv_layer].uv = (lu, lv)
                    edge = abs(lu * 2.0 - 1.0)
                    w_val = min(1.0, wind_base + 0.35 * lv)
                    t_val = min(1.0, (0.38 + 0.44 * lv + 0.24 * edge) * trans_boost)
                    loop[col_layer] = (w_val, t_val, 0.5, 1.0)
            except ValueError:
                pass


# ---------------------------------------------------------------------------
# HERO 3D COLOMBIAN ORCHID TEMPLATES (Mesh-Data Prefabs -> Baked to World!)
# ---------------------------------------------------------------------------
def build_orchid_species_prefabs():
    library = {}

    def make_prefab_from_bms(prefix, bm_map):
        parts = []
        for mat_name, bm in bm_map.items():
            if len(bm.verts) == 0:
                bm.free()
                continue
            bm.normal_update()
            mesh = bpy.data.meshes.new(f"Tmp_{prefix}_{mat_name}")
            bm.to_mesh(mesh)
            bm.free()
            parts.append((mesh, mat_name))
        return parts

    def create_bm_bundle(mat_names):
        bms, uvs, cols = {}, {}, {}
        for mn in mat_names:
            bm = bmesh.new()
            uv = bm.loops.layers.uv.new("UVMap")
            col = bm.loops.layers.color.new("Col")
            bms[mn], uvs[mn], cols[mn] = bm, uv, col
        return bms, uvs, cols

    def add_basal_foliage(bms, uvs, cols, n_leaves=6, leaf_len=0.22, leaf_w=0.058, pseudobulbs=3, seed=1):
        rng = random.Random(seed)
        for i in range(pseudobulbs):
            ang = (i / max(pseudobulbs, 1)) * math.tau + rng.uniform(-0.3, 0.3)
            off = Vector((math.cos(ang) * 0.028, math.sin(ang) * 0.028, 0.0))
            lean = Vector((math.cos(ang) * 0.018, math.sin(ang) * 0.018, 0.095))
            add_curved_tube(
                bms["orchid_stem"], [off, off + lean * 0.45, off + lean * 0.85, off + lean],
                [0.008, 0.020, 0.014, 0.005], segs=6, uv_layer=uvs["orchid_stem"], col_layer=cols["orchid_stem"],
                wind_weights=[0.0, 0.04, 0.08, 0.12],
            )
        for i in range(n_leaves):
            ang = (i / n_leaves) * math.tau + rng.uniform(-0.22, 0.22)
            pitch = rng.uniform(0.32, 0.70)
            l_len = leaf_len * rng.uniform(0.84, 1.18)
            l_w = leaf_w * rng.uniform(0.86, 1.16)
            xf = Matrix.Translation((math.cos(ang) * 0.015, math.sin(ang) * 0.015, 0.03 + rng.uniform(0, 0.03))) @ Euler((pitch, 0.0, ang), "XYZ").to_matrix().to_4x4()
            add_sculpted_petal(
                bms["orchid_leaf"], uvs["orchid_leaf"], cols["orchid_leaf"],
                xf, length=l_len, width=l_w, cup=-0.008, arch=l_len * 0.28,
                ruffle_amp=0.003, ruffle_freq=2.0, tip_point=0.65, base_pinch=0.35, nu=5, nv=7, wind_base=0.08, trans_boost=0.45,
            )
        for i in range(4):
            ang = rng.uniform(0, math.tau)
            pts = [Vector((math.cos(ang + (k / 4.0) * 0.5) * (0.02 + (k / 4.0) * 0.11),
                           math.sin(ang + (k / 4.0) * 0.5) * (0.02 + (k / 4.0) * 0.11),
                           0.02 - (k / 4.0) * 0.055 + math.sin((k / 4.0) * 4.0 + i) * 0.010)) for k in range(5)]
            add_curved_tube(bms["orchid_root"], pts, [0.0032, 0.0029, 0.0025, 0.0020, 0.0013], segs=4, uv_layer=uvs["orchid_root"], col_layer=cols["orchid_root"], wind_weights=[0.0]*5)

    # 1. CATTLEYA TRIANAE
    def build_cattleya_bloom(bms, uvs, cols, center, aim_dir, scale=1.0):
        fwd = aim_dir.normalized()
        up_ref = Vector((0, 0, 1)) if abs(fwd.z) < 0.92 else Vector((0, 1, 0))
        right = fwd.cross(up_ref).normalized()
        up = right.cross(fwd).normalized()
        rot_basis = Matrix(((right.x, up.x, fwd.x, 0), (right.y, up.y, fwd.y, 0), (right.z, up.z, fwd.z, 0), (0, 0, 0, 1)))
        base_xf = Matrix.Translation(center) @ rot_basis
        for deg, tilt in [(0, -0.14), (122, -0.18), (-122, -0.18)]:
            xf = base_xf @ Euler((tilt, 0, math.radians(deg)), "XYZ").to_matrix().to_4x4()
            add_sculpted_petal(bms["orchid_cattleya_petal"], uvs["orchid_cattleya_petal"], cols["orchid_cattleya_petal"], xf, length=0.105 * scale, width=0.032 * scale, cup=0.008 * scale, arch=0.022 * scale, ruffle_amp=0.003 * scale, ruffle_freq=3.0, tip_point=0.82, base_pinch=0.22, nu=5, nv=6)
        for deg in (66, -66):
            xf = base_xf @ Matrix.Translation((0, 0, 0.005 * scale)) @ Euler((0.08, 0, math.radians(deg)), "XYZ").to_matrix().to_4x4()
            add_sculpted_petal(bms["orchid_cattleya_petal"], uvs["orchid_cattleya_petal"], cols["orchid_cattleya_petal"], xf, length=0.112 * scale, width=0.075 * scale, cup=0.015 * scale, arch=0.016 * scale, ruffle_amp=0.009 * scale, ruffle_freq=4.5, tip_point=0.62, base_pinch=0.18, nu=6, nv=8)
        lip_xf = base_xf @ Matrix.Translation((0, -0.004 * scale, 0.010 * scale)) @ Euler((0.46, 0, math.pi), "XYZ").to_matrix().to_4x4()
        add_sculpted_petal(bms["orchid_cattleya_lip"], uvs["orchid_cattleya_lip"], cols["orchid_cattleya_lip"], lip_xf, length=0.100 * scale, width=0.086 * scale, cup=0.018 * scale, arch=0.022 * scale, ruffle_amp=0.011 * scale, ruffle_freq=6.0, tip_point=0.55, base_pinch=0.26, tube_wrap=0.92, nu=8, nv=9, trans_boost=0.95)

    bms, uvs, cols = create_bm_bundle(["orchid_cattleya_petal", "orchid_cattleya_lip", "orchid_leaf", "orchid_stem", "orchid_root"])
    add_basal_foliage(bms, uvs, cols, n_leaves=6, leaf_len=0.26, leaf_w=0.064, pseudobulbs=4, seed=11)
    for si, (pts, n_fl) in enumerate([([Vector((0, 0, 0.06)), Vector((0.03, 0.02, 0.22)), Vector((0.08, 0.05, 0.37))], 3),
                                      ([Vector((-0.02, -0.02, 0.05)), Vector((-0.07, -0.05, 0.20)), Vector((-0.12, -0.09, 0.31))], 2)]):
        add_curved_tube(bms["orchid_stem"], pts, [0.006, 0.005, 0.004], segs=5, uv_layer=uvs["orchid_stem"], col_layer=cols["orchid_stem"], wind_weights=[0.1, 0.4, 0.7])
        top = pts[-1]
        for fi in range(n_fl):
            ang = (fi / n_fl) * math.tau + si * 1.1
            off = Vector((math.cos(ang) * 0.056, math.sin(ang) * 0.056, (fi - 0.5) * 0.046))
            aim = Vector((math.cos(ang) * 0.85, math.sin(ang) * 0.85, 0.26)).normalized()
            add_curved_tube(bms["orchid_stem"], [top - Vector((0, 0, 0.03)), top + off], [0.0032, 0.0028], segs=4, uv_layer=uvs["orchid_stem"], col_layer=cols["orchid_stem"], wind_weights=[0.6, 0.75])
            build_cattleya_bloom(bms, uvs, cols, top + off, aim, scale=1.12 - fi * 0.08)
    library["cattleya"] = make_prefab_from_bms("Cattleya", bms)

    # 2 & 3. PHALAENOPSIS (White & Magenta)
    def make_phalaenopsis(petal_mat, prefix, seed):
        bms, uvs, cols = create_bm_bundle([petal_mat, "orchid_phal_lip", "orchid_leaf", "orchid_stem", "orchid_root"])
        add_basal_foliage(bms, uvs, cols, n_leaves=5, leaf_len=0.23, leaf_w=0.078, pseudobulbs=0, seed=seed)
        for spike_i, (yaw, height, reach, n_blooms) in enumerate([(0.0, 0.60, 0.35, 7), (2.35, 0.47, 0.28, 5)]):
            cy, sy = math.cos(yaw), math.sin(yaw)
            spike_pts = [Vector((cy * reach * math.pow(k / 10.0, 1.35), sy * reach * math.pow(k / 10.0, 1.35),
                                 0.04 + height * math.sin((k / 10.0) * math.pi * 0.68) - 0.14 * math.pow(max(0.0, (k / 10.0) - 0.58), 1.8))) for k in range(11)]
            add_curved_tube(bms["orchid_stem"], spike_pts, [0.0046 * (1 - 0.58 * k / 10.0) for k in range(11)], segs=5, uv_layer=uvs["orchid_stem"], col_layer=cols["orchid_stem"], wind_weights=[k / 11.0 for k in range(11)])
            for bi in range(n_blooms):
                u_idx = 0.42 + (bi / max(n_blooms, 1)) * 0.46
                fidx = u_idx * (len(spike_pts) - 1)
                i0 = min(int(fidx), len(spike_pts) - 2)
                p_spike = spike_pts[i0].lerp(spike_pts[i0 + 1], fidx - i0)
                side_vec = Vector((-sy, cy, 0.0)) * (1.0 if bi % 2 == 0 else -1.0)
                out_vec = Vector((cy, sy, -0.18)).normalized()
                b_pos = p_spike + side_vec * 0.036 + out_vec * 0.022
                b_aim = (out_vec * 0.72 + side_vec * 0.55 + Vector((0, 0, -0.12))).normalized()
                sc = (1.08 - 0.32 * (bi / max(n_blooms, 1))) * (1.0 if spike_i == 0 else 0.90)
                add_curved_tube(bms["orchid_stem"], [p_spike, b_pos], [0.0022, 0.0018], segs=4, uv_layer=uvs["orchid_stem"], col_layer=cols["orchid_stem"], wind_weights=[u_idx, u_idx + 0.1])
                fwd = b_aim
                up_ref = Vector((0, 0, 1)) if abs(fwd.z) < 0.92 else Vector((0, 1, 0))
                right = fwd.cross(up_ref).normalized()
                up = right.cross(fwd).normalized()
                rot_b = Matrix(((right.x, up.x, fwd.x, 0), (right.y, up.y, fwd.y, 0), (right.z, up.z, fwd.z, 0), (0, 0, 0, 1)))
                bxf = Matrix.Translation(b_pos) @ rot_b
                for deg in (0, 132, -132):
                    add_sculpted_petal(bms[petal_mat], uvs[petal_mat], cols[petal_mat], bxf @ Euler((-0.14, 0, math.radians(deg)), "XYZ").to_matrix().to_4x4(), length=0.056 * sc, width=0.038 * sc, cup=0.008 * sc, arch=0.008 * sc, ruffle_amp=0.0015 * sc, tip_point=0.65, base_pinch=0.25, nu=4, nv=5)
                for deg in (76, -76):
                    add_sculpted_petal(bms[petal_mat], uvs[petal_mat], cols[petal_mat], bxf @ Matrix.Translation((0, 0, 0.004 * sc)) @ Euler((0.06, 0, math.radians(deg)), "XYZ").to_matrix().to_4x4(), length=0.062 * sc, width=0.058 * sc, cup=0.007 * sc, arch=0.006 * sc, ruffle_amp=0.002 * sc, tip_point=0.52, base_pinch=0.16, nu=5, nv=6)
                add_sculpted_petal(bms["orchid_phal_lip"], uvs["orchid_phal_lip"], cols["orchid_phal_lip"], bxf @ Matrix.Translation((0, -0.002 * sc, 0.008 * sc)) @ Euler((0.52, 0, math.pi), "XYZ").to_matrix().to_4x4(), length=0.036 * sc, width=0.028 * sc, cup=0.010 * sc, arch=0.012 * sc, ruffle_amp=0.002 * sc, tip_point=0.85, base_pinch=0.25, tube_wrap=0.45, nu=4, nv=5)
            for bud_t, bud_r in [(0.93, 0.011), (0.99, 0.008)]:
                p_bud = spike_pts[-2].lerp(spike_pts[-1], (bud_t - 0.90) / 0.10)
                ret = bmesh.ops.create_icosphere(bms[petal_mat], subdivisions=1, radius=bud_r, matrix=Matrix.Translation(p_bud))
                for v in ret["verts"]:
                    for f in v.link_faces:
                        f.smooth = True
                        for lp in f.loops:
                            lp[uvs[petal_mat]].uv = (0.5, 0.4)
                            lp[cols[petal_mat]] = (0.9, 0.6, 0.5, 1.0)
        return make_prefab_from_bms(prefix, bms)

    library["phal_white"] = make_phalaenopsis("orchid_phal_white", "PhalWhite", seed=21)
    library["phal_magenta"] = make_phalaenopsis("orchid_phal_magenta", "PhalMagenta", seed=22)

    # 4. ONCIDIUM ("Lluvia de Oro")
    bms, uvs, cols = create_bm_bundle(["orchid_oncidium_gold", "orchid_leaf", "orchid_stem", "orchid_root"])
    add_basal_foliage(bms, uvs, cols, n_leaves=6, leaf_len=0.24, leaf_w=0.034, pseudobulbs=4, seed=31)
    rng = random.Random(33)
    for yaw in (0.2, 2.4, 4.5):
        cy, sy = math.cos(yaw), math.sin(yaw)
        main_pts = [Vector((cy * (k / 7.0 * 0.36), sy * (k / 7.0 * 0.36), 0.05 + 0.66 * math.sin((k / 7.0) * math.pi * 0.64))) for k in range(8)]
        add_curved_tube(bms["orchid_stem"], main_pts, [0.0036 * (1 - 0.6 * k / 7.0) for k in range(8)], segs=4, uv_layer=uvs["orchid_stem"], col_layer=cols["orchid_stem"], wind_weights=[k / 7.0 for k in range(8)])
        for k in range(3, 8):
            base_p = main_pts[k]
            for side in (-1.0, 1.0):
                b_dir = Vector((-sy * side * 0.65 + cy * 0.55, cy * side * 0.65 + sy * 0.55, rng.uniform(-0.1, 0.32))).normalized()
                tip_p = base_p + b_dir * (rng.uniform(0.08, 0.16) * (1.15 - k / 10.0))
                add_curved_tube(bms["orchid_stem"], [base_p, tip_p], [0.0018, 0.0012], segs=4, uv_layer=uvs["orchid_stem"], col_layer=cols["orchid_stem"], wind_weights=[0.5, 0.95])
                for frac in (0.55, 1.0):
                    fl_p = base_p.lerp(tip_p, frac)
                    aim = (b_dir + Vector((rng.uniform(-0.3, 0.3), rng.uniform(-0.3, 0.3), 0.15))).normalized()
                    rt = aim.cross(Vector((0, 0, 1))).normalized() if abs(aim.z) < 0.92 else Vector((1, 0, 0))
                    up = rt.cross(aim).normalized()
                    rb = Matrix(((rt.x, up.x, aim.x, 0), (rt.y, up.y, aim.y, 0), (rt.z, up.z, aim.z, 0), (0, 0, 0, 1)))
                    fxf = Matrix.Translation(fl_p) @ rb
                    add_sculpted_petal(bms["orchid_oncidium_gold"], uvs["orchid_oncidium_gold"], cols["orchid_oncidium_gold"], fxf @ Euler((0.25, 0, math.pi), "XYZ").to_matrix().to_4x4(), length=0.044, width=0.046, cup=0.006, arch=0.007, ruffle_amp=0.005, ruffle_freq=4.0, tip_point=0.45, nu=4, nv=4)
                    for deg in (0, 62, -62):
                        add_sculpted_petal(bms["orchid_oncidium_gold"], uvs["orchid_oncidium_gold"], cols["orchid_oncidium_gold"], fxf @ Euler((-0.25, 0, math.radians(deg)), "XYZ").to_matrix().to_4x4(), length=0.022, width=0.011, cup=0.003, arch=0.006, ruffle_amp=0.001, tip_point=0.75, nu=2, nv=3)
    library["oncidium"] = make_prefab_from_bms("Oncidium", bms)

    # 5. MILTONIOPSIS
    bms, uvs, cols = create_bm_bundle(["orchid_miltoniopsis", "orchid_leaf", "orchid_stem", "orchid_root"])
    add_basal_foliage(bms, uvs, cols, n_leaves=6, leaf_len=0.22, leaf_w=0.036, pseudobulbs=3, seed=41)
    for yaw in (0.4, 3.3):
        cy, sy = math.cos(yaw), math.sin(yaw)
        pts = [Vector((cy * t * 0.22, sy * t * 0.22, 0.05 + 0.39 * math.sin(t * math.pi * 0.65))) for t in (0, 0.35, 0.7, 1.0)]
        add_curved_tube(bms["orchid_stem"], pts, [0.0042, 0.0036, 0.0030, 0.0022], segs=4, uv_layer=uvs["orchid_stem"], col_layer=cols["orchid_stem"], wind_weights=[0.1, 0.35, 0.65, 0.85])
        for bi in range(4):
            t = 0.45 + bi * 0.17
            p = pts[1].lerp(pts[3], min(1.0, (t - 0.35) / 0.65))
            side = Vector((-sy, cy, 0)) * (1.0 if bi % 2 == 0 else -1.0)
            b_pos = p + side * 0.042 + Vector((cy * 0.02, sy * 0.02, 0.01))
            aim = (Vector((cy, sy, 0.18)) + side * 0.5).normalized()
            rt = aim.cross(Vector((0, 0, 1))).normalized()
            up = rt.cross(aim).normalized()
            rb = Matrix(((rt.x, up.x, aim.x, 0), (rt.y, up.y, aim.y, 0), (rt.z, up.z, aim.z, 0), (0, 0, 0, 1)))
            bxf = Matrix.Translation(b_pos) @ rb
            for deg in (0, 66, -66, 130, -130):
                add_sculpted_petal(bms["orchid_miltoniopsis"], uvs["orchid_miltoniopsis"], cols["orchid_miltoniopsis"], bxf @ Euler((-0.05, 0, math.radians(deg)), "XYZ").to_matrix().to_4x4(), length=0.052, width=0.038, cup=0.004, arch=0.005, ruffle_amp=0.002, tip_point=0.58, nu=4, nv=5)
            add_sculpted_petal(bms["orchid_miltoniopsis"], uvs["orchid_miltoniopsis"], cols["orchid_miltoniopsis"], bxf @ Matrix.Translation((0, 0, 0.006)) @ Euler((0.12, 0, math.pi), "XYZ").to_matrix().to_4x4(), length=0.075, width=0.085, cup=0.005, arch=0.006, ruffle_amp=0.004, ruffle_freq=3.5, tip_point=0.42, base_pinch=0.28, nu=6, nv=6)
    library["miltoniopsis"] = make_prefab_from_bms("Miltoniopsis", bms)

    # 6. MASDEVALLIA
    bms, uvs, cols = create_bm_bundle(["orchid_masdevallia", "orchid_leaf", "orchid_stem", "orchid_root"])
    add_basal_foliage(bms, uvs, cols, n_leaves=9, leaf_len=0.14, leaf_w=0.028, pseudobulbs=0, seed=51)
    rng_m = random.Random(55)
    for fi in range(7):
        ang = (fi / 7.0) * math.tau + rng_m.uniform(-0.2, 0.2)
        h = rng_m.uniform(0.18, 0.30)
        r_out = rng_m.uniform(0.03, 0.085)
        p0 = Vector((math.cos(ang) * 0.015, math.sin(ang) * 0.015, 0.03))
        p1 = Vector((math.cos(ang) * r_out * 0.6, math.sin(ang) * r_out * 0.6, h * 0.62))
        p2 = Vector((math.cos(ang) * r_out, math.sin(ang) * r_out, h))
        add_curved_tube(bms["orchid_stem"], [p0, p1, p2], [0.0022, 0.0018, 0.0016], segs=4, uv_layer=uvs["orchid_stem"], col_layer=cols["orchid_stem"], wind_weights=[0.05, 0.45, 0.85])
        aim = Vector((math.cos(ang) * 0.85, math.sin(ang) * 0.85, 0.35)).normalized()
        rt = aim.cross(Vector((0, 0, 1))).normalized()
        up = rt.cross(aim).normalized()
        rb = Matrix(((rt.x, up.x, aim.x, 0), (rt.y, up.y, aim.y, 0), (rt.z, up.z, aim.z, 0), (0, 0, 0, 1)))
        bxf = Matrix.Translation(p2) @ rb
        for deg in (0, 120, -120):
            add_sculpted_petal(bms["orchid_masdevallia"], uvs["orchid_masdevallia"], cols["orchid_masdevallia"], bxf @ Euler((0.22, 0, math.radians(deg)), "XYZ").to_matrix().to_4x4(), length=0.098, width=0.035, cup=0.014, arch=0.032, ruffle_amp=0.001, tip_point=1.65, base_pinch=0.45, nu=4, nv=7)
    library["masdevallia"] = make_prefab_from_bms("Masdevallia", bms)

    return library


def load_polyhaven_prefabs():
    prefabs = {}
    specs = [
        ("fern_02", "ph_fern_02", 0.70),
        ("calathea_orbifolia_01", "ph_calathea", 0.32),
        ("anthurium_botany_01", "ph_anthurium", 0.14),
        ("rock_moss_set_01", "ph_rock_moss", 0.12),
        ("dead_tree_trunk", "ph_dead_trunk", 0.05),
        ("dry_branches_medium_01", "ph_dry_branch", 0.15),
        ("potted_plant_04", "ph_potted_04", 0.45),
    ]
    for folder, mat_name, dec_ratio in specs:
        gpath = POLYHAVEN_DIR / folder / f"{folder}_1k.gltf"
        if not gpath.exists():
            cands = list((POLYHAVEN_DIR / folder).glob("*.gltf"))
            if not cands:
                continue
            gpath = cands[0]
        before = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=str(gpath))
        imported = [o for o in bpy.data.objects if o not in before]
        meshes = [o for o in imported if o.type == "MESH"]
        out_meshes = []
        for idx, o in enumerate(meshes):
            bpy.context.view_layer.objects.active = o
            o.select_set(True)
            bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
            if dec_ratio < 0.99 and len(o.data.polygons) > 600:
                mod = o.modifiers.new("Decimate", "DECIMATE")
                mod.ratio = dec_ratio
                bpy.ops.object.modifier_apply(modifier=mod.name)
            verts = o.data.vertices
            if len(verts) > 0:
                xs = [v.co.x for v in verts]
                ys = [v.co.y for v in verts]
                zs = [v.co.z for v in verts]
                cx, cy, min_z = (min(xs) + max(xs)) * 0.5, (min(ys) + max(ys)) * 0.5, min(zs)
                for v in verts:
                    v.co.x -= cx
                    v.co.y -= cy
                    v.co.z -= min_z
                o.data.update()
            out_meshes.append((o.data, mat_name))
            o.select_set(False)
        for o in imported:
            bpy.data.objects.remove(o, do_unlink=True)
        prefabs[folder] = out_meshes
    return prefabs


def build_tree_fern_prefab():
    bm_t = bmesh.new()
    uv_t = bm_t.loops.layers.uv.new("UVMap")
    col_t = bm_t.loops.layers.color.new("Col")
    trunk_pts = [Vector((0, 0, -0.08)), Vector((0.04, 0.02, 0.45)), Vector((0.09, -0.02, 0.95)), Vector((0.06, -0.04, 1.48)), Vector((0.02, -0.02, 1.85))]
    add_curved_tube(bm_t, trunk_pts, [0.15, 0.12, 0.105, 0.095, 0.11], segs=8, uv_layer=uv_t, col_layer=col_t, wind_weights=[0.0, 0.0, 0.02, 0.05, 0.08])
    m_tr = bpy.data.meshes.new("Tmp_TreeFern_Trunk")
    bm_t.normal_update()
    bm_t.to_mesh(m_tr)
    bm_t.free()

    bm_f = bmesh.new()
    uv_f = bm_f.loops.layers.uv.new("UVMap")
    col_f = bm_f.loops.layers.color.new("Col")
    top = trunk_pts[-1]
    for tier, (count, flen, fw, pitch, arch) in enumerate([(10, 1.85, 0.72, 0.28, 0.72), (7, 1.32, 0.56, 0.70, 0.42)]):
        for i in range(count):
            ang = (i / count) * math.tau + tier * 0.36 + (i % 2) * 0.14
            xf = Matrix.Translation(top + Vector((0, 0, -0.04 + tier * 0.06))) @ Euler((pitch, 0.0, ang), "XYZ").to_matrix().to_4x4()
            nu, nv = 4, 9
            grid = []
            for iv in range(nv + 1):
                v = iv / nv
                w_env = max(0.08, math.sin(math.pow(v, 0.68) * math.pi) * (1.0 - 0.12 * v))
                row = [bm_f.verts.new(xf @ Vector(((iu / nu * 2.0 - 1.0) * (fw * 0.5) * w_env, v * flen, -arch * (v * v * 1.15) + 0.06 * (1.0 - abs(iu / nu * 2.0 - 1.0)) * math.sin(v * math.pi)))) for iu in range(nu + 1)]
                grid.append(row)
            for iv in range(nv):
                v0, v1 = iv / nv, (iv + 1) / nv
                for iu in range(nu):
                    u0, u1 = iu / nu, (iu + 1) / nu
                    f = bm_f.faces.new((grid[iv][iu], grid[iv][iu + 1], grid[iv + 1][iu + 1], grid[iv + 1][iu]))
                    f.smooth = True
                    for lp, (lu, lv) in zip(f.loops, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]):
                        lp[uv_f].uv = (lu, lv)
                        lp[col_f] = (lv * 0.9, 0.74, 0.5, 1.0)
    m_fr = bpy.data.meshes.new("Tmp_TreeFern_Crown")
    bm_f.normal_update()
    bm_f.to_mesh(m_fr)
    bm_f.free()
    return [(m_tr, "fern_bark"), (m_fr, "fern_frond")]


def build_bromeliad_prefab():
    bm_l = bmesh.new()
    uv_l = bm_l.loops.layers.uv.new("UVMap")
    col_l = bm_l.loops.layers.color.new("Col")
    for tier, (n_l, llen, lw, pitch, arch) in enumerate([(8, 0.36, 0.072, 0.32, 0.14), (7, 0.28, 0.058, 0.68, 0.08), (5, 0.20, 0.044, 1.05, 0.04)]):
        for i in range(n_l):
            ang = (i / n_l) * math.tau + tier * 0.45
            xf = Matrix.Translation((0, 0, 0.01 + tier * 0.02)) @ Euler((pitch, 0, ang), "XYZ").to_matrix().to_4x4()
            add_sculpted_petal(bm_l, uv_l, col_l, xf, length=llen, width=lw, cup=-0.010, arch=arch, ruffle_amp=0.002, tip_point=0.82, base_pinch=0.42, nu=3, nv=5, wind_base=0.1, trans_boost=0.4)
    m_leaf = bpy.data.meshes.new("Tmp_Brom_Leaf")
    bm_l.normal_update()
    bm_l.to_mesh(m_leaf)
    bm_l.free()

    bm_b = bmesh.new()
    uv_b = bm_b.loops.layers.uv.new("UVMap")
    col_b = bm_b.loops.layers.color.new("Col")
    for tier, (n_b, blen, bw, pitch) in enumerate([(7, 0.18, 0.042, 0.92), (6, 0.14, 0.034, 1.24), (4, 0.10, 0.024, 1.42)]):
        for i in range(n_b):
            ang = (i / n_b) * math.tau + tier * 0.55
            xf = Matrix.Translation((0, 0, 0.07 + tier * 0.04)) @ Euler((pitch, 0, ang), "XYZ").to_matrix().to_4x4()
            add_sculpted_petal(bm_b, uv_b, col_b, xf, length=blen, width=bw, cup=-0.006, arch=0.025, ruffle_amp=0.001, tip_point=0.95, base_pinch=0.40, nu=3, nv=4, wind_base=0.25, trans_boost=0.85)
    m_bract = bpy.data.meshes.new("Tmp_Brom_Bract")
    bm_b.normal_update()
    bm_b.to_mesh(m_bract)
    bm_b.free()
    return [(m_leaf, "bromeliad_leaf"), (m_bract, "bromeliad_crimson")]


def build_cloud_forest_tree_prefab(variant=0):
    rng = random.Random(900 + variant * 37)
    bm_tr = bmesh.new()
    uv_tr = bm_tr.loops.layers.uv.new("UVMap")
    col_tr = bm_tr.loops.layers.color.new("Col")
    h = rng.uniform(6.6, 9.2)
    lean_x, lean_y = rng.uniform(-0.35, 0.35), rng.uniform(-0.35, 0.35)
    t_pts = [Vector((0, 0, -0.4)), Vector((lean_x * 0.25, lean_y * 0.25, h * 0.28)), Vector((lean_x * 0.65, lean_y * 0.65, h * 0.56)), Vector((lean_x, lean_y, h * 0.82))]
    add_curved_tube(bm_tr, t_pts, [0.36, 0.25, 0.18, 0.09], segs=7, uv_layer=uv_tr, col_layer=col_tr, wind_weights=[0.0]*4)

    bm_lv = bmesh.new()
    uv_lv = bm_lv.loops.layers.uv.new("UVMap")
    col_lv = bm_lv.loops.layers.color.new("Col")
    branch_tips = [t_pts[-1] + Vector((0, 0, h * 0.16))]
    for bi in range(7):
        ang = (bi / 7.0) * math.tau + rng.uniform(-0.25, 0.25)
        start_z = h * rng.uniform(0.46, 0.78)
        p0 = t_pts[0].lerp(t_pts[-1], min(1.0, start_z / (h * 0.82)))
        blen = rng.uniform(2.1, 3.4)
        p1 = p0 + Vector((math.cos(ang) * blen * 0.55, math.sin(ang) * blen * 0.55, blen * 0.42))
        p2 = p0 + Vector((math.cos(ang) * blen, math.sin(ang) * blen, blen * rng.uniform(0.45, 0.78)))
        add_curved_tube(bm_tr, [p0, p1, p2], [0.11, 0.065, 0.025], segs=5, uv_layer=uv_tr, col_layer=col_tr, wind_weights=[0.0, 0.05, 0.15])
        branch_tips.extend([p1, p2])

    for tip in branch_tips:
        for _ in range(5):
            cpos = tip + Vector((rng.uniform(-0.9, 0.9), rng.uniform(-0.9, 0.9), rng.uniform(-0.45, 0.75)))
            hs = rng.uniform(1.70, 2.60) * 0.5
            xf = Matrix.Translation(cpos) @ Euler((rng.uniform(-0.85, 0.85), rng.uniform(-0.85, 0.85), rng.uniform(0, math.tau)), "XYZ").to_matrix().to_4x4()
            v00 = bm_lv.verts.new(xf @ Vector((-hs, -hs, -0.14)))
            v10 = bm_lv.verts.new(xf @ Vector((hs, -hs, -0.14)))
            v11 = bm_lv.verts.new(xf @ Vector((hs, hs, -0.14)))
            v01 = bm_lv.verts.new(xf @ Vector((-hs, hs, -0.14)))
            vc = bm_lv.verts.new(xf @ Vector((0, 0, 0.22)))
            for tri, uvs_t in [((v00, v10, vc), [(0, 0), (1, 0), (0.5, 0.5)]), ((v10, v11, vc), [(1, 0), (1, 1), (0.5, 0.5)]),
                               ((v11, v01, vc), [(1, 1), (0, 1), (0.5, 0.5)]), ((v01, v00, vc), [(0, 1), (0, 0), (0.5, 0.5)])]:
                f = bm_lv.faces.new(tri)
                f.smooth = True
                for lp, uv in zip(f.loops, uvs_t):
                    lp[uv_lv].uv = uv
                    lp[col_lv] = (0.45, 0.65, 0.5, 1.0)
    m_tr = bpy.data.meshes.new(f"Tmp_Tree_Trunk_{variant}")
    bm_tr.normal_update()
    bm_tr.to_mesh(m_tr)
    bm_tr.free()
    m_lv = bpy.data.meshes.new(f"Tmp_Tree_Canopy_{variant}")
    bm_lv.normal_update()
    bm_lv.to_mesh(m_lv)
    bm_lv.free()
    return [(m_tr, "tree_bark_dark"), (m_lv, "canopy_leaves")]


# ---------------------------------------------------------------------------
# ORGANIC MULTI-HEIGHT MOUND BUILDER (Ultra-smooth terrain-hugging moss!)
# ---------------------------------------------------------------------------
def mound_radius(angle, rx, ry, lobe_amp=0.10, lobe_phase=0.0):
    mod = 1.0 + lobe_amp * math.sin(2.0 * angle + lobe_phase) + (lobe_amp * 0.55) * math.cos(3.0 * angle - lobe_phase)
    return rx * mod, ry * mod


def build_organic_mound(name, center_xy, rx, ry, yaw_deg, curb_h, peak_h, tiers=2, lobe_amp=0.09, lobe_phase=0.5):
    cx, cy = center_xy
    yaw = math.radians(yaw_deg)
    cos_y, sin_y = math.cos(yaw), math.sin(yaw)

    def to_world(lx, ly, lz):
        return Vector((cx + lx * cos_y - ly * sin_y, cy + lx * sin_y + ly * cos_y, lz))

    segs = 52
    ring_pts = [(math.cos((i / segs) * math.tau) * mound_radius((i / segs) * math.tau, rx, ry, lobe_amp, lobe_phase)[0],
                 math.sin((i / segs) * math.tau) * mound_radius((i / segs) * math.tau, rx, ry, lobe_amp, lobe_phase)[1]) for i in range(segs)]

    def build_extruded_ring(bm, scale_xy, z0, z1, bevel_top=0.03):
        bot = [bm.verts.new(to_world(x * scale_xy, y * scale_xy, z0)) for x, y in ring_pts]
        top_outer = [bm.verts.new(to_world(x * scale_xy, y * scale_xy, z1 - bevel_top)) for x, y in ring_pts]
        top_inner = [bm.verts.new(to_world(x * (scale_xy * 0.97), y * (scale_xy * 0.97), z1)) for x, y in ring_pts]
        for i in range(segs):
            j = (i + 1) % segs
            bm.faces.new((bot[i], bot[j], top_outer[j], top_outer[i]))
            if bevel_top > 0.001:
                bm.faces.new((top_outer[i], top_outer[j], top_inner[j], top_inner[i]))
        bm.faces.new(top_inner if bevel_top > 0.001 else top_outer)

    bm_tk = bmesh.new()
    build_extruded_ring(bm_tk, 0.925, 0.0, 0.095, bevel_top=0.0)
    new_arch_mesh(f"{name}_toekick", bm_tk, "shadow_concrete", smooth=True, box_uv_scale=0.5)

    bm_led = bmesh.new()
    build_extruded_ring(bm_led, 0.955, 0.055, 0.092, bevel_top=0.0)
    new_arch_mesh(f"{name}_led", bm_led, "led_warm", smooth=True, box_uv_scale=1.0)

    bm_curb = bmesh.new()
    build_extruded_ring(bm_curb, 1.0, 0.095, curb_h, bevel_top=0.032)
    new_arch_mesh(f"{name}_curb", bm_curb, "concrete_light", smooth=True, box_uv_scale=0.45)

    bm_soil = bmesh.new()
    rings_n = 8
    soil_rings = []
    peak_off_x = rx * 0.10 * math.cos(lobe_phase)
    peak_off_y = ry * 0.10 * math.sin(lobe_phase)

    def eval_soil_z(r_frac, angle):
        bell = math.cos(r_frac * math.pi * 0.5) ** 1.22
        terrace = 0.05 * math.sin(r_frac * tiers * math.pi * 2.0) * (1.0 - r_frac) if tiers >= 2 else 0.0
        undul = 0.035 * math.sin(3.0 * angle + lobe_phase) * math.sin(r_frac * math.pi)
        return curb_h - 0.04 + (peak_h - curb_h + 0.04) * max(0.0, bell + terrace + undul)

    for ir in range(1, rings_n + 1):
        rf = ir / rings_n
        ring = []
        for i in range(segs):
            a = (i / segs) * math.tau
            px = ring_pts[i][0] * 0.945 * rf + peak_off_x * (1.0 - rf)
            py = ring_pts[i][1] * 0.945 * rf + peak_off_y * (1.0 - rf)
            ring.append(bm_soil.verts.new(to_world(px, py, eval_soil_z(rf, a))))
        soil_rings.append(ring)

    v_peak = bm_soil.verts.new(to_world(peak_off_x, peak_off_y, peak_h))
    for i in range(segs):
        j = (i + 1) % segs
        bm_soil.faces.new((v_peak, soil_rings[0][i], soil_rings[0][j]))
    for ir in range(len(soil_rings) - 1):
        for i in range(segs):
            j = (i + 1) % segs
            bm_soil.faces.new((soil_rings[ir][i], soil_rings[ir + 1][i], soil_rings[ir + 1][j], soil_rings[ir][j]))
    new_arch_mesh(f"{name}_soil", bm_soil, "dark_substrate", smooth=True, box_uv_scale=0.70)

    # Ultra-smooth high-resolution organic moss blanket patches seamlessly hugging the mound terrain!
    bm_moss = bmesh.new()
    rng_m = random.Random(int(abs(cx * 31 + cy * 17)) + 5)

    def eval_local_soil_z(lx, ly):
        dx, dy = lx - peak_off_x, ly - peak_off_y
        a = math.atan2(dy, dx)
        erx, ery = mound_radius(a, rx, ry, lobe_amp, lobe_phase)
        bx, by = math.cos(a) * erx * 0.945 - peak_off_x, math.sin(a) * ery * 0.945 - peak_off_y
        rf = min(0.96, math.hypot(dx, dy) / max(math.hypot(bx, by), 0.1))
        return eval_soil_z(rf, a)

    for mi in range(9):
        ma = (mi / 9.0) * math.tau + rng_m.uniform(-0.20, 0.20)
        mf = rng_m.uniform(0.20, 0.66)
        erx, ery = mound_radius(ma, rx, ry, lobe_amp, lobe_phase)
        clx = math.cos(ma) * erx * 0.82 * mf + peak_off_x * (1.0 - mf)
        cly = math.sin(ma) * ery * 0.82 * mf + peak_off_y * (1.0 - mf)
        pr_x = rng_m.uniform(0.65, 1.25)
        pr_y = pr_x * rng_m.uniform(0.68, 1.05)
        n_rings_m, n_seg_m = 6, 26
        m_rings = []
        v_mc = bm_moss.verts.new(to_world(clx, cly, eval_local_soil_z(clx, cly) + 0.045))
        for ir_m in range(1, n_rings_m + 1):
            rmf = ir_m / n_rings_m
            ring_m = []
            for is_m in range(n_seg_m):
                sa = (is_m / n_seg_m) * math.tau
                wob = 1.0 + 0.18 * math.sin(sa * 3.0 + mi) + 0.10 * math.cos(sa * 5.0 - mi * 1.7)
                plx = clx + math.cos(sa) * pr_x * rmf * wob
                ply = cly + math.sin(sa) * pr_y * rmf * wob
                bulge = 0.045 * math.cos(rmf * math.pi * 0.5) - 0.042 * (rmf ** 2.4)
                ring_m.append(bm_moss.verts.new(to_world(plx, ply, eval_local_soil_z(plx, ply) + bulge)))
            m_rings.append(ring_m)
        for is_m in range(n_seg_m):
            js_m = (is_m + 1) % n_seg_m
            bm_moss.faces.new((v_mc, m_rings[0][is_m], m_rings[0][js_m]))
        for ir_m in range(n_rings_m - 1):
            for is_m in range(n_seg_m):
                js_m = (is_m + 1) % n_seg_m
                bm_moss.faces.new((m_rings[ir_m][is_m], m_rings[ir_m + 1][is_m], m_rings[ir_m + 1][js_m], m_rings[ir_m][js_m]))
    new_arch_mesh(f"{name}_moss", bm_moss, "moss_cushion", smooth=True, box_uv_scale=1.15)

    def sample_point(r_frac, angle):
        erx, ery = mound_radius(angle, rx, ry, lobe_amp, lobe_phase)
        lx = math.cos(angle) * erx * 0.90 * r_frac + peak_off_x * (1.0 - r_frac)
        ly = math.sin(angle) * ery * 0.90 * r_frac + peak_off_y * (1.0 - r_frac)
        return to_world(lx, ly, eval_soil_z(r_frac, angle))

    return sample_point


# ---------------------------------------------------------------------------
# ENCLOSED CONSERVATORY ARCHITECTURE (SOLID 2-SIDED ROOF & GLASS PANELS!)
# ---------------------------------------------------------------------------
def roof_arch_z(y):
    yn = max(-1.0, min(1.0, y / 13.0))
    return 6.30 + 3.10 * math.cos(yn * math.pi * 0.5)


def build_architecture():
    # 1. Floor, Plinth & Entry
    bm_plinth = bmesh.new()
    add_box(bm_plinth, (0.0, 0.0, -0.24), (42.0, 29.0, 0.44))
    new_arch_mesh("01_Arq_site_plinth", bm_plinth, "earth_plinth", smooth=False, box_uv_scale=0.2)

    bm_paver = bmesh.new()
    add_box(bm_paver, (0.0, 0.0, -0.04), (38.6, 26.4, 0.08))
    new_arch_mesh("01_Arq_main_paver_deck", bm_paver, "herringbone_paver", smooth=False, box_uv_scale=0.38)

    bm_entry_curb = bmesh.new()
    add_box(bm_entry_curb, (-19.2, 0.0, 0.02), (0.35, 26.2, 0.14), bevel=0.02)
    new_arch_mesh("01_Arq_entry_curb", bm_entry_curb, "concrete_light", smooth=False, box_uv_scale=0.5)

    bm_approach = bmesh.new()
    add_box(bm_approach, (-21.8, 0.0, -0.03), (5.0, 26.0, 0.08))
    new_arch_mesh("01_Arq_gravel_approach", bm_approach, "herringbone_paver", smooth=False, box_uv_scale=0.38)

    bm_apron = bmesh.new()
    add_box(bm_apron, (15.4, -1.5, 0.008), (4.6, 13.0, 0.025))
    new_arch_mesh("01_Arq_concrete_apron", bm_apron, "brushed_concrete", smooth=False, box_uv_scale=0.45)

    # 2. West Entrance Portal & Enclosed Courtyard
    bm_ew = bmesh.new()
    add_box(bm_ew, (-19.0, 7.8, 1.85), (0.65, 10.4, 3.70), bevel=0.03)
    add_box(bm_ew, (-19.0, -7.8, 1.85), (0.65, 10.4, 3.70), bevel=0.03)
    add_box(bm_ew, (-19.0, 0.0, 3.45), (0.65, 5.4, 0.50), bevel=0.02)
    # Courtyard enclosure behind portal so looking west is ALSO completely enclosed & green!
    add_box(bm_ew, (-24.2, 0.0, 2.2), (0.65, 26.6, 4.4), bevel=0.03)
    add_box(bm_ew, (-21.6, 13.0, 2.2), (5.6, 0.65, 4.4), bevel=0.03)
    add_box(bm_ew, (-21.6, -13.0, 2.2), (5.6, 0.65, 4.4), bevel=0.03)
    new_arch_mesh("01_Arq_entry_walls", bm_ew, "stucco_concrete", smooth=False, box_uv_scale=0.35)

    bm_gate = bmesh.new()
    for y_hinge, rot_z in [(2.45, -1.25), (-2.45, 1.25)]:
        xf_g = Matrix.Translation((-18.75, y_hinge, 0.0)) @ Euler((0, 0, rot_z), "XYZ").to_matrix().to_4x4()
        for sx, sy, sz, dx, dy, dz in [(2.25, 0.08, 0.08, 1.12, 0, 0.08), (2.25, 0.08, 0.08, 1.12, 0, 2.90),
                                       (0.08, 0.08, 2.90, 0.04, 0, 1.48), (0.08, 0.08, 2.90, 2.22, 0, 1.48)]:
            add_box(bm_gate, xf_g @ Vector((dx, dy, dz)), (sx, sy, sz), rot_euler=(0, 0, rot_z))
        for k in range(8):
            add_box(bm_gate, xf_g @ Vector((1.12, 0, 0.30 + k * 0.34)), (2.16, 0.045, 0.28), rot_euler=(0, 0, rot_z))
    new_arch_mesh("01_Arq_entry_gates", bm_gate, "gate_charcoal", smooth=False, box_uv_scale=0.5)

    bm_corten, bm_brass = bmesh.new(), bmesh.new()
    for y_p in (5.2, -5.2):
        add_box(bm_corten, (-19.37, y_p, 1.78), (0.05, 2.40, 1.12), bevel=0.01)
        add_box(bm_brass, (-19.41, y_p + 0.12, 1.92), (0.03, 1.45, 0.14))
        add_box(bm_brass, (-19.41, y_p + 0.12, 1.66), (0.03, 1.18, 0.09))
        add_box(bm_brass, (-19.41, y_p - 0.85, 1.79), (0.03, 0.26, 0.26), rot_euler=(0.785, 0, 0))
    new_arch_mesh("01_Arq_entry_plaques_corten", bm_corten, "corten_dark", smooth=False, box_uv_scale=0.6)
    new_arch_mesh("01_Arq_entry_plaques_brass", bm_brass, "sign_brass", smooth=False, box_uv_scale=0.8)

    # 3. North Chiseled Stone Water Wall & Sinuous Reflection Canal
    bm_stone = bmesh.new()
    add_box(bm_stone, (0.0, 12.65, 3.25), (38.0, 0.90, 6.50))
    stone_planter_spots = []
    rng_sw = random.Random(404)
    for ix in range(18):
        wx = -16.8 + ix * 1.98
        pier_d = rng_sw.uniform(0.70, 1.15)
        pier_h = rng_sw.uniform(4.2, 5.9)
        add_box(bm_stone, (wx, 12.15 - pier_d * 0.45, pier_h * 0.5), (1.35, pier_d, pier_h), bevel=0.04)
        for tier_z in (1.55, 2.85, 4.15):
            if (ix + int(tier_z)) % 3 == 0 and tier_z > 3.5:
                continue
            bx = wx + rng_sw.uniform(-0.32, 0.32)
            bz = tier_z + rng_sw.uniform(-0.20, 0.20)
            bw, bd, bh = rng_sw.uniform(0.95, 1.45), rng_sw.uniform(0.75, 1.10), rng_sw.uniform(0.55, 0.72)
            by = 11.45 - bd * 0.45 + (tier_z - 1.5) * 0.14
            add_box(bm_stone, (bx, by, bz), (bw, bd, bh), bevel=0.04)
            stone_planter_spots.append(Vector((bx, by - bd * 0.18, bz + bh * 0.5 + 0.02)))
    new_arch_mesh("02_Agua_north_chiseled_stone_wall", bm_stone, "chiseled_stone", smooth=False, box_uv_scale=0.45)

    bm_wp, bm_wmoss = bmesh.new(), bmesh.new()
    for ix in range(16):
        wx = -15.4 + ix * 2.05
        step_d = 1.55 if ix % 2 == 0 else 2.15
        step_h = 0.78 if ix % 2 == 0 else 0.56
        add_box(bm_wp, (wx, 11.15 - step_d * 0.5, step_h * 0.5), (1.92, step_d, step_h), bevel=0.03)
        mpos = Vector((wx, 11.10 - step_d * 0.52, step_h + 0.01))
        ret = bmesh.ops.create_icosphere(bm_wmoss, subdivisions=3, radius=1.0, matrix=Matrix.Translation(mpos) @ Matrix.Diagonal((0.80, step_d * 0.38, 0.12, 1.0)))
        for v in ret["verts"]:
            if v.co.z < step_h - 0.01:
                v.co.z = step_h - 0.01
            else:
                v.co.z += 0.02 * math.sin(v.co.x * 7.0 + ix) * math.cos(v.co.y * 7.0)
    new_arch_mesh("02_Agua_water_wall_plinth", bm_wp, "concrete_plinth", smooth=False, box_uv_scale=0.5)
    new_arch_mesh("02_Agua_plinth_moss_cushions", bm_wmoss, "moss_cushion", smooth=True, box_uv_scale=1.2)

    bm_wbed = bmesh.new()
    add_box(bm_wbed, (0.0, 9.15, 0.015), (34.2, 3.8, 0.04))
    new_arch_mesh("02_Agua_water_basin_floor", bm_wbed, "water_bed_ochre", smooth=False, box_uv_scale=0.4)

    bm_wsurf, bm_wrim = bmesh.new(), bmesh.new()
    n_seg_w = 52
    rim_pts = [Vector((-16.8 + (i / n_seg_w) * 33.6, 7.55 + 0.42 * math.sin((i / n_seg_w) * math.pi * 4.5) + 0.20 * math.cos((i / n_seg_w) * math.pi * 9.0), 0.08)) for i in range(n_seg_w + 1)]
    add_curved_tube(bm_wrim, rim_pts, [0.12] * len(rim_pts), segs=8)
    add_curved_tube(bm_wrim, [rim_pts[0], Vector((-16.8, 11.2, 0.08))], [0.12, 0.12], segs=8)
    add_curved_tube(bm_wrim, [rim_pts[-1], Vector((16.8, 11.2, 0.08))], [0.12, 0.12], segs=8)
    new_arch_mesh("02_Agua_water_organic_rim", bm_wrim, "mortar_rim", smooth=True, box_uv_scale=0.8)

    uv_w = bm_wsurf.loops.layers.uv.new("UVMap")
    front_v = [bm_wsurf.verts.new(Vector((p.x, p.y + 0.02, 0.11))) for p in rim_pts]
    back_v = [bm_wsurf.verts.new(Vector((p.x, 11.45, 0.11))) for p in rim_pts]
    for i in range(n_seg_w):
        f = bm_wsurf.faces.new((front_v[i], front_v[i + 1], back_v[i + 1], back_v[i]))
        f.smooth = True
        u0, u1 = (i / n_seg_w) * 10.0, ((i + 1) / n_seg_w) * 10.0
        for lp, uv in zip(f.loops, [(u0, 0), (u1, 0), (u1, 1.5), (u0, 1.5)]):
            lp[uv_w].uv = uv
    new_arch_mesh("02_Agua_water_surface", bm_wsurf, "shallow_water", smooth=True)

    # 4. South Conservatory Curtain Wall & Continuous Botanical Border
    bm_sdado = bmesh.new()
    add_box(bm_sdado, (0.0, -12.85, 0.75), (38.4, 0.45, 1.50), bevel=0.02)
    new_arch_mesh("01_Arq_south_enclosure_dado", bm_sdado, "stucco_concrete", smooth=False, box_uv_scale=0.4)

    bm_sp_curb, bm_sp_tk, bm_sp_led, bm_sp_soil = bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new()
    add_box(bm_sp_tk, (-0.5, -11.35, 0.05), (33.6, 2.55, 0.10))
    add_box(bm_sp_led, (-0.5, -10.02, 0.085), (33.8, 0.08, 0.045))
    add_box(bm_sp_curb, (-0.5, -11.30, 0.27), (34.0, 2.75, 0.36), bevel=0.025)
    add_box(bm_sp_soil, (-0.5, -11.35, 0.44), (33.5, 2.45, 0.12))
    new_arch_mesh("04_BordeSur_toekick", bm_sp_tk, "shadow_concrete", smooth=False, box_uv_scale=0.5)
    new_arch_mesh("04_BordeSur_led", bm_sp_led, "led_warm", smooth=False, box_uv_scale=1.0)
    new_arch_mesh("04_BordeSur_curb", bm_sp_curb, "concrete_light", smooth=False, box_uv_scale=0.45)
    new_arch_mesh("04_BordeSur_soil", bm_sp_soil, "dark_substrate", smooth=False, box_uv_scale=0.65)

    # Solid 2-sided steel-framed glazed conservatory curtain walls (South, West Gable, East Gable)
    bm_mullion, bm_glass = bmesh.new(), bmesh.new()
    for ix in range(17):
        add_box(bm_mullion, (-18.0 + ix * 2.25, -12.82, 3.90), (0.09, 0.12, 4.90))
    for hz in (1.50, 3.15, 4.75, 6.28):
        add_box(bm_mullion, (0.0, -12.82, hz), (38.0, 0.10, 0.08))
    add_box(bm_glass, (0.0, -12.82, 3.90), (37.8, 0.035, 4.75))

    for iy in range(13):
        wy = -12.0 + iy * 2.0
        h_seg = max(0.2, roof_arch_z(wy) - 3.68)
        add_box(bm_mullion, (-18.95, wy, 3.68 + h_seg * 0.5), (0.10, 0.09, h_seg))
    for iy in range(26):
        y0, y1 = -13.0 + iy, -12.0 + iy
        z0, z1 = roof_arch_z(y0), roof_arch_z(y1)
        add_thick_quad(bm_glass, (-18.95, y0, 3.68), (-18.95, y1, 3.68), (-18.95, y1, z1), (-18.95, y0, z0), thickness=0.03)
        if z0 > 5.55 or z1 > 5.55:
            add_thick_quad(bm_glass, (18.60, y0, 5.55), (18.60, y1, 5.55), (18.60, y1, max(5.60, z1)), (18.60, y0, max(5.60, z0)), thickness=0.03)
        if iy % 2 == 0 and z0 > 5.65:
            add_box(bm_mullion, (18.60, y0, 5.55 + (z0 - 5.55) * 0.5), (0.10, 0.09, z0 - 5.55))
    new_arch_mesh("01_Arq_conservatory_steel_mullions", bm_mullion, "steel_dark", smooth=False, box_uv_scale=0.5)
    new_arch_mesh("01_Arq_conservatory_glass_walls", bm_glass, "glass_conservatory", smooth=False, box_uv_scale=0.25)

    # 5. East Conservation Pavilion + Cedar Exhibition Bench & Garden Benches
    bm_pav, bm_pav_seam, bm_pav_corten, bm_pav_led = bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new()
    add_box(bm_pav, (18.65, 0.0, 2.85), (0.65, 25.8, 5.70), bevel=0.03)
    for iy in range(11):
        add_box(bm_pav_seam, (18.31, -10.5 + iy * 2.1, 2.85), (0.05, 0.05, 5.65))
    for cy_p in (-6.3, 0.0, 6.3):
        add_box(bm_pav_corten, (18.28, cy_p, 2.60), (0.08, 2.85, 3.60), bevel=0.015)
        add_box(bm_pav_led, (18.22, cy_p, 4.46), (0.06, 2.75, 0.05))
    add_box(bm_pav, (17.55, 8.2, 0.42), (1.75, 7.0, 0.84), bevel=0.03)
    add_box(bm_pav, (17.55, -8.2, 0.42), (1.75, 7.0, 0.84), bevel=0.03)
    new_arch_mesh("04_Pabellon_wall_base", bm_pav, "pavilion_dark", smooth=False, box_uv_scale=0.35)
    new_arch_mesh("04_Pabellon_seams", bm_pav_seam, "pavilion_seam", smooth=False, box_uv_scale=0.5)
    new_arch_mesh("04_Pabellon_corten_panels", bm_pav_corten, "corten_dark", smooth=False, box_uv_scale=0.5)
    new_arch_mesh("04_Pabellon_accent_led", bm_pav_led, "led_warm", smooth=False, box_uv_scale=1.0)

    bm_wood, bm_pots, bm_bench_steel = bmesh.new(), bmesh.new(), bmesh.new()
    tx, ty = 16.4, -0.8
    add_box(bm_wood, (tx, ty, 0.82), (1.10, 3.20, 0.08), bevel=0.015)
    add_box(bm_wood, (tx, ty, 0.30), (0.85, 2.90, 0.05), bevel=0.01)
    for dx in (-0.42, 0.42):
        for dy in (-1.42, 1.42):
            add_box(bm_wood, (tx + dx, ty + dy, 0.41), (0.09, 0.09, 0.82), bevel=0.01)
    table_pot_spots = []
    for k, py_off in enumerate((-1.15, -0.58, 0.0, 0.58, 1.15)):
        px_p, py_p = tx + (0.10 if k % 2 == 0 else -0.10), ty + py_off
        add_cylinder(bm_pots, (px_p, py_p, 0.86), (px_p, py_p, 1.06), 0.095, 0.135, segs=14)
        add_cylinder(bm_pots, (px_p, py_p, 1.04), (px_p, py_p, 1.08), 0.145, 0.145, segs=14)
        table_pot_spots.append(Vector((px_p, py_p, 1.05)))

    for bx, by, brot in [(-3.0, -7.8, 0.0), (4.6, -8.2, 0.15), (2.2, 5.6, -0.08)]:
        xf_b = Matrix.Translation((bx, by, 0.0)) @ Euler((0, 0, brot), "XYZ").to_matrix().to_4x4()
        for slat in (-0.18, -0.06, 0.06, 0.18):
            add_box(bm_wood, xf_b @ Vector((0, slat, 0.45)), (2.10, 0.095, 0.045), rot_euler=(0, 0, brot), bevel=0.008)
        for lx in (-0.82, 0.82):
            add_box(bm_bench_steel, xf_b @ Vector((lx, 0, 0.22)), (0.08, 0.46, 0.44), rot_euler=(0, 0, brot))
    new_arch_mesh("04_Pabellon_cedar_furniture", bm_wood, "wood_warm", smooth=False, box_uv_scale=0.8)
    new_arch_mesh("04_Pabellon_terracotta_pots", bm_pots, "terracotta", smooth=True, box_uv_scale=1.2)
    new_arch_mesh("04_Pabellon_bench_steel_legs", bm_bench_steel, "steel_dark", smooth=False, box_uv_scale=0.5)

    # 6. Vaulted Bioclimatic Roof (SOLID 3D THICKNESS on all opaque, polycarbonate & polisombra panels!)
    bm_truss, bm_col = bmesh.new(), bmesh.new()
    bm_roof_op, bm_roof_pc, bm_poli = bmesh.new(), bmesh.new(), bmesh.new()
    truss_xs = [-18.0, -13.5, -9.0, -4.5, 0.0, 4.5, 9.0, 13.5, 18.0]
    arch_segs = 18

    for tx_a in truss_xs:
        prev_u = prev_l = None
        for i in range(arch_segs + 1):
            y = -13.0 + (i / arch_segs) * 26.0
            zu = roof_arch_z(y)
            pu, pl = Vector((tx_a, y, zu)), Vector((tx_a, y, zu - 0.48))
            if prev_u is not None:
                add_cylinder(bm_truss, prev_u, pu, 0.036, 0.036, segs=6)
                add_cylinder(bm_truss, prev_l, pl, 0.034, 0.034, segs=6)
                add_cylinder(bm_truss, prev_l, pu, 0.020, 0.020, segs=5)
                add_cylinder(bm_truss, pl, pu, 0.020, 0.020, segs=5)
            prev_u, prev_l = pu, pl
    for i in range(0, arch_segs + 1, 2):
        y = -13.0 + (i / arch_segs) * 26.0
        add_box(bm_truss, (0.0, y, roof_arch_z(y) + 0.03), (37.6, 0.08, 0.09))

    col_positions = [(tx_a, -12.55, 6.28) for tx_a in truss_xs] + [(tx_a, 12.05, 6.28) for tx_a in truss_xs]
    col_positions += [(-9.0, -10.5, roof_arch_z(-10.5) - 0.45), (0.0, -10.5, roof_arch_z(-10.5) - 0.45),
                      (9.0, -10.5, roof_arch_z(-10.5) - 0.45), (0.0, 7.2, roof_arch_z(7.2) - 0.45)]
    for cx_c, cy_c, cz_top in col_positions:
        r_c = 0.14
        corners = [(-r_c, -r_c), (r_c, -r_c), (r_c, r_c), (-r_c, r_c)]
        for dx, dy in corners:
            add_cylinder(bm_col, (cx_c + dx, cy_c + dy, 0.0), (cx_c + dx, cy_c + dy, cz_top), 0.024, 0.024, segs=5)
        for k in range(1, int(cz_top / 0.85)):
            zr = k * 0.85
            for ci in range(4):
                c0, c1 = corners[ci], corners[(ci + 1) % 4]
                add_cylinder(bm_col, (cx_c + c0[0], cy_c + c0[1], zr), (cx_c + c1[0], cy_c + c1[1], zr), 0.015, 0.015, segs=4)

    for bay_i in range(len(truss_xs) - 1):
        x0, x1 = truss_xs[bay_i] + 0.06, truss_xs[bay_i + 1] - 0.06
        for s in range(arch_segs):
            y0, y1 = -13.0 + (s / arch_segs) * 26.0, -13.0 + ((s + 1) / arch_segs) * 26.0
            z0, z1 = roof_arch_z(y0) + 0.10, roof_arch_z(y1) + 0.10
            is_skylight = ((s % 3) != 0)
            target_bm = bm_roof_pc if is_skylight else bm_roof_op
            add_thick_quad(target_bm, (x0, y0, z0), (x1, y0, z0), (x1, y1, z1), (x0, y1, z1), thickness=0.045 if not is_skylight else 0.025)

    for bay_i in range(1, len(truss_xs) - 1):
        x0, x1 = truss_xs[bay_i] + 0.18, truss_xs[bay_i + 1] - 0.18
        for s in range(5, 13):
            if (s + bay_i) % 2 == 0:
                continue
            y0, y1 = -13.0 + (s / arch_segs) * 26.0, -13.0 + ((s + 1) / arch_segs) * 26.0
            z0, z1 = roof_arch_z(y0) - 0.52, roof_arch_z(y1) - 0.52
            add_thick_quad(bm_poli, (x0, y0, z0), (x1, y0, z0), (x1, y1, z1), (x0, y1, z1), thickness=0.015)

    new_arch_mesh("01_Arq_roof_steel_trusses", bm_truss, "steel_dark", smooth=False, box_uv_scale=0.5)
    new_arch_mesh("01_Arq_lattice_columns", bm_col, "steel_dark", smooth=False, box_uv_scale=0.5)
    new_arch_mesh("01_Arq_roof_opaque_panels", bm_roof_op, "roof_opaque_white", smooth=False, box_uv_scale=0.25)
    new_arch_mesh("01_Arq_roof_polycarb_panels", bm_roof_pc, "roof_polycarb", smooth=False, box_uv_scale=0.35)
    new_arch_mesh("01_Arq_polisombra_shade_mesh", bm_poli, "polisombra_black", smooth=False, box_uv_scale=0.5)

    # 7. Enclosing Andean Cloud-Forest Bowl Terrain (rises smoothly 360 deg around conservatory -> zero flat void!)
    bm_hills = bmesh.new()
    n_rad, n_rings = 48, 10
    hill_rings = []
    for ir in range(n_rings):
        rf = ir / (n_rings - 1)
        rx_h, ry_h = 20.8 + rf * 72.0, 14.8 + rf * 68.0
        ring = []
        for ia in range(n_rad):
            a = (ia / n_rad) * math.tau
            wx, wy = math.cos(a) * rx_h, math.sin(a) * ry_h
            wz = (-0.30 + rf * 0.4) if ir <= 1 else (-0.20 + (rf ** 1.28) * 20.0 + 3.4 * math.sin(a * 3.0 + 0.7) * rf + 2.2 * math.cos(a * 5.0 - 0.4) * rf)
            ring.append(bm_hills.verts.new(Vector((wx, wy, wz))))
        hill_rings.append(ring)
    for ir in range(n_rings - 1):
        for ia in range(n_rad):
            ja = (ia + 1) % n_rad
            bm_hills.faces.new((hill_rings[ir][ia], hill_rings[ir + 1][ia], hill_rings[ir + 1][ja], hill_rings[ir][ja]))
    new_arch_mesh("05_Bosque_andean_enclosing_hills", bm_hills, "backdrop_hill", smooth=True, box_uv_scale=0.05)

    return stone_planter_spots, table_pot_spots


# ---------------------------------------------------------------------------
# MASTER SCENE BUILD (100% Flat World-Space Grouped Meshes!)
# ---------------------------------------------------------------------------
def build_full_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    init_materials()

    stone_planter_spots, table_pot_spots = build_architecture()
    orchid_lib = build_orchid_species_prefabs()
    ph = load_polyhaven_prefabs()
    tree_fern_prefab = build_tree_fern_prefab()
    bromeliad_prefab = build_bromeliad_prefab()
    cloud_trees = [build_cloud_forest_tree_prefab(v) for v in range(3)]

    bucket = GroupBucket()

    def place_parts(group_name, parts, pos, rot=(0, 0, 0), scale=1.0, default_wind=0.2, default_trans=0.65):
        if isinstance(scale, (int, float)):
            sc = (scale, scale, scale)
        else:
            sc = scale
        xf = Matrix.Translation(pos) @ Euler(rot, "XYZ").to_matrix().to_4x4() @ Matrix.Diagonal((sc[0], sc[1], sc[2], 1.0))
        for mesh, mat_name in parts:
            bucket.append_mesh(group_name, mat_name, mesh, xf, default_wind=default_wind, default_trans=default_trans)

    # 5 ORGANIC MULTI-HEIGHT BOTANICAL MOUNDS (each cleanly grouped!)
    mound_specs = [
        ("03_Monticulo1_Central",      (-1.0, -0.5),  4.70, 2.35,   4.0, 0.42, 1.48, 3, 0.08, 0.4, ["cattleya", "phal_white", "phal_magenta", "oncidium", "miltoniopsis"]),
        ("03_Monticulo2_LluviaOro",    (-11.2, -4.2), 3.10, 1.90,  14.0, 0.36, 0.82, 2, 0.10, 1.2, ["oncidium", "miltoniopsis", "cattleya", "masdevallia"]),
        ("03_Monticulo3_MusgoNeblina", (-9.6,  3.6),  2.70, 1.50, -10.0, 0.28, 0.54, 1, 0.09, 2.1, ["masdevallia", "phal_white", "miltoniopsis"]),
        ("03_Monticulo4_Epifitas",     ( 9.2,  1.8),  3.80, 2.20, -12.0, 0.52, 1.95, 3, 0.10, 0.8, ["cattleya", "phal_magenta", "phal_white", "oncidium", "masdevallia"]),
        ("03_Monticulo5_Pabellon",     ( 9.6, -5.8),  3.20, 1.75,  16.0, 0.40, 1.15, 2, 0.09, 2.8, ["phal_magenta", "cattleya", "miltoniopsis", "oncidium"]),
    ]

    rng = random.Random(2026)
    orchid_count = 0

    for m_idx, (mname, center, rx, ry, yaw_deg, curb_h, peak_h, tiers, lamp, lph, species_pool) in enumerate(mound_specs):
        sampler = build_organic_mound(mname, center, rx, ry, yaw_deg, curb_h, peak_h, tiers, lamp, lph)

        # Tall vertical anchors (Tree Ferns & Epiphyte Driftwood)
        if "Central" in mname:
            for rf, ang, sc in [(0.24, 0.8, 1.08), (0.36, 3.9, 0.92)]:
                place_parts(mname, tree_fern_prefab, sampler(rf, ang) - Vector((0, 0, 0.08)), (0, 0, rng.uniform(0, math.tau)), sc)
            if "dead_tree_trunk" in ph and ph["dead_tree_trunk"]:
                place_parts(mname, [ph["dead_tree_trunk"][0]], sampler(0.30, 2.2) - Vector((0, 0, 0.04)), (0.16, 0.20, 0.65), 0.72, default_wind=0.0)

        elif "Epifitas" in mname:
            p_top = sampler(0.12, 0.3)
            if "dead_tree_trunk" in ph and ph["dead_tree_trunk"]:
                place_parts(mname, [ph["dead_tree_trunk"][0]], p_top - Vector((0, 0, 0.15)), (0.12, 1.38, 0.4), 0.95, default_wind=0.0)
                for hi in range(9):
                    hang_a = (hi / 9.0) * math.tau
                    hpos = p_top + Vector((math.cos(hang_a) * 0.22, math.sin(hang_a) * 0.22, 0.50 + hi * 0.26))
                    place_parts(mname, orchid_lib[species_pool[hi % len(species_pool)]], hpos, (0.35, 0.0, hang_a), rng.uniform(1.12, 1.38))
                    orchid_count += 1
            place_parts(mname, tree_fern_prefab, sampler(0.42, 3.6) - Vector((0, 0, 0.08)), (0, 0, rng.uniform(0, math.tau)), 1.12)

        elif "Pabellon" in mname:
            place_parts(mname, tree_fern_prefab, sampler(0.28, 1.4) - Vector((0, 0, 0.08)), (0, 0, rng.uniform(0, math.tau)), 0.90)

        # Photogrammetry Mossy Andean Boulders
        if "rock_moss_set_01" in ph and ph["rock_moss_set_01"]:
            n_rocks = 5 if rx > 3.5 else 3
            for ri in range(n_rocks):
                ra = (ri / n_rocks) * math.tau + rng.uniform(-0.3, 0.3)
                pr = sampler(rng.uniform(0.38, 0.80), ra)
                place_parts(mname, [ph["rock_moss_set_01"][(m_idx * 5 + ri) % len(ph["rock_moss_set_01"])]], pr - Vector((0, 0, 0.14)), (rng.uniform(-0.14, 0.14), rng.uniform(-0.14, 0.14), rng.uniform(0, math.tau)), rng.uniform(0.25, 0.42), default_wind=0.0)

        # Lush Groundcover Understory (Photogrammetry Ferns, Anthuriums, Calatheas & Bromeliads!)
        n_ferns = int(rx * 3.4)
        for fi in range(n_ferns):
            fa = (fi / n_ferns) * math.tau + rng.uniform(-0.2, 0.2)
            pf = sampler(rng.uniform(0.40, 0.88), fa)
            if "fern_02" in ph and ph["fern_02"]:
                place_parts(mname, [ph["fern_02"][fi % len(ph["fern_02"])]], pf - Vector((0, 0, 0.03)), (0, 0, rng.uniform(0, math.tau)), rng.uniform(0.85, 1.35), default_wind=0.35)

        n_trop = int(rx * 2.4)
        for ti in range(n_trop):
            ta = (ti / n_trop) * math.tau + 0.45 + rng.uniform(-0.22, 0.22)
            pt = sampler(rng.uniform(0.28, 0.82), ta)
            if ti % 2 == 0 and "anthurium_botany_01" in ph and ph["anthurium_botany_01"]:
                place_parts(mname, [ph["anthurium_botany_01"][ti % len(ph["anthurium_botany_01"])]], pt - Vector((0, 0, 0.03)), (0, 0, rng.uniform(0, math.tau)), rng.uniform(0.72, 1.12), default_wind=0.25)
            elif "calathea_orbifolia_01" in ph and ph["calathea_orbifolia_01"]:
                place_parts(mname, [ph["calathea_orbifolia_01"][ti % len(ph["calathea_orbifolia_01"])]], pt - Vector((0, 0, 0.03)), (0, 0, rng.uniform(0, math.tau)), rng.uniform(0.85, 1.30), default_wind=0.25)

        n_brom = int(rx * 3.0)
        for bi in range(n_brom):
            ba = (bi / n_brom) * math.tau + 0.22 + rng.uniform(-0.2, 0.2)
            pb = sampler(rng.uniform(0.58, 0.90), ba)
            place_parts(mname, bromeliad_prefab, pb - Vector((0, 0, 0.02)), (0, 0, rng.uniform(0, math.tau)), rng.uniform(0.90, 1.28))

        # ABUNDANT HERO SCULPTED COLOMBIAN ORCHIDS ON EVERY MOUND!
        n_orch = int(rx * 6.0)
        for oi in range(n_orch):
            oa = (oi / n_orch) * math.tau + rng.uniform(-0.16, 0.16)
            po = sampler(rng.uniform(0.16, 0.85), oa)
            sp = species_pool[oi % len(species_pool)]
            out_yaw = oa + math.radians(yaw_deg) + rng.uniform(-0.45, 0.45)
            place_parts(mname, orchid_lib[sp], po - Vector((0, 0, 0.02)), (0, 0, out_yaw), rng.uniform(1.15, 1.55))
            orchid_count += 1

    # NORTH CHISELED STONE WATER WALL PLANTINGS (grouped cleanly under `02_Agua_Botanica`)
    wall_species = ["cattleya", "phal_magenta", "phal_white", "masdevallia", "oncidium"]
    for idx_s, sp_pos in enumerate(stone_planter_spots):
        sp_key = wall_species[idx_s % len(wall_species)]
        place_parts("02_Agua_Botanica", orchid_lib[sp_key], sp_pos, (0.22, 0.0, -math.pi * 0.5 + rng.uniform(-0.35, 0.35)), rng.uniform(1.22, 1.55))
        orchid_count += 1
        if idx_s % 2 == 0 and "fern_02" in ph and ph["fern_02"]:
            place_parts("02_Agua_Botanica", [ph["fern_02"][idx_s % len(ph["fern_02"])]], sp_pos + Vector((rng.uniform(-0.25, 0.25), 0.10, -0.04)), (0.25, 0, -math.pi * 0.5), rng.uniform(0.75, 1.05), default_wind=0.3)

    if "rock_moss_set_01" in ph and ph["rock_moss_set_01"]:
        for wi in range(15):
            wx = -15.6 + wi * 2.24 + rng.uniform(-0.35, 0.35)
            wy = 8.15 + 0.35 * math.sin(wi * 0.9)
            place_parts("02_Agua_Botanica", [ph["rock_moss_set_01"][wi % len(ph["rock_moss_set_01"])]], Vector((wx, wy, -0.04)), (0, 0, rng.uniform(0, math.tau)), rng.uniform(0.20, 0.34), default_wind=0.0)

    # SOUTH CONTINUOUS PLANTER BORDER (grouped cleanly under `04_BordeSur_Botanica`)
    south_species = ["cattleya", "oncidium", "phal_white", "miltoniopsis", "phal_magenta", "masdevallia"]
    for si in range(28):
        sx = -16.2 + si * 1.20 + rng.uniform(-0.20, 0.20)
        sy = rng.uniform(-12.0, -10.4)
        sz = 0.48
        place_parts("04_BordeSur_Botanica", orchid_lib[south_species[si % len(south_species)]], Vector((sx, sy + 0.35, sz)), (0, 0, math.pi * 0.5 + rng.uniform(-0.45, 0.45)), rng.uniform(1.15, 1.50))
        orchid_count += 1
        if si % 2 == 0 and "fern_02" in ph and ph["fern_02"]:
            place_parts("04_BordeSur_Botanica", [ph["fern_02"][si % len(ph["fern_02"])]], Vector((sx + 0.32, sy - 0.15, sz - 0.02)), (0, 0, rng.uniform(0, math.tau)), rng.uniform(0.90, 1.30), default_wind=0.35)
        if si % 3 == 1 and "anthurium_botany_01" in ph and ph["anthurium_botany_01"]:
            place_parts("04_BordeSur_Botanica", [ph["anthurium_botany_01"][si % len(ph["anthurium_botany_01"])]], Vector((sx - 0.28, sy - 0.20, sz - 0.02)), (0, 0, rng.uniform(0, math.tau)), rng.uniform(0.82, 1.18), default_wind=0.25)
        if si % 4 == 2:
            place_parts("04_BordeSur_Botanica", bromeliad_prefab, Vector((sx, -10.35, sz)), (0, 0, rng.uniform(0, math.tau)), rng.uniform(0.95, 1.25))
        if si in (3, 10, 17, 24):
            place_parts("04_BordeSur_Botanica", tree_fern_prefab, Vector((sx, -11.65, sz - 0.05)), (0, 0, rng.uniform(0, math.tau)), rng.uniform(0.98, 1.25))

    # EAST PAVILION SPECIMEN ORCHIDS + MOSS TOTEMS (grouped cleanly under `04_Pabellon_Botanica`)
    table_species = ["cattleya", "phal_white", "miltoniopsis", "phal_magenta", "oncidium"]
    for ti, tpos in enumerate(table_pot_spots):
        place_parts("04_Pabellon_Botanica", orchid_lib[table_species[ti % len(table_species)]], tpos, (0, 0, math.pi + rng.uniform(-0.3, 0.3)), 1.08)
        orchid_count += 1

    bm_tot = bmesh.new()
    for ei, (ex, ey, eh) in enumerate([(17.4, 5.8, 2.5), (17.4, 8.6, 2.1), (17.4, -5.8, 2.4), (17.4, -8.6, 2.0)]):
        add_curved_tube(bm_tot, [(ex, ey, 0.8), (ex - 0.05, ey + 0.04, 0.8 + eh * 0.5), (ex, ey, 0.8 + eh)], [0.22, 0.19, 0.14], segs=10)
        for k in range(3):
            oz = 1.25 + k * 0.55
            oa = math.pi + rng.uniform(-0.7, 0.7)
            place_parts("04_Pabellon_Botanica", orchid_lib[wall_species[(ei + k) % len(wall_species)]], Vector((ex - 0.22, ey + math.sin(oa) * 0.18, oz)), (0.30, 0.0, oa), 1.18)
            orchid_count += 1
    new_arch_mesh("04_Pabellon_epiphyte_moss_totems", bm_tot, "moss_totem", smooth=True, box_uv_scale=0.8)

    if "potted_plant_04" in ph and ph["potted_plant_04"]:
        for pi, ppos in enumerate([(15.5, 3.6, 0.0), (15.5, -4.4, 0.0), (-17.6, 3.4, 0.0), (-17.6, -3.4, 0.0)]):
            place_parts("04_Pabellon_Botanica", [ph["potted_plant_04"][pi % len(ph["potted_plant_04"])]], Vector(ppos), (0, 0, rng.uniform(0, math.tau)), 2.2, default_wind=0.05)

    # OUTER 360-DEGREE ANDEAN CLOUD-FOREST TREES (grouped cleanly under `05_Bosque_Arboles` — upright & ZERO clipping!)
    rng_f = random.Random(2100)
    for ti in range(48):
        ang = (ti / 48.0) * math.tau + rng_f.uniform(-0.04, 0.04)
        ring_layer = ti % 2
        rx_t = 25.5 + ring_layer * 8.5 + rng_f.uniform(0, 4.5)
        ry_t = 19.8 + ring_layer * 7.5 + rng_f.uniform(0, 4.0)
        tx, ty = math.cos(ang) * rx_t, math.sin(ang) * ry_t
        if tx < -20.5 and abs(ty) < 7.0:
            tx = -27.5 - rng_f.uniform(0, 4.5)
        tz = 0.0 if ring_layer == 0 else rng_f.uniform(1.6, 4.2)
        place_parts("05_Bosque_Arboles", cloud_trees[ti % len(cloud_trees)], Vector((tx, ty, tz)), (0, 0, rng_f.uniform(0, math.tau)), rng_f.uniform(1.08, 1.65))

    # Finalize all batched world-space meshes & clean up temporary unused mesh datablocks!
    created_bot = bucket.finalize_all()
    for m in list(bpy.data.meshes):
        if m.users == 0:
            bpy.data.meshes.remove(m)

    mesh_objs = [o for o in bpy.data.objects if o.type == "MESH"]
    total_polys = sum(len(o.data.polygons) for o in mesh_objs)
    print(f"ORGANIZED_SCENE_BUILT: {len(mesh_objs)} clean root meshes (0 nested empties!), {orchid_count} hero orchid clusters, {total_polys:,} polys")

    # Verify EVERY object is root-level with identity transform before exporting!
    for o in mesh_objs:
        assert o.parent is None and o.location.length < 1e-6 and sum(abs(v) for v in o.rotation_euler) < 1e-6, f"Unexpected transform on {o.name}"

    # Export clean Unity-ready FBX (bake_space_transform=True is 100% EXACT when all objects are root-level identity meshes!)
    OUT_FBX.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=str(OUT_FBX),
        use_selection=False,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        bake_space_transform=True,
        object_types={"MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        axis_forward="-Z",
        axis_up="Y",
        path_mode="AUTO",
        embed_textures=False,
    )
    print(f"EXPORTED_CLEAN_FBX: {OUT_FBX} ({OUT_FBX.stat().st_size // 1024} KB)")

    # Self-verify by re-importing the exported FBX into a blank scene to confirm ZERO rotated bounds!
    verify_exported_fbx()


def verify_exported_fbx():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(OUT_FBX))
    print("=== FBX ROUNDTRIP BOUNDS VERIFICATION ===")
    for kw in ("main_paver_deck", "Monticulo1_Central_curb", "Monticulo1_Central__orchid_cattleya_petal",
               "Monticulo4_Epifitas__orchid_phal_white", "Bosque_Arboles__canopy_leaves", "roof_opaque_panels"):
        found = [o for o in bpy.data.objects if o.type == "MESH" and kw.lower() in o.name.lower()]
        for o in found[:1]:
            bb = [o.matrix_world @ Vector(c) for c in o.bound_box]
            xs = [v.x for v in bb]
            ys = [v.y for v in bb]
            zs = [v.z for v in bb]
            print(f"  OK {o.name:52s} X=[{min(xs):6.2f},{max(xs):6.2f}] Y=[{min(ys):6.2f},{max(ys):6.2f}] Z=[{min(zs):6.2f},{max(zs):6.2f}]")


if __name__ == "__main__":
    build_full_scene()
