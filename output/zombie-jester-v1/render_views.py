import bpy
from pathlib import Path
OUT=Path(__file__).resolve().parent
s=bpy.data.scenes['Zombie Jester - PSX Concept']
bpy.context.window.scene=s
for cam,filename in [('Camera - three quarter','preview.png'),('Camera - front','front.png'),('Camera - back','back.png')]:
    s.camera=bpy.data.objects[cam]
    s.render.filepath=str(OUT/filename)
    bpy.ops.render.render(write_still=True,scene=s.name)
