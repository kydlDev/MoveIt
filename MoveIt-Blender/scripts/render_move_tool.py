"""MoveIt: preview renders of the move tool (after build_move_tool.py) into <Valheim>/Photos/MoveIt (PROJECT_RULES 20).
Three views (hero 3/4 front, right side, 3/4 rear from above), EEVEE, 1600x1000, neutral studio light. Never overwrites a picture.
Run: exec(open(r'<Valheim>/MoveIt/MoveIt-Blender/scripts/render_move_tool.py').read())"""
import bpy, os, math, datetime
from mathutils import Vector

# every path comes from the open MoveIt.blend (MoveIt/MoveIt-Blender/MoveIt.blend), never from this PC's drive
if not bpy.data.filepath:
    raise RuntimeError("AGENT_FAIL: open MoveIt-Blender/MoveIt.blend first (the paths are found from it)")
BLEND_DIR = os.path.dirname(bpy.data.filepath)
OUT = os.path.normpath(os.path.join(BLEND_DIR, '..', '..', 'Photos', 'MoveIt'))
TARGET = Vector((0, -0.12, 0.08))

def studio():
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_EEVEE'
    sc.render.resolution_x, sc.render.resolution_y = 1600, 1000
    sc.render.film_transparent = False
    sc.view_settings.view_transform = 'Standard'; sc.view_settings.look = 'None'; sc.view_settings.exposure = -0.9
    w = sc.world or bpy.data.worlds.new('World'); sc.world = w; w.use_nodes = True
    bg = w.node_tree.nodes.get('Background'); bg.inputs[0].default_value = (0.16, 0.17, 0.19, 1); bg.inputs[1].default_value = 1.0
    tgt = bpy.data.objects.get('render_target') or bpy.data.objects.new('render_target', None)
    if tgt.name not in sc.collection.objects: sc.collection.objects.link(tgt)
    tgt.location = TARGET
    cam = bpy.data.objects['Camera']; cam.data.lens = 50; cam.data.clip_start = 0.01
    for c in list(cam.constraints): cam.constraints.remove(c)
    tc = cam.constraints.new('TRACK_TO'); tc.target = tgt; tc.track_axis = 'TRACK_NEGATIVE_Z'; tc.up_axis = 'UP_Y'
    sc.camera = cam
    lights = [('key', (-1.2, -1.0, 1.4), 120), ('fill', (1.3, -0.6, 0.6), 45), ('rim', (0.2, 1.4, 1.1), 90)]
    for name, loc, power in lights:
        o = bpy.data.objects.get('light_' + name)
        if o is None:
            o = bpy.data.objects.new('light_' + name, bpy.data.lights.new('light_' + name, 'AREA')); sc.collection.objects.link(o)
        o.location = loc; o.data.energy = power; o.data.size = 0.8
        o.constraints.clear(); t = o.constraints.new('TRACK_TO'); t.target = tgt; t.track_axis = 'TRACK_NEGATIVE_Z'; t.up_axis = 'UP_Y'
    old = bpy.data.objects.get('Light')
    if old: old.hide_render = True
    return cam

def shot(cam, label, loc):
    cam.location = loc
    stamp = datetime.datetime.now().strftime('%Y%m%d-%H%M')
    path = os.path.join(OUT, f'{stamp}_move-tool-{label}.png'); v = 2
    while os.path.exists(path):
        path = os.path.join(OUT, f'{stamp}_move-tool-{label}-v{v}.png'); v += 1
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    return path

try:
    os.makedirs(OUT, exist_ok=True)
    cam = studio()
    done = [shot(cam, 'hero-front', (-0.75, -0.95, 0.45)),
            shot(cam, 'side-right', (1.05, -0.12, 0.10)),
            shot(cam, 'rear-top', (0.62, 0.72, 0.70))]
    ok = all(os.path.getsize(p) > 20000 for p in done)
    assert ok, 'a render is suspiciously small: ' + ', '.join(f'{p}={os.path.getsize(p)}' for p in done)
    result = {'renders': done}
    print('AGENT_OK render_move_tool ' + ' | '.join(done))
except Exception as e:
    import traceback; traceback.print_exc()
    print(f'AGENT_FAIL render_move_tool {type(e).__name__}: {e}')
    raise
