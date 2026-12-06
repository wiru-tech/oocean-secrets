import bpy
from mathutils import Vector
bpy.ops.wm.open_mainfile(filepath=r"E:\ocean-secrets\Tools\blender\out\Shipwreck_Aged.blend")
bpy.ops.import_scene.fbx(filepath=r"E:\ocean-secrets\Assets\OceanSecrets\Models\Shipwreck\Shipwreck_Exterior.fbx")
sc = bpy.context.scene
sc.render.engine = 'BLENDER_WORKBENCH'
sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'MATERIAL'
sc.world = bpy.data.worlds.new("w"); sc.world.color = (0.02, 0.15, 0.2)
sc.render.resolution_x = 1400; sc.render.resolution_y = 800
for loc, tgt, name in [((62, -40, 18), (89, 0, 4), "a"), ((115, 30, 10), (89, 0, 5), "b")]:
    cam = bpy.data.objects.new("c" + name, bpy.data.cameras.new("c" + name)); sc.collection.objects.link(cam)
    cam.location = loc; cam.rotation_euler = (Vector(tgt) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    cam.data.clip_end = 500; cam.data.lens = 28; sc.camera = cam
    sc.render.filepath = r"E:\ocean-secrets\Tools\blender\out\wreck_%s.png" % name
    bpy.ops.render.render(write_still=True)
