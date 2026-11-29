"""
Bouwt SM_Prop_Gsm: een realistische moderne smartphone (7,15 x 14,95 x 0,78 cm).

Run in Blender (Scripting-tab) of via de MCP. Resultaat:
  - blender/models/props/SM_Prop_Gsm.blend
  - mixed_reality/Assets/Art/Props/SM_Prop_Gsm.fbx
Het scherm kijkt naar +Z (Blender); in Unity ligt de gsm dan plat met het scherm omhoog (+Y).
De empty 'ScreenAnchor' staat in het midden van het scherm: daar komt de UI-canvas.
Eén mesh, 4 materialen: M_Gsm_Metal, M_Gsm_Back, M_Gsm_Screen, M_Gsm_Lens.
"""

import math
import os

import bmesh
import bpy
from mathutils import Matrix, Vector

W, H, T = 0.0715, 0.1495, 0.0078   # breedte, hoogte, dikte (m)
R = 0.0105                         # hoekradius in het vlak
EDGE_R = 0.0024                    # afronding rand
BEZEL = 0.0022                     # zwarte rand rond het scherm
SCREEN_RAISE = 0.00005             # scherm net boven de rand tegen z-fighting

# Materiaalslots
METAL, BACK, SCREEN, LENS = 0, 1, 2, 3


def find_repo_root():
    folder = os.path.dirname(os.path.abspath(bpy.data.filepath or __file__))
    while True:
        if os.path.isdir(os.path.join(folder, "mixed_reality", "Assets")):
            return folder
        parent = os.path.dirname(folder)
        if parent == folder:
            raise RuntimeError("Repo-root niet gevonden")
        folder = parent


def make_material(name, color, metallic, roughness, coat=0.0, coat_rough=0.03, spec=0.5):
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if "Coat Weight" in bsdf.inputs:
        bsdf.inputs["Coat Weight"].default_value = coat
        bsdf.inputs["Coat Roughness"].default_value = coat_rough
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = spec
    mat.diffuse_color = (*color, 1.0)
    mat.metallic = metallic
    mat.roughness = roughness
    return mat


def rounded_rect(w, h, r, seg):
    pts = []
    corners = [(w / 2 - r, h / 2 - r, 0), (-w / 2 + r, h / 2 - r, 90),
               (-w / 2 + r, -h / 2 + r, 180), (w / 2 - r, -h / 2 + r, 270)]
    for cx, cy, a0 in corners:
        for i in range(seg + 1):
            a = math.radians(a0 + 90 * i / seg)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


def add_slab(bm, w, h, r, z0, z1, seg=10, bevel=0.0, mat=METAL, cx=0.0, cy=0.0):
    """Afgeronde plaat tussen z0 en z1; geeft de nieuwe faces terug."""
    verts = [bm.verts.new((cx + x, cy + y, z0)) for x, y in rounded_rect(w, h, r, seg)]
    face = bm.faces.new(verts)
    ext = bmesh.ops.extrude_face_region(bm, geom=[face])
    new_verts = [v for v in ext["geom"] if isinstance(v, bmesh.types.BMVert)]
    bmesh.ops.translate(bm, vec=(0, 0, z1 - z0), verts=new_verts)
    faces = [f for f in ext["geom"] if isinstance(f, bmesh.types.BMFace)] + [face]
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    for f in faces:
        f.material_index = mat
    if bevel > 0:
        edges = {e for f in faces if abs(f.normal.z) > 0.99 for e in f.edges}
        bmesh.ops.bevel(bm, geom=list(edges), offset=bevel, segments=3, profile=0.55, affect='EDGES')
    return faces


def add_cylinder(bm, radius, depth, pos, mat, seg=28, axis='Z', r2=None):
    rot = {'Z': Matrix.Identity(4), 'Y': Matrix.Rotation(math.pi / 2, 4, 'X'),
           'X': Matrix.Rotation(math.pi / 2, 4, 'Y')}[axis]
    m = Matrix.Translation(pos) @ rot
    res = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=seg,
                                radius1=radius, radius2=radius if r2 is None else r2,
                                depth=depth, matrix=m)
    for v in res["verts"]:
        for f in v.link_faces:
            f.material_index = mat


def add_box(bm, size, pos, mat, bevel=0.0004):
    res = bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Translation(pos) @ Matrix.Diagonal((*size, 1.0)))
    bm_verts = res["verts"]
    faces = {f for v in bm_verts for f in v.link_faces}
    for f in faces:
        f.material_index = mat
    if bevel > 0:
        edges = {e for f in faces for e in f.edges}
        bmesh.ops.bevel(bm, geom=list(edges), offset=bevel, segments=2, profile=0.6, affect='EDGES')


