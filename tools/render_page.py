# Blender-Skript: Bilder fuer GitHub und Thunderstore aus den echten Modellen.
# Aufruf: blender -b --factory-startup -P tools/render_page.py -- <szene> <ziel.png> [samples]
# Szenen: hives, herbs, mill, garden
import bpy, sys, os, math, random, time
T0 = time.time()
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
scene_name, out = args[0], args[1]
samples = int(args[2]) if len(args) > 2 else 64
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets", "models")

# Reihenfolge wie im Spiel (Biome), Hoehe in Metern
HIVES = [("HH_HiveLog", 1.3), ("HH_HiveMoss", 0.9), ("HH_HiveStone", 0.8), ("HH_HiveSkep", 1.6),
         ("HH_HiveWall", 1.5), ("HH_HiveCharred", 1.4), ("HH_HivePeat", 0.9)]
HERBS = [("HH_PlantWildGarlic", 0.45), ("HH_PlantJuniper", 0.86), ("HH_PlantBogMyrtle", 0.8), ("HH_PlantSamphire", 0.38),
         ("HH_PlantAngelica", 1.2), ("HH_PlantMustard", 0.83), ("HH_PlantIcelandMoss", 0.23), ("HH_PlantFireweed", 1.0),
         ("HH_PlantScurvyGrass", 0.32)]

random.seed(7)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene


