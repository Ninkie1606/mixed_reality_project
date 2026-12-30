"""
Bouwt het spelerspersonage procedureel op: een onverzorgde student (man, ~22 jaar) met een depressie.
School-hoodie met de kap over het hoofd (volledig haar eronder), licht voorovergebogen,
joggingbroek en afgetrapte zwarte sneakers.

Gebruik (Blender 5.x):
  - Scripting-tab -> Open dit bestand -> Run Script
  - of via Blender MCP: exec(open(<pad>).read(), {"__file__": <pad>})

Resultaat:
  - blender/models/characters/SK_Char_Player.blend
  - blender/models/characters/SK_Char_Player_report.json
  - (alleen met EXPORT = True) mixed_reality/Assets/Art/Characters/SK_Char_Player.fbx

Conventies (zelfde als de kits):
  - 1 unit = 1 m, Z-up. Het personage kijkt naar -Y (wordt +Z / vooruit in Unity).
  - Oorsprong onderaan in het midden (tussen de voeten, op de vloer).
  - Armen in A-pose. De gebogen houding zit in BEND (zet op [] voor rechtop).
  - Effen kleuren (Principled BSDF), geen textures.
  - Eén gesloten mesh per onderdeel; details (ogen, mond, logo, vlek) liggen als dunne
    "decals" op het oppervlak, met normalen naar buiten (Unity rendert geen achterkanten).

Aanpassen = dit script wijzigen en opnieuw draaien (niet de .blend met de hand bewerken).
"""

import json
import math
import os
from contextlib import contextmanager

import bmesh
import bpy
from mathutils import Matrix, Euler, Vector
from mathutils.bvhtree import BVHTree

NAME = "SK_Char_Player"
COLLECTION = "Char_Player"
EXPORT = bool(globals().get("EXPORT", False))


def find_repo_root():
    start = globals().get("__file__") or bpy.data.filepath
    d = os.path.dirname(os.path.abspath(start))
    while True:
        if os.path.isdir(os.path.join(d, "blender")) and os.path.isdir(os.path.join(d, "mixed_reality")):
            return d
        parent = os.path.dirname(d)
        if parent == d:
            raise RuntimeError("Repo-root niet gevonden (map met 'blender' en 'mixed_reality').")
        d = parent


REPO = find_repo_root()
BLEND_PATH = os.path.join(REPO, "blender", "models", "characters", NAME + ".blend")
EXPORT_DIR = os.path.join(REPO, "mixed_reality", "Assets", "Art", "Characters")

# name: (base rgba, metallic, roughness)
MATERIALS = {
    "M_Char_Skin": ((0.78, 0.62, 0.54, 1), 0.0, 0.75),        # bleke huid
    "M_Char_Skin_Dark": ((0.58, 0.46, 0.43, 1), 0.0, 0.8),    # wallen, zware oogleden, stoppels
    "M_Char_Hair": ((0.10, 0.08, 0.07, 1), 0.0, 0.9),         # donker, ongewassen haar
    "M_Char_Dark": ((0.04, 0.04, 0.04, 1), 0.0, 0.8),         # ogen, mond, sneakers, uiteinden koordjes
    "M_Char_Hoodie": ((0.22, 0.25, 0.29, 1), 0.0, 0.95),      # verwassen donkergrijze school-hoodie
    "M_Char_Hoodie_Dark": ((0.14, 0.16, 0.18, 1), 0.0, 0.95), # boorden, zak, vlek, binnenkant kap
    "M_Char_Print": ((0.40, 0.40, 0.38, 1), 0.0, 0.95),       # vervaagd schoollogo
    "M_Char_Pants": ((0.11, 0.11, 0.13, 1), 0.0, 0.95),       # donkere joggingbroek
    "M_Char_Shoe": ((0.50, 0.48, 0.43, 1), 0.0, 0.85),        # vuilwitte zolen, veters, koordjes
}

# Gebogen houding: (hoogte van het draaipunt, y van het draaipunt, graden naar voren), van boven naar onder.
BEND = [(1.44, 0.00, 8), (1.22, 0.03, 7), (0.95, 0.02, 3)]
BEND_BLEND = 0.05   # zachte overgang (m) boven en onder elk draaipunt

SEG = 12
X = Vector((1, 0, 0))
Y = Vector((0, 1, 0))
Z = Vector((0, 0, 1))


def bend_point(co, zref=None):
    """De gebogen houding als functie: rust-positie -> gebogen positie (zelfde voor mesh en botten).
    zref: hoogte die het draaipunt-gewicht bepaalt (armen buigen als één blok mee met de schouder)."""
    co = Vector(co)
    rz = co.z if zref is None else zref
    for pz, py, deg in BEND:
        t = max(0.0, min(1.0, (rz - (pz - BEND_BLEND)) / (2 * BEND_BLEND)))
        w = t * t * (3 - 2 * t)
        if w <= 0.0:
            continue
        th = math.radians(deg) * w
        y, z = co.y - py, co.z - pz
        co.y = py + y * math.cos(th) - z * math.sin(th)
        co.z = pz + y * math.sin(th) + z * math.cos(th)
    return co


def get_mat(name):
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    rgba, metal, rough = MATERIALS[name]
    mat.use_nodes = True
    bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = rgba
    bsdf.inputs["Metallic"].default_value = metal
    bsdf.inputs["Roughness"].default_value = rough
    mat.diffuse_color = rgba
    return mat


# ----------------------------------------------------------------------------
# Mesh-bouwer
# ----------------------------------------------------------------------------

