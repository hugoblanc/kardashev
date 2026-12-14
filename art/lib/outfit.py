"""Personnage squeletté habillé d'une tenue Quaternius Ultimate Modular Men (CC0), animé par des clips CC0 reciblés.

Là où Humanoid sculpte une figurine sur le mannequin nu de la Universal Animation Library, Outfit prend une tenue toute
faite (art/third_party/quaternius/umm_men.glb) : corps, vêtements, tête et leurs poids de peau d'origine. Seuls les
accessoires rigides (casque, fusil, outils) restent faits maison, liés à un os comme avant.

- Squelette : celui du jeu (noms et orientations des os de la UAL, 21 os sans les orteils), ses articulations posées
  sur celles de la tenue ; les poids de la tenue passent d'un os UMM à l'os du jeu correspondant (MAP).
- Mains : les doigts de la tenue sont repliés en poings avant d'être fondus dans l'os de la main.
- Clips : ceux de Mesh2Motion (art/third_party/mesh2motion/m2m_human.glb, nom « m2m:<clip> ») et de la UAL (nom
  d'origine), reciblés par rotations du monde : un os prend la rotation que son homologue a prise depuis son repos.
  Les clips composés d'anim.py s'appliquent ensuite comme sur la figurine.
- Taille : la tenue de référence (ouvrier casqué, 1,86 m) mesure HEIGHT unités du jeu, environ 30 % de plus que la
  figurine ; la course et la marche sont recalées dans le temps pour garder les foulées du client (RigModel.RunStride).
- Couleurs : dress(paint) donne à chaque face un matériau de la palette selon son matériau Quaternius et sa zone du
  corps (le gilet devient « team », le treillis la couleur de la nation), puis la maille est décimée au budget.

Exemples : art/models/worker_usa.py et art/models/infantry_usa.py.
"""

import math
import os

import bmesh
import bpy
from mathutils import Matrix, Vector

import anim
import humanoid
from humanoid import Humanoid, Socket, _fcurves
from kit import ROOT, Kit

UMM = os.path.join(ROOT, "art", "third_party", "quaternius", "umm_men.glb")
M2M = os.path.join(ROOT, "art", "third_party", "mesh2motion", "m2m_human.glb")
HEIGHT = 1.0  # hauteur de l'ouvrier casqué de référence, unités du jeu (figurine : 0,9 sans casque) ; x1,35 en jeu
REFERENCE = 1.86  # sa hauteur dans le pack, en mètres

# Os du jeu gardés : ceux de la figurine, sans les orteils (un seul os de pied chez Quaternius UMM).
BONES = humanoid.BONES - {"ball_l", "ball_r"}

# Os UMM -> os du jeu. Les doigts vont à la main, « Body » (sous les hanches) au bassin ; les cibles de genou (PT)
# ne portent aucun poids.
MAP = {"Root": "root", "Body": "pelvis", "Hips": "pelvis", "Abdomen": "spine_01", "Torso": "spine_02",
       "Chest": "spine_03", "Neck": "neck_01", "Head": "Head"}
for _s, _side in (("L", "l"), ("R", "r")):
    MAP.update({f"Shoulder.{_s}": f"clavicle_{_side}", f"UpperArm.{_s}": f"upperarm_{_side}",
                f"LowerArm.{_s}": f"lowerarm_{_side}", f"Wrist.{_s}": f"hand_{_side}",
                f"UpperLeg.{_s}": f"thigh_{_side}", f"LowerLeg.{_s}": f"calf_{_side}", f"Foot.{_s}": f"foot_{_side}"})
    for _f in ("Index", "Middle", "Ring", "Pinky", "Thumb"):
        for _i in range(1, 5):
            MAP[f"{_f}{_i}.{_s}"] = f"hand_{_side}"

