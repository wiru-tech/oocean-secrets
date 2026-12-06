import bpy, math, sys
from mathutils import Vector
bpy.ops.wm.open_mainfile(filepath=r"E:\ocean-secrets\Tools\blender\out\ResearchStation_Neptune.blend")
bpy.ops.import_scene.fbx(filepath=r"E:\ocean-secrets\Assets\OceanSecrets\Models\ResearchStation\Station_Exterior.fbx")
sc = bpy.context.scene
sc.render.engine = 'BLENDER_WORKBENCH'
sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'MATERIAL'
sc.display.shading.show_cavity = True
sc.world = bpy.data.worlds.new("w"); sc.world.color = (0.02, 0.15, 0.2)
sc.render.resolution_x = 1400; sc.render.resolution_y = 800
for i, (loc, tgt, name) in enumerate([((-38, -48, 22), (0, 0, 5), "a"), ((44, -30, 6), (6, 0, 4), "b")]):
    cam = bpy.data.objects.new("cam" + name, bpy.data.cameras.new("c" + name)); sc.collection.objects.link(cam)
    cam.location = loc; d = Vector(tgt) - Vector(loc); cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    cam.data.clip_end = 500; cam.data.lens = 28
    sc.camera = cam
    sc.render.filepath = r"E:\ocean-secrets\Tools\blender\out\preview_%s.png" % name
    bpy.ops.render.render(write_still=True)
