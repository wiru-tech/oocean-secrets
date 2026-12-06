import bpy, mathutils
out=[]
for f in [r"E:\ocean-secrets\Assets\OceanSecrets\Models\ResearchStation\Station_Exterior.fbx", r"E:\ocean-secrets\Assets\OceanSecrets\Models\ResearchStation\Station_Doors.fbx"]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=f)
    for o in bpy.data.objects:
        if o.type!='MESH': continue
        ws=[o.matrix_world@mathutils.Vector(c) for c in o.bound_box]
        mn=[min(w[i] for w in ws) for i in range(3)]; mx=[max(w[i] for w in ws) for i in range(3)]
        out.append("%s mat=%s min=%s max=%s"%(o.name,[m.name for m in o.data.materials][:2],[round(v,1) for v in mn],[round(v,1) for v in mx]))
open(r"E:\ocean-secrets\Tools\blender\dump2.txt","w").write("\n".join(out))
