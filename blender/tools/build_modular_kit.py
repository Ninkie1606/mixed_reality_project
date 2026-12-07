"""
Bouwt de modulaire gebouwkit (Fase 1 van het VR School asset-plan) procedureel op.

Gebruik (Blender 5.x):
  - Scripting-tab -> Open dit bestand -> Run Script
  - of via Blender MCP: exec(open(<pad>).read())

Resultaat:
  - blender/models/environment/SM_Build_Kit.blend
  - mixed_reality/Assets/Art/Building/<AssetNaam>.fbx  (1 FBX per asset)

Conventies:
  - 1 unit = 1 m, Z-up in Blender. "Voorkant" (kamerzijde) = -Y.
  - Muren: lengte langs +X vanaf de oorsprong, dikte 0.2 m gecentreerd op de gridlijn (Y=0).
  - Wandprops (radiator, stopcontact, ...): oorsprong achteraan-midden, object steekt uit naar -Y.
  - Plafondprops (TL, rookmelder): oorsprong bovenaan-midden.
  - Deuren: oorsprong op de scharnierzijde onderaan.
  - UV0 = textures (cube project, 1 m schaal), UV1 = lightmap (smart project, geen overlap).
  - UCX_<naam>_NN = convexe collision-boxen als child.
"""

import json
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector

# Repo-root = twee mappen boven dit script (blender/tools/..), zodat het op elke pc werkt.
REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")) \
    if "__file__" in globals() else r"C:\0_school\3deJaar\Mixed_Reality\project"
BLEND_PATH = os.path.join(REPO, "blender", "models", "environment", "SM_Build_Kit.blend")
EXPORT_DIR = os.path.join(REPO, "mixed_reality", "Assets", "Art", "Building")
KIT_COLLECTION = "Build_Kit"

# name: (base rgba, metallic, roughness, emission rgb or None, emission strength)
MATERIALS = {
    "M_Wall_Paint_White": ((0.82, 0.81, 0.77, 1), 0.0, 0.9, None, 0),
    "M_Floor_Linoleum": ((0.30, 0.36, 0.34, 1), 0.0, 0.55, None, 0),
    "M_Concrete": ((0.50, 0.50, 0.48, 1), 0.0, 0.95, None, 0),
    "M_Wood_Light": ((0.62, 0.45, 0.28, 1), 0.0, 0.6, None, 0),
    "M_Metal_Painted": ((0.28, 0.35, 0.42, 1), 0.3, 0.5, None, 0),
    "M_Metal_White": ((0.88, 0.88, 0.86, 1), 0.2, 0.4, None, 0),
    "M_Metal_Chrome": ((0.80, 0.80, 0.80, 1), 1.0, 0.15, None, 0),
    "M_Glass": ((0.80, 0.90, 0.95, 0.2), 0.0, 0.05, None, 0),
    "M_Plastic_White": ((0.90, 0.90, 0.88, 1), 0.0, 0.5, None, 0),
    "M_Rubber_Black": ((0.03, 0.03, 0.03, 1), 0.0, 0.9, None, 0),
    "M_Paint_Red": ((0.70, 0.03, 0.02, 1), 0.0, 0.35, None, 0),
    "M_Emissive_Light": ((1.0, 0.98, 0.92, 1), 0.0, 0.5, (1.0, 0.98, 0.92), 3.0),
    "M_ExitSign": ((0.05, 0.75, 0.25, 1), 0.0, 0.4, (0.05, 0.9, 0.3), 2.0),
}

WT = 0.2      # wanddikte
WH = 3.0      # wandhoogte


# ----------------------------------------------------------------------------
# Materialen
# ----------------------------------------------------------------------------

def get_mat(name):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)
    rgba, metal, rough, emis, emis_str = MATERIALS[name]
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = rgba
    bsdf.inputs["Metallic"].default_value = metal
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Alpha"].default_value = rgba[3]
    if emis:
        bsdf.inputs["Emission Color"].default_value = (*emis, 1)
        bsdf.inputs["Emission Strength"].default_value = emis_str
    if rgba[3] < 1:
        mat.surface_render_method = 'BLENDED'
    mat.diffuse_color = rgba
    return mat


# ----------------------------------------------------------------------------
# Mesh-bouwer
# ----------------------------------------------------------------------------