# Os du jeu : parent, puis base et bout pris sur le squelette UMM (os, "head" ou "tail").
JOINTS = {
    "pelvis": ("root", ("Hips", "head"), ("Abdomen", "head")),
    "spine_01": ("pelvis", ("Abdomen", "head"), ("Torso", "head")),
    "spine_02": ("spine_01", ("Torso", "head"), ("Chest", "head")),
    "spine_03": ("spine_02", ("Chest", "head"), ("Neck", "head")),
    "neck_01": ("spine_03", ("Neck", "head"), ("Head", "head")),
    "Head": ("neck_01", ("Head", "head"), ("Head", "tail")),
}
for _s, _side in (("L", "l"), ("R", "r")):
    JOINTS.update({
        f"clavicle_{_side}": ("spine_03", (f"Shoulder.{_s}", "head"), (f"UpperArm.{_s}", "head")),
        f"upperarm_{_side}": (f"clavicle_{_side}", (f"UpperArm.{_s}", "head"), (f"LowerArm.{_s}", "head")),
        f"lowerarm_{_side}": (f"upperarm_{_side}", (f"LowerArm.{_s}", "head"), (f"Wrist.{_s}", "head")),
        f"hand_{_side}": (f"lowerarm_{_side}", (f"Wrist.{_s}", "head"), (f"Middle1.{_s}", "tail")),
        f"thigh_{_side}": ("pelvis", (f"UpperLeg.{_s}", "head"), (f"LowerLeg.{_s}", "head")),
        f"calf_{_side}": (f"thigh_{_side}", (f"LowerLeg.{_s}", "head"), (f"LowerLeg.{_s}", "tail")),
        f"foot_{_side}": (f"calf_{_side}", (f"LowerLeg.{_s}", "tail"), (f"Foot.{_s}", "tail")),
    })


