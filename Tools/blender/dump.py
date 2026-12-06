import bpy, glob, mathutils
out=[]
for f in glob.glob(r"E:\ocean-secrets\Assets\OceanSecrets\Models\ResearchStation\*.fbx")+glob.glob(r"E:\ocean-secrets\Assets\OceanSecrets\Models\Station\*.fbx"):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=f)
    mn=mathutils.Vector((1e9,)*3); mx=mathutils.Vector((-1e9,)*3); tris=0
    for o in bpy.data.objects:
        if o.type!='MESH': continue
        tris+=sum(len(p.vertices)-2 for p in o.data.polygons)
        for c in o.bound_box:
            w=o.matrix_world@mathutils.Vector(c)
            mn=mathutils.Vector(map(min,mn,w)); mx=mathutils.Vector(map(max,mx,w))
    out.append("%s tris=%d min=%s max=%s objs=%d"%(f.split("\\")[-1],tris,tuple(round(v,1) for v in mn),tuple(round(v,1) for v in mx),len(bpy.data.objects)))
    out.append("  "+", ".join(o.name for o in list(bpy.data.objects)[:40]))
open(r"E:\ocean-secrets\Tools\blender\dump.txt","w").write("\n".join(out))