class MB:
    """Kleine bmesh-helper: dozen, cilinders, muren met openingen, profielen."""

    # Automatische afwerking, per asset gezet door build_kit:
    # "all" = alle meubels/props (afschuining + rondere cilinders), "trim" = alleen metaal en hout
    # (architectuur), "off" = met de hand afgewerkte assets en collision.
    auto = "off"
    AUTO_BEVEL = 0.006
    NO_BEVEL = ("M_Glass", "M_Screen", "M_Emissive", "M_Mirror", "M_Poster", "M_ExitSign", "M_WorldMap",
                "M_Whiteboard", "M_Chalkboard", "M_Cork", "M_Sign_Letters")
    MORE_SEGMENTS = {6: 8, 8: 12, 10: 12, 12: 16, 16: 20}

    def auto_bevel(self, mn, mx, mat):
        if self.auto == "off" or mat.startswith(self.NO_BEVEL):
            return 0.0
        if self.auto == "trim" and not mat.startswith(("M_Metal", "M_Wood")):
            return 0.0
        thin = min(abs(mx[k] - mn[k]) for k in range(3))
        return min(self.AUTO_BEVEL, 0.2 * thin) if thin >= 0.008 else 0.0

    def segments(self, seg, radius):
        return self.MORE_SEGMENTS.get(seg, seg) if self.auto == "all" and radius >= 0.008 else seg

    def __init__(self):
        self.bm = bmesh.new()
        self.mats = []
        # 1 = afschuiningsvlak (vloeiende normals + randslijtage in de vertexkleur)
        self.bevel_layer = self.bm.faces.layers.int.new("bevel")
        # +-1/2/3 = dit vlak moet naar +-X/Y/Z kijken (open bakken, waar recalc_face_normals verkeerd gokt)
        self.facing_layer = self.bm.faces.layers.int.new("facing")

    def mi(self, mat):
        if mat not in self.mats:
            self.mats.append(mat)
        return self.mats.index(mat)

    def _face(self, verts, mat, smooth=False):
        f = self.bm.faces.new(verts)
        f.material_index = self.mi(mat)
        f.smooth = smooth
        return f

    def _chamfer_box(self, mn, mx, mat, skip, b):
        """Doos met één afschuiningssegment naar binnen: de buitenmaten blijven gelijk.
        Randen naast een weggelaten zijde worden niet afgeschuind (daar sluit andere geometrie aan)."""
        lo, hi = Vector(mn), Vector(mx)
        sides = [(axis, d) for axis in range(3) for d in (0, 1)]
        present = [(a, d) for a, d in sides if ('-', '+')[d] + 'xyz'[a] not in skip]
        verts = {}

        def vert(corner, face):
            # hoekpunt van vlak 'face' op doos-hoek 'corner', ingesprongen weg van de buurzijden die meedoen
            key = (corner, face)
            if key not in verts:
                co = [hi[k] if corner[k] else lo[k] for k in range(3)]
                for k in range(3):
                    if k != face[0] and (k, corner[k]) in present:
                        co[k] += -b if corner[k] else b
                verts[key] = self.bm.verts.new(co)
            return verts[key]

        def corner_of(values):
            return tuple(values[k] for k in range(3))

        def add(loop, outward, bevel):
            f = self._face(loop, mat)
            f.normal_update()
            if f.normal.dot(Vector(outward)) < 0:
                f.normal_flip()
            f[self.bevel_layer] = 1 if bevel else 0

        def direction(*faces):
            n = [0, 0, 0]
            for a, d in faces:
                n[a] = 1 if d else -1
            return n

        for face in present:
            a, d = face
            u, w = [k for k in range(3) if k != a]
            loop = [vert(corner_of({a: d, u: i, w: j}), face) for i, j in ((0, 0), (1, 0), (1, 1), (0, 1))]
            add(loop, direction(face), False)
        for i, f1 in enumerate(present):
            for f2 in present[i + 1:]:
                if f1[0] == f2[0]:
                    continue
                free = 3 - f1[0] - f2[0]
                c0 = corner_of({f1[0]: f1[1], f2[0]: f2[1], free: 0})
                c1 = corner_of({f1[0]: f1[1], f2[0]: f2[1], free: 1})
                add([vert(c0, f1), vert(c1, f1), vert(c1, f2), vert(c0, f2)], direction(f1, f2), True)
        for cx in (0, 1):
            for cy in (0, 1):
                for cz in (0, 1):
                    faces = [(0, cx), (1, cy), (2, cz)]
                    if all(f in present for f in faces):
                        add([vert((cx, cy, cz), f) for f in faces], direction(*faces), True)

    def box(self, mn, mx, mat, skip=(), bevel=None, facing=None):
        """As-uitgelijnde doos. skip: zijden weglaten ('-x','+x','-y','+y','-z','+z'). bevel: afschuining in m (None = automatisch).
        facing: "out" of "in" legt de kijkrichting van de vlakken vast (voor losse randen en binnenwanden)."""
        if facing:
            bevel = 0
        if bevel is None:
            bevel = self.auto_bevel(mn, mx, mat)
        if bevel > 0:
            self._chamfer_box(mn, mx, mat, skip, min(bevel, 0.4 * min(abs(mx[k] - mn[k]) for k in range(3))))
            return
        x0, y0, z0 = mn
        x1, y1, z1 = mx
        v = [self.bm.verts.new(p) for p in (
            (x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0),
            (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1))]
        faces = {
            '-z': (v[0], v[3], v[2], v[1]), '+z': (v[4], v[5], v[6], v[7]),
            '-y': (v[0], v[1], v[5], v[4]), '+y': (v[2], v[3], v[7], v[6]),
            '-x': (v[3], v[0], v[4], v[7]), '+x': (v[1], v[2], v[6], v[5]),
        }
        for k, f in faces.items():
            if k not in skip:
                face = self._face(f, mat)
                if facing:
                    sign = (1 if k[0] == '+' else -1) * (1 if facing == "out" else -1)
                    face[self.facing_layer] = sign * ('xyz'.index(k[1]) + 1)

    def cyl(self, base, radius, depth, mat, axis='Z', seg=8, caps=(True, True), r_top=None):
        """Cilinder (of kegel met r_top) vanaf 'base' langs de positieve as."""
        r_top = radius if r_top is None else r_top
        bx, by, bz = base
        seg = self.segments(seg, max(radius, r_top))

        def p(r, a, h):
            c, s = r * math.cos(a), r * math.sin(a)
            if axis == 'Z':
                return (bx + c, by + s, bz + h)
            if axis == 'Y':
                return (bx + c, by + h, bz + s)
            return (bx + h, by + c, bz + s)

        angs = [2 * math.pi * i / seg for i in range(seg)]
        bot = [self.bm.verts.new(p(radius, a, 0)) for a in angs]
        top = [self.bm.verts.new(p(r_top, a, depth)) for a in angs]
        for i in range(seg):
            j = (i + 1) % seg
            self._face((bot[i], bot[j], top[j], top[i]), mat, smooth=True)
        if caps[0]:
            self._face(list(reversed(bot)), mat)
        if caps[1]:
            self._face(top, mat)

    def grid_panel(self, xcuts, zcuts, y0, y1, holes, mat, skip_outer=()):
        """Plaat in het XZ-vlak van y0 tot y1, opgedeeld in cellen; 'holes' = {(i,j)} open cellen.
        Bouwt voor/achtervlakken + alle randen tussen gevulde en lege cellen (manifold)."""
        nx, nz = len(xcuts) - 1, len(zcuts) - 1
        filled = lambda i, j: 0 <= i < nx and 0 <= j < nz and (i, j) not in holes
        vf, vb = {}, {}

        def vert(cache, i, j, y):
            if (i, j) not in cache:
                cache[(i, j)] = self.bm.verts.new((xcuts[i], y, zcuts[j]))
            return cache[(i, j)]

        for i in range(nx):
            for j in range(nz):
                if not filled(i, j):
                    continue
                # voorkant (-Y) en achterkant (+Y)
                self._face((vert(vf, i, j, y0), vert(vf, i + 1, j, y0),
                            vert(vf, i + 1, j + 1, y0), vert(vf, i, j + 1, y0)), mat)
                self._face((vert(vb, i, j + 1, y1), vert(vb, i + 1, j + 1, y1),
                            vert(vb, i + 1, j, y1), vert(vb, i, j, y1)), mat)
                # randen
                edges = [
                    ((i - 1, j), '-x', (i, j), (i, j + 1)),
                    ((i + 1, j), '+x', (i + 1, j + 1), (i + 1, j)),
                    ((i, j - 1), '-z', (i + 1, j), (i, j)),
                    ((i, j + 1), '+z', (i, j + 1), (i + 1, j + 1)),
                ]
                for nb, side, a, b in edges:
                    if filled(*nb):
                        continue
                    outer = not (0 <= nb[0] < nx and 0 <= nb[1] < nz)
                    if outer and side in skip_outer:
                        continue
                    self._face((vert(vf, *a, y0), vert(vf, *b, y0),
                                vert(vb, *b, y1), vert(vb, *a, y1)), mat)

    def profile_x(self, pts_yz, x0, x1, mat):
        """Extrudeer een (gesloten, CCW in YZ) profiel van x0 naar x1."""
        a = [self.bm.verts.new((x0, y, z)) for y, z in pts_yz]
        b = [self.bm.verts.new((x1, y, z)) for y, z in pts_yz]
        n = len(pts_yz)
        self._face(list(reversed(a)), mat)
        self._face(b, mat)
        for i in range(n):
            j = (i + 1) % n
            self._face((a[i], a[j], b[j], b[i]), mat)

    def lathe(self, profile, mat, base=(0, 0, 0), axis='Z', seg=12):
        """Omwentelingslichaam: profile = [(straal, hoogte), ...] langs 'axis' vanaf 'base'.
        Straal 0 = één punt op de as (gesloten uiteinde)."""
        bx, by, bz = base
        seg = self.segments(seg, max(r for r, _ in profile))

        def p(r, a, h):
            c, s = r * math.cos(a), r * math.sin(a)
            if axis == 'Z':
                return (bx + c, by + s, bz + h)
            if axis == 'Y':
                return (bx + c, by + h, bz + s)
            return (bx + h, by + c, bz + s)

        rings = []
        for r, h in profile:
            if r == 0:
                rings.append([self.bm.verts.new(p(0, 0, h))] * seg)
            else:
                rings.append([self.bm.verts.new(p(r, 2 * math.pi * i / seg, h)) for i in range(seg)])
        for k in range(len(profile) - 1):
            a, b = rings[k], rings[k + 1]
            ra, rb = profile[k][0], profile[k + 1][0]
            if ra == 0 and rb == 0:
                continue
            for i in range(seg):
                j = (i + 1) % seg
                if ra == 0:
                    verts = (a[0], b[j], b[i])
                elif rb == 0:
                    verts = (a[i], a[j], b[0])
                else:
                    verts = (a[i], a[j], b[j], b[i])
                self._face(verts, mat, smooth=True)

    def mark(self):
        """Huidig aantal vertices; gebruik met transform_since om net gebouwde delen te draaien."""
        return len(self.bm.verts)

    def transform_since(self, start, matrix):
        """Past 'matrix' (mathutils.Matrix 4x4) toe op alle vertices die na mark() zijn aangemaakt."""
        self.bm.verts.ensure_lookup_table()
        for v in list(self.bm.verts)[start:]:
            v.co = matrix @ v.co

    def finish(self, name, coll, parent=None, location=(0, 0, 0)):
        bm = self.bm
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        for f in bm.faces:
            code = f[self.facing_layer]
            if code:
                f.normal_update()
                if f.normal[abs(code) - 1] * code < 0:
                    f.normal_flip()
        ngons = [f for f in bm.faces if len(f.verts) > 4]
        if ngons:
            bmesh.ops.triangulate(bm, faces=ngons, quad_method='BEAUTY', ngon_method='BEAUTY')
        # "auto smooth": randen scherper dan 35 graden of tussen vlakke vlakken -> sharp.
        # Afschuiningen blijven vloeiend; de Weighted Normal-modifier houdt de grote vlakken vlak.
        layer = self.bevel_layer
        has_bevel = any(f[layer] for f in bm.faces)
        for e in bm.edges:
            if len(e.link_faces) != 2:
                e.smooth = False
                continue
            f1, f2 = e.link_faces
            if f1[layer] or f2[layer]:
                e.smooth = True
                continue
            sharp = (not f1.smooth or not f2.smooth) or e.calc_face_angle(0) > math.radians(35)
            e.smooth = not sharp
        for f in bm.faces:
            f.smooth = True
        me = bpy.data.meshes.get(name) or bpy.data.meshes.new(name)
        # Materialslots vóór to_mesh: anders klemt Blender material_index op 0.
        me.materials.clear()
        for m in self.mats:
            me.materials.append(get_mat(m))
        bm.to_mesh(me)
        bm.free()
        paint_wear(me)
        obj = bpy.data.objects.new(name, me)
        coll.objects.link(obj)
        if has_bevel:
            mod = obj.modifiers.new("WeightedNormal", 'WEIGHTED_NORMAL')
            mod.keep_sharp = True
        obj.location = location
        if parent:
            obj.parent = parent
        return obj


