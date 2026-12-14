"""Blender -b --factory-startup --python-exit-code 1 -P performance/dusk/stage.py
Optional after -- : Okabe Kurisu Mayuri camera (or a subset).
"""
from pathlib import Path
import math,sys,bpy
from mathutils import Vector as V
sys.dont_write_bytecode=True
here=Path(__file__).resolve().parent
sys.path[:0]=[str(here),str(here.parent)]
import takes as t, pose as p
from chart import compile_take
args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [*t.CAST,'camera']

def local(point,origin,yaw,scale):
    x,h,z=V(point)-V(origin)
    return p.rz(yaw)@V((-x,-z,h))/scale

# Explicit fingertip targets. Includes the 16 mm offset used by Experiment.cs.
def fit_index(f,point):
    _,_,c,mid,g,head=p.spine(f)
    hand=list(p.sample(f,p.right))
    shape=p.sample(f,p.rg)
    q=p.frameq(-V(hand[3:6]),V(hand[6:9]))
    tip=V((0,0,0))
    for j,(a,b) in enumerate(zip(['Hand','IndexProximal','IndexIntermediate'],['IndexProximal','IndexIntermediate','IndexDistal'])):
        link=q@(p.origin('right'+b)-p.origin('right'+a))
        tip+=link
        q=q@p.rz(4*shape[5]*(j==0))@p.ry(-([67,79,44][j]*shape[0]+4*(j==0)))
    tip+=link.normalized()*.016
    if point is None:
        point=head+g@V((-.003,-.111,.021))
    wrist=c.inverted()@(point-mid)-tip
    hand[:3]=wrist*1000
    return (f,*hand)

def contacts(n,role):
    if (n,role)==(27,1):
        gel=local((-.835,.486,-1.176),(-1.451,.0049267,-1.237),92,.955)
        fitted={f:fit_index(f,gel) for f in [39,46,53,57,61]}
        fitted.update({f:fit_index(f,None) for f in [96,99,102,105,109,112]})
        p.right=[fitted.get(k[0],k) for k in p.right]
        assert set(fitted)<={k[0] for k in p.right}
    if (n,role)==(18,2):
        # Wrist positions on the pick and slide (in world metres).
        for i,k in enumerate(p.right):
            f=k[0]
            if f in (12,18,24,31,34,36):
                y={12:.538,18:.509,24:.521,31:.546,34:.554,36:.562}[f]
                w=local((-.904,y,-1.166),(-1.446,.0027336,-1.209),92,1.025)
            elif f in (37,38,45,51,57,64,70,76):
                a=min(1,max(0,((f-1)/139.2-.27)/.28))
                w=local(V((.524,1.001,1.65)).lerp(V((.526,.9415,2.068)),a*a*(3-2*a)),(.765,.0027336,1.638),-46,1.025)
            else:continue
            _,_,c,mid,_,_=p.spine(f)
            p.right[i]=(f,*((c.inverted()@(w-mid))*1000),*k[4:])

def chair(n,role):
    # Sit with the ankles under the knees. Keep calves forward of the sofa.
    if (n,role) not in ((17,2),(18,2),(27,1)):return
    for f in p.times(p.body,p.pelvis,p.head,step=8):
        if (n==17 and f<219) or (n==18 and f>=37):continue
        off,h,*_=p.spine(f)
        for side,sg in [('left',1),('right',-1)]:
            U,L,F=[side+s for s in ('UpperLeg','LowerLeg','Foot')]
            target=p.origin(F)+V((.043*sg,-(.294 if role==2 else .271)+.018*sg,0))
            if n==17:
                sit=p.sample(f,[(218,0),(227,.22),(236,.77),(243,1)])[0]
                target=(p.origin(F)+V((.024*sg,-.027*sg,0))).lerp(target,sit)
            u,l=p.bend(p.origin('hips')+off+h@(p.origin(U)-p.origin('hips')),target,V((.06*sg,-.7,.8)),p.bone(U).length,p.bone(L).length)
            def rot(name,v):
                return p.frameq(v,V((sg*.08,v.z,-v.y)))@p.frameq(p.bone(name).tail_local-p.origin(name),-p.Y).inverted()
            a,b=rot(U,u),rot(L,l)
            p.delta(f,U,h.inverted()@a)
            p.delta(f,L,a.inverted()@b)
            p.delta(f,F,b.inverted()@p.rz(sg*5))
    if n==18:
        # HandCamera holds slots 2–4, so Direct()'s slot 8 -> 6 move
        # never fires. Match that blocking cut behind the reverse on Okabe.
        turn=p.rz(138)
        change=local((.765,0,1.638),(-1.446,0,-1.209),92,1.025)
        for f in p.times(p.body,p.pelvis,p.head,step=8):
            if f<37:continue
            off,h,*_=p.spine(f)
            p.delta(f,'hips',turn@h)
            p.p['hips'].location=p.basis('hips').inverted()@(change+turn@(off+p.origin('hips'))-p.origin('hips'))
            p.p['hips'].keyframe_insert('location',frame=f,group='hips')

for role,a in enumerate(t.CAST):
    if a not in args:continue
    sheets=__import__(a.lower()).sheets
    bpy.ops.wm.open_mainfile(filepath=str(t.ROOT/f'assets/{a.lower()}/output/{a}.blend'))
    prev={}
    for n in range(17,37):
        last=t.end(str(n))
        tracks,face=compile_take(role,n,sheets[n],prev,last)
        p.bind(a,last)
        for field in ('pelvis','body','head','right','left','rg','lg'):
            setattr(p,field,tracks[field].copy())
        contacts(n,role)
        # Stamp the same spine solution at each authored contact (pose.stamp
        # otherwise samples the torso on a different set of frames).
        if (n,role) in ((27,1),(18,2)):
            pose_frames={k[0] for k in p.body}
            added=[(k[0],*p.sample(k[0],p.body)) for k in p.right if k[0] not in pose_frames]
            p.body=sorted(p.body+added)
        p.stamp()
        chair(n,role)
        p.face(face,tracks['eyes'])
        t.export(str(n),a,list(face))
        if (n,role)==(27,1):
            for f in [39,46,53,57,61,96,99,102,105,109,112]:
                p.s.frame_set(f)
                tip=p.p['rightIndexDistal']
                point=tip.head+(tip.head-tip.parent.head).normalized()*.016
                neck=p.p['head']
                target=local((-.835,.486,-1.176),(-1.451,.0049267,-1.237),92,.955)
                if f>=96:target=neck.head+(neck.matrix.to_quaternion()@p.basis('head').inverted())@V((-.003,-.111,.021))
                print('Sample frame',f,'residual mm',round((point-target).length*955,2))
        prev=tracks
        # Drop orphaned, in-memory actions between lines.
        p.a.animation_data_clear()
        p.s.objects['Performance'].data.shape_keys.animation_data_clear()
        for action in list(bpy.data.actions):
            if action.users==0:bpy.data.actions.remove(action)

if 'camera' in args:
    from lens import shots
    for n in range(17,37):t.camera(str(n),shots[n])
