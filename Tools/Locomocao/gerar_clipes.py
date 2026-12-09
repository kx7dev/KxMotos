"""Gera os FBX originais do KxMotos em Blender 5.3.

blender -b --factory-startup -t 2 --python-exit-code 1 --python gerar_clipes.py -- <pasta-saida>
O script usa uma cena vazia temporária, sem ler o acervo externo.
"""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Quaternion, Vector


FPS = 100
POSE_NEUTRA = {
    'hips': (0, 0, 0), 'hips_yaw': 0, 'torso': (4, 0, 0), 'head': (-3, 0, 0),
    'legs': ((3, 8, 2, 0), (3, 8, 2, 0)),
    'arms': ((72, 2, 13), (72, 2, 13)),
}


def rig_humanoide():
    data = bpy.data.armatures.new('KxHumanoid')
    rig = bpy.data.objects.new('KxRigMovimento', data)
    bpy.context.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    rig.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')

    def bone(name, parent, head, tail):
        edit = data.edit_bones.new(name)
        edit.head, edit.tail = head, tail
        edit.parent = data.edit_bones.get(parent) if parent else None

    bone('Hips', None, (0, 0, .977), (0, 0, 1.067))
    bone('Spine', 'Hips', (0, 0, 1.067), (0, 0, 1.216))
    bone('Chest', 'Spine', (0, 0, 1.216), (0, 0, 1.37))
    bone('UpperChest', 'Chest', (0, 0, 1.37), (0, 0, 1.509))
    bone('Neck', 'UpperChest', (0, 0, 1.509), (0, 0, 1.618))
    bone('Head', 'Neck', (0, 0, 1.618), (0, 0, 1.79))
    for side, sign in [('Left', -1), ('Right', 1)]:
        def p(x, y, z):
            return (sign * x, y, z)
        bone(side+'Shoulder', 'UpperChest', p(.055, 0, 1.46), p(.2, 0, 1.46))
        bone(side+'UpperArm', side+'Shoulder', p(.2, 0, 1.46), p(.502, 0, 1.46))
        bone(side+'LowerArm', side+'UpperArm', p(.502, 0, 1.46), p(.767, 0, 1.46))
        bone(side+'Hand', side+'LowerArm', p(.767, 0, 1.46), p(.857, 0, 1.46))
        bone(side+'UpperLeg', 'Hips', p(.093, 0, .964), p(.098, 0, .541))
        bone(side+'LowerLeg', side+'UpperLeg', p(.098, 0, .541), p(.105, .015, .111))
        bone(side+'Foot', side+'LowerLeg', p(.105, .015, .111), p(.11, -.112, .039))
        bone(side+'Toes', side+'Foot', p(.11, -.112, .039), p(.11, -.197, .033))
    bpy.ops.object.mode_set(mode='OBJECT')
    return rig


def aplicar_pose(rig, f, preset):
    p = {**POSE_NEUTRA, **preset}
    eixo_x, eixo_y, eixo_z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))

    def q(axis, deg):
        return Quaternion(axis, math.radians(deg))

    def girar(bone, space_rotation):
        pose = rig.pose.bones[bone]
        rest = pose.bone.matrix_local.to_quaternion()
        pose.rotation_mode = 'QUATERNION'
        value = rest.inverted() @ space_rotation @ rest
        if pose.rotation_quaternion.dot(value) < 0:
            value.negate()
        pose.rotation_quaternion = value
        pose.keyframe_insert('rotation_quaternion', frame=f, group=bone)

    h = rig.pose.bones['Hips']
    x, y, z = p['hips']
    h.location = h.bone.matrix_local.to_quaternion().inverted() @ Vector((x, -y, z))
    h.keyframe_insert('location', frame=f, group='Hips')
    girar('Hips', q(eixo_z, p['hips_yaw']))
    pitch, roll, twist = p['torso']
    for name, influence in [('Spine', .36), ('Chest', .36), ('UpperChest', .28)]:
        girar(name, q(eixo_z, twist * influence) @ q(eixo_y, roll * influence) @ q(eixo_x, pitch * influence))
    pitch, roll, twist = p['head']
    girar('Head', q(eixo_z, twist) @ q(eixo_y, roll) @ q(eixo_x, pitch))
    for i, (side, sign) in enumerate([('Left', -1), ('Right', 1)]):
        thigh, knee, ankle, width = p['legs'][i]
        girar(side+'UpperLeg', q(eixo_y, -sign * width) @ q(eixo_x, -thigh))
        girar(side+'LowerLeg', q(eixo_x, knee))
        girar(side+'Foot', q(eixo_x, -ankle))
        down, front, elbow = p['arms'][i]
        girar(side+'UpperArm', q(eixo_x, -front) @ q(eixo_y, sign * down))
        girar(side+'LowerArm', q(eixo_y, -sign * .14 * elbow) @ q(eixo_x, -elbow))


