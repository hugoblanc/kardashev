"""Extrait des packs Quaternius (CC0) la source des personnages squelettés : art/third_party/quaternius/ual_humanoid.glb.

Garde le mannequin, son squelette de 65 os et les seuls clips listés dans CLIPS, sous leur nom d'origine,
pour que le dépôt n'embarque pas les 48 Mo des deux bibliothèques complètes.
Les archives d'origine se retéléchargent avec fetch.sh (empreintes SHA-256 vérifiées).

    Blender -b --factory-startup -P art/third_party/quaternius/trim.py -- UAL1_Standard.glb UAL2_Standard.glb
"""

import os
import sys

import bpy

CLIPS = [
    "Idle_Loop", "Walk_Loop", "Walk_Carry_Loop", "Jog_Fwd_Loop", "Sprint_Loop",  # UAL1
    "TreeChopping_Loop", "Farm_Harvest", "Farm_PlantSeed", "Farm_Watering", "Idle_FoldArms_Loop",  # UAL2
    "Sword_Attack", "Fixing_Kneeling", "Death01", "Hit_Chest", "Interact", "PickUp_Table",  # UAL1
    "Crouch_Idle_Loop", "Idle_Talking_Loop", "Driving_Loop",  # UAL1 : tireur accroupi, génie, conducteur
]
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "ual_humanoid.glb")

ual1, ual2 = sys.argv[sys.argv.index("--") + 1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.render.fps = 24  # the importer turns seconds into frames at the scene rate; the export turns them back
bpy.ops.import_scene.gltf(filepath=ual1)
keep = {bpy.data.objects["Armature"], bpy.data.objects["Mannequin"]}
before = set(bpy.data.objects)
bpy.ops.import_scene.gltf(filepath=ual2)  # its own mannequin is the same: only its actions are kept
for o in list(bpy.data.objects):
    if o not in keep:
        bpy.data.objects.remove(o)
for a in list(bpy.data.actions):
    if a.name not in CLIPS:
        bpy.data.actions.remove(a)
missing = [c for c in CLIPS if c not in bpy.data.actions]
assert not missing, f"clips absents : {missing}"

arm = bpy.data.objects["Armature"]
arm.animation_data_create()
for name in CLIPS:
    act = bpy.data.actions[name]
    track = arm.animation_data.nla_tracks.new()
    track.name = name
    strip = track.strips.new(name, int(act.frame_range[0]), act)
arm.animation_data.action = None
bpy.ops.export_scene.gltf(
    filepath=OUT, export_format="GLB", export_yup=True, export_animations=True, export_animation_mode="ACTIONS",
    export_force_sampling=True, export_frame_step=1, export_reset_pose_bones=True, export_cameras=False, export_lights=False,
)
print(f"[art] {OUT} : {len(CLIPS)} clips, {os.path.getsize(OUT) // 1024} Ko")
