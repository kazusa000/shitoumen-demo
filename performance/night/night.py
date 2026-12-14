"""Run from the root with blender -b --factory-startup --python-exit-code 1 -P performance/night/night.py.
Optional -- Okabe Kurisu etc. limits rebuilding to those performers.
All timings are on the edited 30 fps dialogue clock, including the pickup and tail.
"""
from pathlib import Path
import bpy, sys
sys.dont_write_bytecode=True
HERE=Path(__file__).resolve().parent
sys.path[:0]=[str(HERE.parent),str(HERE)]
import pose as p, takes as t

# Wrist shorthand. Coordinates remain signed mm from the chest. These local
# finger, dorsal and elbow vectors are written for L, mirrored for R.
hands={
 'hang':(.06,-.22,-1, 1,-.28,0, .56,1,0,.45),
 'back':(.18,.04,-1, 1,-.11,0, .68,1,.04,.47),
 'hip':(-.36,-.45,-1, 1,-.52,0, 1,.55,-.45,.49),
 'low':(-.48,-.78,-.56, .88,-.65,-.3, 1,.48,-.65,.53),
 'cup':(-.65,-.62,.16, .62,-.54,-.74, 1,.19,-1,.54),
 'curl':(-.56,-.1,.84, 1,-.48,.04, 1,.1,-1,.54),
 'heart':(-.95,.06,.47, .12,-1,.12, 1,.16,-1,.56),
 'chin':(-.35,.04,1, .6,-.93,.03, .86,.17,-1,.54),
 'pin':(-.28,-.35,1, .97,-.45,.04, 1,.06,-1,.55),
 'one':(-.04,-.09,1, 1,.04,.02, 1,.08,-1,.53),
 'stop':(.16,-.19,1, .28,1,.12, 1,.14,-1,.52),
 'brake':(.25,-.71,.86, .65,.58,.5, 1,.08,-1,.55),
 'edge':(.14,-1,.51, 1,.09,-.23, 1,.1,-1,.56),
 'offer':(.24,-.99,.43, .47,-.16,-1, 1,.06,-1,.6),
 'spread':(.9,-.68,.37, .36,-.19,-1, 1,.13,-1,.61),
 'press':(-.25,-1,-.29, .72,-.39,.83, 1,.05,-1,.54),
 'level':(-.12,-1,.05, .93,-.21,.43, 1,.14,-1,.54),
 'sweep':(.87,-.57,.14, .43,.69,.32, 1,.1,-1,.56),
 'read':(-.19,-.36,1, .46,-.91,-.21, 1,.1,-1,.58),
}
# Index through little finger, thumb, abduction. Accents intentionally lead
# or lag the wrist. The thumb curls independently during the six keypad cues.
grips={
 'rest':(.26,.35,.43,.5,.31,.44), 'loose':(.15,.26,.34,.43,.23,.58),
 'soft':(.31,.43,.52,.56,.45,.32),'hold':(.46,.61,.68,.74,.54,.22),
 'tight':(.65,.78,.83,.88,.69,.14),'fist':(.85,.91,.94,.92,.82,.08),
 'one':(.035,.72,.82,.85,.66,.23),'count':(.12,.59,.69,.78,.56,.32),
 'pinch':(.41,.64,.71,.76,.71,.26),'tip':(.22,.39,.57,.67,.39,.4),
 'flat':(.04,.08,.12,.17,.1,.33),'fan':(.03,.07,.15,.22,.07,1.15),
 'splay':(.01,.04,.08,.13,.04,1.33),'palm':(.1,.17,.24,.31,.15,.79),
 'phone':(.33,.44,.47,.54,.17,.21),'key':(.36,.48,.51,.57,.63,.17),
 'grasp':(.49,.53,.58,.6,.34,.19),
}

def rows(chart):
    return [s.split() for s in chart.split(';') if s.strip()]