def load(folder, name, height, rot):
    """Laedt ein Modell, dreht die Vorderseite nach -Y, Drehpunkt unten mittig. Gibt (Objekt, Breite) zurueck."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(ROOT, folder, name + ".glb"))
    new = [o for o in bpy.data.objects if o not in before]
    obj = [o for o in new if o.type == 'MESH'][0]
    me = obj.data
    me.transform(obj.matrix_world)
    obj.parent = None
    for o in new:
        if o != obj:
            bpy.data.objects.remove(o)
    from mathutils import Matrix
    obj.matrix_world = Matrix.Identity(4)
    obj.rotation_mode = 'XYZ'
    me.transform(Matrix.Rotation(math.radians(rot), 4, 'Z'))
    c = [[v.co[i] for v in me.vertices] for i in range(3)]
    s = height / (max(c[2]) - min(c[2]))
    me.transform(Matrix.Scale(s, 4) @ Matrix.Translation((-(min(c[0]) + max(c[0])) / 2, -(min(c[1]) + max(c[1])) / 2, -min(c[2]))))
    return obj, (max(c[0]) - min(c[0])) * s


def mat(name, build):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    build(nt, next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'))
    return m


def soil(nt, b):
    n = nt.nodes.new('ShaderNodeTexNoise'); n.inputs['Scale'].default_value = 1.1; n.inputs['Detail'].default_value = 9
    r = nt.nodes.new('ShaderNodeValToRGB')
    r.color_ramp.elements[0].position = 0.38; r.color_ramp.elements[0].color = (0.050, 0.032, 0.016, 1)
    r.color_ramp.elements[1].position = 0.62; r.color_ramp.elements[1].color = (0.035, 0.055, 0.014, 1)
    t = nt.nodes.new('ShaderNodeTexCoord')
    nt.links.new(t.outputs['Object'], n.inputs['Vector'])
    nt.links.new(n.outputs['Fac' if 'Fac' in n.outputs else 0], r.inputs[0])
    nt.links.new(r.outputs[0], b.inputs['Base Color'])
    b.inputs["Roughness"].default_value = 0.95
    sx = nt.nodes.new("ShaderNodeSeparateXYZ"); mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs[1].default_value = 10; mr.inputs[2].default_value = 60; mr.inputs[4].default_value = 0.75
    nt.links.new(t.outputs["Object"], sx.inputs[0]); nt.links.new(sx.outputs["Y"], mr.inputs[0])
    b.inputs["Emission Color"].default_value = HAZE + (1,); nt.links.new(mr.outputs[0], b.inputs["Emission Strength"])  # Dunst in der Ferne
    n2 = nt.nodes.new('ShaderNodeTexNoise'); n2.inputs['Scale'].default_value = 14; n2.inputs['Detail'].default_value = 8
    bump = nt.nodes.new('ShaderNodeBump'); bump.inputs['Strength'].default_value = 0.8; bump.inputs['Distance'].default_value = 0.06
    nt.links.new(t.outputs['Object'], n2.inputs['Vector'])
    nt.links.new(n2.outputs[0], bump.inputs['Height'])
    nt.links.new(bump.outputs[0], b.inputs['Normal'])


def grass_mat(nt, b):
    info = nt.nodes.new('ShaderNodeObjectInfo')
    r = nt.nodes.new('ShaderNodeValToRGB')
    r.color_ramp.elements[0].color = (0.05, 0.10, 0.018, 1)
    r.color_ramp.elements[1].color = (0.20, 0.20, 0.045, 1)
    nt.links.new(info.outputs['Random'], r.inputs[0])
    nt.links.new(r.outputs[0], b.inputs['Base Color'])
    b.inputs['Roughness'].default_value = 0.7


def plain(col, rough=0.9):
    def f(nt, b):
        b.inputs['Base Color'].default_value = col + (1,)
        b.inputs['Roughness'].default_value = rough
    return f


def height_at(x, y):
    h = 0.05 * math.sin(x * 1.3 + 0.5) * math.cos(y * 1.1) + 0.02 * math.sin(x * 3.1 + y * 2.3)
    return h * 0.5


def ground():
    n, size = 220, 120.0
    verts, faces = [], []
    for j in range(n + 1):
        for i in range(n + 1):
            x = (i / n - 0.5) * size; y = (j / n) ** 2 * 130 - 10
            verts.append((x, y, height_at(x, y)))
    for j in range(n):
        for i in range(n):
            a = j * (n + 1) + i
            faces.append((a, a + 1, a + n + 2, a + n + 1))
    me = bpy.data.meshes.new("ground"); me.from_pydata(verts, [], faces)
    for p in me.polygons:
        p.use_smooth = True
    o = bpy.data.objects.new("ground", me); sc.collection.objects.link(o)
    me.materials.append(mat("soil", soil))


def grass(scale, count, blocked, yrange=(-5.5, 26)):
    gm = mat("grass", grass_mat)
    tufts = []
    for k in range(6):
        verts, faces = [], []
        for _ in range(26):
            a = random.uniform(0, math.tau); r = random.uniform(0, 0.10)
            bx, by = math.cos(a) * r, math.sin(a) * r
            h = random.uniform(0.10, 0.30); lean = random.uniform(0.03, 0.15)
            la = a + random.uniform(-0.6, 0.6); w = random.uniform(0.004, 0.009)
            px, py = -math.sin(la) * w, math.cos(la) * w
            base = len(verts)
            for t, ww in ((0, 1), (0.5, 0.8), (1, 0.1)):
                cx, cy = bx + math.cos(la) * lean * t * t, by + math.sin(la) * lean * t * t
                verts += [(cx - px * ww, cy - py * ww, h * t), (cx + px * ww, cy + py * ww, h * t)]
            faces += [(base, base + 1, base + 3, base + 2), (base + 2, base + 3, base + 5, base + 4)]
        me = bpy.data.meshes.new("tuft%d" % k); me.from_pydata(verts, [], faces); me.materials.append(gm)
        tufts.append(me)
    for _ in range(count):
        y = random.uniform(yrange[0], 1.5) if random.random() < 0.5 else 1.5 + (yrange[1] - 1.5) * random.random() ** 1.5
        x = random.uniform(-1, 1) * (6 + max(0, y) * 0.75) * 1.05
        if any((x - bx) ** 2 + (y - by) ** 2 < br * br for bx, by, br in blocked):
            continue
        if math.sin(x * 0.9 + 1.7) * math.cos(y * 1.2 + 0.4) < random.uniform(-1.1, 0.1):
            continue
        o = bpy.data.objects.new("g", random.choice(tufts))
        s = scale * random.uniform(0.6, 1.25)
        o.scale = (s, s, s); o.rotation_euler[2] = random.uniform(0, math.tau)
        o.location = (x, y, height_at(x, y) - 0.01)
        sc.collection.objects.link(o)


def cone(verts, faces, x, y, z, r1, r2, depth, n, jitter=False):
    base = len(verts)
    for k in range(n):
        a = math.tau * k / n + (random.uniform(-0.15, 0.15) if jitter else 0)
        rr = r1 * (random.uniform(0.75, 1.15) if jitter else 1)
        verts.append((x + math.cos(a) * rr, y + math.sin(a) * rr, z - (random.uniform(0, 0.5) if jitter else 0)))
    for k in range(n):
        a = math.tau * k / n
        verts.append((x + math.cos(a) * r2, y + math.sin(a) * r2, z + depth))
    for k in range(n):
        j = (k + 1) % n
        faces.append((base + k, base + j, base + n + j, base + n + k))


def mesh_object(name, verts, faces, material):
    me = bpy.data.meshes.new(name); me.from_pydata(verts, [], faces); me.materials.append(material)
    o = bpy.data.objects.new(name, me); sc.collection.objects.link(o)
    return o


def stones(count, blocked):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=1)
    ico = bpy.context.object; me = ico.data
    iv = [tuple(v.co) for v in me.vertices]; ifa = [tuple(p.vertices) for p in me.polygons]
    bpy.data.objects.remove(ico)
    verts, faces = [], []
    for _ in range(count):
        x, y = random.uniform(-8, 8), random.uniform(-2.0, 6)
        if any((x - bx) ** 2 + (y - by) ** 2 < br * br for bx, by, br in blocked):
            continue
        r = random.uniform(0.02, 0.09); base = len(verts); z = height_at(x, y)
        for v in iv:
            q = r * random.uniform(0.85, 1.12)
            verts.append((x + v[0] * q * 1.3, y + v[1] * q, z + v[2] * q * 0.6))
        faces += [tuple(base + i for i in f) for f in ifa]
    mesh_object("stones", verts, faces, mat("stone", plain((0.11, 0.11, 0.10))))


HAZE = (1.0, 0.54, 0.24)  # Morgendunst am Horizont


def glow(col):
    """Reine Farbe ohne Licht, fuer ferne Silhouetten."""
    def f(nt, b):
        b.inputs['Base Color'].default_value = (0, 0, 0, 1); b.inputs['Roughness'].default_value = 1
        b.inputs['Specular IOR Level'].default_value = 0
        b.inputs['Emission Color'].default_value = col + (1,); b.inputs['Emission Strength'].default_value = 1
    return f


def pines():
    near, far = (0.010, 0.048, 0.050), HAZE
    for layer, (y0, n, fade) in enumerate(((34, 46, 0.06), (46, 70, 0.22), (62, 100, 0.42), (84, 130, 0.62))):
        v, f = [], []
        for _ in range(n):
            y = y0 + random.uniform(-3, 3); x = random.uniform(-1, 1) * y * 0.75; h = random.uniform(4.5, 8.5) * (1 + layer * 0.18); z = -0.3
            cone(v, f, x, y, z, 0.16, 0.03, h, 6)
            levels = 13
            for k in range(levels):
                t = k / (levels - 1)
                cone(v, f, x, y, z + h * (0.10 + 0.82 * t), ((1 - t) * 0.21 + 0.015) * h, 0.02, h * 0.11, 12, True)
        col = tuple(a + (b - a) * fade for a, b in zip(near, far))
        mesh_object("pines%d" % layer, v, f, mat("pines%d" % layer, glow(col)))
    for d, hh, fade in ((150, 20, 0.70), (190, 34, 0.82)):  # Berge
        v, f, x, seed = [], [], -170.0, random.uniform(0, 9)
        while x < 170:
            top = hh * (0.45 + 0.3 * math.sin(x * 0.035 + seed) + 0.13 * math.sin(x * 0.11 + seed * 2) + 0.07 * math.sin(x * 0.31) + 0.03 * math.sin(x * 0.9))
            v += [(x, d, -5), (x, d, max(0.5, top))]
            x += 1.5
        f = [(i, i + 2, i + 3, i + 1) for i in range(0, len(v) - 3, 2)]
        mesh_object("berg%d" % d, v, f, mat("berg%d" % d, glow(tuple(a + (b - a) * fade for a, b in zip((0.10, 0.16, 0.25), far)))))


def bees(spots, size=0.011):
    bm = mat("bee", lambda nt, b: (b.inputs['Base Color'].__setattr__('default_value', (0.9, 0.5, 0.06, 1)),
                                   b.inputs['Emission Color'].__setattr__('default_value', (1.0, 0.55, 0.08, 1)),
                                   b.inputs['Emission Strength'].__setattr__('default_value', 1.2)))
    bpy.ops.mesh.primitive_uv_sphere_add(segments=10, ring_count=6, radius=size)
    base = bpy.context.object; base.data.materials.append(bm); me = base.data; bpy.data.objects.remove(base)
    for x, y, z in spots:
        for _ in range(13):
            o = bpy.data.objects.new("bee", me)
            o.location = (x + random.gauss(0, 0.30), y - abs(random.gauss(0.12, 0.25)), z + random.gauss(0.05, 0.22))
            o.scale = (1.5, 1, 1); o.rotation_euler[2] = random.uniform(0, 6)
            if o.location.z > 0.1:
                sc.collection.objects.link(o)


def light(sun=5.2, sky=0.9):
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; nt = w.node_tree
    bg = next(n for n in nt.nodes if n.type == 'BACKGROUND')
    tc = nt.nodes.new('ShaderNodeTexCoord'); sep = nt.nodes.new('ShaderNodeSeparateXYZ'); r = nt.nodes.new('ShaderNodeValToRGB')
    r.color_ramp.elements[0].position = 0.0; r.color_ramp.elements[0].color = (1.0, 0.58, 0.28, 1)
    r.color_ramp.elements[1].position = 0.32; r.color_ramp.elements[1].color = (0.16, 0.34, 0.55, 1)
    e = r.color_ramp.elements.new(0.11); e.color = (0.90, 0.66, 0.42, 1)
    nt.links.new(tc.outputs['Generated'], sep.inputs[0]); nt.links.new(sep.outputs['Z'], r.inputs[0]); nt.links.new(r.outputs[0], bg.inputs['Color'])
    bg.inputs['Strength'].default_value = sky
    l = bpy.data.lights.new("sun", 'SUN'); l.energy = sun; l.color = (1.0, 0.80, 0.56); l.angle = 0.03
    o = bpy.data.objects.new("sun", l); o.rotation_euler = (math.radians(50), 0, math.radians(-38)); sc.collection.objects.link(o)
    rim = bpy.data.lights.new("rim", 'SUN'); rim.energy = 1.6; rim.color = (0.65, 0.8, 1.0)
    o = bpy.data.objects.new("rim", rim); o.rotation_euler = (math.radians(-55), 0, math.radians(30)); sc.collection.objects.link(o)


def camera(loc, target, lens, focus, fstop, size):
    c = bpy.data.cameras.new("c"); o = bpy.data.objects.new("c", c); sc.collection.objects.link(o); sc.camera = o
    o.location = loc; o.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    c.lens = lens; c.dof.use_dof = True; c.dof.focus_distance = focus; c.dof.aperture_fstop = fstop
    sc.render.resolution_x, sc.render.resolution_y = size


def row(items, folder, rot, gap, arc=0.0, width_min=0.0):
    objs = [load(folder, n, h, rot) for n, h in items]
    total = sum(max(w, width_min) for _, w in objs) + gap * (len(objs) - 1)
    x, spots = -total / 2, []
    for i, ((o, w0), (_, h)) in enumerate(zip(objs, items)):
        w = max(w0, width_min)
        cx = x + w / 2
        y = arc * (abs(cx) / (total / 2)) ** 2 * -1
        o.location = (cx, y, height_at(cx, y) - 0.015)
        o.rotation_euler[2] = math.radians(-cx / (total / 2) * 14)  # leicht zur Kamera drehen
        spots.append((cx, y, w0, h))
        x += w + gap
    return spots, total


if scene_name == "hives":
    spots, total = row(HIVES, "hives", -90, 0.42, arc=0.5)
    blocked = [(x, y, w * 0.55 + 0.08) for x, y, w, h in spots] + [(x, y - 0.5, w * 0.4) for x, y, w, h in spots]
    ground(); stones(90, blocked); pines(); grass(0.62, 15000, blocked)
    bees([(x, y - w * 0.5, h * 0.55) for x, y, w, h in spots])
    light()
    camera((0, -10.2, 1.25), (0, 0, 0.88), 36 * 10.0 / (total + 1.0), 10.0, 1.6, (2400, 860))
elif scene_name == "herbs":
    spots, total = row(HERBS, "herbs", -90, 0.16, arc=0.25, width_min=0.42)
    blocked = [(x, y, w * 0.5 + 0.05) for x, y, w, h in spots] + [(x, y - 0.3, w * 0.5 + 0.05) for x, y, w, h in spots] + [(x, y - 0.7, w * 0.5) for x, y, w, h in spots]
    ground(); stones(70, blocked); pines(); grass(0.42, 12000, blocked, (-3.2, 22))
    light()
    camera((0, -7.4, 0.95), (0, 0, 0.62), 36 * 7.3 / (total + 0.7), 7.3, 1.4, (2400, 860))
elif scene_name == "mill":
    o, w = load("mill", "HH_SpiceMill", 0.8, 0)
    o.rotation_euler[2] = math.radians(-24); o.location = (0.0, 0, height_at(0, 0) - 0.01)
    extra = []
    for n, h, x, y in (("HH_PlantWildGarlic", 0.45, -1.05, 0.35), ("HH_PlantJuniper", 0.86, 1.3, 0.9), ("HH_PlantFireweed", 1.0, -1.7, 1.3), ("HH_PlantMustard", 0.83, 1.95, 0.5)):
        p, pw = load("herbs", n, h, -90); p.location = (x, y, height_at(x, y) - 0.01); extra.append((x, y, pw * 0.45))
    blocked = [(0, 0, w * 0.6 + 0.1), (0, -0.6, w * 0.6)] + extra
    ground(); stones(50, blocked); pines(); grass(0.5, 12000, blocked, (-3.2, 22))
    light()
    camera((0.15, -3.6, 0.85), (0.1, 0, 0.5), 46, 3.6, 1.4, (1600, 900))
elif scene_name == "garden":
    blocked = []
    def put(folder, n, h, x, y, rot, turn):
        o, w = load(folder, n, h, rot); o.location = (x, y, height_at(x, y) - 0.015); o.rotation_euler[2] = math.radians(turn)
        blocked.append((x, y, w * 0.5)); blocked.append((x, y - 0.35, w * 0.35))
        return x, y, w, h
    # links frei fuer das Logo
    hv = [put("hives", "HH_HiveSkep", 1.6, 1.15, 0.5, -90, 10), put("hives", "HH_HiveWall", 1.5, 3.0, 0.9, -90, -6),
          put("hives", "HH_HiveLog", 1.3, 4.75, 0.45, -90, -16), put("hives", "HH_HiveMoss", 0.9, -0.2, 1.5, -90, 12)]
    for n, h, spots_ in (("HH_PlantWildGarlic", 0.45, ((0.35, -1.0), (0.95, -1.35), (-0.35, -0.65))), ("HH_PlantMustard", 0.83, ((2.0, -0.55), (2.5, -0.95))),
                         ("HH_PlantFireweed", 1.0, ((4.0, -0.75), (5.4, -0.3))), ("HH_PlantSamphire", 0.38, ((1.75, -1.5), (3.15, -1.5))),
                         ("HH_PlantAngelica", 1.2, ((3.85, 0.75),)), ("HH_PlantIcelandMoss", 0.23, ((2.4, -1.75), (4.6, -1.45))), ("HH_PlantJuniper", 0.86, ((-1.35, 0.9),)),
                         ("HH_PlantScurvyGrass", 0.32, ((1.45, -0.75), (3.6, -1.6)))):
        for k, (x, y) in enumerate(spots_):
            put("herbs", n, h * random.uniform(0.92, 1.08), x, y, -90, random.uniform(-60, 60))
    ground(); stones(80, blocked); pines(); grass(0.5, 15000, blocked, (-4.0, 24))
    bees([(x, y - 0.5, h * 0.55) for x, y, w, h in hv]); bees([(x, y - 0.5, h * 0.8) for x, y, w, h in hv])
    light()
    camera((0.9, -8.2, 1.2), (0.9, 0, 0.95), 36 * 8.2 / 9.6, 8.0, 1.6, (2400, 1000))

print("SPOTS", [(round(x, 3), round(w, 2), h) for x, y, w, h in spots] if scene_name in ("hives", "herbs") else "")
from bpy_extras.object_utils import world_to_camera_view
bpy.context.view_layer.update()
if scene_name in ("hives", "herbs"):
    print("PIXEL", [round(world_to_camera_view(sc, sc.camera, Vector((x, y, 0)))[0] * sc.render.resolution_x) for x, y, w, h in spots])

print("SZENE fertig nach %.1f s" % (time.time() - T0), flush=True)
sc.render.engine = 'CYCLES'
p = bpy.context.preferences.addons['cycles'].preferences
p.compute_device_type = 'OPTIX'; p.get_devices()
for d in p.devices:
    d.use = d.type == 'OPTIX'
sc.cycles.device = 'GPU'; sc.cycles.samples = samples; sc.cycles.use_denoising = True
sc.cycles.max_bounces = 5; sc.cycles.volume_bounces = 0
if len(args) > 3:
    sc.render.resolution_percentage = int(args[3])
sc.view_settings.view_transform = 'AgX'; sc.view_settings.look = 'AgX - Punchy'; sc.view_settings.exposure = 0.45
sc.render.image_settings.file_format = 'PNG'
sc.render.filepath = os.path.abspath(out)
bpy.ops.render.render(write_still=True)
print("FERTIG", out)
