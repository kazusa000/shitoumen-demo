"""Run with Blender -b --factory-startup --python-exit-code 1 -P performance/summer/bake.py [-- IDs]."""
from pathlib import Path
import sys,struct,bpy
sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parent))
import summer as score
import takes as t, pose as p

def bookend(id,actor,curves):
    # Recover the exact neighbouring drawing, including finger roll and lids,
    # from the signed-off take. Invert the FK01 local bind conversion in takes.
    inbound=id=='05'
    src=(t.folder('04' if inbound else '02')/(actor+'.bytes')).read_bytes()
    _,_,_,n,k,_=struct.unpack_from('<4siiiif',src)
    *names,data=src[24:].split(b'\0',len(t.BONES)+k)
    w=219+k
    row=struct.unpack_from('<%df'%w,data,4*w*(n-1) if inbound else 0)
    inv=t.vrm_bind(actor)
    targets={}
    for i,name in enumerate(t.BONES):
        x,y,z,r=row[3+4*i:7+4*i]
        parent=p.p[name].parent
        q=p.Q((r,x,z,-y))@inv[i].inverted()
        if parent:
            q=p.basis(parent.name)@inv[t.BONES.index(parent.name)]@q
        targets[name]=p.basis(name).inverted()@q
    loc=p.basis('hips').inverted()@p.V((-row[0],-row[2],row[1]))
    shapes=p.s.objects['Performance'].data.shape_keys.key_blocks
    values={s.decode():v for s,v in zip(names[-k:],row[-k:])}
    count=14 if inbound else 21
    start=1 if inbound else p.stop-count
    frames=[]
    for f in range(start,start+count+1):
        p.s.frame_set(f)
        frames.append(({n:p.p[n].rotation_quaternion.copy() for n in targets},
            p.p['hips'].location.copy(),{n:shapes[n].value for n in curves}))
    p.last.clear()
    for i,(rot,base,face) in enumerate(frames):
        f=start+i
        u=i/count
        u=u*u*(3-2*u)
        if inbound:u=1-u
        for n,q in rot.items():
            dest=targets[n].copy()
            if q.dot(dest)<0:dest.negate()
            p.key(f,n,q.slerp(dest,u))
        hip=p.p['hips']
        hip.location=base.lerp(loc,u)
        hip.keyframe_insert('location',frame=f,group='hips')
        for n,v in face.items():
            shapes[n].value=v*(1-u)+values.get(n,0)*u
            shapes[n].keyframe_insert('value',frame=f,group=n)

def seat(id):
    # Sofa mark at (-1.56,0,-1.27), heading 92. The normal seated controller
    # is bypassed by HandTake. Replace just the leg rotation keys p.stamp
    # wrote, solving to the same two floor marks through sit / rise.
    p.last.clear()
    for f in sorted(set(p.times(p.pelvis,p.body,p.head,step=8))|set(range(1,p.stop+1,3))):
        offset,h,*_=p.spine(f)
        for side,sg,forward in [('left',1,-.389),('right',-1,-.361)]:
            U,L,F=[side+n for n in ('UpperLeg','LowerLeg','Foot')]
            hip=p.origin('hips')
            thigh=hip+offset+h@(p.origin(U)-hip)
            ankle=p.V((sg*.078,forward,p.origin(F).z))
            if id=='14':
                # Settle the heels in front of the cushion after rising.
                path=([(1,0,0),(166,0,0),(176,31,16),(187,61,0),(203,61,0)]
                      if sg<0 else [(1,0,0),(181,0,0),(192,34,18),(203,59,0)])
                travel,lift=p.sample(f,path)
                ankle.y+=travel*.001
                ankle.z+=lift*.001
            u,l=p.bend(thigh,ankle,p.V((sg*.042,-1,1)),p.bone(U).length,p.bone(L).length)
            def leg(n,v):
                across=p.X.cross(v).normalized()
                return p.frameq(v,-across)@p.frameq(p.bone(n).tail_local-p.origin(n),-p.Y).inverted()
            a,b=leg(U,u),leg(L,l)
            p.delta(f,U,h.inverted()@a)
            p.delta(f,L,a.inverted()@b)
            p.delta(f,F,b.inverted()@p.rz(sg*4))

def pose(id,actor):
    p.bind(actor,t.end(id))
    charts,curves=score.scenes[id,actor]
    p.pelvis,p.body,p.head,p.right,p.left,p.rg,p.lg,eyes=charts
    p.stamp()
    if actor==score.M and id in ('13','14'):seat(id)
    p.face(curves,eyes)
    if id in ('01','05'):bookend(id,actor,curves)
    return list(curves)

def bake():
    ids=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else list(score.lenses)
    assert set(ids)<=set(score.lenses) and not set(ids)&{'02','03','04'}
    for actor in t.CAST:
        bpy.ops.wm.open_mainfile(filepath=str(t.ROOT/f'assets/{actor.lower()}/output/{actor}.blend'))
        for id in ids:
            channels=pose(id,actor)
            t.export(id,actor,channels)
    for id in ids:
        t.camera(id,score.lenses[id])
        t.validate(id)
if __name__=='__main__':bake()
