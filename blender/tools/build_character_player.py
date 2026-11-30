"""
Bouwt het spelerspersonage procedureel op: een onverzorgde student (man, ~22 jaar) met een depressie.
Hoodie met de kap over het hoofd, licht voorovergebogen.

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
  - Armen in A-pose (~33 graden van het lichaam). De gebogen houding zit in BEND (zet op [] voor rechtop).
  - Effen kleuren (Principled BSDF), geen textures.

Aanpassen = dit script wijzigen en opnieuw draaien (niet de .blend met de hand bewerken).
"""

import json
import math
import os

import bmesh
import bpy
from mathutils import Euler, Vector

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
    "M_Char_Skin": ((0.78, 0.62, 0.54, 1), 0.0, 0.75),       # bleke huid
    "M_Char_Skin_Dark": ((0.52, 0.41, 0.40, 1), 0.0, 0.8),   # wallen, stoppels
    "M_Char_Hair": ((0.10, 0.08, 0.07, 1), 0.0, 0.9),        # donker, vettig haar
    "M_Char_Dark": ((0.04, 0.04, 0.04, 1), 0.0, 0.8),        # ogen, mond, zwarte sneakers
    "M_Char_Hoodie": ((0.22, 0.25, 0.29, 1), 0.0, 0.95),     # verwassen donkergrijze hoodie
    "M_Char_Hoodie_Dark": ((0.14, 0.16, 0.18, 1), 0.0, 0.95),  # zak, koordjes, vlek, binnenkant kap
    "M_Char_Pants": ((0.11, 0.11, 0.13, 1), 0.0, 0.95),      # donkere joggingbroek
    "M_Char_Shoe": ((0.50, 0.48, 0.43, 1), 0.0, 0.85),       # vuilwitte zool, neus en veters
}

# Gebogen houding: (hoogte van het draaipunt, y van het draaipunt, graden naar voren), van boven naar onder.
BEND = [(1.44, 0.00, 8), (1.22, 0.03, 7), (0.95, 0.02, 3)]
BEND_BLEND = 0.05   # zachte overgang (m) boven en onder elk draaipunt

