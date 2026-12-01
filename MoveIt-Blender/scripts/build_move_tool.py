"""MoveIt: builds the move tool (D-012 / D-013) in the open .blend, in the 'Model' collection.
Original design: bronze-plated body, tin emitter head + top bar + rivets, fine-wood core and lever, leather-wrapped grip.
Units: 1 BU = 1 m. Origin = middle of the grip (held item). The tool points along -Y (GunPowdered convention). Z up.
Run (Blender MCP or Text editor): exec(open(r'E:/Projects/Valheim/MoveIt/MoveIt-Blender/scripts/build_move_tool.py').read())
Idempotent: removes the objects it made before (everything in 'Model'). Ends with AGENT_OK / AGENT_FAIL on stdout."""
import bpy, bmesh, math
from mathutils import Vector, Euler

COL = 'Model'

def col():
    c = bpy.data.collections.get(COL)
    if c is None:
        c = bpy.data.collections.new(COL); bpy.context.scene.collection.children.link(c)
    return c

def clear():
    for o in list(col().objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes):
        if m.users == 0: bpy.data.meshes.remove(m)
    for cu in list(bpy.data.curves):
        if cu.users == 0: bpy.data.curves.remove(cu)

def mat(name, rgb, metal, rough, emit=None, wood=False, leather=False):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree; nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputMaterial'); bsdf = nt.nodes.new('ShaderNodeBsdfPrincipled')
    nt.links.new(bsdf.outputs['BSDF'], out.inputs['Surface'])
    bsdf.inputs['Base Color'].default_value = (*rgb, 1)
    bsdf.inputs['Metallic'].default_value = metal
    bsdf.inputs['Roughness'].default_value = rough
    if emit:
        bsdf.inputs['Emission Color'].default_value = (*emit, 1)
        bsdf.inputs['Emission Strength'].default_value = 2.5
    if wood or leather:
        # procedural grain only for the preview renders; the game texture is painted later
        tex = nt.nodes.new('ShaderNodeTexWave' if wood else 'ShaderNodeTexNoise')
        coord = nt.nodes.new('ShaderNodeTexCoord'); nt.links.new(coord.outputs['Object'], tex.inputs['Vector'])
        if wood:
            tex.wave_type = 'BANDS'; tex.bands_direction = 'Y'
            tex.inputs['Scale'].default_value = 18.0; tex.inputs['Distortion'].default_value = 6.0
        else:
            tex.inputs['Scale'].default_value = 120.0
        ramp = nt.nodes.new('ShaderNodeValToRGB')
        ramp.color_ramp.elements[0].color = (*[c * 0.6 for c in rgb], 1)
        ramp.color_ramp.elements[1].color = (*rgb, 1)
        nt.links.new(tex.outputs['Fac'], ramp.inputs['Fac']); nt.links.new(ramp.outputs['Color'], bsdf.inputs['Base Color'])
    return m

def link(o, m=None, parent=None):
    col().objects.link(o)
    if m: o.data.materials.append(m)
    if parent: o.parent = parent
    return o

def box(name, size, loc, m, parent, bevel=0.006, rot=(0, 0, 0)):
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    bm.to_mesh(me); bm.free()
    o = link(bpy.data.objects.new(name, me), m, parent)
    o.location = loc; o.rotation_euler = Euler(rot)
    if bevel:
        b = o.modifiers.new('bevel', 'BEVEL'); b.width = bevel; b.segments = 2; b.limit_method = 'ANGLE'
    return o

def cyl(name, r, depth, loc, m, parent, rot=(0, 0, 0), seg=10, r2=None):
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r if r2 is None else r2, depth=depth)
    bm.to_mesh(me); bm.free()
    o = link(bpy.data.objects.new(name, me), m, parent)
    o.location = loc; o.rotation_euler = Euler(rot)
    return o

def ring(name, R, r, loc, m, parent, rot=(0, 0, 0)):
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    seg, ss = 16, 6
    rings = []
    for i in range(seg):
        a = 2 * math.pi * i / seg; row = []
        for j in range(ss):
            b = 2 * math.pi * j / ss
            row.append(bm.verts.new(((R + r * math.cos(b)) * math.cos(a), (R + r * math.cos(b)) * math.sin(a), r * math.sin(b))))
        rings.append(row)
    for i in range(seg):
        for j in range(ss):
            bm.faces.new((rings[i][j], rings[(i + 1) % seg][j], rings[(i + 1) % seg][(j + 1) % ss], rings[i][(j + 1) % ss]))
    bm.to_mesh(me); bm.free()
    o = link(bpy.data.objects.new(name, me), m, parent)
    o.location = loc; o.rotation_euler = Euler(rot)
    return o

