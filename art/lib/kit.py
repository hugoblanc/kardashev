"""Boîte à outils partagée pour écrire un modèle en Python (Blender 5.x, mode headless).

Conventions, identiques à celles du client Godot :
- 1 unité = 1 case. Le modèle pose sur z = 0 (Blender est en Z vers le haut, Godot en Y : l'export glTF convertit).
- Une unité regarde vers +X. Un bâtiment est centré sur son emprise.
- Les pièces sont des primitives biseautées en facettes plates ; une couleur = un matériau nommé de palette.py.
- Le matériau "team" (et "team_glow") porte la couleur d'équipe : Godot le remplace par celle du propriétaire.

Usage type (voir art/models/worker.py) :

    k = Kit("worker")
    rig = k.rig([Bone("hips", (0, 0, .3), (0, 0, .38)), ...])
    k.box("torse", (.14, .2, .2), (0, 0, .45), "team", bone="chest")
    k.action("walk", 16, {"leg_l": [(0, pose(pitch=30)), (8, pose(pitch=-30)), (16, pose(pitch=30))]})
    k.build()
"""

import math
import os
import random
import sys
from dataclasses import dataclass

import bmesh
import bpy
from mathutils import Euler, Matrix, Quaternion, Vector

sys.path.insert(0, os.path.dirname(__file__))
from palette import MATERIALS, srgb_to_linear  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
GLB_DIR = os.path.join(ROOT, "game", "assets", "models")
RENDER_DIR = os.path.join(ROOT, "art", "renders")
FPS = 24


@dataclass
class Bone:
    name: str
    head: tuple
    tail: tuple
    parent: str | None = None


@dataclass
class Pose:
    """Rotation en degrés dans les axes du modèle, et déplacement en unités.

    pitch : l'extrémité de l'os part vers l'avant (+X), qu'il pende (bras, jambe) ou qu'il monte (buste, tête).
    roll : bascule sur le côté, l'extrémité part vers la gauche (+Y).
    yaw : rotation autour de la verticale, vers la gauche.
    """
    pitch: float = 0.0
    roll: float = 0.0
    yaw: float = 0.0
    loc: tuple = (0.0, 0.0, 0.0)


def pose(pitch=0.0, roll=0.0, yaw=0.0, loc=(0.0, 0.0, 0.0)):
    return Pose(pitch, roll, yaw, loc)