class CB:
    """Kleine bmesh-helper: buizen, dozen, schillen, dikte en decals."""

    def __init__(self):
        self.bm = bmesh.new()
        self.mats = list(MATERIALS)
        self.rigid = []      # (eerste vert, laatste vert + 1, z_ref): buigt mee als één blok (armen)
        self.fixed = set()   # faces met een vaste (al juiste) normaal: decals
        self.parts = []      # (eerste vert, laatste vert + 1, onderdeel, kant) voor de skin-weights
        self.rest = []

    def mi(self, mat):
        return self.mats.index(mat)

    def count(self):
        return len(self.bm.verts)

    def _face(self, verts, mat, smooth=False):
        f = self.bm.faces.new(verts)
        f.material_index = self.mi(mat)
        f.smooth = smooth
        return f

    def tube(self, pts, radii, mat, seg=SEG, axis=None, smooth=True):
        """Gesloten buis langs 'pts'. radii: getal of (rx, ry) per punt.
        axis: vaste richting voor alle ringen (bv. Z voor romp en hoofd)."""
        pts = [Vector(p) for p in pts]
        n = len(pts)
        rings = []
        for i, p in enumerate(pts):
            d = Vector(axis) if axis else (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)])
            d.normalize()
            ref = Y if abs(d.y) < 0.9 else X
            u = d.cross(ref).normalized()
            v = d.cross(u).normalized()
            r = radii[i]
            rx, ry = r if isinstance(r, (tuple, list)) else (r, r)
            rings.append([self.bm.verts.new(p + u * rx * math.cos(2 * math.pi * k / seg)
                                            + v * ry * math.sin(2 * math.pi * k / seg))
                          for k in range(seg)])
        faces = []
        for a, b in zip(rings, rings[1:]):
            for k in range(seg):
                j = (k + 1) % seg
                faces.append(self._face((a[k], a[j], b[j], b[k]), mat, smooth))
        faces.append(self._face(list(reversed(rings[0])), mat))
        faces.append(self._face(rings[-1], mat))
        return faces

    def box(self, center, size, mat, rot=(0, 0, 0)):
        """Doos rond 'center', gedraaid met Euler 'rot' (radialen)."""
        c = Vector(center)
        m = Euler(rot).to_matrix()
        hx, hy, hz = (s / 2 for s in size)
        v = [self.bm.verts.new(c + m @ Vector(p)) for p in (
            (-hx, -hy, -hz), (hx, -hy, -hz), (hx, hy, -hz), (-hx, hy, -hz),
            (-hx, -hy, hz), (hx, -hy, hz), (hx, hy, hz), (-hx, hy, hz))]
        for f in ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (2, 3, 7, 6), (3, 0, 4, 7), (1, 2, 6, 5)):
            self._face([v[i] for i in f], mat)

    def shell(self, levels, steps, mat, mat_in=None, closed=False):
        """Gesloten schil over een boog (haar, boord, zak).
        levels: [(center, rx, ry, k_in, k_out, a0, a1, [dz per kolom] of None)], hoeken in graden.
        Hoek 90 = voorkant (-Y), 270 = achterkant.
        closed=True: volledige cirkel (a0..a0+360) zonder naad of uiteinden."""
        mat_in = mat_in or mat
        grid_in, grid_out = [], []
        for c, rx, ry, k_in, k_out, a0, a1, dz in levels:
            row_in, row_out = [], []
            for s in range(steps if closed else steps + 1):
                a = math.radians(a0 + (a1 - a0) * s / steps)
                ox, oy, oz = -rx * math.cos(a), -ry * math.sin(a), (dz[s] if dz else 0.0)
                base = Vector(c)
                row_in.append(self.bm.verts.new(base + Vector((ox * k_in, oy * k_in, oz))))
                row_out.append(self.bm.verts.new(base + Vector((ox * k_out, oy * k_out, oz))))
            if closed:   # laatste kolom = eerste kolom
                row_in.append(row_in[0])
                row_out.append(row_out[0])
            grid_in.append(row_in)
            grid_out.append(row_out)
        nl = len(levels)
        for i in range(nl - 1):
            for s in range(steps):
                self._face((grid_out[i][s], grid_out[i][s + 1], grid_out[i + 1][s + 1], grid_out[i + 1][s]), mat, True)
                self._face((grid_in[i][s], grid_in[i + 1][s], grid_in[i + 1][s + 1], grid_in[i][s + 1]), mat_in, True)
        for s in range(steps):   # onder- en bovenrand
            self._face((grid_in[0][s], grid_in[0][s + 1], grid_out[0][s + 1], grid_out[0][s]), mat)
            self._face((grid_in[-1][s], grid_out[-1][s], grid_out[-1][s + 1], grid_in[-1][s + 1]), mat)
        if closed:
            return
        for i in range(nl - 1):  # uiteinden
            self._face((grid_in[i][0], grid_out[i][0], grid_out[i + 1][0], grid_in[i + 1][0]), mat)
            self._face((grid_in[i][-1], grid_in[i + 1][-1], grid_out[i + 1][-1], grid_out[i][-1]), mat)

    def solidify(self, faces, thick, mat_in, mat_rim, center):
        """Geeft een open oppervlak dikte (naar binnen) en sluit de randen: één gesloten stuk stof."""
        bm = self.bm
        bmesh.ops.recalc_face_normals(bm, faces=faces)
        out = sum((f.normal.dot(f.calc_center_median() - center) for f in faces))
        if out < 0:
            for f in faces:
                f.normal_flip()
        fs = set(faces)
        edges = {e for f in faces for e in f.edges}
        verts = {v for f in faces for v in f.verts}
        inner = {}
        for v in verts:
            n = Vector()
            for f in v.link_faces:
                if f in fs:
                    n += f.normal
            n.normalize()
            inner[v] = bm.verts.new(v.co - n * thick)
        for f in faces:
            self._face([inner[v] for v in reversed(f.verts)], mat_in, True)
        for e in edges:
            lf = [f for f in e.link_faces if f in fs]
            if len(lf) != 1:
                continue
            for loop in lf[0].loops:
                if loop.edge == e:
                    a, b = loop.vert, loop.link_loop_next.vert
            self._face((b, a, inner[a], inner[b]), mat_rim)

    # --- decals: dunne vlakjes die op een oppervlak geprojecteerd worden (van voren, langs +Y) ---
    def bvh(self, faces):
        self.bm.verts.index_update()
        return BVHTree.FromPolygons([v.co.copy() for v in self.bm.verts],
                                    [[v.index for v in f.verts] for f in faces])

    @staticmethod
    def project(bvh, x, z, off):
        hit, n, _, _ = bvh.ray_cast(Vector((x, -1.0, z)), Y)
        if hit is None:
            raise RuntimeError("Decal valt naast het oppervlak: (%.3f, %.3f)" % (x, z))
        if n.y > 0:
            n = -n
        return hit + n * off, n

    def _decal_face(self, verts, mat, n):
        f = self._face(verts, mat)
        f.normal_update()
        if f.normal.dot(n) < 0:
            f.normal_flip()
        self.fixed.add(f)

    def strip(self, bvh, top, bot, mat, off=0.0015):
        """Strook tussen twee lijnen (x, z) op het oppervlak: volgt de ronding."""
        tv, bv, ns = [], [], []
        for (tx, tz), (bx, bz) in zip(top, bot):
            p, n = self.project(bvh, tx, tz, off)
            q, _ = self.project(bvh, bx, bz, off)
            tv.append(self.bm.verts.new(p))
            bv.append(self.bm.verts.new(q))
            ns.append(n)
        for i in range(len(tv) - 1):
            self._decal_face((tv[i], tv[i + 1], bv[i + 1], bv[i]), mat, ns[i])

    def patch(self, bvh, pts, mat, off=0.0015):
        """Klein vlak (x, z)-omtrek op het oppervlak, als waaier rond het midden."""
        cx = sum(p[0] for p in pts) / len(pts)
        cz = sum(p[1] for p in pts) / len(pts)
        c, n = self.project(bvh, cx, cz, off)
        cv = self.bm.verts.new(c)
        ring = [self.bm.verts.new(self.project(bvh, x, z, off)[0]) for x, z in pts]
        for i in range(len(ring)):
            self._decal_face((cv, ring[i], ring[(i + 1) % len(ring)]), mat, n)

    @contextmanager
    def part(self, name, side=0):
        """Alles wat binnen dit blok gebouwd wordt, krijgt de skin-weights van onderdeel 'name'."""
        start = self.count()
        yield
        self.parts.append((start, self.count(), name, side))

    def bend(self):
        """Buigt het bovenlichaam naar voren (-Y) rond de draaipunten in BEND.
        Bewaart eerst de rechte (rust)posities: de skin-weights worden daarop berekend."""
        self.bm.verts.ensure_lookup_table()
        zref = {}
        for a, b, z in self.rigid:
            for i in range(a, b):
                zref[i] = z
        self.rest = [v.co.copy() for v in self.bm.verts]
        for i, v in enumerate(self.bm.verts):
            v.co = bend_point(v.co, zref.get(i))

    def finish(self, name, coll, rig=None):
        self.bend()
        bmesh.ops.recalc_face_normals(self.bm, faces=[f for f in self.bm.faces if f not in self.fixed])
        mesh = bpy.data.meshes.new(name)
        for m in self.mats:  # Blender 5: slots vóór to_mesh(), anders wordt material_index 0
            mesh.materials.append(get_mat(m))
        self.bm.to_mesh(mesh)
        self.bm.free()
        obj = bpy.data.objects.new(name, mesh)
        coll.objects.link(obj)
        if rig:
            self.skin(obj, rig)
        return obj

    def skin(self, obj, rig):
        """Vertex groups per bot (weights uit skin_weights) + Armature-modifier."""
        groups = {}
        for a, b, part, side in self.parts:
            for i in range(a, b):
                for bone, w in skin_weights(part, side, self.rest[i]).items():
                    if w < 1e-3:
                        continue
                    if bone not in groups:
                        groups[bone] = obj.vertex_groups.new(name=bone)
                    groups[bone].add([i], w, 'REPLACE')
        obj.parent = rig
        mod = obj.modifiers.new("Armature", 'ARMATURE')
        mod.object = rig


