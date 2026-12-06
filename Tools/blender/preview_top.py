import bpy, math
from mathutils import Vector
bpy.ops.wm.open_mainfile(filepath=r"E:\ocean-secrets\Tools\blender\out\ResearchStation_NeptuneInterior.blend")
for n in ("Station_Interior", "Station_Furniture", "Station_Machinery", "Station_Doors"):
    bpy.ops.import_scene.fbx(filepath=r"E:\ocean-secrets\Assets\OceanSecrets\Models\ResearchStation\%s.fbx" % n)
for o in list(bpy.data.objects):          # hide the old ceilings so the camera sees inside
    if o.name.startswith("Ceiling_"): bpy.data.objects.remove(o, do_unlink=True)
sc = bpy.context.scene
sc.render.engine = 'BLENDER_WORKBENCH'
sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'MATERIAL'; sc.display.shading.show_cavity = False
sc.world = bpy.data.worlds.new("w"); sc.world.color = (0.02, 0.05, 0.08)
sc.render.resolution_x = 1300; sc.render.resolution_y = 760
views = {"top": ((-12.75, -0.25, 14.0), (-12.75, -0.25, 0.5))}
for name, (loc, tgt) in views.items():
    cam = bpy.data.objects.new("c" + name, bpy.data.cameras.new("c" + name)); sc.collection.objects.link(cam)
    cam.location = loc; cam.rotation_euler = (Vector(tgt) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    cam.data.lens = 18; cam.data.clip_start = 0.05; sc.camera = cam
    sc.render.filepath = r"E:\ocean-secrets\Tools\blender\out\top_%s.png" % name
    bpy.ops.render.render(write_still=True)
