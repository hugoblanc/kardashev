"""Personnage squeletté à partir du mannequin CC0 de Quaternius (art/third_party/quaternius/ual_humanoid.glb).

Le mannequin apporte un vrai squelette humanoïde, une peau déformée par ce squelette et des animations réalistes
faites par des animateurs (Universal Animation Library 1 et 2, pas de la capture de mouvement). Ce module le ramène
au style du jeu :

- taille de figurine (0,85 de haut), regard vers +X, tête et mains grossies pour se lire de haut ;
- mains refermées en poings, squelette allégé (les phalanges disparaissent, leurs poids passent à la main),
  maille décimée au budget ;
- tenue peinte par zones du corps (un matériau de palette par zone, choisi par le script de la nation) ;
- volumes ajoutés (veste, bottes) en gonflant des zones, accessoires rigides liés à un os (casque, serviette) ;
- outils et chargements en groupes nommés, que Godot montre selon l'action, comme pour l'ouvrier rigide.

Une variante nationale est un script de quelques dizaines de lignes : voir art/models/worker_usa.py.
"""

import math
import os

import bmesh
import bpy
from mathutils import Matrix, Vector

from kit import ROOT, Kit

SOURCE = os.path.join(ROOT, "art", "third_party", "quaternius", "ual_humanoid.glb")
SOURCE_HEIGHT = 1.83  # mannequin, sol au sommet du crâne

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


class Humanoid(Kit):
    def __init__(self, key, height=0.85, head_scale=1.35, hand_scale=1.3, triangles=1000):
        super().__init__(key)
        self.hand_scale = hand_scale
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
        self._grow("Head", head_scale)
        for side in "lr":
            self._grow("hand_" + side, hand_scale)
        self._decimate(triangles)
        # Le mannequin regarde vers -Y : un quart de tour vers +X, et l'échelle de figurine. Les deux restent sur l'objet
        # pendant que le script de la nation pose ses accessoires, puis assemble() les fait entrer dans le squelette.
        s = height / (SOURCE_HEIGHT + (head_scale - 1) * 0.12)
        self.armature.rotation_mode = "XYZ"  # the glTF importer leaves objects in quaternions
        self.armature.rotation_euler = (0, 0, math.radians(90))
        self.armature.scale = (s, s, s)
        bpy.context.view_layer.update()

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

    def _grow(self, bone, factor):
        """Grossit ce qui suit un os autour de sa base, au prorata du poids : la jonction reste continue."""
        body = self.body
        center = self.armature.data.bones[bone].head_local
        gi = body.vertex_groups[bone].index
        for v in body.data.vertices:
            w = next((g.weight for g in v.groups if g.group == gi), 0.0)
            if w > 0:
                v.co = center + (v.co - center) * (1 + (factor - 1) * w)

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

    def outfit(self, paint):
        """Peint le corps : paint(zone, p) -> nom de matériau, p étant le centre de la face en mètres du mannequin
        (x vers la gauche du personnage, -y vers l'avant, z vers le haut, au repos en T)."""
        body = self.body
        body.data.materials.clear()
        index = {}
        zones = [self.zone(v) for v in body.data.vertices]
        for poly in body.data.polygons:
            count = {}
            for vi in poly.vertices:
                count[zones[vi]] = count.get(zones[vi], 0) + 1
            zone = max(count, key=count.get)
            mat = paint(zone, Vector(poly.center))
            if mat not in index:
                index[mat] = len(body.data.materials)
                body.data.materials.append(self.material(mat))
            poly.material_index = index[mat]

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

    def _pose_at(self, clip, frame):
        arm = self.armature
        act = bpy.data.actions[clip]
        arm.animation_data.action = act
        if act.slots:
            arm.animation_data.action_slot = act.slots[0]
        bpy.context.scene.frame_set(frame)

    def _unpose(self):
        arm = self.armature
        arm.animation_data.action = None
        for pb in arm.pose.bones:
            pb.location, pb.rotation_quaternion, pb.scale = (0, 0, 0), (1, 0, 0, 0), (1, 1, 1)
        bpy.context.scene.frame_set(0)
        bpy.context.view_layer.update()

    def hand_frame(self, side="r"):
        """Main au repos en T, dans le monde : (creux du poing, direction du bras vers l'extérieur)."""
        head, tail = self.joint("hand_" + side), self.joint("hand_" + side, tail=True)
        out = (tail - head).normalized()
        return head + out * 0.075 * self.armature.scale.x * self.hand_scale, out

    # Animations ------------------------------------------------------------------------------

    def clips(self, mapping):
        """Renomme les clips de la source vers les noms du jeu ({nom du jeu: clip source}) et jette les autres.

        Un nom qui finit par "_once" se joue une fois (la mort) ; les autres bouclent dans Godot.
        """
        wanted = {src: name for name, src in mapping.items()}
        for act in list(bpy.data.actions):
            if act.name not in wanted:
                bpy.data.actions.remove(act)
        arm = self.armature
        for src, name in wanted.items():
            act = bpy.data.actions[src]
            act.name = name
            track = arm.animation_data.nla_tracks.new()
            track.name = name
            track.strips.new(name, int(act.frame_range[0]), act)
            self.actions.append((name, int(act.frame_range[1])))
        arm.animation_data.action = None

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
        self._bake_transform()
        result = super().assemble()
        rigid = next((o for o in result if o.name == self.key), None)
        body = self.body
        if rigid is not None:
            rigid.modifiers.clear()
            with bpy.context.temp_override(active_object=body, selected_editable_objects=[body, rigid], selected_objects=[body, rigid]):
                bpy.ops.object.join()
        body.name = self.key
        body.data.calc_loop_triangles()
        print(f"[art] {self.key}: peau {len(body.data.loop_triangles)} triangles, {len(self.armature.data.bones)} os, "
              f"{len(body.data.materials)} matériaux")
        return result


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
