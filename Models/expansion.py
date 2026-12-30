"""Half-track and siege chassis. Blender axes: X across the axle, Y forward."""
import math
import bpy


def axle(part, x, y, z, width, radius, material):
    part(x, y, z, 2*radius, 2*radius, width, material, 16)
    bpy.context.object.rotation_euler.y = math.pi / 2


def track(part, side, offset, y, length, width, rollers):
    x = offset * side
    part(x, y, .21, width, length, .37, 1)
    count = round(length/.102)
    for j in range(count):
        pos = y + length*((j+.5)/count-.5)
        for z in (.039, .402):
            part(x, pos, z, width+.012, .069, .042, 2)
    for end in (-1, 1):
        for z in (.105, .21, .315):
            part(x, y+end*length/2, z, width, .038, .054, 2)
    for j in range(rollers):
        pos = y + (length-.204)*(j/(rollers-1)-.5)
        axle(part, x+side*width/2, pos, .209, .047, .097, 2)
        axle(part, x+side*(width/2+.026), pos, .209, .023, .061, 1)


def swift(part, turret, gun, wheel, fork):
    for side in (-1, 1):
        track(part, side, .39, -.325, 1.055, .218, 5)
    part(0, -.28, .267, .64, 1.07, .27, 1)
    part(0, -.235, .442, .604, 1.264, .224)
    # Taper the nose of the fairing without narrowing the track mounts.
    for v in bpy.context.object.data.vertices:
        if v.co.y > 0:
            v.co.x *= .55
    part(0, -.766, .568, .211, .108, .042, 5)
    part(0, .391, .461, .258, .048, .084, 4)
    for side in (-1, 1):
        part(side*.082, .22, .555, .045, .327, .015, 3)
        for j in range(3):
            part(side*.21, -.62+.068*j, .558, .083, .032, .017, 1)
    part(0, -.401, .561, .34, .34, .031, 1, 16, turret)
    part(0, -.401, .581, .29, .29, .022, 0, 16, turret)
    part(0, -.09, .613, .234, .29, .162, 2, 0, turret)
    part(0, .086, .617, .134, .296, .12, 2, 0, gun)
    part(0, .222, .617, .154, .083, .14, 1, 0, gun)
    part(0, .172, .617, .148, .027, .132, 3, 0, gun)
    # Export axle and fork independently for runtime steering and wheel rotation.
    def tire(*args):
        part(*args, p=wheel)
    axle(tire, 0, .67, .285, .255, .242, 1)
    for side in (-1, 1):
        axle(tire, side*.127, .67, .285, .027, .164, 0)
        axle(tire, side*.149, .67, .285, .036, .09, 2)
        part(side*.164, .49, .352, .044, .427, .066, 2, p=fork)
        bpy.context.object.rotation_euler.x = -.35
        part(side*.164, .67, .285, .068, .088, .09, 2, p=fork)
    for j in range(14):
        angle = j*math.pi/7
        part(0, .67+.252*math.sin(angle), .285+.252*math.cos(angle),
             .237 if j%2 else .16, .073, .052, 1, p=wheel)
        bpy.context.object.rotation_euler.x = -angle


def titan(part, turret, gun):
    part(0, 0, .24, 1.304, 1.27, .31, 1)
    part(0, 0, .426, 1.24, 1.439, .275)
    for side in (-1, 1):
        for end in (-1, 1):
            track(part, side, .678, end*.429, .658, .354, 3)
            part(side*.65, end*.43, .47, .367, .53, .181)
            part(side*.669, end*.606, .569, .226, .094, .038, 4)
            part(side*.654, end*.29, .58, .341, .19, .067, 2)
        part(side*.55, 0, .48, .2, 1.02, .19, 2)
        part(side*.273, -.613, .568, .213, .089, .032, 5)
        part(side*.55, 0, .708, .212, .817, .265, 2, 0, turret)
        part(side*.648, 0, .695, .077, .68, .132, 1, 0, turret)
        part(side*.25, .01, .906, .072, .647, .02, 3, 0, turret)
    part(0, 0, .586, 1.137, 1.097, .127, 1, 12, turret)
    part(0, 0, .69, 1.243, 1.182, .179, 2, 8, turret, math.pi/8)
    part(0, 0, .775, 1.108, 1.109, .242, 0, 8, turret, math.pi/8)
    part(0, -.105, .92, .42, .42, .07, 1, 12, turret)
    part(0, -.105, .965, .335, .335, .06, 0, 12, turret)
    part(0, .484, .752, .511, .28, .321, 2, 0, turret)
    part(0, .696, .752, .38, .413, .288, 2, 0, gun)
    part(0, .72, .752, .447, .05, .345, 3, 0, gun)
    part(0, .833, .752, .432, .186, .329, 1, 0, gun)
    part(0, .926, .752, .318, .025, .24, 2, 0, gun)
    part(0, .94, .752, .244, .018, .168, 1, 0, gun)