def bar(name, pts, radius, m, parent):
    cu = bpy.data.curves.new(name, 'CURVE'); cu.dimensions = '3D'
    cu.bevel_depth = radius; cu.bevel_resolution = 2; cu.resolution_u = 6
    sp = cu.splines.new('BEZIER'); sp.bezier_points.add(len(pts) - 1)
    for bp, p in zip(sp.bezier_points, pts):
        bp.co = p; bp.handle_left_type = bp.handle_right_type = 'AUTO'
    o = link(bpy.data.objects.new(name, cu), m, parent)
    return o

def strap(name, pts, width, thick, m, parent, seg=24):
    """Flat leather band along a Bezier-like path in the YZ plane (width along X): quad strip with thickness."""
    def bez(t):
        n = len(pts) - 1; c = [Vector(p) for p in pts]
        while len(c) > 1:
            c = [c[i].lerp(c[i + 1], t) for i in range(len(c) - 1)]
        return c[0]
    me = bpy.data.meshes.new(name); bm = bmesh.new(); rows = []
    for i in range(seg + 1):
        t = i / seg; p = bez(t); d = (bez(min(1, t + 0.01)) - bez(max(0, t - 0.01))).normalized()
        nrm = Vector((0, -d.z, d.y))                     # in-plane normal (YZ), thickness direction
        rows.append([bm.verts.new(p + Vector((sx * width / 2, 0, 0)) + nrm * sn * thick / 2) for sx, sn in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
    for a, b in zip(rows, rows[1:]):
        for k in range(4):
            bm.faces.new((a[k], a[(k + 1) % 4], b[(k + 1) % 4], b[k]))
    bm.faces.new(rows[0][::-1]); bm.faces.new(rows[-1])
    bm.normal_update(); bm.to_mesh(me); bm.free()
    return link(bpy.data.objects.new(name, me), m, parent)

def build():
    clear()
    bronze = mat('mt_bronze', (0.80, 0.50, 0.20), 0.85, 0.30)
    tin = mat('mt_tin', (0.62, 0.63, 0.65), 0.85, 0.42)
    wood = mat('mt_finewood', (0.17, 0.07, 0.028), 0.0, 0.60, wood=True)
    leather = mat('mt_leather', (0.075, 0.037, 0.017), 0.0, 0.80, leather=True)
    glow = mat('mt_core_glow', (0.02, 0.10, 0.20), 0.0, 0.3, emit=(0.10, 0.55, 1.0))

    root = bpy.data.objects.new('move_tool', None); link(root); root.empty_display_size = 0.05

    tilt = math.radians(-14)                               # grip top leans forward (-Y)
    # grip: fine-wood core wrapped in leather, ridges every 2.2 cm, tin pommel
    cyl('grip_leather', 0.024, 0.15, (0, 0, 0), leather, root, rot=(tilt, 0, 0), seg=8)
    for k in range(6):
        z = -0.055 + k * 0.022
        p = Vector((0, 0, z)); p.rotate(Euler((tilt, 0, 0)))
        ring(f'grip_wrap_{k}', 0.0245, 0.0045, p, leather, root, rot=(tilt, 0, 0))
    pb = Vector((0, 0, -0.082)); pb.rotate(Euler((tilt, 0, 0)))
    cyl('pommel_tin', 0.029, 0.018, pb, tin, root, rot=(tilt, 0, 0), seg=10)

    # body: fine-wood core, bronze side plates, bronze top plate, tin rivets
    zc = 0.115
    box('body_finewood', (0.085, 0.42, 0.10), (0, -0.11, zc), wood, root, bevel=0.012)
    for sx in (-1, 1):
        box(f'plate_bronze_{"l" if sx < 0 else "r"}', (0.008, 0.33, 0.082), (sx * 0.046, -0.12, zc), bronze, root, bevel=0.004)
        for (y, z) in ((0.03, zc + 0.03), (0.03, zc - 0.03), (-0.12, zc + 0.03), (-0.12, zc - 0.03), (-0.27, zc + 0.03), (-0.27, zc - 0.03)):
            cyl(f'rivet_{sx}_{y:+.2f}_{z:.2f}', 0.0065, 0.006, (sx * 0.051, y, z), tin, root, rot=(0, math.radians(90), 0), seg=8)
        box(f'strap_tin_{"l" if sx < 0 else "r"}', (0.004, 0.012, 0.09), (sx * 0.0515, -0.20, zc), tin, root, bevel=0.0)
    box('plate_bronze_top', (0.070, 0.26, 0.012), (0, -0.13, zc + 0.056), bronze, root, bevel=0.004)
    box('vent_tin', (0.05, 0.05, 0.006), (0, -0.05, zc + 0.064), tin, root, bevel=0.002)
    box('stock_finewood', (0.07, 0.07, 0.085), (0, 0.11, zc - 0.005), wood, root, bevel=0.012)
    box('stock_cap_bronze', (0.074, 0.012, 0.089), (0, 0.148, zc - 0.005), bronze, root, bevel=0.003)

    # emitter head: tin drum, bronze collar ring, glowing core, four tin prongs
    yh = -0.355
    cyl('head_tin', 0.066, 0.075, (0, yh, zc), tin, root, rot=(math.radians(90), 0, 0), seg=12)
    ring('head_collar_bronze', 0.066, 0.009, (0, yh + 0.03, zc), bronze, root, rot=(math.radians(90), 0, 0))
    ring('head_lip_bronze', 0.052, 0.008, (0, yh - 0.04, zc), bronze, root, rot=(math.radians(90), 0, 0))
    cyl('head_core_glow', 0.036, 0.01, (0, yh - 0.038, zc), glow, root, rot=(math.radians(90), 0, 0), seg=12)
    for a in range(4):
        ang = math.radians(45 + 90 * a)
        box(f'prong_tin_{a}', (0.012, 0.045, 0.012), (0.058 * math.cos(ang), yh - 0.055, zc + 0.058 * math.sin(ang)), tin, root, bevel=0.002,
            rot=(0, ang, 0))

    # leather carry strap (D-015): from a tin D-ring on the stock over the body to a tin D-ring on the body behind the head;
    # each ring sits in a riveted tin plate on the wood, so the strap is fastened to the body at both ends
    rear, front = Vector((0, 0.105, zc + 0.058)), Vector((0, -0.285, zc + 0.068))
    strap('strap_leather', [rear, Vector((0, 0.09, zc + 0.16)), Vector((0, -0.25, zc + 0.17)), front], 0.026, 0.006, leather, root)
    for tag, pos, plate_z in (('rear', rear, zc + 0.0375), ('front', front, zc + 0.05)):
        ring(f'strap_ring_tin_{tag}', 0.014, 0.0035, (0, pos.y, pos.z - 0.008), tin, root, rot=(0, math.radians(90), 0))
        box(f'strap_plate_tin_{tag}', (0.034, 0.030, 0.004), (0, pos.y, plate_z + 0.002), tin, root, bevel=0.001)
        for sx in (-1, 1):
            cyl(f'strap_rivet_tin_{tag}_{sx}', 0.004, 0.004, (sx * 0.011, pos.y, plate_z + 0.005), tin, root, seg=6)

    # lever: fine wood, hinged under the body in front of the grip, tin pin
    pivot = (0, -0.075, zc - 0.052)
    lever = box('lever_finewood', (0.022, 0.028, 0.15), (0, -0.115, zc - 0.115), wood, root, bevel=0.005, rot=(math.radians(-22), 0, 0))
    cyl('lever_pin_tin', 0.008, 0.034, pivot, tin, root, rot=(0, math.radians(90), 0), seg=8)
    return root

def tris():
    dg = bpy.context.evaluated_depsgraph_get(); n = 0
    for o in col().objects:
        if o.type in ('MESH', 'CURVE'):
            me = o.evaluated_get(dg).to_mesh()
            n += sum(len(p.vertices) - 2 for p in me.polygons)
            o.evaluated_get(dg).to_mesh_clear()
    return n

try:
    r = build()
    count = len(col().objects); t = tris()
    assert count > 30 and t > 300, f"too little geometry: {count} objects, {t} tris"
    result = {"objects": count, "tris": t}
    print(f"AGENT_OK build_move_tool objects={count} tris={t}")
except Exception as e:
    import traceback; traceback.print_exc()
    print(f"AGENT_FAIL build_move_tool {type(e).__name__}: {e}")
    raise