def main():
    for o in list(bpy.data.objects):
        if o.name in ("SM_Prop_Gsm", "ScreenAnchor"):
            bpy.data.objects.remove(o, do_unlink=True)

    mats = [
        make_material("M_Gsm_Metal", (0.34, 0.33, 0.32), 1.0, 0.30),                      # titanium
        make_material("M_Gsm_Back", (0.030, 0.045, 0.060), 0.0, 0.22, coat=0.6, coat_rough=0.12),  # mat glas
        make_material("M_Gsm_Screen", (0.002, 0.002, 0.003), 0.0, 0.04, coat=1.0, coat_rough=0.01),
        make_material("M_Gsm_Lens", (0.002, 0.002, 0.004), 0.2, 0.03, coat=1.0, coat_rough=0.01),
    ]

    bm = bmesh.new()

    # --- Body: frame + glas achter + scherm voor ---------------------------------
    body = add_slab(bm, W, H, R, -T / 2, T / 2, seg=10, bevel=EDGE_R, mat=METAL)
    front = max((f for f in bm.faces if f.normal.z > 0.99), key=lambda f: f.calc_area())
    back = max((f for f in bm.faces if f.normal.z < -0.99), key=lambda f: f.calc_area())
    back.material_index = BACK

    inset = bmesh.ops.inset_individual(bm, faces=[front], thickness=BEZEL, use_even_offset=True)
    front.material_index = SCREEN
    for f in bm.faces:
        if f.normal.z > 0.99 and f is not front:
            f.material_index = SCREEN            # zwarte bezel
    screen_center_z = T / 2 - EDGE_R * 0.0 + SCREEN_RAISE
    for v in front.verts:
        v.co.z += SCREEN_RAISE

    # --- Camera-eiland ------------------------------------------------------------
    cx, cy = -0.0185, H / 2 - 0.0215
    bump = 0.0017
    add_slab(bm, 0.0345, 0.0345, 0.0085, -T / 2 - bump, -T / 2 + 0.0003, seg=6, bevel=0.0006, mat=BACK, cx=cx, cy=cy)
    zb = -T / 2 - bump
    lens_pos = [(-0.0085, 0.0085), (-0.0085, -0.0085), (0.0085, -0.0085)]
    for lx, ly in lens_pos:
        p = (cx + lx, cy + ly)
        add_cylinder(bm, 0.0070, 0.0016, (p[0], p[1], zb - 0.0008), METAL, seg=36)          # ring
        add_cylinder(bm, 0.0054, 0.0020, (p[0], p[1], zb - 0.0009), LENS, seg=36)           # glas
        add_cylinder(bm, 0.0030, 0.0022, (p[0], p[1], zb - 0.0010), LENS, seg=24, r2=0.0024)  # lenscoating
    add_cylinder(bm, 0.0026, 0.0006, (cx + 0.0085, cy + 0.0085, zb - 0.0003), LENS, seg=20)  # flits
    add_cylinder(bm, 0.0010, 0.0007, (cx + 0.0085, cy + 0.0010, zb - 0.0003), LENS, seg=12)  # microfoon

    # --- Zijknoppen (X = rechts) ---------------------------------------------------
    add_box(bm, (0.0016, 0.0170, 0.0036), (W / 2 + 0.0002, 0.0260, 0.0), METAL)       # aan/uit
    add_box(bm, (0.0016, 0.0105, 0.0036), (-W / 2 - 0.0002, 0.0330, 0.0), METAL)      # volume +
    add_box(bm, (0.0016, 0.0105, 0.0036), (-W / 2 - 0.0002, 0.0170, 0.0), METAL)      # volume -
    add_box(bm, (0.0016, 0.0065, 0.0030), (-W / 2 - 0.0002, 0.0480, 0.0), METAL)      # actieknop

    # --- Onderkant: USB-C + luidsprekergaatjes ------------------------------------
    add_box(bm, (0.0088, 0.0008, 0.0026), (0.0, -H / 2 + 0.0003, 0.0), LENS, bevel=0.0010)
    for side in (-1, 1):
        for i in range(6):
            x = side * (0.0075 + 0.0018 * i + 0.0045)
            add_cylinder(bm, 0.00055, 0.0008, (x, -H / 2 + 0.0002, 0.0), LENS, seg=8, axis='Y')

    # --- Gladde schaduw met scherpe randen -----------------------------------------
    for f in bm.faces:
        f.smooth = True
    for e in bm.edges:
        if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > math.radians(38):
            e.smooth = False

    # --- UV (eenvoudig, wordt niet gebruikt: kleuren komen uit materialen) ---------
    uv = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        for l in f.loops:
            l[uv].uv = (l.vert.co.x / W + 0.5, l.vert.co.y / H + 0.5)

    mesh = bpy.data.meshes.new("SM_Prop_Gsm")
    bm.to_mesh(mesh)
    bm.free()
    for m in mats:
        mesh.materials.append(m)
    obj = bpy.data.objects.new("SM_Prop_Gsm", mesh)
    bpy.context.scene.collection.objects.link(obj)

    anchor = bpy.data.objects.new("ScreenAnchor", None)
    anchor.empty_display_type = 'PLAIN_AXES'
    anchor.empty_display_size = 0.01
    anchor.location = (0.0, 0.0, T / 2 + SCREEN_RAISE)
    bpy.context.scene.collection.objects.link(anchor)
    anchor.parent = obj

    return obj, anchor


def export(obj, anchor):
    root = find_repo_root()
    blend_dir = os.path.join(root, "blender", "models", "props")
    fbx_dir = os.path.join(root, "mixed_reality", "Assets", "Art", "Props")
    os.makedirs(blend_dir, exist_ok=True)
    os.makedirs(fbx_dir, exist_ok=True)

    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    anchor.select_set(True)
    bpy.context.view_layer.objects.active = obj

    fbx = os.path.join(fbx_dir, "SM_Prop_Gsm.fbx")
    bpy.ops.export_scene.fbx(
        filepath=fbx, use_selection=True, object_types={'MESH', 'EMPTY'},
        global_scale=1.0, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z', axis_up='Y', use_space_transform=True, bake_space_transform=True,
        use_mesh_modifiers=True, mesh_smooth_type='EDGE', add_leaf_bones=False,
        bake_anim=False, path_mode='AUTO', embed_textures=False)
    blend = os.path.join(blend_dir, "SM_Prop_Gsm.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend, copy=True)
    return fbx, blend


if __name__ == "__main__" or True:
    _obj, _anchor = main()
    print("[build_gsm] tris:", sum(len(p.vertices) - 2 for p in _obj.data.polygons))
