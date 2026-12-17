# Blender-Skript: GLB aus Tripo -> Spielformat fuer Herbs & Hives.
# Aufruf: blender -b --factory-startup -P tools/export_hives.py -- <glb-ordner> <ziel-ordner>
# Je Modell: <Name>.hhm (Mesh), <Name>_c.jpg (Farbe), <Name>_n.jpg (Normal-Map, OpenGL).
# Kraeuter (HH_Plant...): gleiche Schritte, Textur 512.
# Dreht den Eingang (+X bei Tripo) nach vorne, skaliert auf die Hoehe aus HEIGHTS,
# Drehpunkt unten mittig, wandelt in Unity-Achsen (Y oben, linkshaendig).
import bpy, sys, os, glob, math, struct
import numpy as np

HEIGHTS = {  # Hoehe im Spiel in Metern (KONZEPT_GEWUERZMOD.md, Optik und Assets)
    "HH_HiveLog": 1.3, "HH_HiveMoss": 0.9, "HH_HiveStone": 0.8, "HH_HiveSkep": 1.6,
    "HH_HiveWall": 1.5, "HH_HiveCharred": 1.4, "HH_HivePeat": 0.9,
    # Kraeuter: so gross, dass Hoehe UND Breite aus BILD_PROMPTS_KRAEUTER.md mindestens erreicht werden
    "HH_PlantWildGarlic": 0.45, "HH_PlantJuniper": 0.86, "HH_PlantBogMyrtle": 0.8, "HH_PlantSamphire": 0.38,
    "HH_PlantAngelica": 1.2, "HH_PlantMustard": 0.83, "HH_PlantIcelandMoss": 0.23, "HH_PlantFireweed": 1.0,
    "HH_PlantScurvyGrass": 0.32,
    "HH_SpiceMill": 0.8,
}
TEX, TEX_PLANT = 1024, 512
ENTRANCE_ROT_Z = -90.0  # +X -> -Y (Blender vorne) -> Unity -Z
ROT_Z = {"HH_SpiceMill": 0.0}  # Ausnahmen: Vorderseite zeigt im GLB schon nach -Y
# Helle Flaechen (Schnee, Stroh, Lehm, Engelwurz-Blueten) ueberstrahlen im Spiel in der Sonne: ab KNEE nur noch SLOPE der Helligkeit.
# Gemessen an der Umgebung (RADIUS Pixel), damit feine Struktur und Loecher ihren Kontrast behalten
SOFTEN = {"HH_HivePeat", "HH_HiveSkep", "HH_HiveWall", "HH_HiveStone", "HH_PlantAngelica"}
KNEE, SLOPE, RADIUS = 0.3, 0.3, 12

args = sys.argv[sys.argv.index("--") + 1:]
src, out = args[0], args[1]
os.makedirs(out, exist_ok=True)


def blur(a, r):
    for axis in (0, 1):
        pad = [(0, 0), (0, 0)]
        pad[axis] = (r + 1, r)
        c = np.cumsum(np.pad(a, pad, mode='edge'), axis=axis, dtype=np.float64)
        n = a.shape[axis]
        a = (np.take(c, range(2 * r + 1, n + 2 * r + 1), axis) - np.take(c, range(0, n), axis)) / (2 * r + 1)
    return a


