"""Extrait du pack Quaternius Ultimate Modular Men (CC0) les tenues utilisées : art/third_party/quaternius/umm_men.glb.

Garde les mailles listées dans PARTS (corps, jambes, pieds, et la tête de l'ouvrier) sur un seul squelette, sans les
24 clips du pack (les clips du jeu viennent de la Universal Animation Library et de Mesh2Motion, art/lib/outfit.py) :
quelques centaines de Ko au lieu de 3 Mo par personnage.
Les fichiers d'origine sont les « Individual Characters/glTF/<Tenue>.gltf » du pack (empreintes dans LICENSES.md).

    Blender -b --factory-startup -P art/third_party/quaternius/umm_trim.py -- DOSSIER/Individual\\ Characters/glTF
"""

import os
import sys

import bmesh
import bpy

# Tenue -> mailles gardées. Toutes les tenues du pack partagent le même squelette (vérifié ci-dessous).
PARTS = {
    "Worker": ["Worker_Body", "Worker_Legs", "Worker_Feet", "Worker_Head"],
    "Swat": ["Swat_Body", "Swat_Legs", "Swat_Feet"],
}
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "umm_men.glb")

folder = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.render.fps = 24
skeleton = None
for outfit, meshes in PARTS.items():
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(folder, outfit + ".gltf"))
    new = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in new if o.type == "ARMATURE")
    if skeleton is None:
        skeleton, arm.name = arm, "UMM"
    else:
        rest = {b.name: b.head_local for b in skeleton.data.bones}
        drift = max((b.head_local - rest[b.name]).length for b in arm.data.bones)
        assert set(rest) == {b.name for b in arm.data.bones} and drift < 1e-4, f"{outfit} : autre squelette ({drift})"
    missing = [m for m in meshes if m not in bpy.data.objects]
    assert not missing, f"{outfit} : mailles absentes {missing}"
    for o in new:
        if o.name in meshes:
            o.parent = skeleton
            for mod in o.modifiers:
                if mod.type == "ARMATURE":
                    mod.object = skeleton
        elif o is not skeleton:
            bpy.data.objects.remove(o)
for o in skeleton.children:
    # The pack's meshes are flat shaded, every triangle on its own vertices: welded back, they hold together
    # (decimation, normals) and weigh three times less.
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    bm.to_mesh(o.data)
    bm.free()
    # Four bones per vertex, what glTF and Godot keep anyway: one weight set less.
    with bpy.context.temp_override(object=o, active_object=o, selected_objects=[o]):
        bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
        bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
for act in list(bpy.data.actions):
    bpy.data.actions.remove(act)
skeleton.animation_data_clear()
for pb in skeleton.pose.bones:  # the importer leaves the skeleton in the first frame of a clip
    pb.location, pb.rotation_quaternion, pb.scale = (0, 0, 0), (1, 0, 0, 0), (1, 1, 1)
# Ni coordonnées de texture (couleurs unies) ni normales (recalculées par outfit.py) : chaque sommet n'est plus
# dédoublé par face, le fichier pèse trois fois moins.
bpy.ops.export_scene.gltf(
    filepath=OUT, export_format="GLB", export_yup=True, export_apply=False, export_animations=False,
    export_texcoords=False, export_normals=False, export_cameras=False, export_lights=False, export_extras=False,
)
print(f"[art] {OUT} : {', '.join(m for ms in PARTS.values() for m in ms)}, {os.path.getsize(OUT) // 1024} Ko")