# ----------------------------------------------------------------------------
# Profielen (z, rx = halve breedte, ry = halve diepte, y-verschuiving)
# ----------------------------------------------------------------------------

HEAD_Y = -0.020

HEAD = [   # jong gezicht: smallere kaak, gladde vorm
    (1.500, 0.030, 0.036, -0.022),
    (1.513, 0.052, 0.062, -0.016),
    (1.545, 0.070, 0.086, -0.008),
    (1.595, 0.080, 0.098, 0.000),
    (1.650, 0.085, 0.104, 0.005),
    (1.700, 0.081, 0.100, 0.008),
    (1.735, 0.060, 0.076, 0.010),
    (1.755, 0.030, 0.040, 0.010),
]

TORSO = [   # te grote hoodie op een mager lijf, valt tot over de heupen
    (0.800, 0.160, 0.110, 0.000),
    (0.860, 0.165, 0.115, -0.002),
    (0.930, 0.163, 0.114, -0.003),   # extra ringen in de buigzones (BEND): romp buigt rond mee
    (1.000, 0.161, 0.113, -0.004),
    (1.150, 0.160, 0.110, -0.002),
    (1.180, 0.163, 0.110, -0.001),
    (1.225, 0.167, 0.109, 0.0015),
    (1.265, 0.171, 0.108, 0.003),
    (1.280, 0.172, 0.108, 0.004),
    (1.370, 0.176, 0.100, 0.012),
    (1.425, 0.135, 0.088, 0.012),
    (1.465, 0.080, 0.075, 0.006),
]

HOOD = [   # (z, rx, ry, y-verschuiving t.o.v. HEAD_Y, halve opening vooraan in graden; 0 = dicht)
    (1.405, 0.166, 0.104, 0.034, 0),    # ligt op de schouders; voorranden komen samen aan de hals
    (1.450, 0.134, 0.114, 0.026, 34),
    (1.500, 0.120, 0.124, 0.020, 50),
    (1.570, 0.118, 0.134, 0.015, 56),
    (1.650, 0.119, 0.140, 0.012, 54),
    (1.715, 0.113, 0.138, 0.008, 47),
    (1.760, 0.096, 0.126, 0.004, 34),   # rand hangt over het voorhoofd
    (1.788, 0.068, 0.100, 0.006, 0),    # opening sluit hier
    (1.806, 0.036, 0.058, 0.012, 0),
    (1.813, 0.000, 0.000, 0.016, 0),    # top: één punt, volledig dicht
]
HOOD_THICK = 0.011

# Sneaker: doorsneden van hiel naar neus: (y, halve breedte, hoogte)
SHOE = [(0.095, 0.036, 0.072), (0.082, 0.043, 0.093), (0.045, 0.046, 0.099), (0.005, 0.047, 0.095),
        (-0.035, 0.049, 0.083), (-0.075, 0.050, 0.068), (-0.115, 0.049, 0.056), (-0.150, 0.045, 0.047),
        (-0.175, 0.036, 0.040), (-0.190, 0.022, 0.033)]
SOLE = 0.024


