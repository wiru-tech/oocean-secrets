import bpy, mathutils
out=[]
for f in ["Station_Interior","Station_Furniture","Station_Machinery","Station_LightFixtures"]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=r"E:\ocean-secrets\Assets\OceanSecrets\Models\ResearchStation\%s.fbx"%f)
    out.append("== "+f)
    for o in bpy.data.objects:
        if o.type!='MESH': continue
        ws=[o.matrix_world@mathutils.Vector(c) for c in o.bound_box]
        mn=[round(min(w[i] for w in ws),1) for i in range(3)]; mx=[round(max(w[i] for w in ws),1) for i in range(3)]
        if f=="Station_Interior" or o.name.startswith(("Control_Console","Cabinet_Lab","Display_Lab","Chair","Bench","Locker","Shelf_Metal_East_01","Compressor","Support_Frame","Transformer","Fixture_Ceiling")):
            out.append("%s %s %s %s"%(o.name,mn,mx,[m.name for m in o.data.materials][:2]))
open(r"E:\ocean-secrets\Tools\blender\dump3.txt","w").write("\n".join(out))