def paint_wear(me):
    """Vertexkleur voor VRSchool/Surface: R = randslijtage (afschuiningen), G = occlusie, A = 0.5 (markering)."""
    attr = me.color_attributes.get("Col") or me.color_attributes.new("Col", 'FLOAT_COLOR', 'CORNER')
    bevel = me.attributes.get("bevel")
    for poly in me.polygons:
        edge = 1.0 if bevel and bevel.data[poly.index].value else 0.0
        under = 0.5 if poly.normal.z < -0.5 else 0.0
        for li in poly.loop_indices:
            z = me.vertices[me.loops[li].vertex_index].co.z
            floor = 0.5 if abs(z) < 0.02 and poly.normal.z < 0.5 else 0.0
            attr.data[li].color = (edge, max(under, floor), 0.0, 0.5)


def box_uv(me):
    """UV0 in meters (box-projectie). Per los onderdeel loopt U langs de langste as, zodat houtnerf klopt."""
    uv = me.uv_layers["UVMap"].data
    parent = list(range(len(me.vertices)))

    def find(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    for a, b in (e.vertices for e in me.edges):
        parent[find(a)] = find(b)
    parts = {}
    for v in me.vertices:
        parts.setdefault(find(v.index), []).append(v.co)
    longest, offset = {}, {}
    for n, (root, cos) in enumerate(sorted(parts.items())):
        size = [max(c[k] for c in cos) - min(c[k] for c in cos) for k in range(3)]
        longest[root] = size.index(max(size))
        offset[root] = ((n * 0.371) % 1.0, (n * 0.617) % 1.0)
    for poly in me.polygons:
        root = find(poly.vertices[0])
        n = [abs(c) for c in poly.normal]
        p, q = [k for k in range(3) if k != n.index(max(n))]
        if q == longest[root]:
            p, q = q, p
        du, dv = offset[root]
        for li in poly.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            uv[li].uv = (co[p] + du, co[q] + dv)


def ucx(name, idx, mn, mx, parent, coll):
    """Convexe collision-doos als child (geen materiaal)."""
    mb = MB()
    mb.box(mn, mx, "M_Concrete", bevel=0)
    mb.mats = []
    obj = mb.finish(f"UCX_{name}_{idx:02d}", coll, parent=parent)
    obj.data.materials.clear()
    obj.display_type = 'WIRE'
    obj.hide_render = True
    return obj


# ----------------------------------------------------------------------------
# Assets
# ----------------------------------------------------------------------------

def wall(length):
    def build(name, coll):
        mb = MB()
        mb.grid_panel([0, length], [0, WH], -WT / 2, WT / 2, set(), "M_Wall_Paint_White",
                      skip_outer=('-z',))
        return mb.finish(name, coll)
    return build


def wall_corner_in(name, coll):
    mb = MB()
    mb.box((-WT / 2, -WT / 2, 0), (WT / 2, WT / 2, WH), "M_Wall_Paint_White", skip=('-z',))
    return mb.finish(name, coll)


def wall_corner_out(name, coll):
    # Kolom met hoekbeschermer (metalen L-profiel op de buitenhoek, -X/-Y kant)
    mb = MB()
    h = WT / 2
    mb.box((-h, -h, 0), (h, h, WH), "M_Wall_Paint_White", skip=('-z',))
    g, t = 0.05, 0.004
    mb.box((-h - t, -h - t, 0.1), (-h + g, -h, 2.0), "M_Metal_Chrome", skip=('+y',))
    mb.box((-h - t, -h, 0.1), (-h, -h + g, 2.0), "M_Metal_Chrome", skip=('+x', '-y'))
    return mb.finish(name, coll)


def wall_window(name, coll):
    x0, x1, z0, z1 = 0.3, 1.7, 0.9, 2.1
    mb = MB()
    mb.grid_panel([0, x0, x1, 2.0], [0, z0, z1, WH], -WT / 2, WT / 2, {(1, 1)},
                  "M_Wall_Paint_White", skip_outer=('-z',))
    # kader (metaal) in de dagkant
    f, d = 0.05, 0.05
    # (vlakken die tegen de dagkant liggen weglaten -> geen z-fighting)
    mb.box((x0, -d, z0), (x0 + f, d, z1), "M_Metal_Painted", skip=('-x', '-z', '+z'))
    mb.box((x1 - f, -d, z0), (x1, d, z1), "M_Metal_Painted", skip=('+x', '-z', '+z'))
    mb.box((x0 + f, -d, z0), (x1 - f, d, z0 + f), "M_Metal_Painted", skip=('-z', '-x', '+x'))
    mb.box((x0 + f, -d, z1 - f), (x1 - f, d, z1), "M_Metal_Painted", skip=('+z', '-x', '+x'))
    # vensterbank aan de kamerzijde (-Y)
    mb.box((x0 - 0.05, -WT / 2 - 0.05, z0 - 0.03), (x1 + 0.05, -d, z0 + 0.01), "M_Concrete")
    obj = mb.finish(name, coll)
    ucx(name, 1, (0, -WT / 2, 0), (x0, WT / 2, WH), obj, coll)
    ucx(name, 2, (x1, -WT / 2, 0), (2.0, WT / 2, WH), obj, coll)
    ucx(name, 3, (x0, -WT / 2, 0), (x1, WT / 2, z0), obj, coll)
    ucx(name, 4, (x0, -WT / 2, z1), (x1, WT / 2, WH), obj, coll)
    return obj


def door_wall(length, x0, x1, zh=2.1):
    def build(name, coll):
        mb = MB()
        mb.grid_panel([0, x0, x1, length], [0, zh, WH], -WT / 2, WT / 2, {(1, 0)},
                      "M_Wall_Paint_White", skip_outer=('-z',))
        # kozijn
        f, d = 0.05, WT / 2
        # kozijn vlak met de muur; vlakken tegen de dagkant weglaten -> geen z-fighting
        mb.box((x0, -d, 0), (x0 + f, d, zh), "M_Metal_Painted", skip=('-z', '-x', '+z'), bevel=0.006)
        mb.box((x1 - f, -d, 0), (x1, d, zh), "M_Metal_Painted", skip=('-z', '+x', '+z'), bevel=0.006)
        mb.box((x0 + f, -d, zh - f), (x1 - f, d, zh), "M_Metal_Painted", skip=('+z', '-x', '+x'), bevel=0.006)
        # aanslaglat in de opening en twee scharnierplaatjes
        for sx in (x0 + f, x1 - f - 0.012):
            mb.box((sx, 0.022, 0), (sx + 0.012, 0.045, zh - f), "M_Metal_Painted", skip=('-z',), bevel=0.002)
        for z in (0.25, 1.75):
            mb.box((x0 + f - 0.004, -0.03, z), (x0 + f + 0.002, 0.01, z + 0.1), "M_Metal_Painted", bevel=0.0015)
        obj = mb.finish(name, coll)
        ucx(name, 1, (0, -WT / 2, 0), (x0 + f, WT / 2, WH), obj, coll)
        ucx(name, 2, (x1 - f, -WT / 2, 0), (length, WT / 2, WH), obj, coll)
        ucx(name, 3, (x0 + f, -WT / 2, zh - f), (x1 - f, WT / 2, WH), obj, coll)
        return obj
    return build


DOOR_W, DOOR_H, DOOR_T = 0.89, 2.04, 0.04


def door_leaf(mb, w, h, mat, window=None, mirror=False):
    """Deurblad vanaf x=0 (scharnier) tot x=w (of -w als mirror), optioneel glasvak."""
    s = -1 if mirror else 1
    t = DOOR_T / 2
    if window:
        wx0, wx1, wz0, wz1 = window
        xc = sorted([0, s * wx0, s * wx1, s * w])
        hole_i = 1
        mb.grid_panel(xc, [0.005, wz0, wz1, h], -t, t, {(hole_i, 1)}, mat)
        gx = sorted([s * wx0, s * wx1])
        mb.box((gx[0], -0.004, wz0), (gx[1], 0.004, wz1), "M_Glass", skip=('-x', '+x', '-z', '+z'))
    else:
        xc = sorted([0, s * w])
        mb.box((xc[0], -t, 0.005), (xc[1], t, h), mat)


def door_classroom(name, coll):
    mb = MB()
    wx0, wx1, wz0, wz1 = 0.55, 0.75, 1.2, 1.8
    door_leaf(mb, DOOR_W, DOOR_H, "M_Wood_Light", window=(wx0, wx1, wz0, wz1))
    t = DOOR_T / 2
    for s in (-1, 1):
        def lath(x0, z0, x1, z1, depth=0.004):
            ys = sorted((s * t, s * (t + depth)))
            skip = ('+y',) if s < 0 else ('-y',)
            mb.box((x0, ys[0], z0), (x1, ys[1], z1), "M_Wood_Light", skip=skip, bevel=0.0025)

        # glaslatten rond het raampje
        lath(wx0 - 0.03, wz0 - 0.03, wx1 + 0.03, wz0)
        lath(wx0 - 0.03, wz1, wx1 + 0.03, wz1 + 0.03)
        lath(wx0 - 0.03, wz0, wx0, wz1)
        lath(wx1, wz0, wx1 + 0.03, wz1)
        # twee sierlijsten (kaders) onderaan en bovenaan
        for z0, z1 in ((0.18, 0.88), (1.25, 1.85)):
            right = wx0 - 0.10 if z0 > 1 else DOOR_W - 0.12
            lath(0.12, z0, right, z0 + 0.025)
            lath(0.12, z1 - 0.025, right, z1)
            lath(0.12, z0 + 0.025, 0.145, z1 - 0.025)
            lath(right - 0.025, z0 + 0.025, right, z1 - 0.025)
    return mb.finish(name, coll)


def door_emergency(name, coll):
    mb = MB()
    door_leaf(mb, DOOR_W, DOOR_H, "M_Metal_Painted")
    # paniekbalk aan de -Y zijde
    t = DOOR_T / 2
    for x in (0.12, 0.80):
        mb.box((x - 0.02, -t - 0.07, 0.97), (x + 0.02, -t, 1.05), "M_Metal_Chrome", skip=('+y',))
    mb.cyl((0.12, -t - 0.06, 1.01), 0.018, 0.68, "M_Metal_Chrome", axis='X', seg=8)
    return mb.finish(name, coll)


def door_double(name, coll):
    # Root = empty op het linkerscharnier; twee bladen als children met eigen scharnierpivot.
    root = bpy.data.objects.new(name, None)
    root.empty_display_type = 'ARROWS'
    root.empty_display_size = 0.3
    coll.objects.link(root)
    w = 0.85
    win = (0.2, 0.65, 0.9, 1.9)
    mb = MB()
    door_leaf(mb, w, DOOR_H, "M_Wood_Light", window=win)
    mb.box((w - 0.08, -DOOR_T / 2 - 0.05, 1.0), (w - 0.05, -DOOR_T / 2, 1.3), "M_Metal_Chrome", skip=('+y',))
    mb.finish(name + "_L", coll, parent=root)
    mb = MB()
    door_leaf(mb, w, DOOR_H, "M_Wood_Light", window=win, mirror=True)
    mb.box((-w + 0.05, -DOOR_T / 2 - 0.05, 1.0), (-w + 0.08, -DOOR_T / 2, 1.3), "M_Metal_Chrome", skip=('+y',))
    mb.finish(name + "_R", coll, parent=root, location=(2 * w, 0, 0))
    return root


def door_handle(name, coll):
    # Pivot = midden van de rozet op het deuroppervlak; klink wijst naar -X (scharnierzijde).
    mb = MB()
    mb.lathe([(0.026, 0), (0.026, -0.008), (0.022, -0.012), (0, -0.012)], "M_Metal_Chrome", axis='Y', seg=16)
    mb.cyl((0, -0.012, 0), 0.009, -0.045, "M_Metal_Chrome", axis='Y', seg=12, caps=(False, True))
    mb.lathe([(0, 0.012), (0.008, 0.011), (0.011, 0.006), (0.011, -0.11), (0.0095, -0.116), (0, -0.118)],
             "M_Metal_Chrome", base=(0, -0.057, 0), axis='X', seg=12)
    for z in (-0.017, 0.017):   # schroeven op de rozet
        mb.cyl((0, -0.012, z), 0.003, -0.0015, "M_Metal_Chrome", axis='Y', seg=6, caps=(False, True))
    return mb.finish(name, coll)


def floor_2x2(name, coll):
    mb = MB()
    mb.box((0, 0, -0.1), (2, 2, 0), "M_Floor_Linoleum", skip=('-z',))
    return mb.finish(name, coll)


def ceiling_2x2(name, coll):
    # Systeemplafond: plaat + T-profielen per 0.5 m. Pivot = hoek onderaan -> op 3 m plaatsen.
    mb = MB()
    mb.box((0, 0, 0), (2, 2, 0.02), "M_Wall_Paint_White", skip=('+z',))
    s, t = 0.012, 0.006
    for k in (0.5, 1.0, 1.5):
        mb.box((k - s, 0, -t), (k + s, 2, 0), "M_Metal_White", skip=('+z', '-y', '+y'))
        mb.box((0, k - s, -t), (2, k + s, 0), "M_Metal_White", skip=('+z', '-x', '+x'))
    return mb.finish(name, coll)


def stairs_straight(name, coll):
    # 18 optreden x 0.1667 = 3.0 m, aantrede 0.28 m, breedte 1.2 m. Loopt op langs +Y.
    n, rise, run, width = 18, 3.0 / 18, 0.28, 1.2
    pts = [(0.0, 0.0)]
    for k in range(n):
        pts.append((k * run, (k + 1) * rise))
        if k < n - 1:
            pts.append(((k + 1) * run, (k + 1) * rise))
    last_y = (n - 1) * run
    pts += [(last_y, 3.0 - 0.3), (1.2, 0.0)]
    # profile_x verwacht een gesloten polygoon; volgorde maakt niet uit (normals worden herberekend)
    mb = MB()
    mb.profile_x(pts, 0, width, "M_Concrete")
    obj = mb.finish(name, coll)
    return obj


def railing(name, coll):
    # 2 m recht segment, leuning op 1.0 m, tussenregel op 0.5 m.
    mb = MB()
    for x in (0.0, 1.0, 2.0):
        mb.cyl((x, 0, 0), 0.02, 1.0, "M_Metal_Chrome", seg=6, caps=(False, False))
    mb.cyl((-0.03, 0, 1.0), 0.025, 2.06, "M_Metal_Chrome", axis='X', seg=8)
    mb.cyl((0, 0, 0.5), 0.012, 2.0, "M_Metal_Chrome", axis='X', seg=6, caps=(False, False))
    return mb.finish(name, coll)


def window_glass(name, coll):
    # Past in de opening van SM_Build_Wall_Window (binnen het kader): plaatsen op (0.35, 0, 0.95).
    # Raamvleugel: scharnier links (oorsprong), vleugel loopt naar +X; dun kader en een greep aan de vrije rand (-Y = kamerzijde).
    mb = MB()
    w, h, f = 1.3, 1.1, 0.03
    mb.box((f, -0.004, f), (w - f, 0.004, h - f), "M_Glass", skip=('-x', '+x', '-z', '+z'))
    mb.box((0, -0.012, 0), (w, 0.012, f), "M_Metal_White")
    mb.box((0, -0.012, h - f), (w, 0.012, h), "M_Metal_White")
    mb.box((0, -0.012, f), (f, 0.012, h - f), "M_Metal_White", skip=('-z', '+z'))
    mb.box((w - f, -0.012, f), (w, 0.012, h - f), "M_Metal_White", skip=('-z', '+z'))
    mb.box((w - 0.09, -0.045, h / 2 - 0.05), (w - 0.07, -0.012, h / 2 + 0.05), "M_Metal_Chrome", skip=('+y',))
    return mb.finish(name, coll)


def light_tl(name, coll):
    mb = MB()
    mb.box((-0.62, -0.16, -0.07), (0.62, 0.16, 0), "M_Metal_White", skip=('+z',))
    mb.box((-0.6, -0.14, -0.075), (0.6, 0.14, -0.07), "M_Emissive_Light", skip=('+z',))
    for x in (-0.62, 0.6):          # eindkappen over de buis
        mb.box((x, -0.15, -0.075), (x + 0.02, 0.15, -0.07), "M_Metal_White", skip=('+z',))
    for x in (-0.35, 0.35):         # klemmen van de diffuser
        for y in (-0.15, 0.14):
            mb.box((x, y, -0.075), (x + 0.03, y + 0.01, -0.07), "M_Metal_White", skip=('+z',))
    return mb.finish(name, coll)


def radiator(name, coll):
    mb = MB()
    w, h0, h1, d0, d1 = 0.5, 0.15, 0.75, -0.11, -0.03
    mb.box((-w, d0, h0), (w, d1, h1), "M_Metal_White")
    n = 16
    for i in range(n):
        x = -w + 0.03 + i * (2 * w - 0.06) / (n - 1)
        mb.box((x - 0.012, d0 - 0.008, h0 + 0.03), (x + 0.012, d0, h1 - 0.03), "M_Metal_White", skip=('+y',))
    for x in (-w + 0.1, w - 0.1):
        mb.box((x - 0.02, d1, h1 - 0.1), (x + 0.02, 0, h1 - 0.06), "M_Metal_White")
    mb.cyl((w - 0.03, -0.07, h0), 0.012, -0.08, "M_Metal_Chrome", seg=8)
    mb.cyl((w - 0.03, -0.07, h1), 0.018, 0.06, "M_Plastic_White", seg=8)
    return mb.finish(name, coll)


def socket(name, coll):
    mb = MB()
    mb.box((-0.04, -0.012, -0.04), (0.04, 0, 0.04), "M_Plastic_White", skip=('+y',))
    mb.cyl((0, -0.012, 0), 0.024, -0.004, "M_Plastic_White", axis='Y', seg=12, caps=(False, True))
    for x in (-0.0095, 0.0095):
        mb.box((x - 0.002, -0.0165, -0.002), (x + 0.002, -0.016, 0.002), "M_Rubber_Black", skip=('+y',))
    return mb.finish(name, coll)


def light_switch(name, coll):
    mb = MB()
    mb.box((-0.04, -0.01, -0.04), (0.04, 0, 0.04), "M_Plastic_White", skip=('+y',))
    mb.box((-0.025, -0.018, -0.025), (0.025, -0.01, 0.025), "M_Plastic_White", skip=('+y',))
    return mb.finish(name, coll)


def fire_extinguisher(name, coll):
    mb = MB()
    r = 0.075
    mb.cyl((0, 0, 0), r, 0.44, "M_Paint_Red", seg=16)
    mb.cyl((0, 0, 0.44), r, 0.04, "M_Paint_Red", seg=16, r_top=0.03, caps=(False, True))
    mb.cyl((0, 0, 0.48), 0.018, 0.05, "M_Rubber_Black", seg=8)
    mb.box((-0.015, -0.015, 0.53), (0.09, 0.015, 0.56), "M_Rubber_Black")
    mb.box((-0.01, -0.012, 0.565), (0.08, 0.012, 0.58), "M_Metal_Chrome")
    mb.cyl((0.0, -r - 0.012, 0.08), 0.012, 0.42, "M_Rubber_Black", seg=6)
    mb.box((-0.06, -r - 0.001, 0.12), (0.06, -r + 0.01, 0.32), "M_Plastic_White", skip=('+y',))
    return mb.finish(name, coll)


def exit_sign(name, coll):
    mb = MB()
    mb.box((-0.18, -0.06, -0.08), (0.18, 0, 0.08), "M_Plastic_White", skip=('+y',))
    root = mb.finish(name, coll)
    mb = MB()
    mb.box((-0.165, 0, -0.065), (0.165, 0, 0.065), "M_ExitSign", skip=('+y', '-x', '+x', '-z', '+z'))
    face = mb.finish(name + "_Face", coll, parent=root, location=(0, -0.062, 0))
    face["uv_fill"] = True
    return root


def smoke_detector(name, coll):
    mb = MB()
    mb.cyl((0, 0, 0), 0.055, -0.03, "M_Plastic_White", seg=16, caps=(False, True))
    mb.cyl((0, 0, -0.03), 0.035, -0.012, "M_Plastic_White", seg=12, caps=(False, True))
    mb.box((0.04, -0.003, -0.032), (0.046, 0.003, -0.03), "M_ExitSign", skip=('+z',))
    return mb.finish(name, coll)


def speaker(name, coll):
    mb = MB()
    mb.box((-0.125, -0.12, -0.175), (0.125, 0, 0.175), "M_Plastic_White", skip=('+y',))
    mb.box((-0.105, -0.123, -0.155), (0.105, -0.12, 0.155), "M_Rubber_Black", skip=('+y',))
    return mb.finish(name, coll)


ASSETS = [
    ("SM_Build_Wall_2m", wall(2.0)),
    ("SM_Build_Wall_4m", wall(4.0)),
    ("SM_Build_Wall_Corner_In", wall_corner_in),
    ("SM_Build_Wall_Corner_Out", wall_corner_out),
    ("SM_Build_Wall_Window", wall_window),
    ("SM_Build_Wall_Door", door_wall(2.0, 0.5, 1.5)),
    ("SM_Build_Wall_Door_Double", door_wall(4.0, 1.1, 2.9)),
    ("SM_Build_Floor_2x2", floor_2x2),
    ("SM_Build_Ceiling_2x2", ceiling_2x2),
    ("SM_Build_Stairs_Straight", stairs_straight),
    ("SM_Build_Railing", railing),
    ("SM_Build_Door_Classroom", door_classroom),
    ("SM_Build_Door_Double", door_double),
    ("SM_Build_Door_Emergency", door_emergency),
    ("SM_Build_DoorHandle", door_handle),
    ("SM_Build_Window_Glass", window_glass),
    ("SM_Build_Light_TL", light_tl),
    ("SM_Build_Radiator", radiator),
    ("SM_Build_Socket", socket),
    ("SM_Build_LightSwitch", light_switch),
    ("SM_Build_FireExtinguisher", fire_extinguisher),
    ("SM_Build_ExitSign", exit_sign),
    ("SM_Build_SmokeDetector", smoke_detector),
    ("SM_Build_Speaker", speaker),
]

# Al met de hand afgeschuind (proeflokaal): niet automatisch bewerken.
HAND_FINISHED = {"SM_Class_Desk_A", "SM_Class_Chair_A", "SM_Build_Door_Classroom", "SM_Build_DoorHandle",
                 "SM_Build_Wall_Door", "SM_Build_Wall_Door_Double"}

# Architectuur krijgt wereldschaal-UV's (textures lopen door over modules), props smart project.
WORLD_UV = {"SM_Build_Wall_2m", "SM_Build_Wall_4m", "SM_Build_Wall_Corner_In", "SM_Build_Wall_Corner_Out",
            "SM_Build_Wall_Window", "SM_Build_Wall_Door", "SM_Build_Wall_Door_Double",
            "SM_Build_Floor_2x2", "SM_Build_Ceiling_2x2", "SM_Build_Stairs_Straight"}


# ----------------------------------------------------------------------------
# UV's, export, rapport
# ----------------------------------------------------------------------------

def unwrap(obj, world):
    me = obj.data
    while me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    me.uv_layers.new(name="UVMap")
    me.uv_layers.new(name="Lightmap")
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    for idx, layer in enumerate(("UVMap", "Lightmap")):
        if idx == 0 and not world:
            continue    # props: box_uv() hieronder
        me.uv_layers.active = me.uv_layers[layer]
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='SELECT')
        if idx == 0:
            bpy.ops.uv.cube_project(cube_size=1.0, scale_to_bounds=False, correct_aspect=True)
        else:
            bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.03 if idx else 0.01,
                                     scale_to_bounds=False, correct_aspect=True)
        bpy.ops.object.mode_set(mode='OBJECT')
    if not world:
        box_uv(me)
    me.uv_layers.active = me.uv_layers["UVMap"]
    me.uv_layers["UVMap"].active_render = True