def lerp_rows(rows, z):
    """Lineaire interpolatie van een profiel (eerste kolom = z) -> overige kolommen op hoogte z."""
    z = max(rows[0][0], min(rows[-1][0], z))
    for a, b in zip(rows, rows[1:]):
        if a[0] <= z <= b[0]:
            t = (z - a[0]) / (b[0] - a[0])
            return tuple(a[i] + (b[i] - a[i]) * t for i in range(1, len(a)))
    return tuple(rows[-1][1:])


def front_y(profile, x, z, y_base=0.0):
    """Y van het voorvlak (-Y-kant) van een profiel op positie (x, z)."""
    rx, ry, yoff = lerp_rows(profile, z)
    t = max(0.0, 1.0 - (x / rx) ** 2)
    return y_base + yoff - ry * math.sqrt(t)


# ----------------------------------------------------------------------------
# Onderdelen
# ----------------------------------------------------------------------------

def build_legs(cb):
    """Ruime joggingbroek met elastische enkelboorden."""
    with cb.part("pelvis"):
        cb.tube([(0, 0, 0.83), (0, 0, 0.88), (0, 0, 0.95)],
                [(0.11, 0.09), (0.145, 0.098), (0.145, 0.100)], "M_Char_Pants", axis=Z)
    for s in (-1, 1):
        x = s * 0.085
        with cb.part("leg", s):
            cb.tube([(x, 0, 0.92), (x * 1.03, 0, 0.70), (x, -0.006, 0.50), (x, 0, 0.30), (x, 0, 0.16), (x, 0, 0.12)],
                    [0.072, 0.076, 0.064, 0.059, 0.056, 0.050], "M_Char_Pants")
            cb.tube([(x, 0.004, 0.084), (x, 0.004, 0.126)], [(0.050, 0.054), (0.052, 0.056)], "M_Char_Pants",
                    axis=Z)


def shoe_ring(w, h):
    """Doorsnede van een sneaker: platte zool met opstaande rand, bolle bovenkant. 16 punten."""
    up = lambda f: SOLE + 0.002 + f * (h - SOLE - 0.002)
    half = [(0.80 * w, 0.0), (1.05 * w, 0.007), (1.05 * w, SOLE), (0.97 * w, SOLE + 0.002),
            (0.97 * w, up(0.45)), (0.78 * w, up(0.85)), (0.40 * w, h)]
    return [(0.0, 0.0)] + half + [(0.0, h)] + [(-x, z) for x, z in reversed(half)]


def build_shoes(cb):
    """Afgetrapte zwarte sneakers: één gesloten vorm per schoen, vuilwitte zool en veters."""
    for s in (-1, 1):
        x0 = s * 0.088
        with cb.part("shoe", s):
            rings = []
            for y, w, h in SHOE:
                rings.append([cb.bm.verts.new((x0 + px, y, pz)) for px, pz in shoe_ring(w, h)])
            n = len(rings[0])
            for a, b in zip(rings, rings[1:]):
                for k in range(n):
                    j = (k + 1) % n
                    quad = (a[k], a[j], b[j], b[k])
                    sole = all(v.co.z <= SOLE + 0.0025 for v in quad)
                    cb._face(quad, "M_Char_Shoe" if sole else "M_Char_Dark")
            for ring in (rings[0], rings[-1]):   # hiel en neus: zool en bovenkant apart
                cb._face([ring[i] for i in (0, 1, 2, 3, 4, 12, 13, 14, 15)], "M_Char_Shoe")
                cb._face([ring[i] for i in range(4, 13)], "M_Char_Dark")
            for y in (-0.112, -0.090, -0.068, -0.046):   # veters, volgen de helling van de wreef
                h = lerp_rows([(r[0], r[2]) for r in reversed(SHOE)], y)[0]
                h2 = lerp_rows([(r[0], r[2]) for r in reversed(SHOE)], y + 0.01)[0]
                slope = math.atan2(h2 - h, 0.01)
                cb.box((x0, y, h + 0.0012), (0.046, 0.008, 0.005), "M_Char_Shoe", rot=(slope, 0, 0))


def build_torso(cb):
    """Hoodie-romp met boord, buikzak, vlek en een vervaagd schoollogo."""
    with cb.part("torso"):
        torso_faces = cb.tube([(0, t[3], t[0]) for t in TORSO], [(t[1], t[2]) for t in TORSO],
                              "M_Char_Hoodie", seg=16, axis=Z)
        hem = []
        for z in (0.796, 0.842):
            rx, ry, yoff = lerp_rows(TORSO, z)
            hem.append(((0, yoff, z), rx, ry, 0.97, 1.025, 0, 360, None))
        cb.shell(hem, 16, "M_Char_Hoodie_Dark", closed=True)
        # buikzak: volgt de ronding van de buik, schuine zij-openingen
        pocket = []
        for z, half in ((0.870, 44), (0.935, 42), (1.000, 28)):
            rx, ry, yoff = lerp_rows(TORSO, z)
            pocket.append(((0, yoff, z), rx, ry, 0.99, 1.024, 90 - half, 90 + half, None))
        cb.shell(pocket, 6, "M_Char_Hoodie_Dark")

        bvh = cb.bvh(torso_faces)
        # schoollogo op de linkerborst (+X = linkerkant van het personage): schild met binnenrand
        lx, lz = 0.088, 1.300
        shield = [(-0.022, 0.024), (0.022, 0.024), (0.022, -0.002), (0.014, -0.018), (0.0, -0.028),
                  (-0.014, -0.018), (-0.022, -0.002)]
        cb.patch(bvh, [(lx + dx, lz + dz) for dx, dz in shield], "M_Char_Print", off=0.0015)
        cb.patch(bvh, [(lx + dx * 0.62, lz + 0.003 + dz * 0.62) for dx, dz in shield], "M_Char_Hoodie",
                 off=0.0025)
        # vlek (onverzorgd): onregelmatige vlek rechts onder de borst
        stain = [(0.020, 0.0), (0.012, 0.012), (-0.004, 0.015), (-0.018, 0.006), (-0.020, -0.008),
                 (-0.006, -0.016), (0.010, -0.012)]
        cb.patch(bvh, [(-0.075 + dx, 1.190 + dz) for dx, dz in stain], "M_Char_Hoodie_Dark")


