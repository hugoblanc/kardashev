"""Réunit les clips Mesh2Motion (CC0) utilisés par le jeu en un fichier : art/third_party/mesh2motion/m2m_human.glb.

Un clip Mesh2Motion est un fichier par animation, chacun avec son squelette « human » (les noms d'os de la Universal
Animation Library de Quaternius, sauf « head ») : on garde un seul squelette, les clips de CLIPS, et seulement les
courbes des os que le jeu garde (art/lib/outfit.py, BONES) : les rotations, plus la translation de la racine et
du bassin. Les fichiers d'origine se retéléchargent avec fetch.sh.

    Blender -b --factory-startup -P art/third_party/mesh2motion/trim.py -- DOSSIER_DE_FETCH
"""

import os
import sys

import bpy

# Fichier d'origine -> nom du clip dans le fichier réduit.
CLIPS = {
    "idle-a": "Idle_A", "walk": "Walk", "jog": "Jog",
    "chop-tree": "Chop_Tree", "mining": "Mining", "hammering": "Hammering", "farm-harvest": "Farm_Harvest",
    "rifle-idle": "Rifle_Idle", "rifle-fire": "Rifle_Fire", "rifle-reload": "Rifle_Reload",
    "rifle-walk": "Rifle_Walk", "rifle-run": "Rifle_Run", "death-a": "Death_A",
}
KEEP = {
    "root", "pelvis", "spine_01", "spine_02", "spine_03", "neck_01", "head",
    "clavicle_l", "upperarm_l", "lowerarm_l", "hand_l", "clavicle_r", "upperarm_r", "lowerarm_r", "hand_r",
    "thigh_l", "calf_l", "foot_l", "thigh_r", "calf_r", "foot_r",
}
MOVES = {"root", "pelvis"}  # the only bones whose translation the retargeting reads (art/lib/outfit.py)
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "m2m_human.glb")


def fcurves(act):
    for layer in act.layers:
        for strip in layer.strips:
            for bag in strip.channelbags:
                yield bag, list(bag.fcurves)


folder = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.render.fps = 24  # the importer turns seconds into frames at the scene rate; the export turns them back
bpy.ops.import_scene.gltf(filepath=os.path.join(folder, "rest-pose.glb"))
skeleton = next(o for o in bpy.data.objects if o.type == "ARMATURE")
rest = {b.name: b.matrix_local.copy() for b in skeleton.data.bones}
for o in list(bpy.data.objects):
    if o is not skeleton:
        bpy.data.objects.remove(o)
for act in list(bpy.data.actions):
    bpy.data.actions.remove(act)
skeleton.animation_data_clear()
skeleton.animation_data_create()

for source, name in CLIPS.items():
    before, acts = set(bpy.data.objects), set(bpy.data.actions)
    bpy.ops.import_scene.gltf(filepath=os.path.join(folder, source + ".glb"))
    arm = next(o for o in bpy.data.objects if o not in before and o.type == "ARMATURE")
    drift = max((b.matrix_local.translation - rest[b.name].translation).length for b in arm.data.bones)
    assert {b.name for b in arm.data.bones} == set(rest) and drift < 1e-4, f"{source} : autre squelette ({drift:.4f})"
    new = [a for a in bpy.data.actions if a not in acts]
    assert len(new) == 1, f"{source} : {len(new)} clips"
    act = new[0]
    act.name = name
    for bag, curves in fcurves(act):
        for fc in curves:
            bone = fc.data_path.split('"')[1] if fc.data_path.startswith("pose.bones") else None
            prop = fc.data_path.rsplit(".", 1)[-1]
            if bone not in KEEP or prop == "scale" or (prop == "location" and bone not in MOVES):
                bag.fcurves.remove(fc)
    for o in [o for o in bpy.data.objects if o not in before]:
        bpy.data.objects.remove(o)
    track = skeleton.animation_data.nla_tracks.new()
    track.name = name
    track.strips.new(name, int(act.frame_range[0]), act)

bpy.context.view_layer.objects.active = skeleton
bpy.ops.object.mode_set(mode="EDIT")  # fingers and leaf bones: the export would sample them in every clip
for eb in list(skeleton.data.edit_bones):
    if eb.name not in KEEP:
        skeleton.data.edit_bones.remove(eb)
bpy.ops.object.mode_set(mode="OBJECT")
for pb in skeleton.pose.bones:
    pb.location, pb.rotation_quaternion, pb.scale = (0, 0, 0), (1, 0, 0, 0), (1, 1, 1)
bpy.ops.export_scene.gltf(
    filepath=OUT, export_format="GLB", export_yup=True, export_animations=True, export_animation_mode="ACTIONS",
    export_force_sampling=False, export_reset_pose_bones=True, export_optimize_animation_size=True,
    export_cameras=False,
    export_lights=False,
)
print(f"[art] {OUT} : {len(CLIPS)} clips, {os.path.getsize(OUT) // 1024} Ko")