def chart(name,src,width):
    result=[]
    for row in rows(src):
        f=int(row[0])
        if name in ('right','left'):
            assert len(row)==5, (line,name,row)
            side=-1 if name=='right' else 1
            dirs=list(hands[row[4]])
            for i in (0,3,6): dirs[i]*=side
            value=[*map(float,row[1:4]),*dirs]
        elif name in ('rg','lg'):
            value=list(grips[row[1]])
        else:
            value=list(map(float,row[1:]))
        assert len(value)==width,(line,name,row)
        result.append((f,*value))
    if not result or result[0][0]!=1:
        result.insert(0,(1,*carry[name]))
    assert all(0<a[0]<b[0]<=p.stop for a,b in zip(result,result[1:])),(line,name,result)
    carry[name]=result[-1][1:]
    return result

def seated():
    # 41. The Game hand branch bypasses MotionSlots' seated transform.
    # Keep both heels in front of the cushion throughout the weight transfer.
    for side,sg in [('left',1),('right',-1)]:
        upper,lower,foot=[side+x for x in ('UpperLeg','LowerLeg','Foot')]
        reach=[(1,7,-361-17*sg,0),(317,7,-361-17*sg,0)]
        for f in p.times(p.body,p.head,p.pelvis,reach,step=1):
            off,h,*_=p.spine(f)
            thigh=p.origin('hips')+off+h@(p.origin(upper)-p.origin('hips'))
            x,y,z=p.sample(f,reach)
            ankle=p.origin(foot)+.001*p.V((sg*x,y,z))
            u,l=p.bend(thigh,ankle,p.V((sg*.20,-1,0)),p.bone(upper).length,p.bone(lower).length)
            def aligned(n,v):
                return p.frameq(v,p.X)@p.frameq(p.bone(n).tail_local-p.origin(n),p.X).inverted()
            a,b=aligned(upper,u),aligned(lower,l)
            # Match the precise standing reference at both ends.
            def stand(n,v):
                return p.frameq(v,p.V((sg*.14,-1,0)))@p.frameq(p.bone(n).tail_local-p.origin(n),-p.Y).inverted()
            mix=p.sample(f,[(1,1),(24,0),(276,0),(304,1)])[0]
            a=a.slerp(stand(upper,u),mix)
            b=b.slerp(stand(lower,l),mix)
            p.delta(f,upper,h.inverted()@a)
            p.delta(f,lower,a.inverted()@b)
            p.delta(f,foot,b.inverted()@p.rz(sg*8))

def take(n,hips,torso,head,right,left,rg,lg,eyes,blinks,**face):
    global line
    line=str(n)
    p.bind(actor,t.end(line))
    for name,src,width in [('pelvis',hips,6),('body',torso,7),('head',head,3),
                           ('right',right,13),('left',left,13),('rg',rg,6),('lg',lg,6)]:
        setattr(p,name,chart(name,src,width))
    look=chart('eyes',eyes,2)
    curves={'Blink':[(1,0)]}
    for b in rows(blinks):
        start,peak,release,end=map(int,b)
        assert curves['Blink'][-1][0]<start<peak<=release<end<=p.stop
        curves['Blink'].extend([(start,0),(peak,1)])
        if release>peak: curves['Blink'].append((release,1))
        curves['Blink'].append((end,0))
    for name in sorted(face.keys()|set(prev)):
        values=face.get(name,'18 0')
        carry.setdefault(name,(0.,))
        curves[name]=chart(name,values,1)
    assert not (set(curves)-set(t.FACE[t.CAST.index(actor)].split())-{'Blink'})
    prev.clear()
    prev.update(name for name in face if carry[name][0])
    # Keep weights neutral until the first authored accent. Blender holds
    # the first sample backwards, so chart() inserts explicit carry keys.
    p.stamp()
    if actor=='Mayuri' and n==41: seated()
    p.face(curves,look)
    t.export(line,actor,list(curves))

if __name__=='__main__':
    args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
    for actor in t.CAST:
        if args and actor not in args: continue
        bpy.ops.wm.open_mainfile(filepath=str(t.ROOT/f'assets/{actor.lower()}/output/{actor}.blend'))
        carry,prev={},set()
        src=HERE/(actor.lower()+'.py')
        exec(compile(src.read_text('utf8'),str(src),'exec'),{'take':take})
    if not args or 'camera' in args:
        import camera
        for line,keys in camera.shots.items():
            t.camera(str(line),keys)
