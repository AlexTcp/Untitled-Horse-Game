"""Look at built models side by side under morning light (Blender 4.0, off-screen).

blender --background --factory-startup --python tools/blender/env/look.py -- OUT_DIR
    --place "gate_stall -1.05 0 0; gate_stall 0 0 0; gate_end 0.525 0 0; gate_end -0.525 0 0 180 flip"
    --view "front: 3 1.7 6 > 0 1.5 0 @40" [--view ...]
    [--size 960x540] [--ground turf|dirt|none] [--sun AZIMUTH ELEVATION] [--turn "DoorL 54; DoorR -54"] [--clay]

Everything is in the game's axes and metres, as in envkit.py. A placement is: model x y z [turn about y] [flip].
`flip` mirrors in x, the way the game uses one end piece for both ends. Writes OUT_DIR/<view>.png.
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import envkit as k


def arguments():
    argv = sys.argv[sys.argv.index("--") + 1:]
    options = {"out": argv[0], "place": "", "view": [], "size": "960x540", "ground": "turf", "sun": (38.0, 32.0),
               "turn": "", "clay": False}
    i = 1
    while i < len(argv):
        name = argv[i][2:]
        if name == "clay":
            options["clay"] = True
        elif name == "sun":
            options["sun"] = (float(argv[i + 1]), float(argv[i + 2]))
            i += 2
        elif name == "view":
            options["view"].append(argv[i + 1])
            i += 1
        else:
            options[name] = argv[i + 1]
            i += 1
        i += 1
    return options


def place(text, turns):
    for item in filter(None, (t.strip() for t in text.split(";"))):
        words = item.split()
        flip = "flip" in words
        words = [w for w in words if w != "flip"]
        name, (x, y, z) = words[0], [float(w) for w in words[1:4]]
        turn = float(words[4]) if len(words) > 4 else 0.0
        before = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=os.path.join(k.OUT, name + ".glb"))
        new = [o for o in bpy.data.objects if o not in before]
        move = Matrix.Translation(k.to_blender((x, y, z))) @ Matrix.Rotation(math.radians(turn), 4, "Z")
        move = move @ Matrix.Diagonal((-1 if flip else 1, 1, 1, 1))
        for o in new:
            if o.parent is None:
                angle = turns.get(o.name.split(".")[0], 0.0)
                o.matrix_world = move @ o.matrix_world @ Matrix.Rotation(math.radians(angle), 4, "Z")


def main():
    options = arguments()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    turns = {t.split()[0]: float(t.split()[1]) for t in options["turn"].split(";") if t.strip()}
    place(options["place"], turns)
    for m in bpy.data.materials:
        m.use_backface_culling = True

    if options["ground"] != "none":
        colour = {"turf": "#7FA35A", "dirt": "#A47C56"}[options["ground"]]
        mesh = bpy.data.meshes.new("Ground")
        mesh.from_pydata([(-300, -300, -0.004), (300, -300, -0.004), (300, 300, -0.004), (-300, 300, -0.004)], [], [(0, 1, 2, 3)])
        ground = bpy.data.materials.new("Ground")
        ground.use_nodes = True
        shader = ground.node_tree.nodes["Principled BSDF"]
        shader.inputs["Base Color"].default_value = (*[k.linear(c) for c in k.rgb(colour)], 1)
        shader.inputs["Roughness"].default_value = 1.0
        mesh.materials.append(ground)
        scene.collection.objects.link(bpy.data.objects.new("Ground", mesh))

    azimuth, height = (math.radians(a) for a in options["sun"])
    towards = Vector((math.cos(height) * math.sin(azimuth), math.sin(height), math.cos(height) * math.cos(azimuth)))
    lamp = bpy.data.lights.new("Sun", "SUN")
    lamp.energy, lamp.color, lamp.angle = 3.6, (1.0, 0.88, 0.70), math.radians(1.5)
    sun = bpy.data.objects.new("Sun", lamp)
    sun.rotation_euler = k.to_blender(towards).to_track_quat("Z", "Y").to_euler()
    scene.collection.objects.link(sun)
    world = bpy.data.worlds.new("Sky")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (*[k.linear(c) for c in k.rgb("#A9C9D8")], 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.85

    width, height = (int(v) for v in options["size"].split("x"))
    scene.render.resolution_x, scene.render.resolution_y = width, height
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "Standard"
    if options["clay"]:
        scene.render.engine = "BLENDER_WORKBENCH"
        shading = scene.display.shading
        shading.light, shading.color_type = "STUDIO", "SINGLE"
        shading.single_color = (0.75, 0.74, 0.72)
        shading.show_cavity, shading.cavity_type, shading.show_backface_culling = True, "BOTH", True
    else:
        scene.render.engine = "BLENDER_EEVEE"
        scene.eevee.taa_render_samples = 32
        scene.eevee.use_soft_shadows = True
        scene.eevee.shadow_cascade_size = "4096"
        lamp.shadow_cascade_max_distance = 120
        lamp.use_contact_shadow = True
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    camera.data.clip_end = 2000
    scene.collection.objects.link(camera)
    scene.camera = camera
    os.makedirs(options["out"], exist_ok=True)
    for text in options["view"]:
        name, rest = text.split(":")
        eye, rest = rest.split(">")
        target, _, fov = rest.partition("@")
        eye, target = (k.to_blender([float(v) for v in t.split()]) for t in (eye, target))
        camera.data.sensor_fit = "VERTICAL"
        camera.data.angle = math.radians(float(fov or 40))
        camera.location = eye
        camera.rotation_euler = (target - eye).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(os.path.abspath(options["out"]), name.strip() + ".png")
        bpy.ops.render.render(write_still=True)
    print("LOOK_OK")


main()