SEG = 12
X = Vector((1, 0, 0))
Y = Vector((0, 1, 0))
Z = Vector((0, 0, 1))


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
    """Kleine bmesh-helper voor het personage: buizen, dozen en schillen."""

    def __init__(self):
        self.bm = bmesh.new()
        self.mats = list(MATERIALS)
        self.rigid = []   # (eerste vert, laatste vert + 1, z_ref): buigt mee als één blok (armen)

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
        self._face(list(reversed(rings[0])), mat)
        self._face(rings[-1], mat)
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
        """Gesloten schil over een boog (kap, haar).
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
        for i in range(nl - 1):  # uiteinden (rand van de opening)
            self._face((grid_in[i][0], grid_out[i][0], grid_out[i + 1][0], grid_in[i + 1][0]), mat)
            self._face((grid_in[i][-1], grid_in[i + 1][-1], grid_out[i + 1][-1], grid_out[i][-1]), mat)

    def bend(self):
        """Buigt het bovenlichaam naar voren (-Y) rond de draaipunten in BEND."""
        self.bm.verts.ensure_lookup_table()
        zref = {}
        for a, b, z in self.rigid:
            for i in range(a, b):
                zref[i] = z
        rest_z = [zref.get(i, v.co.z) for i, v in enumerate(self.bm.verts)]
        for pz, py, deg in BEND:
            for i, v in enumerate(self.bm.verts):
                t = (rest_z[i] - (pz - BEND_BLEND)) / (2 * BEND_BLEND)
                t = max(0.0, min(1.0, t))
                w = t * t * (3 - 2 * t)
                if w <= 0.0:
                    continue
                th = math.radians(deg) * w
                y, z = v.co.y - py, v.co.z - pz
                v.co.y = py + y * math.cos(th) - z * math.sin(th)
                v.co.z = pz + y * math.sin(th) + z * math.cos(th)

    def finish(self, name, coll):
        self.bend()
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        mesh = bpy.data.meshes.new(name)
        for m in self.mats:  # Blender 5: slots vóór to_mesh(), anders wordt material_index 0
            mesh.materials.append(get_mat(m))
        self.bm.to_mesh(mesh)
        self.bm.free()
        obj = bpy.data.objects.new(name, mesh)
        coll.objects.link(obj)
        return obj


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

TORSO = [   # te grote hoodie op een mager lijf
    (0.850, 0.158, 0.108, 0.000),
    (0.930, 0.164, 0.114, -0.002),
    (1.040, 0.160, 0.112, -0.004),
    (1.150, 0.160, 0.110, -0.002),
    (1.280, 0.172, 0.108, 0.004),
    (1.375, 0.178, 0.098, 0.012),
    (1.430, 0.130, 0.086, 0.012),
    (1.470, 0.085, 0.080, 0.004),
]

HOOD = [   # (z, rx, ry, y-verschuiving t.o.v. HEAD_Y, halve opening vooraan in graden)
    (1.425, 0.122, 0.104, 0.022, 66),   # ligt breed op de schouders
    (1.480, 0.116, 0.116, 0.018, 64),
    (1.560, 0.116, 0.132, 0.014, 58),
    (1.650, 0.118, 0.140, 0.012, 54),
    (1.720, 0.112, 0.138, 0.008, 50),
    (1.768, 0.092, 0.122, 0.002, 42),   # rand hangt wat over het voorhoofd
    (1.796, 0.050, 0.072, 0.006, 0.2),
    (1.806, 0.004, 0.006, 0.016, 0.2),   # sluit de bovenkant
]


def profile_at(profile, z):
    """Lineaire interpolatie -> (rx, ry, yoff) op hoogte z."""
    z = max(profile[0][0], min(profile[-1][0], z))
    for a, b in zip(profile, profile[1:]):
        if a[0] <= z <= b[0]:
            t = (z - a[0]) / (b[0] - a[0])
            return tuple(a[i] + (b[i] - a[i]) * t for i in (1, 2, 3))
    return profile[-1][1:]


def front_y(profile, x, z, y_base=0.0):
    """Y van het voorvlak (-Y-kant) van een profiel op positie (x, z)."""
    rx, ry, yoff = profile_at(profile, z)
    t = max(0.0, 1.0 - (x / rx) ** 2)
    return y_base + yoff - ry * math.sqrt(t)


# ----------------------------------------------------------------------------
# Het personage
# ----------------------------------------------------------------------------

def build_player(name, coll):
    cb = CB()

    # --- Broek: bekken + benen (ruime joggingbroek) ---
    cb.tube([(0, 0, 0.78), (0, 0, 0.84), (0, 0, 0.93)],
            [(0.10, 0.09), (0.145, 0.098), (0.145, 0.100)], "M_Char_Pants", axis=Z)
    for s in (-1, 1):
        x = s * 0.080
        cb.tube([(x, 0, 0.90), (x * 1.03, 0, 0.70), (x, -0.006, 0.50), (x, 0, 0.30), (x, 0, 0.11), (x, 0, 0.065)],
                [0.072, 0.076, 0.064, 0.059, 0.056, 0.045], "M_Char_Pants")

        # --- Schoenen: afgetrapte zwarte sneakers met vuilwitte zool ---
        cb.tube([(x, -0.055, 0.0), (x, -0.055, 0.006), (x, -0.055, 0.030)],
                [(0.050, 0.143), (0.053, 0.147), (0.052, 0.145)], "M_Char_Shoe", seg=16, axis=Z, smooth=False)
        # bovenkant: (y, hoogte van het midden, halve hoogte, halve breedte), van hiel naar neus
        upper = [(0.082, 0.056, 0.026, 0.028), (0.055, 0.070, 0.044, 0.041), (0.000, 0.070, 0.045, 0.045),
                 (-0.050, 0.060, 0.034, 0.046), (-0.105, 0.051, 0.024, 0.047), (-0.128, 0.047, 0.020, 0.046)]
        cb.tube([(x, y, cz) for y, cz, rv, rh in upper], [(rv, rh) for y, cz, rv, rh in upper],
                "M_Char_Dark", axis=(0, -1, 0))
        toe = [(-0.124, 0.049, 0.0245, 0.0495), (-0.155, 0.045, 0.021, 0.047), (-0.180, 0.040, 0.015, 0.040),
               (-0.194, 0.036, 0.008, 0.026)]
        cb.tube([(x, y, cz) for y, cz, rv, rh in toe], [(rv, rh) for y, cz, rv, rh in toe],
                "M_Char_Shoe", axis=(0, -1, 0))
        for y, z in ((-0.030, 0.1005), (-0.058, 0.0900), (-0.086, 0.0800)):   # veters
            cb.box((x, y, z), (0.052, 0.009, 0.006), "M_Char_Shoe", rot=(math.radians(20), 0, 0))
    # één losse veter
    cb.box((0.080 + 0.040, -0.050, 0.060), (0.006, 0.008, 0.060), "M_Char_Shoe", rot=(0, math.radians(-28), 0))

    # --- Hoodie: romp ---
    cb.tube([(0, t[3], t[0]) for t in TORSO], [(t[1], t[2]) for t in TORSO], "M_Char_Hoodie", axis=Z)
    # boord onderaan
    hem = []
    for z in (0.846, 0.890):
        rx, ry, yoff = profile_at(TORSO, z)
        hem.append(((0, yoff, z), rx, ry, 0.97, 1.022, 0, 360, None))
    cb.shell(hem, 12, "M_Char_Hoodie_Dark", closed=True)
    # buikzak: volgt de ronding van de buik, bovenaan smaller
    pocket = []
    for z, half in ((0.925, 44), (0.985, 42), (1.050, 28)):
        rx, ry, yoff = profile_at(TORSO, z)
        pocket.append(((0, yoff, z), rx, ry, 0.985, 1.045, 90 - half, 90 + half, None))
    cb.shell(pocket, 6, "M_Char_Hoodie_Dark")
    # koordjes: komen uit de kraag en hangen langs de borst, ongelijk lang
    for s, z_end in ((-1, 1.290), (1, 1.245)):
        pts = []
        for i, z in enumerate((1.452, 1.400, 1.340, z_end)):
            cx = s * (0.034 + 0.004 * i)
            pts.append((cx, front_y(TORSO, cx, z) - 0.005, z))
        cb.tube(pts, [0.0045] * 4, "M_Char_Hoodie_Dark", seg=6)
        ex, ey, ez = pts[-1]
        cb.box((ex, ey - 0.001, ez - 0.010), (0.011, 0.011, 0.022), "M_Char_Dark")   # uiteinde
    # vlek: dunne lap die de ronding van de borst volgt
    stain = []
    for z, a0, a1 in ((1.178, 113, 123), (1.200, 108, 127), (1.224, 112, 121)):
        rx, ry, yoff = profile_at(TORSO, z)
        stain.append(((0, yoff, z), rx, ry, 0.99, 1.012, a0, a1, None))
    cb.shell(stain, 2, "M_Char_Hoodie_Dark")

    # --- Armen (A-pose) + handen: buigen als één blok mee met de schouders ---
    arm_start = cb.count()
    for s in (-1, 1):
        top = Vector((s * 0.188, 0.012, 1.366))
        elbow = Vector((s * 0.322, 0.010, 1.160))
        wrist = Vector((s * 0.432, -0.015, 0.955))
        d = (elbow - top).normalized()
        arm_axis = (wrist - top).normalized()   # één as voor alle ringen -> ronde schouder, geen punt
        cb.tube([top - d * 0.058, top - d * 0.035, top, elbow, wrist],
                [0.030, 0.052, 0.061, 0.053, 0.047], "M_Char_Hoodie", axis=arm_axis)
        cb.tube([wrist - arm_axis * 0.004, wrist + arm_axis * 0.034], [0.044, 0.040],   # boord van de mouw
                "M_Char_Hoodie_Dark", axis=arm_axis)
        d = (wrist - elbow).normalized()   # mouwen te lang: handen half in de mouw
        cb.tube([wrist + d * 0.01, wrist + d * 0.045, wrist + d * 0.085, wrist + d * 0.130, wrist + d * 0.165],
                [(0.019, 0.027), (0.019, 0.033), (0.021, 0.040), (0.017, 0.036), (0.010, 0.021)], "M_Char_Skin")
        thumb = wrist + d * 0.055 + Vector((0, -0.032, 0))
        cb.tube([thumb, thumb + d * 0.03 + Vector((0, -0.012, 0)), thumb + d * 0.06 + Vector((0, -0.010, 0))],
                [0.013, 0.012, 0.008], "M_Char_Skin", seg=6)
    cb.rigid.append((arm_start, cb.count(), 1.366))

    # --- Nek + hoofd ---
    cb.tube([(0, 0.004, 1.44), (0, HEAD_Y + 0.010, 1.525)], [0.046, 0.043], "M_Char_Skin")
    head_faces = cb.tube([(0, HEAD_Y + t[3], t[0]) for t in HEAD], [(t[1], t[2]) for t in HEAD],
                         "M_Char_Skin", axis=Z)
    for f in head_faces:   # ongeschoren kin
        c = f.calc_center_median()
        if c.z < 1.535 and c.y < HEAD_Y + 0.020:
            f.material_index = cb.mi("M_Char_Skin_Dark")

    def face_y(x, z):
        return front_y(HEAD, x, z, HEAD_Y)

    # ogen (half dicht), wallen en droevige wenkbrauwen (binnenkant omhoog)
    for s in (-1, 1):
        ex = s * 0.033
        yaw = s * math.radians(20)   # volgt de ronding van het gezicht
        cb.box((ex, face_y(ex, 1.636) + 0.007, 1.636), (0.026, 0.012, 0.012), "M_Char_Dark", rot=(0, 0, yaw))
        cb.box((ex, face_y(ex, 1.644) + 0.006, 1.6445), (0.030, 0.014, 0.007), "M_Char_Skin_Dark",   # zwaar ooglid
               rot=(0, 0, yaw))
        cb.box((ex, face_y(ex, 1.622) + 0.006, 1.623), (0.030, 0.010, 0.011), "M_Char_Skin_Dark",    # wal
               rot=(0, s * math.radians(7), yaw))
        cb.box((ex, face_y(ex, 1.659) + 0.006, 1.660), (0.032, 0.012, 0.007), "M_Char_Hair",         # wenkbrauw
               rot=(0, s * math.radians(16), yaw))
    # neus
    cb.box((0, face_y(0, 1.602) - 0.004, 1.602), (0.020, 0.026, 0.040), "M_Char_Skin", rot=(math.radians(-16), 0, 0))
    # mond: recht streepje met hangende mondhoeken
    cb.box((0, face_y(0, 1.553) + 0.002, 1.553), (0.030, 0.010, 0.006), "M_Char_Dark")
    for s in (-1, 1):
        mx = s * 0.020
        cb.box((mx, face_y(mx, 1.550) + 0.002, 1.550), (0.013, 0.010, 0.006), "M_Char_Dark",
               rot=(0, s * math.radians(28), 0))

    # --- Haar: volle, slordige bos haar over het hele hoofd (pony komt onder de kap uit) ---
    steps = 12   # 30 graden per stap: valt samen met de ringen van het hoofd
    # haargrens per kolom: 0 = opzij, 3 = voor (pony), 6 = opzij, 9 = achter (nek)
    hairline = [-0.034, -0.002, 0.016, 0.024, 0.006, -0.008, -0.034, -0.062, -0.074, -0.082, -0.070, -0.056]
    levels = []
    for i, z in enumerate((1.660, 1.705, 1.735, 1.755)):
        rx, ry, yoff = profile_at(HEAD, z)
        k_out = (1.09, 1.11, 1.16, 1.50)[i]
        levels.append(((0, HEAD_Y + yoff, z), rx, ry, 0.96, k_out, 0, 360, hairline if i == 0 else None))
    levels.append(((0, HEAD_Y + 0.010, 1.776), 0.004, 0.005, 0.5, 1.0, 0, 360, None))   # sluit de kruin
    cb.shell(levels, steps, "M_Char_Hair", closed=True)
    # losse slierten die over het voorhoofd en één oog hangen
    for x, z, h, tilt in ((-0.052, 1.664, 0.046, 5), (-0.034, 1.660, 0.058, -4), (-0.014, 1.674, 0.034, 6),
                          (0.006, 1.678, 0.026, -5), (0.026, 1.672, 0.038, 4), (0.048, 1.668, 0.044, -6)):
        cb.box((x, face_y(x, z) - 0.003, z), (0.011, 0.009, h), "M_Char_Hair",
               rot=(math.radians(-6), math.radians(tilt), (1 if x > 0 else -1) * math.radians(18)))

    # --- Kap over het hoofd (open vooraan) ---
    hood_levels = []
    for z, rx, ry, yoff, opening in HOOD:
        hood_levels.append(((0, HEAD_Y + yoff, z), rx, ry, 0.90, 1.0, 90 + opening, 450 - opening, None))
    cb.shell(hood_levels, 14, "M_Char_Hoodie", "M_Char_Hoodie_Dark")

    return cb.finish(name, coll)


# ----------------------------------------------------------------------------
# Opbouwen, opslaan, (optioneel) exporteren
# ----------------------------------------------------------------------------

def tris(obj):
    obj.data.calc_loop_triangles()
    return len(obj.data.loop_triangles)


def export_fbx(obj, path):
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={'MESH', 'ARMATURE', 'EMPTY'},
        axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL',
        bake_space_transform=True, mesh_smooth_type='FACE', add_leaf_bones=False)


def main(export=EXPORT):
    if bpy.context.object and bpy.context.object.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    old = bpy.data.collections.get(COLLECTION)
    if old:
        for o in list(old.objects):
            bpy.data.objects.remove(o, do_unlink=True)
        bpy.data.collections.remove(old)
    for m in list(bpy.data.meshes):
        if m.users == 0:
            bpy.data.meshes.remove(m)

    coll = bpy.data.collections.new(COLLECTION)
    bpy.context.scene.collection.children.link(coll)
    obj = build_player(NAME, coll)

    bpy.context.view_layer.update()
    size = [round(v, 3) for v in obj.dimensions]
    report = {NAME: {
        "tris": tris(obj),
        "materials": sorted(s.material.name for s in obj.material_slots if s.material),
        "size_m": size,
    }}

    os.makedirs(os.path.dirname(BLEND_PATH), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH, relative_remap=True)
    if export:
        os.makedirs(EXPORT_DIR, exist_ok=True)
        export_fbx(obj, os.path.join(EXPORT_DIR, NAME + ".fbx"))
    with open(os.path.splitext(BLEND_PATH)[0] + "_report.json", "w") as f:
        json.dump(report, f, indent=2)
    return report


if globals().get("RUN_MAIN", True):
    REPORT = main()
    print(json.dumps(REPORT, indent=2))