class Outfit(Humanoid):
    """parts : mailles du fichier UMM à porter ("Worker_Body"...), dans n'importe quelle combinaison de tenues."""

    def __init__(self, key, parts, height=HEIGHT, curl=70):
        Kit.__init__(self, key)  # not Humanoid.__init__, which builds the figurine: its state is set here
        self.hand_scale = 1.0
        self._bone, self._group = None, None
        self._checks = []
        self._sockets = {}
        self.sources = {}  # préfixe de clip -> squelette source
        self.sources["ual"] = self._load(humanoid.SOURCE, "ual", keep=())
        self.sources["m2m"] = self._load(M2M, "m2m", keep=())
        umm = self._load(UMM, None, keep=parts)
        self._curl_fingers(umm, curl)
        self.armature = self._skeleton(umm)
        self.body = self._wear(umm)
        bpy.data.objects.remove(umm)
        self.armature.animation_data_create()
        bpy.context.view_layer.update()
        self.hands = {side: self._fist(side) for side in "lr"}
        s = height / REFERENCE
        self.armature.rotation_mode = "XYZ"
        self.armature.rotation_euler = (0, 0, math.radians(90))
        self.armature.scale = (s, s, s)
        bpy.context.view_layer.update()

    # Sources -----------------------------------------------------------------------------------

    def _load(self, path, prefix, keep):
        """Importe un fichier source : rend son squelette, garde les mailles nommées dans keep, préfixe ses clips."""
        before, acts = set(bpy.data.objects), {a.name for a in bpy.data.actions}
        bpy.ops.import_scene.gltf(filepath=path)
        new = [o for o in bpy.data.objects if o not in before]
        arm = next(o for o in new if o.type == "ARMATURE")
        missing = [k for k in keep if k not in {o.name for o in new}]
        assert not missing, f"mailles absentes de {os.path.basename(path)} : {missing}"
        for o in new:
            if o is not arm and o.name not in keep:
                bpy.data.objects.remove(o)
        for act in [a for a in bpy.data.actions if a.name not in acts]:  # renaming re-sorts the collection
            act.name = f"source:{prefix}:{act.name}"
        if arm.animation_data:
            arm.animation_data.action = None
            for track in list(arm.animation_data.nla_tracks):
                arm.animation_data.nla_tracks.remove(track)
        for pb in arm.pose.bones:
            pb.rotation_mode = "QUATERNION"
            pb.location, pb.rotation_quaternion, pb.scale = (0, 0, 0), (1, 0, 0, 0), (1, 1, 1)
        arm.name = f"source_{prefix or 'umm'}"
        bpy.context.view_layer.update()
        return arm

    def _curl_fingers(self, umm, curl):
        """Ferme les mains de la tenue en poings : chaque phalange (pas le métacarpe) tourne autour de l'axe horizontal
        perpendiculaire au doigt, la pointe vers le bas (paume vers le sol en T), puis la peau ainsi posée devient
        la peau au repos."""
        for pb in umm.pose.bones:
            name = pb.name.split(".")[0]
            if not name.rstrip("1234") in ("Index", "Middle", "Ring", "Pinky", "Thumb") or name.endswith("1"):
                continue
            bone = pb.bone
            m = bone.matrix_local.to_3x3()
            along = (bone.tail_local - bone.head_local).normalized()
            hinge = along.cross(Vector((0, 0, 1)))
            if hinge.length < 1e-4:
                continue
            angle = math.radians(curl * (0.5 if name.startswith("Thumb") else 1.0))
            r = Matrix.Rotation(angle, 3, hinge.normalized())
            if (r @ along).z > along.z:
                r = Matrix.Rotation(-angle, 3, hinge.normalized())
            pb.rotation_quaternion = (m.inverted() @ r @ m).to_quaternion()
        bpy.context.view_layer.update()
        deps = bpy.context.evaluated_depsgraph_get()
        for o in umm.children:
            coords = [v.co.copy() for v in o.evaluated_get(deps).data.vertices]
            for v, c in zip(o.data.vertices, coords):
                v.co = c
        for pb in umm.pose.bones:
            pb.rotation_quaternion = (1, 0, 0, 0)
        bpy.context.view_layer.update()

    def _skeleton(self, umm):
        """Squelette du jeu, articulations posées sur la tenue, chaque os orienté comme son homologue de la UAL."""
        ual = self.sources["ual"].data.bones
        u = {b.name: b for b in umm.data.bones}
        data = bpy.data.armatures.new("Armature")
        arm = bpy.data.objects.new("Armature", data)
        bpy.context.scene.collection.objects.link(arm)
        bpy.context.view_layer.objects.active = arm
        bpy.ops.object.mode_set(mode="EDIT")
        root = data.edit_bones.new("root")
        root.head, root.tail = ual["root"].head_local, ual["root"].tail_local
        root.align_roll(ual["root"].matrix_local.col[2].xyz)
        for name, (parent, (hb, hend), (tb, tend)) in JOINTS.items():
            eb = data.edit_bones.new(name)
            eb.head = getattr(u[hb], hend + "_local")
            eb.tail = getattr(u[tb], tend + "_local")
            eb.parent = data.edit_bones[parent]
            eb.align_roll(ual[name].matrix_local.to_3x3().col[2])
        bpy.ops.object.mode_set(mode="OBJECT")
        for pb in arm.pose.bones:
            pb.rotation_mode = "QUATERNION"
        assert {b.name for b in data.bones} == BONES
        return arm

    def _wear(self, umm):
        """Une seule maille : les parties de la tenue, leurs poids passés aux os du jeu, déformées par son squelette."""
        parts = list(umm.children)
        for o in parts:
            groups = {g.index: MAP.get(g.name) for g in o.vertex_groups}
            weights = []
            for v in o.data.vertices:
                w = {}
                for g in v.groups:
                    bone = groups.get(g.group)
                    if bone and g.weight > 0:
                        w[bone] = w.get(bone, 0.0) + g.weight
                weights.append(w)
            o.vertex_groups.clear()
            made = {}
            for i, w in enumerate(weights):
                for bone, x in w.items():
                    if bone not in made:
                        made[bone] = o.vertex_groups.new(name=bone)
                    made[bone].add([i], x, "REPLACE")
            o.modifiers.clear()
        body = self._join(parts, "Body")
        world = body.matrix_world.copy()
        body.parent = self.armature
        body.matrix_parent_inverse = Matrix.Identity(4)
        body.matrix_world = world
        mod = body.modifiers.new("Armature", "ARMATURE")
        mod.object = self.armature
        with bpy.context.temp_override(object=body, active_object=body, selected_objects=[body]):
            bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
        return body

    def _fist(self, side):
        """Boîte (min, max, en mètres de la tenue) du poing replié : le creux où passent les manches d'outils."""
        body = self.body
        gi = body.vertex_groups["hand_" + side].index
        pts = [v.co.copy() for v in body.data.vertices
               if next((g.weight for g in v.groups if g.group == gi), 0.0) >= 0.5]
        lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
        hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
        return lo, hi

    # Couleurs et budget ------------------------------------------------------------------------

    def dress(self, paint, triangles=2300):
        """Matériau de chaque face : paint(matériau Quaternius, zone, p) -> nom de la palette, ou None pour retirer la
        face (moustache, accessoire du pack). p : centre de la face, en mètres de la tenue (x vers la gauche du
        personnage, -y vers l'avant, z vers le haut, au repos en T). Puis la maille est décimée à triangles."""
        body = self.body
        names = [m.name for m in body.data.materials]
        zones = [self.zone(v) for v in body.data.vertices]
        index, chosen, doomed = {}, [], []
        for poly in body.data.polygons:
            count = {}
            for vi in poly.vertices:
                count[zones[vi]] = count.get(zones[vi], 0) + 1
            mat = paint(names[poly.material_index].split(".")[0], max(count, key=count.get), Vector(poly.center))
            if mat is None:
                doomed.append(poly.index)
            chosen.append(mat)
        body.data.materials.clear()
        for poly, mat in zip(body.data.polygons, chosen):
            if mat is None:
                continue
            if mat not in index:
                index[mat] = len(body.data.materials)
                body.data.materials.append(self.material(mat))
            poly.material_index = index[mat]
        bm = bmesh.new()
        bm.from_mesh(body.data)
        bm.faces.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[bm.faces[i] for i in doomed], context="FACES")
        bm.to_mesh(body.data)
        bm.free()
        for mat in list(bpy.data.materials):
            if mat.users == 0:
                bpy.data.materials.remove(mat)
        self._decimate(triangles)
        bpy.context.view_layer.update()

    # Points d'accroche ajustés à un clip -------------------------------------------------------

    def socket(self, name):
        return self._sockets.get(name) or super().socket(name)

    def hold_between_hands(self, name, clip, at=0.5):
        """Point d'accroche name pour une arme tenue à deux mains : origine au poing droit, axe b (le canon) vers le
        poing gauche, axe a (le dessus de l'arme) vers le haut, mesurés dans le clip à la phase at, puis ramenés au
        repos dans la main droite. Rend la distance entre les poings (unités du jeu) : où poser le garde-main.

        Les clips Mesh2Motion tiennent un fusil invisible ; l'arme faite maison épouse ainsi leurs deux mains."""
        arm = self.armature
        act = self._source(clip)
        f0, f1 = act.frame_range
        self._pose_at(clip, f0 + (f1 - f0) * at)
        mw = arm.matrix_world
        fists = {}
        for side in "lr":
            lo, hi = self.hands[side]
            rest = arm.data.bones["hand_" + side].matrix_local
            fists[side] = mw @ arm.pose.bones["hand_" + side].matrix @ rest.inverted() @ ((lo + hi) / 2)
        pose_r = mw @ arm.pose.bones["hand_r"].matrix
        back = (mw @ arm.data.bones["hand_r"].matrix_local) @ pose_r.inverted()  # posé -> repos, pour la main droite
        self._unpose()
        barrel = (fists["l"] - fists["r"]).normalized()
        top = Vector((0, 0, 1)) - barrel * barrel.z
        rot = back.to_3x3()
        b, a = (rot @ barrel).normalized(), (rot @ top).normalized()
        origin = back @ fists["r"]
        self._sockets[name] = Socket(name, "hand_r", origin, a, b, a.cross(b))
        return (fists["l"] - fists["r"]).length

    def level(self, socket):
        """Composition (anim.Clip) : la main droite tourne autour du poignet pour que l'arme du point d'accroche socket
        vise le poing gauche, le dessus vers le haut. Les clips Mesh2Motion ne tiennent pas tous leur arme invisible
        de la même façon (le tir l'épaule, le repos la porte basse) : l'arme suit ainsi les deux mains dans chacun."""

        def fn(rig, t):
            arm = self.armature
            s = self._sockets[socket]
            to_arm = arm.matrix_world.to_3x3().normalized().inverted()
            b0, a0 = to_arm @ s.b, to_arm @ s.a
            rest = {side: arm.data.bones["hand_" + side].matrix_local for side in "lr"}
            for _ in range(3):  # turning about the wrist moves the fist a little: settle in a few passes
                pose_r = rig.pb("hand_r").matrix.copy()
                fist = {side: rig.pb("hand_" + side).matrix @ rest[side].inverted() @ ((lo + hi) / 2)
                        for side, (lo, hi) in self.hands.items()}
                turn = pose_r.to_3x3() @ rest["r"].to_3x3().inverted()
                b, a = turn @ b0, turn @ a0
                want = (fist["l"] - fist["r"]).normalized()
                top = (Vector((0, 0, 1)) - want * want.z).normalized()
                now = Matrix((b, a, b.cross(a))).transposed()
                goal = Matrix((want, top, want.cross(top))).transposed()
                wrist = pose_r.translation.copy()
                rig.pb("hand_r").matrix = (Matrix.Translation(wrist) @ (goal @ now.inverted()).to_4x4()
                                           @ Matrix.Translation(-wrist) @ pose_r)
                rig._update()

        return fn

    # Clips -------------------------------------------------------------------------------------

    def _source(self, base):
        """Le clip source base (« m2m:<clip> » ou nom d'un clip UAL), reciblé sur ce squelette au premier appel."""
        if base not in bpy.data.actions:
            prefix, _, clip = base.rpartition(":")
            self._retarget(self.sources[prefix or "ual"], f"source:{prefix or 'ual'}:{clip}", base)
        return bpy.data.actions[base]

    def animations(self, clips):
        """Comme Humanoid.animations, après avoir reciblé sur ce squelette les clips sources nommés : « m2m:<clip> »
        pour Mesh2Motion, le nom d'origine pour la UAL. La course, la charge et la marche sont ensuite recalées dans
        le temps à la foulée du client."""
        bases = {(c if isinstance(c, str) else c.base) for c in clips.values()}
        for base in sorted(bases):
            self._source(base)
        for src in self.sources.values():
            bpy.data.objects.remove(src)
        for act in list(bpy.data.actions):
            if act.name.startswith("source:"):
                bpy.data.actions.remove(act)
        super().animations(clips)
        for clip, stride in (("run", anim.RUN_STRIDE), ("carry", anim.RUN_STRIDE), ("walk", anim.WALK_STRIDE)):
            if clip in bpy.data.actions:
                self._fit_stride(clip, stride)

    def _retarget(self, src, source, name):
        """Clip source (sur le squelette src) recopié sur ce squelette, image par image, par rotations du monde."""
        arm, sb, tb = self.armature, src.data.bones, self.armature.data.bones
        alias = {n: n if n in sb else n.lower() for n in tb.keys()}
        rest_t = {b.name: b.matrix_local.copy() for b in tb}
        rest_s = {n: sb[alias[n]].matrix_local.copy() for n in rest_t}
        ratio = tb["pelvis"].head_local.z / sb["pelvis"].head_local.z
        act = bpy.data.actions[source]
        src.animation_data_create()
        src.animation_data.action = act
        if act.slots:
            src.animation_data.action_slot = act.slots[0]
        f0, f1 = (int(round(x)) for x in act.frame_range)
        order = sorted(tb, key=lambda b: len(b.parent_recursive))
        frames = []
        for f in range(f0, f1 + 1):
            bpy.context.scene.frame_set(f)
            posed, keys = {}, []
            for b in order:
                n = b.name
                sp = src.pose.bones[alias[n]].matrix
                rot = (sp.to_3x3() @ rest_s[n].to_3x3().inverted() @ rest_t[n].to_3x3()).normalized()
                if b.parent is None or n == "pelvis":
                    head = rest_t[n].translation + (sp.translation - rest_s[n].translation) * ratio
                else:
                    p = b.parent.name
                    head = (posed[p] @ rest_t[p].inverted() @ rest_t[n]).translation
                m = Matrix.Translation(head) @ rot.to_4x4()
                posed[n] = m
                local = rest_t[n] if b.parent is None else rest_t[b.parent.name].inverted() @ rest_t[n]
                parent = Matrix.Identity(4) if b.parent is None else posed[b.parent.name]
                loc, q, _ = (local.inverted() @ parent.inverted() @ m).decompose()
                keys.append((n, (loc, q)))
            frames.append(dict(keys))
        src.animation_data.action = None
        out = bpy.data.actions.new(name)
        arm.animation_data.action = out
        prev = None
        for i, keys in enumerate(frames):
            for pb in arm.pose.bones:
                loc, q = keys[pb.name]
                if prev is not None and q.dot(prev[pb.name][1]) < 0:
                    q.negate()
                pb.location, pb.rotation_quaternion = loc, q
                pb.keyframe_insert("location", frame=i)
                pb.keyframe_insert("rotation_quaternion", frame=i)
            prev = keys
        arm.animation_data.action = None
        self._unpose()

    def _fit_stride(self, clip, expected):
        """Ralentit (ou accélère) un clip de déplacement pour que ses pieds ne glissent pas à la foulée du client."""
        got = self.stride(clip)
        act = bpy.data.actions[clip]
        f0, f1 = act.frame_range
        factor = round((f1 - f0) * got / expected) / (f1 - f0)  # the loop still ends on a whole frame
        for fc in _fcurves(act):
            for kp in fc.keyframe_points:
                for p in (kp.co, kp.handle_left, kp.handle_right):
                    p.x *= factor
        self.actions = [(n, int(round(act.frame_range[1])) if n == clip else f) for n, f in self.actions]
        print(f"[art] {self.key}: {clip} recalé x{factor:.2f} ({got:.3f} -> {expected:.3f} unités par seconde)")