# Armen in rust (A-pose), voor s = +1 (linkerarm, +X); de rechterarm is gespiegeld.
# Verhoudingen van een jongen van ~1,72 m: bovenarm 29,5 cm, onderarm 25 cm, hand ~17 cm (vingertoppen halverwege de
# dij). Afgestemd op een meting met een Quest 2 (30-12-2026); kleine verschillen per speler vangt PlayerBody op met
# een beetje stretch in de arm-IK.
ARM_TOP = (0.180, 0.012, 1.345)
ARM_ELBOW = (0.3557, 0.0095, 1.1082)
ARM_WRIST = (0.4755, -0.0174, 0.8903)
ARM_ZREF = 1.345   # armen buigen als één blok mee met de schouder


def arm_points(s):
    top, elbow, wrist = (Vector((s * p[0], p[1], p[2])) for p in (ARM_TOP, ARM_ELBOW, ARM_WRIST))
    return top, elbow, wrist


def hand_frame(s, wrist, d):
    """Assen van de hand in rust: d = langs de onderarm, n = palm (wijst naar het lichaam), f = duimkant (vooraan)."""
    n = Vector((-s, 0, 0))
    n = (n - d * n.dot(d)).normalized()
    f = Vector((0, -1, 0))
    f = (f - d * f.dot(d) - n * f.dot(n)).normalized()
    return n, f


# Vingers: (afstand op de knokkellijn langs f, lengtefactor). Wijsvinger vooraan (duimkant).
FINGERS = ((0.025, 1.00), (0.008, 1.07), (-0.009, 1.00), (-0.024, 0.84))
FINGER_SEGS = (0.036, 0.026, 0.021)
FINGER_CURL = (35, 105, 165)   # cumulatieve buiging (graden) per kootje richting de palm: grijpt rond de greep
TRIGGER_CURL = (28, 78, 118)   # wijsvinger: ligt op de trekker, minder gebogen


def oval_tube(cb, pts, radii, n, f, mat, seg=10):
    """Buis met ovale doorsnede in de vaste assen n (radius rn) en f (radius rf)."""
    rings = []
    for p, (rn, rf) in zip(pts, radii):
        rings.append([cb.bm.verts.new(p + n * rn * math.cos(2 * math.pi * k / seg)
                                      + f * rf * math.sin(2 * math.pi * k / seg)) for k in range(seg)])
    for r0, r1 in zip(rings, rings[1:]):
        for k in range(seg):
            j = (k + 1) % seg
            cb._face((r0[k], r0[j], r1[j], r1[k]), mat, True)
    cb._face(list(reversed(rings[0])), mat, True)
    cb._face(rings[-1], mat, True)


def rounded_path(joints, radii, tip=True):
    """Middellijn langs gewrichten met afgeronde knikken (kwadratische hoek per gewricht) en een bolle top.
    Geeft (punten, radii) voor cb.tube: zachte, gestileerde vingers in plaats van losse staafjes."""
    pts, rs = [joints[0]], [radii[0]]
    for i in range(1, len(joints) - 1):
        p, r = joints[i], radii[i]
        d0 = (p - joints[i - 1]).normalized()
        d1 = (joints[i + 1] - p).normalized()
        c = r * 0.9
        a, b = p - d0 * c, p + d1 * c
        pts += [a, a * 0.25 + p * 0.5 + b * 0.25, b]
        rs += [r, r * 1.04, r]   # gewricht een tikje dikker: leest als een knokkel
    last = (joints[-1] - joints[-2]).normalized()
    pts.append(joints[-1])
    rs.append(radii[-1])
    if tip:
        r = radii[-1]
        for t, k in ((0.45, 0.89), (0.78, 0.62), (0.95, 0.3)):   # halve bol
            pts.append(joints[-1] + last * r * t)
            rs.append(r * k)
    return pts, rs


def build_hand(cb, s, wrist, d):
    """Gestileerde hand in grijphouding, zoals je een Quest-controller vasthoudt: palm naar het lichaam, vingers rond
    de greep, duim vooraan erover. Zachte vormen met weinig polygonen, passend bij de rest van het personage.
    PlayerBody.cs (Unity) gaat uit van deze houding om de hand op de controller te zetten."""
    n, f = hand_frame(s, wrist, d)
    # handpalm: begint in de mouw, wordt breder naar de knokkels en rondt daar zacht af
    palm = [(-0.012, 0.016, 0.025), (0.004, 0.017, 0.029), (0.024, 0.0185, 0.035), (0.048, 0.019, 0.0395),
            (0.070, 0.018, 0.0415), (0.084, 0.0155, 0.040), (0.093, 0.0105, 0.034), (0.097, 0.004, 0.024)]
    oval_tube(cb, [wrist + d * t for t, _, _ in palm], [(rn, rf) for _, rn, rf in palm], n, f, "M_Char_Skin", seg=12)
    knuckle = wrist + d * 0.080
    for i, (off, k) in enumerate(FINGERS):
        w = 0.9 if k < 0.9 else 1.0   # pink iets smaller
        curls = TRIGGER_CURL if i == 0 else FINGER_CURL
        p = knuckle + f * off + n * 0.004
        joints = [p - d * 0.014, p]
        for seg, curl in zip(FINGER_SEGS, curls):
            a = math.radians(curl)
            p = p + (d * math.cos(a) + n * math.sin(a)) * seg * k
            joints.append(p)
        pts, rs = rounded_path(joints, [r * w for r in (0.0102, 0.0104, 0.0099, 0.0091, 0.0083)])
        cb.tube(pts, rs, "M_Char_Skin", seg=8)
    # duim: vanuit de duimmuis (in de palm) naar voren, ligt over de greep heen richting de wijsvinger
    b0 = wrist + d * 0.012 + f * 0.016 + n * 0.004
    b1 = wrist + d * 0.034 + f * 0.030 + n * 0.012
    t1 = b1 + (d * 0.55 + f * 0.60 + n * 0.55).normalized() * 0.032
    t2 = t1 + (d * 0.75 + f * 0.05 + n * 0.65).normalized() * 0.027
    pts, rs = rounded_path([b0, b1, t1, t2], [0.0150, 0.0138, 0.0115, 0.0098])
    cb.tube(pts, rs, "M_Char_Skin", seg=8)


