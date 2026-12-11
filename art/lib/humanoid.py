"""Personnage squeletté à partir du mannequin CC0 de Quaternius (art/third_party/quaternius/ual_humanoid.glb).

Le mannequin apporte un vrai squelette humanoïde, une peau déformée par ce squelette et des animations réalistes
faites par des animateurs (Universal Animation Library 1 et 2). Ce module le ramène au style figurine du jeu, commun
à tous les rôles et toutes les nations (docs/design/personnages-kit.md) :

- proportions de figurine : tête x1,75, mains x1,5, membres et buste épaissis, regard vers +X, 0,9 de haut ;
- mains refermées en poings puis remplacées par des moufles propres, squelette allégé à 23 os, maille décimée ;
- tenue peinte par zones (paint(zone, p)), limites de tenue coupées par des plans (cut_x, cut_z) : des lignes nettes ;
- visage commun (face()), accessoires rigides liés à un os, points d'accroche standard (socket(), attach()) ;
- clips du jeu (anim.py) : clips sources et clips composés par cinématique inverse, cuits en clés ;
- contrôles à la génération : peau (faces, poids, os), outils qui frappent du tranchant, armes qui visent devant.

Une variante est un script de quelques dizaines de lignes : voir art/models/worker_usa.py et art/models/infantry_usa.py.
"""

import contextlib
import math
import os

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

import anim
from kit import ROOT, Kit
from palette import MATERIALS

MATERIALS.setdefault("lip", ((0.62, 0.36, 0.32), 0.7, 0.0, 0.0))  # bouche, commune à tous les visages

SOURCE = os.path.join(ROOT, "art", "third_party", "quaternius", "ual_humanoid.glb")
HEIGHT = 0.9  # sommet du crâne, unités du jeu (sans casque) ; le jeu agrandit encore les unités de 1,35
COLLAR_DZ = -0.012  # hauteur du col sous la base du cou (monde) : la tenue s'arrête là

# Os gardés : tout le reste (phalanges, os terminaux) est fondu dans son parent.
BONES = {
    "root", "pelvis", "spine_01", "spine_02", "spine_03", "neck_01", "Head",
    "clavicle_l", "upperarm_l", "lowerarm_l", "hand_l", "clavicle_r", "upperarm_r", "lowerarm_r", "hand_r",
    "thigh_l", "calf_l", "foot_l", "ball_l", "thigh_r", "calf_r", "foot_r", "ball_r",
}

# Zones du corps : chaque os appartient à une zone, la tenue donne un matériau par zone.
ZONES = {
    "head": ("Head",), "neck": ("neck_01",),
    "chest": ("spine_02", "spine_03", "clavicle_l", "clavicle_r"), "belly": ("spine_01",), "hips": ("pelvis", "root"),
    "upperarm": ("upperarm_l", "upperarm_r"), "forearm": ("lowerarm_l", "lowerarm_r"), "hand": ("hand_l", "hand_r"),
    "thigh": ("thigh_l", "thigh_r"), "calf": ("calf_l", "calf_r"), "foot": ("foot_l", "foot_r", "ball_l", "ball_r"),
}
ZONE_OF = {bone: zone for zone, bones in ZONES.items() for bone in bones}

# Budget d'un personnage squeletté (direction artistique, section 5), vérifié à chaque génération : peau et pièces
# montrées selon l'état comprises ; chaque matériau coûte un appel de dessin par personnage à l'écran.
TRIANGLES, MATERIALS_MAX = 3200, 12

# Épaisseur commune à tous les personnages (mètres du mannequin), avant celle de la tenue : la figurine trapue se lit
# de loin, le mannequin d'origine est fin comme un écorché.
BULK = {"neck": 0.012, "chest": 0.03, "belly": 0.03, "hips": 0.022, "upperarm": 0.03, "forearm": 0.026,
        "thigh": 0.034, "calf": 0.03, "foot": 0.014}

# Points d'accroche : os porteur et repère au repos. Chaque repère a trois axes (a, b, c) ; socket(nom).p(a, b, c).
#   hand_r, hand_l : creux du poing ; a = le manche qu'il serre (vers l'avant au repos), b = le dos de la main
#                    (le côté qui frappe), c = le troisième axe.
#   back           : entre les omoplates, à fleur de peau ; a = vers le haut, b = vers l'arrière, c = vers la droite.
#   chest          : devant la poitrine ; a = vers le haut, b = vers l'avant, c = vers la droite.
#   head           : sommet du crâne ; a = vers le haut, b = vers l'avant, c = vers la droite.
#   hip_r, hip_l   : flanc, à la ceinture ; a = vers le bas, b = vers l'extérieur, c = vers l'avant.
SOCKETS = ("hand_r", "hand_l", "back", "chest", "head", "hip_r", "hip_l")


class Socket:
    """Repère d'accroche au repos, dans le monde (modèle regardant +X). p(a, b, c) : point à ces distances sur ses axes."""

    def __init__(self, name, bone, origin, a, b, c):
        self.name, self.bone, self.o = name, bone, Vector(origin)
        self.a, self.b, self.c = Vector(a).normalized(), Vector(b).normalized(), Vector(c).normalized()

    def p(self, a=0.0, b=0.0, c=0.0):
        return self.o + self.a * a + self.b * b + self.c * c

    def size(self, a, b, c):
        """Dimensions (a, b, c) exprimées sur les axes du monde, pour box() : les repères au repos sont alignés."""
        v = self.a * a + self.b * b + self.c * c
        return Vector((abs(v.x), abs(v.y), abs(v.z)))


