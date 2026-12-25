"""Blender side shared by the builds: meshes, skeletons, actions and the .glb export (Blender 4.0)."""
import bpy
import numpy as np
from mathutils import Matrix, Vector


def empty():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.render.fps = 30
    s.unit_settings.system = 'METRIC'


def material(name, colour, rough=.6):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = (*colour, 1)
    b.inputs['Roughness'].default_value = rough
    m.diffuse_color = (*colour, 1)
    return m


def mesh(name, v, f, normals, materials, which=None, uvs=(), colour=None):
    """A mesh object. `uvs`: per corner (faces, 3, 2), written so that glTF gets them as given (its v runs down)."""
    me = bpy.data.meshes.new(name)
    v, f = np.asarray(v, float), np.asarray(f, int)
    me.vertices.add(len(v))
    me.vertices.foreach_set('co', v.ravel())
    me.loops.add(len(f) * 3)
    me.loops.foreach_set('vertex_index', f.ravel())
    me.polygons.add(len(f))
    me.polygons.foreach_set('loop_start', np.arange(len(f)) * 3)
    me.polygons.foreach_set('use_smooth', np.ones(len(f), bool))
    for m in materials:
        me.materials.append(m)
    if which is not None:
        me.polygons.foreach_set('material_index', np.asarray(which, int))
    for i, uv in enumerate(uvs):
        layer = me.uv_layers.new(name='UVMap' if i == 0 else 'UVMap%d' % i, do_init=False)
        u = np.array(uv, float).reshape(-1, 2)
        u[:, 1] = 1 - u[:, 1]
        layer.data.foreach_set('uv', u.ravel())
    me.update(calc_edges=True)
    if colour is not None:
        a = me.color_attributes.new('Color', 'FLOAT_COLOR', 'POINT')
        a.data.foreach_set('color', np.concatenate([colour, np.ones((len(v), 1))], 1).ravel())
        me.color_attributes.active_color = a
        me.color_attributes.render_color_index = 0
    if normals is not None:
        me.use_auto_smooth = True
        me.normals_split_custom_set_from_vertices(np.asarray(normals, float).tolist())
    bad = me.validate(verbose=False)
    if bad:
        print('  ! Blender mended', name)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def armature(bones, name='Armature'):
    """`bones`: (name, parent, head, tail). Their x axes lie across the model, so that one that points straight up has the model's own axes."""
    a = bpy.data.armatures.new(name)
    ob = bpy.data.objects.new(name, a)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode='EDIT')
    for n, p, h, t in bones:
        b = a.edit_bones.new(n)
        b.head, b.tail = Vector(h), Vector(t)
        d = (Vector(t) - Vector(h)).normalized()
        b.align_roll(Vector((1, 0, 0)).cross(d))
        if p:
            b.parent = a.edit_bones[p]
    bpy.ops.object.mode_set(mode='OBJECT')
    return ob


def skin(ob, rig, names, w):
    """Vertex groups from weights (points, bones), bound to the skeleton."""
    for i, n in enumerate(names):
        on = np.nonzero(w[:, i] > 0)[0]
        if not len(on):
            continue
        g = ob.vertex_groups.new(name=n)
        for value in np.unique(np.round(w[on, i], 4)):
            g.add(on[np.round(w[on, i], 4) == value].tolist(), float(value), 'REPLACE')
    ob.parent = rig
    m = ob.modifiers.new('Armature', 'ARMATURE')
    m.object = rig


def action(rig, name, poses, start=0):
    """An action from poses {bone: (turn against the rest pose in the model's axes, place of its head)}, one a frame."""
    names = [b.name for b in rig.data.bones]
    rest = {b.name: np.array(b.matrix_local) for b in rig.data.bones}
    parent = {b.name: b.parent.name if b.parent else None for b in rig.data.bones}
    local = {n: np.linalg.inv(rest[n] if not parent[n] else np.linalg.inv(rest[parent[n]]) @ rest[n]) for n in names}
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    act.id_root = 'OBJECT'                     # without it the exporter passes over all but the active one
    loc = {n: [] for n in names}
    rot = {n: [] for n in names}
    for pose in poses:
        whole = {}
        for n in names:
            r, h = pose[n]
            m = np.eye(4)
            m[:3, :3] = r @ rest[n][:3, :3]
            m[:3, 3] = h
            whole[n] = m
        for n in names:
            m = whole[n] if not parent[n] else np.linalg.inv(whole[parent[n]]) @ whole[n]
            b = Matrix((local[n] @ m).tolist())
            q = b.to_quaternion()
            if rot[n] and q.dot(rot[n][-1]) < 0:
                q.negate()
            rot[n].append(q)
            loc[n].append(b.to_translation())
    at = np.arange(start, start + len(poses), dtype=float)
    for n in names:
        l, q = np.array(loc[n]), np.array([list(x) for x in rot[n]])
        l[np.abs(l) < 1e-7] = 0
        for path, rows in (('location', l), ('rotation_quaternion', q)):
            for i in range(rows.shape[1]):
                c = act.fcurves.new('pose.bones["%s"].%s' % (n, path), index=i, action_group=n)
                c.keyframe_points.add(len(at))
                c.keyframe_points.foreach_set('co', np.stack([at, rows[:, i]], 1).ravel())
                c.keyframe_points.foreach_set('interpolation', np.full(len(at), 1))        # linear
                c.update()
    return act


def play(rig, act):
    rig.animation_data_create()
    rig.animation_data.action = act


def export(path, objects, animations=True):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:
        o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=path, export_format='GLB', use_selection=True, export_yup=True, export_apply=False, export_normals=True, export_tangents=False,
                              export_colors=True, export_texcoords=True, export_materials='EXPORT', export_skins=True, export_all_influences=False, export_def_bones=False,
                              export_rest_position_armature=True, export_morph=False, export_animations=animations, export_animation_mode='ACTIONS', export_frame_range=False,
                              export_force_sampling=True, export_optimize_animation_size=True, export_lights=False, export_cameras=False, export_extras=False)
