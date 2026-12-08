"""MoveIt: exports the Move Tool (the 'move_tool' empty and its children) to FBX for Unity.
Run in Blender (MCP or Text editor): exec(open(r'<Valheim>/MoveIt/MoveIt-Blender/scripts/export_fbx.py').read())
Contract (exports/README.md): metres, apply transforms, forward -Z, up Y, apply_scale_options FBX_SCALE_UNITS, selected objects only, MESH + EMPTY,
smoothing FACE, no embedded textures. Origin = middle of the grip; the tool points along -Y in Blender (+Z in Unity).
Ends with AGENT_OK / AGENT_FAIL on stdout."""
import bpy, os

# every path comes from the open MoveIt.blend (MoveIt/MoveIt-Blender/MoveIt.blend), never from this PC's drive
if not bpy.data.filepath:
    raise RuntimeError("AGENT_FAIL: open MoveIt-Blender/MoveIt.blend first (the paths are found from it)")
BLEND_DIR = os.path.dirname(bpy.data.filepath)
OUT = os.path.join(BLEND_DIR, 'exports')
UNITY = os.path.normpath(os.path.join(BLEND_DIR, '..', 'MoveIt-Unity', 'Assets', 'MoveIt_Tool'))
NAME = 'MoveItTool.fbx'

def run():
    root = bpy.data.objects.get('move_tool')
    if root is None:
        print('AGENT_FAIL no move_tool object'); return
    os.makedirs(OUT, exist_ok=True); os.makedirs(UNITY, exist_ok=True)
    if bpy.context.object and bpy.context.object.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    bpy.ops.object.select_all(action='DESELECT')
    objs = [root] + [o for o in bpy.data.objects if o.parent == root]
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = root
    path = os.path.join(OUT, NAME)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH', 'EMPTY'},
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True,
                             axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', embed_textures=False, path_mode='AUTO',
                             add_leaf_bones=False, use_mesh_modifiers=True)
    import shutil
    shutil.copyfile(path, os.path.join(UNITY, NAME))
    print('AGENT_OK exported', len(objs), 'objects to', path, os.path.getsize(path), 'bytes')

try:
    run()
except Exception as e:
    print('AGENT_FAIL', e)
    raise
