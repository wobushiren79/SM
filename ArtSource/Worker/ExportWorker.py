"""Export Worker.blend in a background Blender process. The editable .blend stays unchanged."""
from pathlib import Path

import bpy
import bmesh
from mathutils import Matrix


def prepare_surface(obj, ratio):
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    reduction = obj.modifiers.new('Mobile', 'DECIMATE')
    reduction.ratio = ratio
    bpy.ops.object.modifier_move_to_index(modifier=reduction.name, index=0)
    bpy.ops.object.modifier_apply(modifier=reduction.name)


def add_outline(mesh):
    """An inverted shell lets the 2D renderer draw skin and ink in one pass."""
    bm = bmesh.new()
    bm.from_mesh(mesh)
    shape = bm.verts.layers.float_color['Shape']
    geometry = list(bm.faces) + list(bm.edges) + list(bm.verts)
    shell = bmesh.ops.duplicate(bm, geom=geometry)['geom']
    bmesh.ops.reverse_faces(bm, faces=[f for f in shell if isinstance(f, bmesh.types.BMFace)])
    for v in shell:
        if isinstance(v, bmesh.types.BMVert):
            v[shape][3] = 0
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()


def export():
    if not bpy.app.background:
        raise RuntimeError("Run in background mode to preserve the editable mesh.")
    source = Path(__file__).resolve().with_name("Worker.blend")
    target = source.with_suffix(".fbx")
    bpy.ops.wm.open_mainfile(filepath=str(source))
    rig = bpy.data.objects['Rig']
    rig.animation_data.action = None
    for bone in rig.pose.bones:
        bone.matrix_basis = Matrix.Identity(4)
    skin = bpy.data.objects['Skin']
    prepare_surface(skin, 0.29)
    add_outline(skin.data)
    prepare_surface(bpy.data.objects['SidePart'], 0.26)
    for name in ('Skin', 'Hair'):
        bpy.data.materials[name].use_nodes = False
    bpy.context.view_layer.update()
    bpy.ops.export_scene.fbx(
        filepath=str(target), object_types={'ARMATURE', 'MESH', 'EMPTY'},
        apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
        colors_type='LINEAR', use_mesh_modifiers=True, add_leaf_bones=False,
        bake_anim=True, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=True,
        bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0, path_mode='STRIP',
    )


if __name__ == '__main__':
    export()