def pose(hips=(0,0,0), torso=(4,0,0), legs=POSE_NEUTRA['legs'], arms=POSE_NEUTRA['arms'], yaw=0, head=(-3,0,0)):
    return dict(hips=hips, hips_yaw=yaw, torso=torso, head=head, legs=legs, arms=arms)


def espelhar(p):
    x, y, z = p['hips']
    pitch, roll, twist = p['torso']
    hp, hr, ht = p['head']
    return pose((-x,y,z), (pitch,-roll,-twist), p['legs'][::-1], p['arms'][::-1], -p['hips_yaw'], (hp,-hr,-ht))


base = pose()
jump_ready = pose((0, -.015, -.075), (18, 1, -5), ((29, 55, 20, 2), (18, 45, 22, 2)), ((78, -34, 21), (76, -25, 28)))
jump_drive = pose((-.015, .015, .032), (10, -2, 7), ((62, 78, 22, 3), (-16, 37, 5, 4)), ((83, 20, 59), (70, 57, 38)))
airborne = pose((0, .025, .014), (15, -2, 0), ((32, 50, 15, 6), (18, 51, 17, 9)), ((47, 23, 37), (49, 26, 46)))
land_touch = pose((0, .016, -.016), (13, 0, 2), ((18, 32, 13, 5), (13, 30, 18, 5)), ((63, 25, 27), (66, 22, 34)))
land_sink = pose((0, -.02, -.104), (28, 1, -1), ((41, 73, 28, 5), (36, 69, 29, 5)), ((64, 44, 29), (71, 46, 21)))
land_heavy = pose((0, -.024, -.196), (47, 2, 1), ((63, 104, 40, 8), (53, 99, 40, 10)), ((71, 62, 36), (64, 57, 30)), head=(-25, 0, 0))


def giro(sign, alto):
    n = 1.25 if alto else 1
    peak = pose((-.035, -.008, -.025), (11, -5, -15*n), ((25,47,11,11),(-9,13,24,9)), ((74, -3, 18), (70, 23, 28)), -18*n, (-5, 5, -17*n))
    transfer = pose((.031, .008, -.05), (14, 7, 13*n), ((-4,22,25,10),(20,36,6,7)), ((66,21,26),(73,-12,37)), 11*n, (-11, -5, 5*n))
    if sign > 0:
        peak, transfer = espelhar(peak), espelhar(transfer)
    return [(0, base), (.29, peak), (.67, transfer), (1, base)]


sprint_contact = pose((-.023,.003,-.053),(20,-5,12),((48,39,7,1),(-36,86,20,1)),((84,-42,84),(79,45,74)), yaw=-8, head=(-16,1,-3))
sprint_push = pose((-.023,-.003,-.015),(24,-5,1),((-32,49,30,1),(35,101,26,2)),((82,-22,71),(80,23,82)), yaw=4, head=(-18,2,3))
sprint_air = pose((-.012,.005,.035),(21,-2,-9),((-32,98,26,1),(59,59,9,1)),((79,38,64),(80,-30,93)), yaw=7, head=(-16,1,4))