def build_arms(cb, piece):
    """Armen (A-pose), in twee stukken voor VR:
    - piece "upper": schouder tot net voorbij de elleboog, in het lichaam (in first person alleen schaduw);
    - piece "lower": onderarm met boord en hand in grijphouding, een apart mesh (in first person zichtbaar).
    Ze overlappen rond de elleboog, zodat er in de spiegel geen kier is als de arm buigt.
    Slanke mouwen met extra ringen rond de elleboog; buigen als één blok mee met de schouder."""
    arm_start = cb.count()
    for s in (-1, 1):
        top, elbow, wrist = arm_points(s)
        with cb.part("arm", s):
            d = (elbow - top).normalized()
            arm_axis = (wrist - top).normalized()   # één as voor alle ringen -> ronde schouder, geen punt
            upper = elbow - top
            lower = wrist - elbow
            ud, ld = upper.normalized(), lower.normalized()
            if piece == "upper":
                pts = [top - d * 0.058, top - d * 0.035, top, top + upper * 0.5, elbow - ud * 0.035,
                       elbow, elbow + ld * 0.030]
                radii = [0.030, 0.047, 0.051, 0.046, 0.043, 0.043, 0.042]
                cb.tube(pts, radii, "M_Char_Hoodie", axis=arm_axis)
            else:
                pts = [elbow - ud * 0.025, elbow, elbow + ld * 0.035, elbow + lower * 0.55, wrist]
                radii = [0.040, 0.0415, 0.041, 0.039, 0.037]
                cb.tube(pts, radii, "M_Char_Hoodie", axis=arm_axis)
                cb.tube([wrist - arm_axis * 0.004, wrist + arm_axis * 0.030], [0.039, 0.035],
                        "M_Char_Hoodie_Dark", axis=arm_axis)
                build_hand(cb, s, wrist + ld * 0.012, ld)
    cb.rigid.append((arm_start, cb.count(), ARM_ZREF))


def build_head(cb):
    """Nek, hoofd en een moe, droevig gezicht (decals op de huid)."""
    with cb.part("neck"):
        cb.tube([(0, 0.004, 1.42), (0, HEAD_Y + 0.010, 1.53)], [0.046, 0.043], "M_Char_Skin")
    with cb.part("head"):
        head_faces = cb.tube([(0, HEAD_Y + t[3], t[0]) for t in HEAD], [(t[1], t[2]) for t in HEAD],
                             "M_Char_Skin", seg=16, axis=Z)
        for f in head_faces:   # ongeschoren kaak en kin
            c = f.calc_center_median()
            if c.z < 1.535 and c.y < HEAD_Y + 0.020:
                f.material_index = cb.mi("M_Char_Skin_Dark")

        bvh = cb.bvh(head_faces)
        for s in (-1, 1):
            xs = [s * x for x in (0.020, 0.029, 0.038, 0.046)]
            # half dichte, vermoeide ogen (buitenhoeken hangen), groot genoeg om in de spiegel te lezen
            eye_top = list(zip(xs, (1.6385, 1.6418, 1.6413, 1.6368)))
            eye_bot = list(zip(xs, (1.6338, 1.6322, 1.6318, 1.6315)))
            cb.strip(bvh, eye_top, eye_bot, "M_Char_Dark", off=0.0018)
            # zware oogleden
            lid_top = list(zip(xs, (1.6428, 1.6462, 1.6457, 1.6408)))
            cb.strip(bvh, lid_top, [(x, z - 0.0004) for x, z in eye_top], "M_Char_Skin_Dark", off=0.0012)
            # wallen
            bag_top = [(x, z - 0.0012) for x, z in eye_bot]
            bag_bot = list(zip(xs, (1.6300, 1.6265, 1.6260, 1.6285)))
            cb.strip(bvh, bag_top, bag_bot, "M_Char_Skin_Dark", off=0.0012)
            # droevige wenkbrauwen: binnenkant omhoog
            bx = [s * x for x in (0.013, 0.030, 0.049)]
            cb.strip(bvh, list(zip(bx, (1.6640, 1.6590, 1.6500))), list(zip(bx, (1.6595, 1.6545, 1.6460))),
                     "M_Char_Hair", off=0.0015)
        # mond: dun streepje met hangende mondhoeken
        mx = (-0.019, -0.009, 0.009, 0.019)
        cb.strip(bvh, list(zip(mx, (1.5495, 1.5535, 1.5535, 1.5495))),
                 list(zip(mx, (1.5470, 1.5510, 1.5510, 1.5470))), "M_Char_Dark", off=0.0018)
        # neus: wig op het gezicht
        lb = cb.project(bvh, -0.011, 1.588, 0)[0]
        rb = cb.project(bvh, 0.011, 1.588, 0)[0]
        tp = cb.project(bvh, 0.0, 1.626, 0)[0]
        tip = cb.project(bvh, 0.0, 1.594, 0)[0] + Vector((0, -0.017, -0.002))
        vs = [cb.bm.verts.new(p) for p in (lb, rb, tp, tip)]
        base_c = (lb + rb + tp) / 3
        for tri in ((0, 1, 3), (2, 0, 3), (1, 2, 3)):
            f = cb._face([vs[i] for i in tri], "M_Char_Skin")
            f.normal_update()
            if f.normal.dot(f.calc_center_median() - base_c) < 0:
                f.normal_flip()
            cb.fixed.add(f)


def build_hair(cb):
    """Volle, slordige bos haar; onder de kap zie je vooral de pony."""
    steps = 24   # 15 graden per kolom; 0 = links, 6 = voor, 12 = rechts, 18 = achter
    hairline = [-0.045, -0.035, -0.022, -0.012, -0.010, -0.003, -0.012, -0.004, -0.011, -0.002, -0.014, -0.030,
                -0.045, -0.060, -0.075, -0.085, -0.090, -0.094, -0.095, -0.094, -0.090, -0.085, -0.075, -0.060]
    levels = []
    for i, z in enumerate((1.676, 1.705, 1.735, 1.755)):
        rx, ry, yoff = lerp_rows(HEAD, z)
        k_out = (1.08, 1.10, 1.15, 1.45)[i]
        levels.append(((0, HEAD_Y + yoff, z), rx, ry, 0.97, k_out, 0, 360, hairline if i == 0 else None))
    levels.append(((0, HEAD_Y + 0.010, 1.775), 0.004, 0.005, 0.5, 1.0, 0, 360, None))   # sluit de kruin
    with cb.part("head"):
        cb.shell(levels, steps, "M_Char_Hair", closed=True)


def hood_at(z):
    return lerp_rows(HOOD, z)


def hood_point(z, ang):
    rx, ry, yoff, _ = hood_at(z)
    a = math.radians(ang)
    return Vector((-rx * math.cos(a), HEAD_Y + yoff - ry * math.sin(a), z))