class Humanoid(Kit):
    def __init__(self, key, head_scale=1.75, hand_scale=1.5, legs=0.8, triangles=760):
        super().__init__(key)
        self.hand_scale = hand_scale
        self._bone, self._group = None, None
        self._checks = []
        bpy.ops.import_scene.gltf(filepath=SOURCE)
        for o in list(bpy.data.objects):
            if o.name not in ("Armature", "Mannequin"):
                bpy.data.objects.remove(o)
        self.armature = bpy.data.objects["Armature"]
        self.body = bpy.data.objects["Mannequin"]
        self.armature.animation_data_create()
        self.armature.animation_data.action = None
        for track in list(self.armature.animation_data.nla_tracks):  # the importer stacks every clip there
            self.armature.animation_data.nla_tracks.remove(track)
        self._weld()
        self._make_fists()
        self._strip_bones()
        self._shorten_legs(legs)
        self._grow("Head", head_scale, down=0.35)
        for side in "lr":
            self._grow("hand_" + side, hand_scale)
        self.hands = {side: self._cut_hand(side) for side in "lr"}
        self._decimate(triangles)
        self.inflate(BULK)
        # Le mannequin regarde vers -Y : un quart de tour vers +X, et l'échelle de figurine. Les deux restent sur l'objet
        # pendant que le script de la nation pose ses accessoires, puis assemble() les fait entrer dans le squelette.
        top = max(v.co.z for v in self.body.data.vertices)
        s = HEIGHT / top
        self.armature.rotation_mode = "XYZ"  # the glTF importer leaves objects in quaternions
        self.armature.rotation_euler = (0, 0, math.radians(90))
        self.armature.scale = (s, s, s)
        bpy.context.view_layer.update()

    # Couleurs propres à une nation ou un rôle ---------------------------------------------------

    @staticmethod
    def color(name, rgb, rough=0.8, metal=0.0, emit=0.0):
        """Déclare une couleur hors de art/lib/palette.py (préfixer par la nation : "usa_khaki") : aucun fichier partagé
        à modifier. Une couleur déjà déclarée garde sa première valeur."""
        MATERIALS.setdefault(name, (tuple(rgb), rough, metal, emit))
        return name

    # Squelette et maille ---------------------------------------------------------------------

    def _weld(self):
        """Recoud les sommets doublés aux coutures de texture : la peau gonflée reste d'un seul tenant."""
        bm = bmesh.new()
        bm.from_mesh(self.body.data)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005)
        bm.to_mesh(self.body.data)
        bm.free()

    def _make_fists(self, curl=75):
        """Ferme les mains : sans phalanges animées, une main ouverte en T ne tiendrait aucun outil.

        Chaque phalange tourne autour de son axe local X, dans le sens qui baisse sa pointe (paume vers le sol en T),
        puis la peau ainsi déformée devient la peau au repos.
        """
        arm, body = self.armature, self.body
        self._unpose()  # the importer leaves the skeleton in the first frame of a clip
        for pb in arm.pose.bones:
            name = pb.name
            if not name.startswith(("index_", "middle_", "ring_", "pinky_", "thumb_")) or "leaf" in name:
                continue
            angle = math.radians(curl * (0.45 if name.startswith("thumb_") else 1.0))
            bone = arm.data.bones[name]
            tip = bone.tail_local - bone.head_local
            down = Matrix.Rotation(angle, 3, bone.matrix_local.to_3x3().col[0]) @ tip
            sign = 1 if down.z < tip.z else -1
            pb.rotation_mode = "QUATERNION"
            pb.rotation_quaternion = Matrix.Rotation(sign * angle, 3, "X").to_quaternion()
        bpy.context.view_layer.update()
        deps = bpy.context.evaluated_depsgraph_get()
        coords = [v.co.copy() for v in body.evaluated_get(deps).data.vertices]
        for v, c in zip(body.data.vertices, coords):
            v.co = c
        for pb in arm.pose.bones:
            pb.rotation_quaternion = (1, 0, 0, 0)
        bpy.context.view_layer.update()

    def _strip_bones(self):
        arm, body = self.armature, self.body
        bones = arm.data.bones
        target = {}
        for b in bones:
            keep = b
            while keep.name not in BONES:
                keep = keep.parent
            target[b.name] = keep.name
        for name, keep in target.items():
            if name == keep or name not in body.vertex_groups:
                continue
            src, dst = body.vertex_groups[name], body.vertex_groups[keep]
            for v in body.data.vertices:
                for g in v.groups:
                    if g.group == src.index and g.weight > 0:
                        dst.add([v.index], g.weight, "ADD")
            body.vertex_groups.remove(src)
        bpy.context.view_layer.objects.active = arm
        bpy.ops.object.mode_set(mode="EDIT")
        for eb in list(arm.data.edit_bones):
            if eb.name not in BONES:
                arm.data.edit_bones.remove(eb)
        bpy.ops.object.mode_set(mode="OBJECT")
        for act in bpy.data.actions:
            for fc in list(_fcurves(act)):
                bone = fc.data_path.split('"')[1] if fc.data_path.startswith("pose.bones") else None
                if bone and bone not in BONES:
                    _remove_fcurve(act, fc)

    def _shorten_legs(self, ratio):
        """Raccourcit cuisses et mollets (proportions de figurine) : os, peau et clips ensemble.

        Chaque sommet suit ses os au prorata des poids (un os de jambe se raccourcit le long de son axe, le pied suit la
        cheville), puis tout le corps descend pour garder les pieds au sol. Les clips ne tournent que les os, sauf la
        translation du bassin (accroupi, à genoux, chute) : elle est réduite dans la même proportion, sinon un personnage
        à genoux s'enfoncerait dans le sol.
        """
        if ratio == 1.0:
            return
        arm, body = self.armature, self.body
        bones = arm.data.bones
        moves = {}
        for side in "lr":
            hip, knee = bones["thigh_" + side].head_local.copy(), bones["calf_" + side].head_local.copy()
            ankle = bones["foot_" + side].head_local.copy()
            new_knee = hip + (knee - hip) * ratio
            shift = new_knee + (ankle - knee) * ratio - ankle
            moves["thigh_" + side] = lambda p, a=hip, d=(knee - hip).normalized(): a + _squash(p - a, d, ratio)
            moves["calf_" + side] = lambda p, a=knee, b=new_knee, d=(ankle - knee).normalized(): b + _squash(p - a, d, ratio)
            moves["foot_" + side] = moves["ball_" + side] = lambda p, t=shift: p + t
        drop = -shift.z
        for v in body.data.vertices:
            w = {b: x for b, x in self.weights(v).items() if b in moves}
            rest = 1.0 - sum(w.values())
            co = v.co * max(rest, 0.0)
            for b, x in w.items():
                co = co + moves[b](v.co) * x
            v.co = co - Vector((0, 0, drop))
        bpy.context.view_layer.objects.active = arm
        bpy.ops.object.mode_set(mode="EDIT")
        edit = arm.data.edit_bones
        ends = {b.name: (b.head.copy(), b.tail.copy()) for b in edit}
        for b in edit:
            if b.name == "root":
                continue
            head, tail = ends[b.name]
            move = moves.get(b.name, lambda p: p)
            # a bone's tail is its child's head: the thigh ends where the shortened calf starts
            tail_move = moves.get(next((c.name for c in b.children if c.name in moves), ""), move)
            b.head = move(head) - Vector((0, 0, drop))
            b.tail = tail_move(tail) - Vector((0, 0, drop))
        bpy.ops.object.mode_set(mode="OBJECT")
        for act in bpy.data.actions:
            for fc in _fcurves(act):
                if fc.data_path == 'pose.bones["pelvis"].location':
                    for kp in fc.keyframe_points:
                        kp.co.y *= ratio
                        kp.handle_left.y *= ratio
                        kp.handle_right.y *= ratio
        bpy.context.view_layer.update()

    def _grow(self, bone, factor, down=1.0):
        """Grossit ce qui suit un os autour de sa base, au prorata du poids : la jonction reste continue.

        down : part de l'agrandissement vers le bas, sous la base de l'os. La tête grossit vers le haut, l'avant et les
        côtés mais à peine vers le bas : sinon la mâchoire et l'arrière du crâne descendent sur le cou et la peau
        de la nuque se replie (faces retournées).
        """
        body = self.body
        center = self.armature.data.bones[bone].head_local
        gi = body.vertex_groups[bone].index
        for v in body.data.vertices:
            w = next((g.weight for g in v.groups if g.group == gi), 0.0)
            if w > 0:
                d = v.co - center
                f = 1 + (factor - 1) * w
                fz = f if d.z >= 0 else 1 + (factor - 1) * w * down
                v.co = center + Vector((d.x * f, d.y * f, d.z * fz))

    def _cut_hand(self, side):
        """Retire la main de la peau et rend la boîte (min, max, en mètres du mannequin) du poing qu'elle formait.

        Décimés, les doigts repliés donnaient des poings hérissés d'éclats : outfit() pose à leur place une moufle
        propre avec un pouce, rigide sur l'os de la main.
        """
        body = self.body
        gi = body.vertex_groups["hand_" + side].index
        doomed = [v.index for v in body.data.vertices
                  if next((g.weight for g in v.groups if g.group == gi), 0.0) >= 0.5]
        pts = [body.data.vertices[i].co.copy() for i in doomed]
        lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
        hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
        bm = bmesh.new()
        bm.from_mesh(body.data)
        bm.verts.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[bm.verts[i] for i in doomed], context="VERTS")
        bm.to_mesh(body.data)
        bm.free()
        return lo, hi

    def _decimate(self, triangles):
        body = self.body
        body.data.calc_loop_triangles()
        mod = body.modifiers.new("Decimate", "DECIMATE")
        mod.ratio = min(1.0, triangles / len(body.data.loop_triangles))
        mod.use_symmetry = True
        mod.symmetry_axis = "X"
        with bpy.context.temp_override(object=body, active_object=body):
            bpy.ops.object.modifier_move_to_index(modifier="Decimate", index=0)
            bpy.ops.object.modifier_apply(modifier="Decimate")
        for p in body.data.polygons:
            p.use_smooth = True

    def weights(self, v):
        """Poids de chaque os gardé pour un sommet du corps."""
        names = self.body.vertex_groups
        return {names[g.group].name: g.weight for g in v.groups if g.weight > 0}

    def zone(self, v):
        w = self.weights(v)
        return ZONE_OF.get(max(w, key=w.get), "hips") if w else "hips"

    # Tenue -----------------------------------------------------------------------------------

    def inflate(self, amounts):
        """Épaissit des zones en écartant la peau de l'axe de leurs os (en mètres du mannequin) : veste, bottes.

        amounts : {zone: épaisseur}. Écarter de l'axe plutôt que le long des normales garde jointes les pièces
        du mannequin qui se chevauchent (articulations) ; un sommet partagé entre deux os prend la moyenne pondérée.
        """
        body, bones = self.body, self.armature.data.bones
        for v in body.data.vertices:
            w = self.weights(v)
            total = sum(w.values()) or 1.0
            push = Vector()
            for b, x in w.items():
                d = amounts.get(ZONE_OF.get(b, ""), 0.0)
                if not d:
                    continue
                a, t = bones[b].head_local, bones[b].tail_local
                axis = t - a
                f = max(0.0, min(1.0, (v.co - a).dot(axis) / axis.length_squared))
                radial = v.co - (a + axis * f)
                if radial.length > 1e-6:
                    push += radial.normalized() * d * x / total
            v.co += push

    def mark(self, name):
        """Repère du corps au repos, en mètres du mannequin, pour placer une limite de tenue :
        "shoulder", "elbow", "wrist" : distance |x| à l'axe du corps (bras en T, à mi-chemin le long du bras pour
        "biceps" et "forearm") ; "neck", "chest", "waist", "hip", "knee", "shin", "ankle" : hauteur z."""
        b = self.armature.data.bones
        xs = {"shoulder": b["upperarm_l"].head_local.x, "elbow": b["lowerarm_l"].head_local.x,
              "wrist": b["hand_l"].head_local.x}
        xs["biceps"] = (xs["shoulder"] + xs["elbow"]) / 2
        xs["forearm"] = (xs["elbow"] + xs["wrist"]) / 2
        zs = {"neck": b["neck_01"].head_local.z, "chest": b["spine_03"].head_local.z, "waist": b["spine_01"].head_local.z,
              "hip": b["thigh_l"].head_local.z, "knee": b["calf_l"].head_local.z, "ankle": b["foot_l"].head_local.z + 0.03}
        zs["shin"] = (zs["knee"] + zs["ankle"]) / 2
        return xs.get(name, zs.get(name))

    def cut_x(self, *xs):
        """Coupe la peau par les plans |x| = x (les deux bras, perpendiculaires au bras en T) : une manche ou une
        épaule de gilet posée là devient une ligne nette au lieu de suivre les triangles décimés."""
        for x in xs:
            for side in (1, -1):
                self._slice(Vector((side * x, 0, 0)), Vector((1, 0, 0)))

    def cut_z(self, *zs):
        """Coupe la peau par les plans horizontaux z = ... (taille, ourlet de pantalon, tige de botte)."""
        for z in zs:
            self._slice(Vector((0, 0, z)), Vector((0, 0, 1)))

    def outfit(self, paint, cut_neck=True):
        """Peint le corps : paint(zone, p) -> nom de matériau, p étant le centre de la face en mètres du mannequin
        (x vers la gauche du personnage, -y vers l'avant, z vers le haut, au repos en T). Les limites de tenue posées
        par position (abs(p.x) < épaule, p.z < taille) suivent les plans de cut_x() et cut_z() appelés avant."""
        body = self.body
        body.data.materials.clear()
        index = {}
        # Le col (collar()) partage buste et cou à l'horizontale : la tenue s'arrête net dessous au lieu de monter
        # en dents de scie sur la nuque ou de descendre sur la gorge.
        neck_cut = self.armature.data.bones["neck_01"].head_local.z + COLLAR_DZ / self.armature.scale.x
        if cut_neck:
            self._slice(Vector((0, 0, neck_cut)), Vector((0, 0, 1)), ("chest", "neck"))
        self._drop_slivers()
        # Au-dessus du col, seul le cou est de la peau : le haut du buste qui déborde du col vers l'avant (sternum,
        # clavicules gonflées par la carrure) reste de la tenue, sinon il fait un « V » de torse nu sous le col.
        head = self.armature.data.bones["neck_01"].head_local
        throat = self._neck_profile(neck_cut)
        zones = [self.zone(v) for v in body.data.vertices]
        for poly in body.data.polygons:
            count = {}
            for vi in poly.vertices:
                count[zones[vi]] = count.get(zones[vi], 0) + 1
            zone = max(count, key=count.get)
            if zone in ("chest", "neck"):
                off = Vector((poly.center.x - head.x, poly.center.y - head.y))
                bound = throat[round(math.atan2(off.y, off.x) / math.tau * len(throat)) % len(throat)]
                zone = "neck" if poly.center.z > neck_cut and off.length < bound * 1.1 else "chest"
            mat = paint(zone, Vector(poly.center))
            if mat not in index:
                index[mat] = len(body.data.materials)
                body.data.materials.append(self.material(mat))
            poly.material_index = index[mat]
        for side, (lo, hi) in self.hands.items():
            self._mitten(side, lo, hi, paint("hand", (lo + hi) / 2))

    def _neck_profile(self, z, rays=24):
        """Distance du centre du cou à la peau, rayon par rayon, à la hauteur z (mètres du mannequin) et un peu
        au-dessus : la largeur du cou dans chaque direction, plus étroite devant que sur les côtés."""
        head = self.armature.data.bones["neck_01"].head_local
        top = z + 0.04
        mw = self.body.matrix_world
        out = []
        for i in range(rays):
            a = math.tau * i / rays
            d = Vector((math.cos(a), math.sin(a), 0))
            hit = self.surface(mw @ Vector((head.x, head.y, top)), mw.to_3x3() @ d)
            out.append(((mw.inverted() @ hit) - Vector((head.x, head.y, top))).length if hit else 1.0)
        return out

    def _slice(self, co, normal, zones=None):
        """Coupe la peau (ou les zones données) par un plan (mètres du mannequin). Les poids des sommets créés sont
        interpolés le long des arêtes coupées."""
        body = self.body
        keep = None if zones is None else {i for i, v in enumerate(body.data.vertices) if self.zone(v) in zones}
        bm = bmesh.new()
        bm.from_mesh(body.data)
        bm.verts.ensure_lookup_table()
        faces = [f for f in bm.faces if keep is None or all(v.index in keep for v in f.verts)]
        edges = list({e for f in faces for e in f.edges})
        verts = list({v for f in faces for v in f.verts})
        bmesh.ops.bisect_plane(bm, geom=faces + edges + verts, plane_co=co, plane_no=normal)
        bmesh.ops.dissolve_degenerate(bm, dist=1e-5, edges=bm.edges)  # slivers where the plane grazes a vertex
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
        bm.to_mesh(body.data)
        bm.free()

    def _drop_slivers(self):
        """Retire les triangles plats comme une aiguille et les ailerons posés dans le plan de symétrie (x = 0) que
        laissent la décimation symétrique et les coupes : invisibles, mais leur normale ne veut rien dire et le
        contrôle des faces retournées les attrape."""
        bm = bmesh.new()
        bm.from_mesh(self.body.data)
        doomed = [f for f in bm.faces if f.calc_area() < 0.02 * max(e.calc_length() for e in f.edges) ** 2
                  or all(abs(v.co.x) < 1e-3 for v in f.verts)]
        bmesh.ops.delete(bm, geom=doomed, context="FACES_ONLY")
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
        bm.to_mesh(self.body.data)
        bm.free()

    def _mitten(self, side, lo, hi, mat):
        """Moufle à la place du poing retiré : un bloc arrondi qui avale le poignet, et un pouce posé devant."""
        mw = self.body.matrix_world
        a, b = mw @ lo, mw @ hi
        lo, hi = Vector(map(min, a, b)), Vector(map(max, a, b))
        wrist = self.joint("hand_" + side)
        inward = 1 if wrist.y > (lo.y + hi.y) / 2 else -1  # vers le poignet, le long du bras
        hi.y, lo.y = (hi.y + 0.006, lo.y) if inward > 0 else (hi.y, lo.y - 0.006)
        c = (lo + hi) / 2
        size = hi - lo
        bevel = min(size) * 0.28
        self.box(f"mitten_{side}", size * 0.96, c, mat, bevel=bevel, bone="hand_" + side)
        thumb = Vector((hi.x - size.x * 0.05, c.y + inward * size.y * 0.18, c.z + size.z * 0.12))
        self.box(f"thumb_{side}", (size.x * 0.32, size.y * 0.42, size.z * 0.36), thumb, mat, bevel=0.0,
                 bone="hand_" + side)

    # Repères pour poser les accessoires (coordonnées du monde, modèle regardant +X) ------------

    def joint(self, bone, tail=False):
        b = self.armature.data.bones[bone]
        return self.armature.matrix_world @ (b.tail_local if tail else b.head_local)

    def extent(self, zone, threshold=0.5):
        """Boîte englobante, dans le monde, des sommets d'une zone : (min, max)."""
        mw = self.body.matrix_world
        pts = [mw @ v.co for v in self.body.data.vertices if self.zone(v) == zone
               and max(self.weights(v).values(), default=0) >= threshold]
        lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
        hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
        return lo, hi

    def surface(self, origin, direction):
        """Premier point de la peau au repos touché depuis origin dans direction (monde), ou None.

        Sert à poser les traits du visage et les accessoires à fleur de peau plutôt qu'à l'estime.
        """
        mw = self.body.matrix_world
        verts = [mw @ v.co for v in self.body.data.vertices]
        tree = BVHTree.FromPolygons(verts, [tuple(p.vertices) for p in self.body.data.polygons])
        hit, *_ = tree.ray_cast(Vector(origin), Vector(direction).normalized())
        return hit

    def neck_ring(self, dz=0.0, rays=16):
        """Centre et rayon de la peau autour du cou, à dz de la base du cou : pour un col ou une serviette qui l'entoure
        sans y entrer. Les rayons partent du centre vers l'extérieur, sinon ils toucheraient d'abord les bras en T."""
        neck = self.joint("neck_01")
        centre = Vector((neck.x, neck.y, neck.z + dz))
        reach = 0.0
        for i in range(rays):
            a = math.tau * i / rays
            hit = self.surface(centre, (math.cos(a), math.sin(a), 0))
            if hit:
                reach = max(reach, (hit - centre).length)
        return centre, reach

    def collar(self, name, mat, dz=COLLAR_DZ, thick=0.013, bone="spine_03"):
        """Col roulé autour de la base du cou : il cache la frontière en dents de scie entre la peau et la tenue."""
        centre, reach = self.neck_ring(dz)
        return self.torus(name, reach + thick * 0.4, thick, centre, mat, segments=10, sides=5, bone=bone)

    def helmet(self, name, radius, at, mat, height, cover="team", cover_from=0.35, segments=14):
        """Casque en coque (dôme) et son couvre-casque aux couleurs de l'équipe sur le haut : vu de dessus, à la
        distance de jeu, c'est la couleur d'équipe qu'on voit (direction artistique : au moins un quart de la surface
        vue d'en haut) ; de côté, la coque et son bord restent ceux de la nation. cover=None : coque nue.

        Le couvre-casque est un second dôme posé plus haut, juste assez étroit pour que son bord rentre dans la coque."""
        at = Vector(at)
        self.dome(name, radius, at, mat, segments=segments, rings=4, height=height, bone="Head")
        if cover:
            d = height * cover_from
            narrow = radius * math.sqrt(1 - cover_from ** 2) * 0.99
            self.dome(name + "_cover", narrow, at + Vector((0, 0, d)), cover, segments=segments, rings=4,
                      height=height * 0.72, bone="Head")

    def head_box(self):
        """Centre, largeur, hauteur et profondeur de la tête au repos (monde) : pour poser un couvre-chef."""
        lo, hi = self.extent("head")
        return (lo + hi) / 2, hi.y - lo.y, hi.z - lo.z, hi.x - lo.x

    def face(self, hair="hair", moustache=False, beard=False, brows=None, helmet=False):
        """Visage commun à tous les personnages, lisible de loin sans caricature : yeux (blanc, iris, reflet),
        sourcils, nez, bouche, oreilles, cheveux courts. Chaque trait est posé à fleur de peau par un rayon lancé sur
        la tête au repos, aux tailles de la tête : une nation ne change que les cheveux, la moustache ou la barbe.
        helmet : sous un casque, les cheveux ne dépassent qu'à la nuque et aux tempes (sinon ils percent la coque)."""
        lo, hi = self.extent("head")
        c = (lo + hi) / 2
        w, h, d = hi.y - lo.y, hi.z - lo.z, hi.x - lo.x
        fwd = Vector((1, 0, 0))
        brows = brows or hair

        def front(y, z):
            return self.surface((hi.x + 0.3, y, z), (-1, 0, 0)) or Vector((hi.x, y, z))

        eye_z = lo.z + h * 0.5
        for side in (1, -1):
            y = c.y + side * w * 0.17
            p = front(y, eye_z)
            self.box(f"eye_white_{side}", (w * 0.08, w * 0.16, w * 0.14), p, "paint_white", bevel=0.0, bone="Head")
            self.box(f"eye_{side}", (w * 0.08, w * 0.1, w * 0.13), p + fwd * w * 0.022 - Vector((0, side * w * 0.02, 0)),
                     "eye", bevel=0.0, bone="Head")
            b = front(y, eye_z + w * 0.19)
            self.box(f"brow_{side}", (w * 0.07, w * 0.25, w * 0.05), b + fwd * w * 0.02 + Vector((0, 0, 0)), brows,
                     bevel=0.0, bone="Head")
            ear = self.surface((c.x - d * 0.08, c.y + side * (w + 0.3), eye_z - h * 0.04), (0, -side, 0))
            if ear:
                self.box(f"ear_{side}", (w * 0.2, w * 0.1, w * 0.28), ear, "skin", bevel=0.0, bone="Head")
        nose = front(c.y, eye_z - w * 0.16)
        self.box("nose", (w * 0.16, w * 0.15, w * 0.24), nose + fwd * w * 0.04, "skin", bevel=0.0, bone="Head",
                 taper=(0.55, 0.7))
        mouth = front(c.y, eye_z - w * 0.4)
        self.box("mouth", (w * 0.05, w * 0.26, w * 0.045), mouth + fwd * w * 0.01, "lip", bevel=0.0, bone="Head")
        if moustache:
            m = front(c.y, eye_z - w * 0.31)
            self.box("moustache", (w * 0.09, w * 0.34, w * 0.08), m + fwd * w * 0.025, hair, bevel=0.0, bone="Head")
        if beard:
            chin = front(c.y, lo.z + h * 0.12)
            self.box("beard", (w * 0.14, w * 0.56, w * 0.26), chin + fwd * w * 0.01, hair, bevel=0.01, bone="Head",
                     taper=(1.0, 1.1))
        # Cheveux courts : une calotte reculée qui épouse le crâne et la nuque ; son avant reste sous la peau du front.
        if helmet:
            self.sphere("hair", 1.0, (c.x - d * 0.12, c.y, c.z - h * 0.06), hair, segments=12, rings=6,
                        scale=(d * 0.42, w * 0.51, h * 0.28), bone="Head")
        else:
            self.sphere("hair", 1.0, (c.x - d * 0.16, c.y, c.z + h * 0.06), hair, segments=12, rings=6,
                        scale=(d * 0.5, w * 0.53, h * 0.38), bone="Head")

    # Points d'accroche et pièces tenues ----------------------------------------------------------

    def socket(self, name):
        """Point d'accroche standard (voir SOCKETS) : os porteur et repère au repos dans le monde."""
        fwd, up, left = Vector((1, 0, 0)), Vector((0, 0, 1)), Vector((0, 1, 0))
        if name in ("hand_r", "hand_l"):
            side = name[-1]
            lo, hi = self.hands[side]
            centre = self.armature.matrix_world @ ((lo + hi) / 2)
            out = -left if side == "r" else left
            return Socket(name, name, centre, fwd, out, fwd.cross(out))
        if name in ("back", "chest"):
            lo, hi = self.extent("chest")
            z = (lo.z + hi.z) / 2 + 0.02
            if name == "back":
                hit = self.surface((lo.x - 0.3, (lo.y + hi.y) / 2, z), fwd) or Vector((lo.x, 0, z))
                return Socket(name, "spine_03", hit, up, -fwd, -left)
            hit = self.surface((hi.x + 0.3, (lo.y + hi.y) / 2, z), -fwd) or Vector((hi.x, 0, z))
            return Socket(name, "spine_03", hit, up, fwd, -left)
        if name == "head":
            lo, hi = self.extent("head")
            return Socket(name, "Head", Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, hi.z)), up, fwd, -left)
        if name in ("hip_r", "hip_l"):
            side = 1 if name == "hip_l" else -1
            j = self.joint("thigh_" + name[-1])
            hit = self.surface((j.x, j.y + side * 0.3, j.z + 0.03), (0, -side, 0)) or j
            return Socket(name, "pelvis", hit, -up, left * side, fwd)
        raise ValueError(f"point d'accroche inconnu : {name} (attendu : {', '.join(SOCKETS)})")

    @contextlib.contextmanager
    def attach(self, socket, group=None):
        """Toutes les pièces posées dans ce bloc suivent l'os du point d'accroche (et forment le groupe donné) :

            with k.attach("hand_r", group="tool_axe__chop") as s:
                k.beam("axe_handle", s.p(-0.06), s.p(0.32), 0.024, "wood_light")

        Nom de groupe : "tool_<nom>__<clip>__<clip>" ne se montre en jeu que pendant ces clips ; "cargo_wood",
        "cargo_food", "cargo_ore" selon la charge portée ; sans groupe, la pièce fait partie du corps.
        """
        s = self.socket(socket)
        self._bone, self._group = s.bone, group
        try:
            yield s
        finally:
            self._bone, self._group = None, None

    def _finish_part(self, name, bm, at, rot, mat, bevel, bone, group, smooth, extra=()):
        return super()._finish_part(name, bm, at, rot, mat, bevel, bone or self._bone, group or self._group, smooth, extra)

    def strikes(self, tool, clip, reach, socket="hand_r", required=True):
        """Contrôle à la génération : l'outil frappe du tranchant. Le fer, à reach du poing le long du manche, doit
        avancer du côté du dos de la main (le prolongement du bras au repos) à l'image où il va le plus vite."""
        self._checks.append(("strike", tool, clip, reach, socket, required))

    def aims(self, weapon, clips, reach, socket="hand_r"):
        """Contrôle à la génération : l'arme vise devant. Le canon (le long du dos de la main, de 0 à reach) doit
        pointer vers l'avant du personnage, à 25° près, à chaque image de ces clips."""
        for clip in clips:
            self._checks.append(("aim", weapon, clip, reach, socket, True))

    def _run_checks(self):
        problems = []
        for kind, tool, clip, reach, socket, required in self._checks:
            s = self.socket(socket)
            wrong = self._held_backward(kind, tool, reach, s) if required else None
            if wrong:
                problems.append(wrong)
                continue
            if kind == "strike":
                head = s.p(reach)
                frames = self.follow(s.bone, clip, [head, head + s.b * 0.1])
                speed, cos = 0.0, 0.0
                for a, b in zip(frames, frames[1:]):
                    v = b[0] - a[0]
                    if v.length > speed:
                        speed, cos = v.length, v.normalized().dot((b[1] - b[0]).normalized())
                print(f"[art] {self.key}: {tool} frappe du tranchant, cosinus {cos:+.2f} au plus vite du geste ({clip})")
                if required and cos < 0.5:
                    problems.append(f"{tool} tenu à l'envers dans {clip} (cosinus {cos:+.2f})")
            else:
                frames = self.follow(s.bone, clip, [s.p(), s.p(0, reach)])
                worst = min(((f[1] - f[0]).normalized().x for f in frames), default=1.0)
                print(f"[art] {self.key}: {tool} vise devant dans {clip}, cosinus le plus faible {worst:+.2f}")
                if worst < math.cos(math.radians(25)):
                    problems.append(f"{tool} ne vise pas devant dans {clip} (cosinus {worst:+.2f})")
        if problems:
            raise SystemExit(f"[art] {self.key}: " + " ; ".join(problems))

    def _held_backward(self, kind, tool, reach, s):
        """L'objet lui-même, au repos : le fer d'un outil (ses sommets au-delà de 60 % de reach le long du manche) est
        du côté du dos de la main ; le canon d'une arme (la pièce "<arme>_barrel") part vers le dos de la main.
        Sans cela, le contrôle du geste validerait un outil monté à l'envers."""
        def local(v):
            d = v - s.o
            return d.dot(s.a), d.dot(s.b)

        if kind == "strike":
            pieces = [o for o, _, group in self.parts if group and (group == tool or group.startswith(tool + "__"))]
            head = [local(v.co) for o in pieces for v in o.data.vertices]
            head = [b for a, b in head if a > reach * 0.6]
            if not head:
                return f"{tool} : aucune pièce du groupe au-delà de {reach * 0.6:.2f} le long du manche"
            side = sum(head) / len(head)
            return f"{tool} monté à l'envers : le fer est du côté de la paume ({side:+.3f})" if side < 0 else None
        barrel = [o for o, _, _ in self.parts if o.name == tool + "_barrel"]
        if not barrel:
            return f"{tool} : pas de pièce {tool}_barrel (le canon, nommé ainsi pour ce contrôle)"
        along = [local(v.co)[1] for v in barrel[0].data.vertices]
        return f"{tool} monté à l'envers : le canon part vers la paume" if sum(along) / len(along) < 0 else None

    def _pose_at(self, clip, frame):
        arm = self.armature
        act = bpy.data.actions[clip]
        arm.animation_data.action = act
        if act.slots:
            arm.animation_data.action_slot = act.slots[0]
        bpy.context.scene.frame_set(int(frame), subframe=frame - int(frame))

    def _unpose(self):
        arm = self.armature
        arm.animation_data.action = None
        for pb in arm.pose.bones:
            pb.location, pb.rotation_quaternion, pb.scale = (0, 0, 0), (1, 0, 0, 0), (1, 1, 1)
        bpy.context.scene.frame_set(0)
        bpy.context.view_layer.update()

    # Animations ------------------------------------------------------------------------------

    def animations(self, clips):
        """Fabrique les clips du jeu ({nom du jeu: nom du clip source ou anim.Clip}) et jette les clips sources.

        Un nom qui finit par "_once" se joue une fois (la mort) ; les autres bouclent dans Godot.
        """
        sources = {a.name for a in bpy.data.actions}
        arm = self.armature
        skin = [m for m in self.body.modifiers if m.type == "ARMATURE"]
        for m in skin:
            m.show_viewport = False  # the skin is not needed while baking: much faster
        rig = anim.Rig(self)
        made = []
        for name, spec in clips.items():
            spec = anim.Clip(spec) if isinstance(spec, str) else spec
            made.append(self._bake(name, spec, rig))
        for m in skin:
            m.show_viewport = True
        for act in list(bpy.data.actions):
            if act.name in sources:
                bpy.data.actions.remove(act)
        for act in made:
            track = arm.animation_data.nla_tracks.new()
            track.name = act.name
            track.strips.new(act.name, int(act.frame_range[0]), act)
            self.actions.append((act.name, int(act.frame_range[1])))
        arm.animation_data.action = None
        self._unpose()

    def _bake(self, name, spec, rig):
        """Clé à chaque image : le clip source posé, puis la composition (si elle existe) par-dessus."""
        arm = self.armature
        src = bpy.data.actions[spec.base]
        if spec.fn is None:
            act = src.copy()
            act.name = name
            return act
        f0, f1 = (float(x) for x in src.frame_range)
        span = f1 - f0
        n = max(2, round(spec.seconds * anim.FPS)) if spec.seconds else int(span)
        poses = []
        for i in range(n + 1):
            t = i / n
            self._pose_at(spec.base, f0 + (t * span * spec.rate) % span if spec.rate != 1.0 or i < n else f1)
            arm.animation_data.action = None
            spec.fn(rig, t)
            poses.append([(pb.location.copy(), pb.rotation_quaternion.copy()) for pb in arm.pose.bones])
        act = bpy.data.actions.new(name)
        arm.animation_data.action = act
        prev = None
        for i, pose in enumerate(poses):
            for j, (pb, (loc, rot)) in enumerate(zip(arm.pose.bones, pose)):
                if prev is not None and rot.dot(prev[j][1]) < 0:
                    rot.negate()  # keep the quaternion on the same side as the last key: no spin between keys
                pb.location, pb.rotation_quaternion, pb.scale = loc, rot, (1, 1, 1)
                pb.keyframe_insert("location", frame=i)
                pb.keyframe_insert("rotation_quaternion", frame=i)
            prev = pose
        arm.animation_data.action = None
        return act

    def stride(self, clip):
        """Vitesse au sol (unités du monde par seconde, avant l'agrandissement du jeu) à laquelle la marche ne glisse pas."""
        arm = self.armature
        f0, f1 = (int(x) for x in bpy.data.actions[clip].frame_range)
        xs = []
        for f in range(f0, f1 + 1):
            self._pose_at(clip, f)
            xs.append((arm.matrix_world @ arm.pose.bones["foot_l"].head).x)
        self._unpose()
        return 2 * (max(xs) - min(xs)) / ((f1 - f0) / bpy.context.scene.render.fps)

    def follow(self, bone, clip, points):
        """Où vont, image par image du clip, des points du monde au repos liés rigidement à bone : [[point posé]]."""
        arm = self.armature
        rest = arm.matrix_world @ arm.data.bones[bone].matrix_local
        f0, f1 = (int(x) for x in bpy.data.actions[clip].frame_range)
        frames = []
        for f in range(f0, f1 + 1):
            self._pose_at(clip, f)
            move = arm.matrix_world @ arm.pose.bones[bone].matrix @ rest.inverted()
            frames.append([move @ p for p in points])
        self._unpose()
        return frames

    # Assemblage ------------------------------------------------------------------------------

    def _bake_transform(self):
        arm, body = self.armature, self.body
        s = arm.scale.x
        for obj in (arm, body):
            with bpy.context.temp_override(active_object=obj, selected_editable_objects=[obj], selected_objects=[obj]):
                bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        # Bone translations are keyed in the parent bone's space: the rotation went into the rest pose, the scale did not.
        for act in bpy.data.actions:
            for fc in _fcurves(act):
                if fc.data_path.endswith(".location"):
                    for kp in fc.keyframe_points:
                        kp.co.y *= s
                        kp.handle_left.y *= s
                        kp.handle_right.y *= s
        bpy.context.view_layer.update()

    def assemble(self):
        """Les accessoires rigides (sans groupe) rejoignent la peau : une seule maille skinnée par personnage.

        Le quart de tour et l'échelle de figurine passent d'abord dans le squelette, la peau et les translations
        des clips : l'exporteur glTF déforme mal une peau sous un squelette tourné et mis à l'échelle.
        """
        self._run_checks()
        for clip, expected in (("run", anim.RUN_STRIDE), ("walk", anim.WALK_STRIDE)):
            if clip in bpy.data.actions:
                got = self.stride(clip)
                print(f"[art] {self.key}: {clip} sans glissement à {got:.3f} unités par seconde (avant l'échelle du jeu)")
                if abs(got - expected) > expected * 0.04:
                    raise SystemExit(f"[art] {self.key}: foulée de {clip} {got:.3f} au lieu de {expected:.3f} : les jambes "
                                     "glisseraient en jeu (proportions changées ? sinon anim.py et RigModel.cs à mettre à jour)")
        self._bake_transform()
        result = super().assemble()
        rigid = next((o for o in result if o.name == self.key), None)
        body = self.body
        parts = sum(len(f.vertices) - 2 for o in result if o is not rigid and o.type == "MESH" for f in o.data.polygons)
        if rigid is not None:
            rigid.modifiers.clear()
            with bpy.context.temp_override(active_object=body, selected_editable_objects=[body, rigid], selected_objects=[body, rigid]):
                bpy.ops.object.join()
        body.name = self.key
        with bpy.context.temp_override(object=body, active_object=body, selected_objects=[body]):
            bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)  # what glTF and Godot keep
            bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
        self._check_skin(body)
        body.data.calc_loop_triangles()
        skin = len(body.data.loop_triangles)
        print(f"[art] {self.key}: peau {skin} triangles, {len(self.armature.data.bones)} os, "
              f"{len(body.data.materials)} matériaux ; pièces montrées selon l'état : {parts} triangles")
        if skin + parts > TRIANGLES:
            raise SystemExit(f"[art] {self.key}: {skin + parts} triangles, {TRIANGLES} au plus (direction artistique, "
                             "section 5) : moins de découpes, des pièces sans biseau, des cylindres à moins de côtés")
        return [o for o in result if o is not rigid]

    def _check_skin(self, body):
        """Arrête la génération sur un défaut de peau : faces retournées, os sans poids, poids qui ne somment pas à 1."""
        problems = []
        names = {g.index: g.name for g in body.vertex_groups}
        bones = {b.name for b in self.armature.data.bones}
        used = set()
        unbalanced = 0
        for v in body.data.vertices:
            total = 0.0
            for g in v.groups:
                if g.weight > 0 and names[g.group] in bones:
                    used.add(names[g.group])
                    total += g.weight
            unbalanced += abs(total - 1.0) > 0.01
        if unbalanced:
            problems.append(f"{unbalanced} sommets dont les poids ne font pas 1")
        idle = sorted(bones - used - {"root"})  # root only carries the others
        if idle:
            problems.append(f"os sans aucun poids : {', '.join(idle)}")
        bm = bmesh.new()
        bm.from_mesh(body.data)
        before = [f.normal.copy() for f in bm.faces]
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        flipped = [f for f, n in zip(bm.faces, before) if f.normal.dot(n) < 0]
        if flipped:
            where = sorted({f"{body.data.materials[f.material_index].name} en {tuple(round(x, 2) for x in f.calc_center_median())}" for f in flipped})
            problems.append(f"{len(flipped)} faces retournées (normale vers l'intérieur) : {', '.join(where[:6])}")
        bm.free()
        if len(body.data.materials) > MATERIALS_MAX:
            problems.append(f"{len(body.data.materials)} matériaux ({MATERIALS_MAX} au plus : un appel de dessin chacun)")
        print(f"[art] {self.key}: contrôle de la peau : {'; '.join(problems) or 'poids, os et normales en ordre'}")
        if problems:
            raise SystemExit(f"[art] {self.key}: peau à corriger")


def _squash(v, axis, ratio):
    """v raccourci de ratio le long de axis (unitaire), intact en travers."""
    along = axis * v.dot(axis)
    return along * ratio + (v - along)


def _fcurves(act):
    """Courbes d'une action, qu'elle soit à l'ancienne ou en calques (Blender 4.4 et suivants)."""
    if hasattr(act, "layers") and act.layers:
        for layer in act.layers:
            for strip in layer.strips:
                for bag in strip.channelbags:
                    yield from bag.fcurves
    elif hasattr(act, "fcurves"):
        yield from act.fcurves


def _remove_fcurve(act, fc):
    if hasattr(act, "layers") and act.layers:
        for layer in act.layers:
            for strip in layer.strips:
                for bag in strip.channelbags:
                    if fc in bag.fcurves.values():
                        bag.fcurves.remove(fc)
                        return
    else:
        act.fcurves.remove(fc)
