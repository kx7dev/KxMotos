"""blender -b CG160_KxMotos.blend -P levantar.py -- <pasta> : grava m9.bin no formato do KxEscapeLevantar (a moto montada, para medir folga dos escapes)."""
import bpy, struct, sys, os
out=sys.argv[-1];os.makedirs(out,exist_ok=True)
with open(out+'/m9.bin','wb') as w:
    for o in bpy.data.objects:
        if o.type!='MESH' or o.name in('cg_tela',):continue
        n=o.name;nome='LeanPivot/'+('Eixo_wheel_lr/'+n if n.startswith('Roda_tras') else n if not n.startswith('Balanca') else 'Balanca_tras/'+n)+'|malha|'+('pneu' if n.startswith('Roda_tras') else n);b=nome.encode('utf8');k=len(b)
        while True:
            c=k&127;k>>=7;w.write(bytes([c|(128 if k else 0)]))
            if not k:break
        w.write(b);me=o.data;me.calc_loop_triangles();v=[o.matrix_world@x.co for x in me.vertices]
        w.write(struct.pack('<i',len(v)));[w.write(struct.pack('<3f',p.x,p.z,p.y)) for p in v];t=[i for q in me.loop_triangles for i in q.vertices];w.write(struct.pack('<i',len(t)));w.write(struct.pack('<%di'%len(t),*t))