class Kit:
    def __init__(self, key):
        self.key = key
        self.parts = []  # (object, bone or None, group or None)
        self.armature = None
        self.actions = []
        self.pivots = {}
        self.parents = {}
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.context.scene.render.fps = FPS

    # Matériaux -------------------------------------------------------------------------------

    def material(self, name):
        mat = bpy.data.materials.get(name)
        if mat:
            return mat
        color, rough, metal, emit = MATERIALS[name]
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
        mat.use_backface_culling = True
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        lin = srgb_to_linear(color) + (1.0,)
        bsdf.inputs["Base Color"].default_value = lin
        bsdf.inputs["Roughness"].default_value = rough
        bsdf.inputs["Metallic"].default_value = metal
        if emit > 0:
            bsdf.inputs["Emission Color"].default_value = lin
            bsdf.inputs["Emission Strength"].default_value = emit
        mat.diffuse_color = lin
        return mat

    # Primitives ------------------------------------------------------------------------------

    def box(self, name, size, at, mat, bevel=0.012, rot=(0, 0, 0), bone=None, group=None, taper=None):
        """Pavé de dimensions size (x, y, z) centré sur at. taper=(sx, sy) rétrécit la face du haut."""
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        for v in bm.verts:
            if taper and v.co.z > 0:
                v.co.x *= taper[0]
                v.co.y *= taper[1]
            v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
        return self._finish_part(name, bm, at, rot, mat, bevel, bone, group, smooth=False)

    def cyl(self, name, radius, height, at, mat, top=None, segments=8, bevel=0.01, rot=(0, 0, 0), bone=None, group=None):
        """Cylindre (ou cône si top diffère) vertical, centré sur at."""
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segments,
                              radius1=radius, radius2=radius if top is None else top, depth=height)
        return self._finish_part(name, bm, at, rot, mat, bevel, bone, group, smooth=False)

    def sphere(self, name, radius, at, mat, segments=10, rings=6, scale=(1, 1, 1), rot=(0, 0, 0), bone=None, group=None, smooth=False):
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=segments, v_segments=rings, radius=radius)
        for v in bm.verts:
            v.co = Vector((v.co.x * scale[0], v.co.y * scale[1], v.co.z * scale[2]))
        return self._finish_part(name, bm, at, rot, mat, 0.0, bone, group, smooth=smooth)

    def dome(self, name, radius, at, mat, segments=12, rings=4, height=None, bone=None, group=None):
        """Demi-sphère posée sur at (casque, coupole)."""
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=segments, v_segments=rings * 2, radius=radius)
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < -1e-5], context="VERTS")
        bottom = [e for e in bm.edges if e.is_boundary]
        bmesh.ops.edgeloop_fill(bm, edges=bottom)
        if height is not None:
            for v in bm.verts:
                v.co.z *= height / radius
        return self._finish_part(name, bm, at, (0, 0, 0), mat, 0.0, bone, group, smooth=False)

    def lathe(self, name, profile, at, mat, segments=16, rot=(0, 0, 0), cap_top=True, cap_bottom=True, inside=False,
              bone=None, group=None):
        """Volume de révolution autour de la verticale (tour de refroidissement, silo, cuve).

        profile : liste de (rayon, z) de bas en haut, en coordonnées locales ; at place la base.
        Un rayon nul ferme la pièce en pointe. Les faces restent plates (style facettes).
        inside=True tourne les faces vers l'axe : paroi intérieure d'une pièce ouverte (les faces arrière sont masquées).
        """
        bm = bmesh.new()
        rings = []
        for r, z in profile:
            ring = [bm.verts.new((r * math.cos(2 * math.pi * i / segments), r * math.sin(2 * math.pi * i / segments), z))
                    for i in range(segments)]
            rings.append(ring)
        for a, b in zip(rings, rings[1:]):
            for i in range(segments):
                j = (i + 1) % segments
                bm.faces.new((a[i], a[j], b[j], b[i]))
        if cap_bottom and profile[0][0] > 0:
            bm.faces.new(list(reversed(rings[0])))
        if cap_top and profile[-1][0] > 0:
            bm.faces.new(rings[-1])
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
        if inside:
            bmesh.ops.reverse_faces(bm, faces=bm.faces)
        return self._finish_part(name, bm, at, rot, mat, 0.0, bone, group, smooth=False)

    def beam(self, name, start, end, thick, mat, bevel=0.008, bone=None, group=None):
        """Poutre, câble ou tapis tendu entre deux points. thick : côté de la section, ou (largeur, épaisseur)."""
        a, b = Vector(start), Vector(end)
        w, t = (thick, thick) if isinstance(thick, (int, float)) else thick
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        length = (b - a).length
        for v in bm.verts:
            v.co = Vector((v.co.x * t, v.co.y * w, v.co.z * length))
        d = (b - a).normalized()
        q = Vector((0, 0, 1)).rotation_difference(d)
        # Garde la largeur à l'horizontale : la section ne vrille pas autour de la poutre.
        side = Vector((0, 0, 1)).cross(d)
        if side.length > 1e-4:
            twist = (q @ Vector((0, 1, 0))).angle(side.normalized())
            if (q @ Vector((0, 1, 0))).cross(side).dot(d) < 0:
                twist = -twist
            q = Quaternion(d, twist) @ q
        if bevel > 0:
            bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, offset_type="OFFSET", segments=1,
                            profile=0.5, affect="EDGES", clamp_overlap=True)
        bm.transform(q.to_matrix().to_4x4())
        return self._finish_part(name, bm, (a + b) / 2, (0, 0, 0), mat, 0.0, bone, group, smooth=False)

    def torus(self, name, major, minor, at, mat, segments=24, sides=6, rot=(0, 0, 0), bone=None, group=None):
        """Anneau horizontal (anneau de plasma, couronne) : major est le rayon de l'anneau, minor celui du tube."""
        bm = bmesh.new()
        rings = []
        for i in range(segments):
            a = 2 * math.pi * i / segments
            ring = []
            for j in range(sides):
                b = 2 * math.pi * j / sides
                r = major + minor * math.cos(b)
                ring.append(bm.verts.new((r * math.cos(a), r * math.sin(a), minor * math.sin(b))))
            rings.append(ring)
        for i in range(segments):
            a, b = rings[i], rings[(i + 1) % segments]
            for j in range(sides):
                k = (j + 1) % sides
                bm.faces.new((a[j], b[j], b[k], a[k]))
        return self._finish_part(name, bm, at, rot, mat, 0.0, bone, group, smooth=False)

    def hull(self, name, points, at, mat, bevel=0.01, rot=(0, 0, 0), bone=None, group=None):
        """Volume convexe passant par points (coordonnées locales autour de at) : coin, toit en shed, carénage.

        Les triangles coplanaires sont refondus en faces planes avant le biseau, comme un pavé.
        """
        bm = bmesh.new()
        verts = [bm.verts.new(Vector(p)) for p in points]
        out = bmesh.ops.convex_hull(bm, input=verts)
        bmesh.ops.delete(bm, geom=[v for v in out["geom_interior"] + out["geom_unused"] if isinstance(v, bmesh.types.BMVert)], context="VERTS")
        bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(1), verts=list(bm.verts), edges=list(bm.edges))
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        return self._finish_part(name, bm, at, rot, mat, bevel, bone, group, smooth=False)

    def extrude(self, name, profile, width, at, mat, bevel=0.012, rot=(0, 0, 0), bone=None, group=None):
        """Profil (x, z) fermé, dans le plan de côté, extrudé sur width le long de Y et centré sur at.

        Pour les volumes que les pavés rendent mal : glacis de caisse, chenille en stade, cabine à pare-brise incliné.
        Avec rot=(90, 0, 0), le profil devient une vue de dessus (x, -y) extrudée vers le haut (tourelle, coque).
        """
        bm = bmesh.new()
        sides = []
        for y in (-width / 2, width / 2):
            sides.append([bm.verts.new((x, y, z)) for x, z in profile])
        bm.faces.new(sides[0])
        bm.faces.new(list(reversed(sides[1])))
        n = len(profile)
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((sides[0][i], sides[0][j], sides[1][j], sides[1][i]))
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        return self._finish_part(name, bm, at, rot, mat, bevel, bone, group, smooth=False)

    def tube(self, name, radius, inner, height, at, mat, segments=16, bevel=0.006, rot=(0, 0, 0), bone=None, group=None):
        """Anneau vertical (carénage d'hélice, couronne de tourelle), centré sur at."""
        bm = bmesh.new()
        rings = []
        for z in (-height / 2, height / 2):
            for r in (radius, inner):
                rings.append([bm.verts.new((r * math.cos(a), r * math.sin(a), z))
                              for a in (2 * math.pi * i / segments for i in range(segments))])
        outer_lo, inner_lo, outer_hi, inner_hi = rings
        for i in range(segments):
            j = (i + 1) % segments
            for a, b in ((outer_lo, outer_hi), (inner_hi, inner_lo), (outer_hi, inner_hi), (inner_lo, outer_lo)):
                bm.faces.new((a[i], a[j], b[j], b[i]))
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        return self._finish_part(name, bm, at, rot, mat, bevel, bone, group, smooth=False)

    def blob(self, name, radius, at, mat, subdivisions=1, jitter=0.15, scale=(1, 1, 1), rot=(0, 0, 0), seed=0,
             floor=None, accent=None, bone=None, group=None):
        """Volume organique en facettes (houppier, rocher) : icosphère dont chaque sommet est poussé au hasard.

        subdivisions : 1 donne un icosaèdre (20 faces), 2 en donne 80. jitter : écart relatif du rayon. floor : les sommets sous cette hauteur locale
        (avant scale) y sont ramenés, pour un rocher qui pose à plat. accent = (matériau, test(centre, normale)) :
        les faces qui passent le test prennent ce second matériau (veines d'un minerai, mousse au sommet d'un rocher).
        """
        rng = random.Random(seed)
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=subdivisions, radius=radius)
        for v in bm.verts:
            v.co *= 1.0 + rng.uniform(-jitter, jitter)
            if floor is not None and v.co.z < floor:
                v.co.z = floor
            v.co = Vector((v.co.x * scale[0], v.co.y * scale[1], v.co.z * scale[2]))
        extra = ()
        if accent:
            extra = (accent[0],)
            bm.normal_update()
            for f in bm.faces:
                if accent[1](f.calc_center_median(), f.normal):
                    f.material_index = 1
        return self._finish_part(name, bm, at, rot, mat, 0.0, bone, group, smooth=False, extra=extra)

    def _finish_part(self, name, bm, at, rot, mat, bevel, bone, group, smooth, extra=()):
        if bevel > 0:
            bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, offset_type="OFFSET", segments=1,
                            profile=0.5, affect="EDGES", clamp_overlap=True)
        m = Matrix.Translation(Vector(at)) @ Euler([math.radians(a) for a in rot]).to_matrix().to_4x4()
        bm.transform(m)
        mesh = bpy.data.meshes.new(name)
        bm.to_mesh(mesh)
        bm.free()
        for p in mesh.polygons:
            p.use_smooth = smooth
        mesh.materials.append(self.material(mat))
        for extra_name in extra:
            mesh.materials.append(self.material(extra_name))
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        self.parts.append((obj, bone, group))
        return obj

    def scale(self, factor, about=(0, 0, 0)):
        """Agrandit toutes les pièces déjà posées et leurs pivots autour du point about (une unité volante grossit
        autour de sa hauteur de vol, sans monter ni descendre). Modèles sans squelette seulement."""
        assert self.armature is None, "Kit.scale : modèle sans squelette seulement"
        m = Matrix.Translation(Vector(about)) @ Matrix.Scale(factor, 4) @ Matrix.Translation(-Vector(about))
        for obj, _, _ in self.parts:
            obj.data.transform(m)
        for group, p in self.pivots.items():
            self.pivots[group] = m @ p

    def pivot(self, group, point):
        """Origine d'un groupe (centre d'une roue, axe d'une pale) : Godot le fait tourner autour de ce point."""
        self.pivots[group] = Vector(point)

    def parent(self, child, parent):
        """Accroche un groupe à un autre (tube sur berceau, berceau sur tourelle) : il suit ses rotations dans Godot.

        Modèles sans squelette seulement (un groupe lié à un os garde son os). Les deux groupes devraient avoir un
        pivot ; le lien se fait sans rotation, la position locale est la différence des origines.
        """
        self.parents[child] = parent

    # Squelette et animations ---------------------------------------------------------------------

    def rig(self, bones):
        arm = bpy.data.armatures.new(self.key + "_rig")
        obj = bpy.data.objects.new("Armature", arm)
        bpy.context.scene.collection.objects.link(obj)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.mode_set(mode="EDIT")
        for b in bones:
            eb = arm.edit_bones.new(b.name)
            eb.head, eb.tail = Vector(b.head), Vector(b.tail)
            if b.parent:
                eb.parent = arm.edit_bones[b.parent]
        bpy.ops.object.mode_set(mode="OBJECT")
        for pb in obj.pose.bones:
            pb.rotation_mode = "QUATERNION"
        self.armature = obj
        return obj

    def _local(self, bone_name, p: Pose):
        """Convertit une Pose (axes du modèle) en rotation et translation locales de l'os."""
        bone = self.armature.data.bones[bone_name]
        rest = bone.matrix_local.to_quaternion()
        direction = (Vector(bone.tail_local) - Vector(bone.head_local)).normalized()
        pitch_axis = Vector((0, -1, 0)) if direction.z < -0.5 else Vector((0, 1, 0))
        q = (Quaternion(Vector((0, 0, 1)), math.radians(p.yaw))
             @ Quaternion(pitch_axis, math.radians(p.pitch))
             @ Quaternion(Vector((-1, 0, 0)), math.radians(p.roll)))
        local_q = rest.inverted() @ q @ rest
        local_loc = rest.inverted() @ Vector(p.loc)
        return local_q, local_loc

    def action(self, name, frames, keys):
        """Une animation : keys = {os: [(image, Pose), ...]}. Pour une boucle, la dernière clé égale la première.

        Godot fait boucler toutes les animations, sauf celles dont le nom finit par "_once" (geste joué une fois).

        Les os absents restent au repos. Durée en images à 24 par seconde.
        """
        arm = self.armature
        arm.animation_data_create()
        act = bpy.data.actions.new(name)
        arm.animation_data.action = act
        for pb in arm.pose.bones:
            pb.rotation_quaternion = (1, 0, 0, 0)
            pb.location = (0, 0, 0)
            track = keys.get(pb.name, [(0, Pose())])
            for frame, p in track:
                q, loc = self._local(pb.name, p)
                pb.rotation_quaternion = q
                pb.location = loc
                pb.keyframe_insert("rotation_quaternion", frame=frame)
                pb.keyframe_insert("location", frame=frame)
            if not keys.get(pb.name):
                pb.keyframe_insert("rotation_quaternion", frame=frames)
                pb.keyframe_insert("location", frame=frames)
        nla = arm.animation_data.nla_tracks.new()
        nla.name = name
        nla.strips.new(name, 0, act)
        arm.animation_data.action = None
        self.actions.append((name, frames))

    # Assemblage et export ------------------------------------------------------------------------

    def _join(self, objs, name):
        if len(objs) == 1:
            objs[0].name = name
            return objs[0]
        ctx = {"active_object": objs[0], "selected_editable_objects": objs, "selected_objects": objs}
        with bpy.context.temp_override(**ctx):
            bpy.ops.object.join()
        objs[0].name = name
        return objs[0]

    def assemble(self):
        """Fusionne les pièces : une seule maille skinnée par modèle (os rigides, poids 1), plus un objet par groupe.

        group="Wheel" : pièce séparée, nommée, que Godot peut animer par son nom (avec bone=..., elle suit l'os).
        """
        self._rest_pose(True)
        groups = {}
        for obj, bone, group in self.parts:
            groups.setdefault(group, []).append((obj, bone))
        result = []
        for group, items in groups.items():
            objs = [o for o, _ in items]
            if self.armature and group is None:
                for obj, bone in items:
                    vg = obj.vertex_groups.new(name=bone or "root")
                    vg.add(list(range(len(obj.data.vertices))), 1.0, "REPLACE")
            body = self._join(objs, self.key if group is None else group)
            if group in self.pivots:
                p = self.pivots[group]
                body.data.transform(Matrix.Translation(-p))
                body.location = p
            if self.armature:
                if group is None:
                    mod = body.modifiers.new("Armature", "ARMATURE")
                    mod.object = self.armature
                    body.parent = self.armature
                else:
                    bone = items[0][1]
                    world = body.matrix_world.copy()
                    body.parent = self.armature
                    if bone:
                        body.parent_type = "BONE"
                        body.parent_bone = bone
                    bpy.context.view_layer.update()
                    body.matrix_world = world
            result.append(body)
        named = {o.name: o for o in result}
        origins = {name: o.location.copy() for name, o in named.items()}
        for child, parent in self.parents.items():
            assert child in named and parent in named, f"groupe inconnu : {child} -> {parent}"
            c = named[child]
            c.parent = named[parent]
            c.matrix_parent_inverse = Matrix.Identity(4)
            c.location = origins[child] - origins[parent]
        self._rest_pose(False)
        return result

    def _rest_pose(self, rest):
        """Coupe (ou rétablit) les pistes d'animation pour travailler sur le squelette au repos."""
        if not (self.armature and self.armature.animation_data):
            return
        for track in self.armature.animation_data.nla_tracks:
            track.mute = rest
        for pb in self.armature.pose.bones:
            pb.rotation_quaternion = (1, 0, 0, 0)
            pb.location = (0, 0, 0)
        bpy.context.view_layer.update()

    def build(self, render=True, hide=()):
        """Assemble, exporte game/assets/models/<clé>.glb et rend art/renders/<clé>.png.

        hide : préfixes des groupes à cacher sur la vignette (outils et chargements de rechange).
        """
        self.assemble()
        os.makedirs(GLB_DIR, exist_ok=True)
        path = os.path.join(GLB_DIR, self.key + ".glb")
        bpy.ops.export_scene.gltf(
            filepath=path, export_format="GLB", export_yup=True, export_apply=True,
            export_animations=bool(self.actions), export_animation_mode="ACTIONS",
            export_force_sampling=True, export_frame_step=1, export_reset_pose_bones=True,
            export_cameras=False, export_lights=False, export_extras=False,
        )
        tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in bpy.data.objects if o.type == "MESH")
        print(f"[art] {self.key}: {path} ({tris} triangles, animations: {', '.join(a[0] for a in self.actions) or 'aucune'})")
        if render:
            for o in bpy.data.objects:
                o.hide_render = any(o.name.startswith(h) for h in hide)
            self.render()
        return path

    # Vignette de contrôle -------------------------------------------------------------------------

    def render(self, size=512):
        """Vignette 3/4 face au repos (les pistes d'animation sont coupées), sur un sol neutre."""
        scene = bpy.context.scene
        self._rest_pose(True)
        meshes = [o for o in bpy.data.objects if o.type == "MESH" and not o.hide_render]
        pts = [o.matrix_world @ Vector(c) for o in meshes for c in o.bound_box]
        lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
        hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
        center = (lo + hi) / 2
        extent = max((hi - lo).length, 0.5)

        world = bpy.data.worlds.new("World")
        world.use_nodes = True
        world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.42, 0.47, 0.52, 1)
        world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.9
        scene.world = world

        sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
        sun.data.energy = 3.2
        sun.data.angle = math.radians(8)
        sun.rotation_euler = Euler((math.radians(45), 0, math.radians(-35)))
        scene.collection.objects.link(sun)

        ground = bpy.data.meshes.new("ground")
        bm = bmesh.new()
        bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=extent * 3)
        bm.to_mesh(ground)
        bm.free()
        gmat = bpy.data.materials.new("ground")
        gmat.use_nodes = True
        gmat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = srgb_to_linear((0.36, 0.42, 0.30)) + (1,)
        ground.materials.append(gmat)
        gobj = bpy.data.objects.new("Ground", ground)
        scene.collection.objects.link(gobj)

        cam = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
        cam.data.type = "ORTHO"
        cam.data.ortho_scale = extent * 1.15
        direction = Vector((1.25, -0.9, 0.85)).normalized()
        cam.location = center + direction * extent * 4
        cam.rotation_euler = (-direction).to_track_quat("-Z", "Y").to_euler()
        scene.collection.objects.link(cam)
        scene.camera = cam

        scene.render.engine = "BLENDER_EEVEE"
        scene.render.resolution_x = scene.render.resolution_y = size
        scene.render.film_transparent = False
        scene.view_settings.view_transform = "Standard"
        os.makedirs(RENDER_DIR, exist_ok=True)
        scene.render.filepath = os.path.join(RENDER_DIR, self.key + ".png")
        bpy.ops.render.render(write_still=True)
        print(f"[art] vignette : {scene.render.filepath}")