STRING_Z_EYE = 1.432   # hoogte van de oogjes waar de koordjes uit de kap komen


def eyelet(s):
    """Positie en normaal (naar buiten) van het oogje aan kant s (-1 = rechts/-X, +1 = links/+X)."""
    op = hood_at(STRING_Z_EYE)[3]
    p = hood_point(STRING_Z_EYE, 90 + s * (op + 7))
    c = Vector((0, HEAD_Y + hood_at(STRING_Z_EYE)[2], STRING_Z_EYE))
    return p, Vector((p.x - c.x, p.y - c.y, 0)).normalized()


def build_hood(cb):
    """Kap over het hoofd: één gesloten schil met dikte, dicht vanboven, open voor het gezicht."""
    with cb.part("hood"):
        steps = 16
        grid = []
        for z, rx, ry, yoff, op in HOOD:
            c = Vector((0, HEAD_Y + yoff, z))
            if rx <= 0.0:
                row = [cb.bm.verts.new(c)] * (steps + 1)
            else:
                row = []
                for s in range(steps + 1):
                    a = math.radians(90 + op + (360 - 2 * op) * s / steps)
                    row.append(cb.bm.verts.new(c + Vector((-rx * math.cos(a), -ry * math.sin(a), 0))))
                if op == 0:   # dicht vooraan: eerste en laatste kolom zijn hetzelfde punt
                    cb.bm.verts.remove(row[-1])
                    row[-1] = row[0]
            grid.append(row)
        faces = []
        for r0, r1 in zip(grid, grid[1:]):
            for s in range(steps):
                quad = []
                for v in (r0[s], r0[s + 1], r1[s + 1], r1[s]):
                    if v not in quad:
                        quad.append(v)
                if len(quad) >= 3:
                    faces.append(cb._face(quad, "M_Char_Hoodie", True))
        cb.solidify(faces, HOOD_THICK, "M_Char_Hoodie_Dark", "M_Char_Hoodie", Vector((0, HEAD_Y, 1.60)))
        for s in (-1, 1):   # oogjes in de kaprand
            p, n = eyelet(s)
            cb.tube([p - n * 0.003, p + n * 0.0025], [0.0075, 0.0075], "M_Char_Dark", seg=8, axis=n)


def string_points(s, z_end):
    p, n = eyelet(s)
    pts = [p + n * 0.002]
    for z in (1.405, 1.36, 1.31, z_end):
        x = s * (abs(p.x) + (0.045 - abs(p.x)) * min(1.0, (STRING_Z_EYE - z) / 0.08))
        y = front_y(TORSO, x, z) - 0.0065
        if z > 1.39:
            y = min(y, p.y - 0.004)
        pts.append(Vector((x, y, z)))
    return pts


STRINGS = ((-1, 1.262), (1, 1.228))   # (kant, hoogte van het uiteinde): ongelijk lang


def build_strings(cb, upper):
    """Koordjes: komen uit de oogjes onderaan de kaprand en hangen ongelijk over de borst.
    upper=True: alleen het stukje oogje -> kraag (hoort bij het hoofd-mesh, verdwijnt in first person
    samen met de kap); upper=False: de rest over de borst (lichaam, zichtbaar als je naar beneden kijkt)."""
    with cb.part("hood" if upper else "torso"):
        for s, z_end in STRINGS:
            pts = string_points(s, z_end)
            if upper:
                d = (pts[1] - pts[0]).normalized()
                cb.tube([pts[0], pts[1] + d * 0.004], [0.0042, 0.0042], "M_Char_Shoe", seg=6)
                continue
            cb.tube(pts[1:], [0.0042] * (len(pts) - 1), "M_Char_Shoe", seg=6)
            d = (pts[-1] - pts[-2]).normalized()
            cb.tube([pts[-1] - d * 0.002, pts[-1] + d * 0.022], [0.0058, 0.0055], "M_Char_Dark", seg=6)


# ----------------------------------------------------------------------------
# Skelet (Unity Humanoid-namen) en skin-weights
# ----------------------------------------------------------------------------

def bone_defs():
    """(naam, ouder, kop, staart, zref kop, zref staart) in rust-coördinaten (vóór BEND).
    Left = +X: het personage kijkt naar -Y, dus zijn linkerkant ligt aan +X."""
    defs = [
        ("Hips", None, (0, 0, 0.93), (0, 0, 1.00)),
        ("Spine", "Hips", (0, 0, 1.00), (0, 0, 1.15)),
        ("Chest", "Spine", (0, 0, 1.15), (0, 0, 1.30)),
        ("UpperChest", "Chest", (0, 0, 1.30), (0, 0.004, 1.42)),
        ("Neck", "UpperChest", (0, 0.004, 1.42), (0, HEAD_Y + 0.010, 1.53)),
        ("Head", "Neck", (0, HEAD_Y + 0.010, 1.53), (0, HEAD_Y + 0.010, 1.76)),
    ]
    out = [(n, p, h, t, None, None) for n, p, h, t in defs]
    for s, side in ((1, "Left"), (-1, "Right")):
        top, elbow, wrist = arm_points(s)
        hand_end = wrist + (wrist - elbow).normalized() * 0.16
        z = ARM_ZREF
        out += [
            (side + "Shoulder", "UpperChest", (s * 0.035, 0.008, 1.38), top, None, z),
            (side + "UpperArm", side + "Shoulder", top, elbow, z, z),
            (side + "LowerArm", side + "UpperArm", elbow, wrist, z, z),
            (side + "Hand", side + "LowerArm", wrist, hand_end, z, z),
            (side + "UpperLeg", "Hips", (s * 0.085, 0, 0.90), (s * 0.087, -0.006, 0.50), None, None),
            (side + "LowerLeg", side + "UpperLeg", (s * 0.087, -0.006, 0.50), (s * 0.085, 0.020, 0.085), None, None),
            (side + "Foot", side + "LowerLeg", (s * 0.085, 0.020, 0.085), (s * 0.088, -0.100, 0.025), None, None),
            (side + "Toes", side + "Foot", (s * 0.088, -0.100, 0.025), (s * 0.088, -0.190, 0.025), None, None),
        ]
    return out