vault_reach = pose((-.021,.032,-.04),(38,-12,-15),((46,61,17,5),(16,45,30,4)),((57,49,33),(81,42,15)), yaw=-9, head=(-18,0,5))
vault_cross = pose((-.047,.03,.017),(41,-15,-21),((79,96,34,13),(52,104,30,11)),((48,3,68),(88,22,7)), yaw=-12, head=(-22, 7, 10))
vault_exit = pose((.014,.018,-.014),(16,6,5),((13,24,13,6),(-15,57,36,10)),((75,23,48),(61,22,47)), head=(-10,0,3))
climb_reach = pose((0, .035, -.066),(21,1,-2),((15,36,12,6),(38,61,13,7)),((47,74,24),(49,69,29)), head=(-24,0,0))
climb_pull = pose((0, .055, .005),(29,-2,9),((57,99,23,10),(37,71,17,11)),((65,49,77),(69,45,71)), yaw=-6, head=(-17,0,0))
climb_top = pose((-.019,.018,-.083),(39,-8,2),((67,108,42,10),(13,62,18,9)),((69,23,66),(73,28,51)), head=(-20,0,4))
idle_l = pose((-.028,0,-.018),(2,5,-5),((5,15,9,3),(4,11,6,4)),((75,4,16),(68,6,21)), yaw=-4, head=(-1,2,-7))
idle_r = espelhar(idle_l)

CLIPES = {
    'Jump': (.36, [(0, base), (.17, jump_ready), (.46, jump_drive), (1, airborne)]),
    'Fall': (.64, [(0, airborne), (.32, pose((.016,.023,.006),(16,3,4),((34,56,13,7),(14,45,13,10)),((45,30,33),(53,18,44)))), (.71, pose((-.008,.016,.015),(14,-4,-3),((28,48,13,5),(21,53,18,9)),((52,22,51),(42,33,34)))), (1, airborne)]),
    'LandSoft': (.24, [(0, land_touch), (.34, land_sink), (.78, pose((0, .002, -.035), (12, 0, 0), ((21,34,13,3),(14,29,14,3)), ((69,19,28),(70,15,23)))), (1, base)]),
    'LandHard': (.43, [(0, land_touch), (.26, land_heavy), (.58, land_sink), (1, base)]),
    'Vault': (.68, [(0, base), (.23, vault_reach), (.46, vault_cross), (.72, vault_exit), (1, land_touch)]),
    'Climb': (1.05, [(0, base), (.19, climb_reach), (.49, climb_pull), (.73, climb_top), (1, base)]),
    'Sprint': (.68, [(0, sprint_contact), (.19, sprint_push), (.40, sprint_air), (.5, espelhar(sprint_contact)), (.69, espelhar(sprint_push)), (.90, espelhar(sprint_air)), (1, sprint_contact)]),
    'IdleVariant': (3.6, [(0, base), (.28, idle_l), (.52, idle_l), (.79, idle_r), (1, base)]),
    'TurnLeft90': (.40, giro(-1, False)),
    'TurnRight90': (.40, giro(1, False)),
    'TurnLeft180': (.60, giro(-1, True)),
    'TurnRight180': (.60, giro(1, True)),
}


def gerar(pasta):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.fps = FPS
    rig = rig_humanoide()
    pasta.mkdir(parents=True, exist_ok=True)
    for name, (duracao, poses) in CLIPES.items():
        fim = round(duracao * FPS)
        scene.frame_start, scene.frame_end = 0, fim
        rig.animation_data_clear()
        for t, preset in poses:
            aplicar_pose(rig, round(t*fim), preset)
        action = rig.animation_data.action
        action.name = name
        # As bone rotations above are relative to the authored T-pose. The
        # meshless source needs no tracks for unmapped/helper objects.
        bpy.ops.export_scene.fbx(
            filepath=str(pasta / (name + '.fbx')), use_selection=True, object_types={'ARMATURE'},
            add_leaf_bones=False, use_armature_deform_only=True, bake_anim=True,
            bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
            bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True,
            bake_anim_simplify_factor=.3, axis_forward='-Z', axis_up='Y',
        )
        rig.animation_data_clear()
        bpy.data.actions.remove(action)


if __name__ == '__main__':
    gerar(Path(sys.argv[sys.argv.index('--') + 1]))