def tris(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons) if obj.type == 'MESH' else 0


def export_fbx(root, path):
    hierarchy = [root] + list(root.children_recursive)
    loc = root.location.copy()
    root.location = (0, 0, 0)
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action='DESELECT')
    for o in hierarchy:
        o.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={'MESH', 'EMPTY'},
        global_scale=1.0, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z', axis_up='Y', use_space_transform=True, bake_space_transform=True,
        use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False,
        bake_anim=False, path_mode='AUTO', embed_textures=False, colors_type='LINEAR')
    root.location = loc


def fill_uv(obj):
    """UV0 = volledige 0..1 over de XZ-bounding box (posters, kaarten: textures passen precies)."""
    me = obj.data
    xs = [v.co.x for v in me.vertices]
    zs = [v.co.z for v in me.vertices]
    w, h = (max(xs) - min(xs)) or 1, (max(zs) - min(zs)) or 1
    uv = me.uv_layers["UVMap"].data
    for loop in me.loops:
        co = me.vertices[loop.vertex_index].co
        uv[loop.index].uv = ((co.x - min(xs)) / w, (co.z - min(zs)) / h)


def remove_kit_collections():
    """Verwijdert alle *_Kit-collections uit de open scene (de .blend-bestanden op schijf blijven)."""
    for coll in [c for c in bpy.context.scene.collection.children if c.name.endswith("_Kit")]:
        for o in list(coll.all_objects):
            bpy.data.objects.remove(o, do_unlink=True)
        for c in list(coll.children_recursive):
            bpy.data.collections.remove(c)
        bpy.data.collections.remove(coll)
    for me in [m for m in bpy.data.meshes if m.users == 0]:
        bpy.data.meshes.remove(me)