def soften(img):
    img.scale(TEX, TEX)
    px = np.empty(len(img.pixels), dtype=np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(TEX, TEX, 4)
    area = blur(blur(px[:, :, :3].max(axis=2), RADIUS), RADIUS)
    new = np.where(area > KNEE, KNEE + (area - KNEE) * SLOPE, area)
    px[:, :, :3] *= (new / np.maximum(area, 1e-4))[:, :, None]
    img.pixels.foreach_set(px.ravel())
    img.update()


def save_jpg(img, path, quality):
    size = TEX_PLANT if "HH_Plant" in path else TEX
    img.scale(size, size)
    sc = bpy.context.scene
    sc.view_settings.view_transform = 'Standard'  # sonst AgX: Farben dunkler als im Original
    s = sc.render.image_settings
    s.file_format = 'JPEG'
    s.quality = quality
    s.color_mode = 'RGB'
    img.save_render(path, scene=sc)


for f in sorted(glob.glob(os.path.join(src, "*.glb"))):
    name = os.path.splitext(os.path.basename(f))[0]
    if name not in HEIGHTS:
        print("SKIP", name)
        continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=f)
    obj = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]
    me = obj.data
    me.transform(obj.matrix_world)
    obj.matrix_world.identity()

    xs = [v.co.x for v in me.vertices]; ys = [v.co.y for v in me.vertices]; zs = [v.co.z for v in me.vertices]
    cx, cy, z0 = (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, min(zs)
    scale = HEIGHTS[name] / (max(zs) - z0)
    a = math.radians(ROT_Z.get(name, ENTRANCE_ROT_Z))
    ca, sa = math.cos(a), math.sin(a)

    def conv(x, y, z, translate=True):
        if translate:
            x, y, z = (x - cx) * scale, (y - cy) * scale, (z - z0) * scale
        rx, ry = x * ca - y * sa, x * sa + y * ca
        return (rx, z, ry)  # Unity: x=bx, y=bz, z=by

    me.calc_loop_triangles()
    uvl = me.uv_layers.active.data
    cn = me.corner_normals
    verts, index, lookup = [], [], {}
    for tri in me.loop_triangles:
        ids = []
        for li in tri.loops:
            vi = me.loops[li].vertex_index
            p = me.vertices[vi].co
            n = cn[li].vector
            uv = uvl[li].uv
            key = (vi, round(n.x, 4), round(n.y, 4), round(n.z, 4), round(uv.x, 5), round(uv.y, 5))
            k = lookup.get(key)
            if k is None:
                k = len(verts)
                lookup[key] = k
                verts.append(conv(p.x, p.y, p.z) + conv(n.x, n.y, n.z, False) + (uv.x, uv.y))
            ids.append(k)
        # Spiegelung durch Achsentausch -> Drehsinn umkehren
        index += [ids[0], ids[2], ids[1]]

    with open(os.path.join(out, name + ".hhm"), "wb") as fh:
        fh.write(b"HHM1")
        fh.write(struct.pack("<ii", len(verts), len(index)))
        for v in verts:
            fh.write(struct.pack("<8f", *v))
        fh.write(struct.pack("<%di" % len(index), *index))

    # Probe: Flaechenrichtung (Unity: im Uhrzeigersinn = vorne) muss zur Normale passen
    good = 0
    for i in range(0, len(index), 3):
        a3, b3, c3 = (verts[k] for k in index[i:i + 3])
        u = [b3[j] - a3[j] for j in range(3)]; w = [c3[j] - a3[j] for j in range(3)]
        g = (u[1] * w[2] - u[2] * w[1], u[2] * w[0] - u[0] * w[2], u[0] * w[1] - u[1] * w[0])
        good += sum(g[j] * (a3[3 + j] + b3[3 + j] + c3[3 + j]) for j in range(3)) > 0
    size = [round(max(v[j] for v in verts) - min(v[j] for v in verts), 2) for j in range(3)]

    color = normal = None
    for m in me.materials:
        for n in m.node_tree.nodes:
            if n.type == 'TEX_IMAGE' and n.image:
                tgt = [l.to_node.type for l in n.outputs[0].links]
                if 'BSDF_PRINCIPLED' in tgt:
                    color = n.image
                elif 'NORMAL_MAP' in tgt:
                    normal = n.image
    if normal is not None:
        normal.colorspace_settings.name = 'Non-Color'
    if name in SOFTEN:
        soften(color)
    save_jpg(color, os.path.join(out, name + "_c.jpg"), 88)
    if normal is not None:
        save_jpg(normal, os.path.join(out, name + "_n.jpg"), 92)
    print("OK", name, "verts", len(verts), "tris", len(index) // 3, "Groesse x/y/z", size, "Flaechen richtig %d%%" % (300 * good / len(index)))