def build_rig(name, coll):
    data = bpy.data.armatures.new(name)
    rig = bpy.data.objects.new(name, data)
    coll.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode='EDIT')
    for bname, parent, head, tail, zh, zt in bone_defs():
        eb = data.edit_bones.new(bname)
        eb.head = bend_point(head, zh)
        eb.tail = bend_point(tail, zt)
        if parent:
            eb.parent = data.edit_bones[parent]
    bpy.ops.object.mode_set(mode='OBJECT')
    data.display_type = 'STICK'
    rig.show_in_front = True
    return rig


def ss(e0, e1, x):
    """Smoothstep van e0 naar e1 (mag ook dalend: e0 > e1)."""
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


def chain(x, bones, cuts, bw):
    """Zachte overgang langs een ketting botten: bones[i] tot cuts[i], blend-breedte bw (getal of lijst)."""
    for i, c in enumerate(cuts):
        b = bw[i] if isinstance(bw, (list, tuple)) else bw
        if x < c + b:
            t = ss(c - b, c + b, x)
            return {bones[i]: 1 - t, bones[i + 1]: t}
    return {bones[-1]: 1.0}


def skin_weights(part, s, p):
    """Gewichten per bot voor één vertex (rust-positie p) van onderdeel 'part'."""
    side = "Left" if s > 0 else "Right"
    if part == "torso":
        w = chain(p.z, ["Hips", "Spine", "Chest", "UpperChest"], [1.00, 1.15, 1.30], 0.04)
        f = 0.7 * ss(0.10, 0.17, abs(p.x)) * ss(1.26, 1.36, p.z)   # schouders volgen een beetje de arm
        if f > 0:
            w = {k: v * (1 - f) for k, v in w.items()}
            w[("Left" if p.x > 0 else "Right") + "Shoulder"] = f
        return w
    if part == "pelvis":
        f = ss(0.88, 0.82, p.z) * min(1.0, abs(p.x) / 0.08)
        return {"Hips": 1 - f, ("Left" if p.x > 0 else "Right") + "UpperLeg": f}
    if part == "leg":
        return chain(p.z, [side + "Foot", side + "LowerLeg", side + "UpperLeg", "Hips"],
                     [0.10, 0.50, 0.89], [0.03, 0.05, 0.03])
    if part == "shoe":
        return chain(-p.y, [side + "Foot", side + "Toes"], [0.09], 0.025)
    if part == "arm":
        top, elbow, wrist = arm_points(s)
        axis = (wrist - top).normalized()
        l = (p - top).dot(axis)
        return chain(l, [side + "Shoulder", side + "UpperArm", side + "LowerArm", side + "Hand"],
                     [0.0, (elbow - top).dot(axis), (wrist - top).dot(axis) + 0.01], [0.03, 0.04, 0.02])
    if part == "neck":
        return chain(p.z, ["UpperChest", "Neck"], [1.44], 0.02)
    if part == "head":
        return {"Head": 1.0}
    if part == "hood":
        return chain(p.z, ["UpperChest", "Neck", "Head"], [1.44, 1.52], [0.025, 0.03])
    raise ValueError(part)


def build_player(coll):
    """Rig + drie meshes: het lichaam, het hoofd (hoofd, haar, kap) en de handen (onderarmen en handen).
    In first person ziet de speler alleen de handen; lichaam en hoofd werpen dan alleen schaduw en zijn volledig te zien
    in de spiegel (zie PlayerBody.cs en PlayerMirrorReflection.cs)."""
    rig = build_rig(NAME, coll)
    body = CB()
    build_legs(body)
    build_shoes(body)
    build_torso(body)
    build_arms(body, "upper")
    build_strings(body, upper=False)
    head = CB()
    build_head(head)
    build_hair(head)
    build_hood(head)
    build_strings(head, upper=True)
    hands = CB()
    build_arms(hands, "lower")
    return rig, [body.finish(NAME + "_Body", coll, rig), head.finish(NAME + "_Head", coll, rig),
                 hands.finish(NAME + "_Hands", coll, rig)]


# ----------------------------------------------------------------------------
# Opbouwen, opslaan, (optioneel) exporteren
# ----------------------------------------------------------------------------

def tris(obj):
    obj.data.calc_loop_triangles()
    return len(obj.data.loop_triangles)


def export_fbx(objs, path):
    """Rig + meshes. Geen bake_space_transform (onbetrouwbaar met armatures); Unity krijgt dan een
    root-rotatie op het rig, wat voor een skinned personage normaal is."""
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={'MESH', 'ARMATURE'},
        axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL',
        bake_space_transform=False, mesh_smooth_type='FACE', add_leaf_bones=False,
        use_armature_deform_only=True, armature_nodetype='NULL',
        primary_bone_axis='Y', secondary_bone_axis='X', bake_anim=False)


def main(export=EXPORT):
    if bpy.context.object and bpy.context.object.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    old = bpy.data.collections.get(COLLECTION)
    if old:
        for o in list(old.objects):
            bpy.data.objects.remove(o, do_unlink=True)
        bpy.data.collections.remove(old)
    for o in list(bpy.data.objects):   # oude versie (één mesh, zonder rig) uit eerdere runs
        if o.name.startswith(NAME):
            bpy.data.objects.remove(o, do_unlink=True)
    for coll_data in (bpy.data.meshes, bpy.data.armatures):
        for d in list(coll_data):
            if d.users == 0:
                coll_data.remove(d)

    coll = bpy.data.collections.new(COLLECTION)
    bpy.context.scene.collection.children.link(coll)
    rig, meshes = build_player(coll)

    bpy.context.view_layer.update()
    mats = {s.material.name for o in meshes for s in o.material_slots if s.material}
    report = {NAME: {
        "tris": sum(tris(o) for o in meshes),
        "tris_per_mesh": {o.name: tris(o) for o in meshes},
        "bones": len(rig.data.bones),
        "materials": sorted(mats),
        "size_m": [round(v, 3) for v in meshes[0].dimensions],
    }}

    os.makedirs(os.path.dirname(BLEND_PATH), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH, relative_remap=True)
    if export:
        os.makedirs(EXPORT_DIR, exist_ok=True)
        export_fbx([rig] + meshes, os.path.join(EXPORT_DIR, NAME + ".fbx"))
    with open(os.path.splitext(BLEND_PATH)[0] + "_report.json", "w") as f:
        json.dump(report, f, indent=2)
    return report


if globals().get("RUN_MAIN", True):
    REPORT = main()
    print(json.dumps(REPORT, indent=2))