def build_kit(assets, collection_name, blend_path, export_dir_for, world_uv=(), export=True, only=None):
    """Bouwt 'assets' [(naam, builder)], slaat 'blend_path' op en exporteert elke root naar export_dir_for(naam).
    Objecten met custom property 'uv_fill' krijgen UV0 over de volle 0..1.
    only: exporteer enkel deze assets (de .blend en het rapport bevatten altijd de hele kit).
    Op de commandline: blender -b --factory-startup --python <script> -- <assetnaam> [<assetnaam> ...]"""
    if only is None and "--" in sys.argv:
        only = set(sys.argv[sys.argv.index("--") + 1:]) or None
    if bpy.context.object and bpy.context.object.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    remove_kit_collections()

    kit = bpy.data.collections.new(collection_name)
    bpy.context.scene.collection.children.link(kit)

    report = {}
    cursor_x = 0.0
    for name, build in assets:
        coll = bpy.data.collections.new(name)
        kit.children.link(coll)
        MB.auto = "off" if name in HAND_FINISHED else "trim" if name in world_uv else "all"
        root = build(name, coll)
        MB.auto = "off"
        meshes = [o for o in [root] + list(root.children_recursive)
                  if o.type == 'MESH' and not o.name.startswith("UCX_")]
        for o in meshes:
            unwrap(o, name in world_uv)
            if o.get("uv_fill"):
                fill_uv(o)
        bpy.context.view_layer.update()
        # Bounding box (in lokale ruimte van root, incl. children)
        pts = []
        for o in meshes:
            m = root.matrix_world.inverted() @ o.matrix_world
            pts += [m @ Vector(c) for c in o.bound_box]
        mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
        mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
        root.location = (cursor_x - mn.x, 0, 0)
        cursor_x += (mx.x - mn.x) + 0.5
        mats = sorted({s.material.name for o in meshes for s in o.material_slots if s.material})
        report[name] = {
            "tris": sum(tris(o) for o in meshes),
            "materials": mats,
            "size_m": [round(v, 3) for v in (mx - mn)],
            "ucx": len([o for o in root.children_recursive if o.name.startswith("UCX_")]),
        }

    os.makedirs(os.path.dirname(blend_path), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=blend_path, relative_remap=True)

    if export:
        for name, _ in assets:
            if only and name not in only:
                continue
            out_dir = export_dir_for(name)
            os.makedirs(out_dir, exist_ok=True)
            export_fbx(bpy.data.objects[name], os.path.join(out_dir, name + ".fbx"))
        bpy.ops.wm.save_mainfile()

    with open(os.path.splitext(blend_path)[0] + "_report.json", "w") as f:
        json.dump(report, f, indent=2)
    return report


def main(export=True, only=None):
    return build_kit(ASSETS, KIT_COLLECTION, BLEND_PATH, lambda name: EXPORT_DIR, WORLD_UV, export, only)


if __name__ == "__main__":
    main()
