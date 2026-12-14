"""Offline contract. Plain Python for manifests/publishing, Blender Python for sampling."""
from pathlib import Path
import math, struct, wave, json, sys
HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
CANON = ROOT/'UnityProject/Assets/Game/Resources/Canon'
CAST = ('Okabe','Kurisu','Mayuri')
FPS = 30
BONES = ['hips','spine','chest','upperChest','neck','head']
for side in ('left','right'):
    BONES.extend(side+n for n in ('UpperLeg','LowerLeg','Foot','Toes','Shoulder','UpperArm','LowerArm','Hand'))
    BONES.extend(side+d+j for d in ('Thumb','Index','Middle','Ring','Little')
                 for j in (('Metacarpal','Proximal','Distal') if d=='Thumb' else ('Proximal','Intermediate','Distal')))
BONES += ['leftEye','rightEye']
FACE = [
 'LaughEyes SmirkEyes SeriousEyes RageEyes WorryEyes ExhaustedEyes JoyEyes DisbeliefEyes FearEyes PainEyes HurtEyes ResolveEyes Squint WideEyes BrowRaise BrowLeft BrowRight BrowKnit Constrict CornersUp CornersDown Crooked',
 'KFocus KDefiant KAstonished KBashful KFury KSmile KHurt KTerror KFocusBrow KDefiantBrow KAstonishedBrow KBashfulBrow KFuryBrow KSmileBrow KHurtBrow KTerrorBrow KIrisTight KClench KPress KHalfSmile KGasp KFrown KSmileLip KTremble KCry',
 ' '.join(x+y for x in ('Brow','Lid','Lip') for y in ('Joy','Smile','Rest','Worry','Hurt','Startle','Fear','Scowl','Confused','Purse','Cry'))+' LipGrin IrisTight Tears'
]
LINES = {v['id']:v for v in json.loads((CANON/'script.json').read_text('utf8'))['lines']}
# Gap edits from DialogueEdit.cs, in original audio time. Third column inserts silence.
EDITS = {'02':[(0,.78,0),(1.73,2.01,0),(3.60,3.8,0)],'06':[(4.12,4.32,0),(6.32,6.6,0)],
 '23':[(0,1.97,0),(2.71,3.58,0),(5.2,5.7,0)],'27':[(2.39,2.39,1.06)],
 '34':[(1.81,2.42,0),(8.53,9.03,0)],'38':[(7.23,7.58,0),(8.22,8.84,0),(9.63,9.94,0)],
 '43':[(5.46,5.46,.215),(6.076,6.076,.215),(6.65,7.16,0),(7.97,8.13,0),(8.86,8.92,0)]}
def lane(id):
    assert id in LINES
    n=int(id[:2])
    return 'summer' if n<17 else 'dusk' if n<37 else 'night' if n<47 else 'endings'
def seconds(id):
    with wave.open(str(CANON/f'Voice/{id}.wav')) as w:
        hz=w.getframerate()
        return (w.getnframes()+sum(round(c*hz)+round(a*hz)-round(b*hz) for a,b,c in EDITS.get(id,[])))/hz
def end(id): return math.ceil((seconds(id)+.65)*FPS)+1
def folder(id): return HERE/lane(id)/'out'/id

def vrm_bind(actor):
    # The VRM exporter straightens the limbs to T pose. Read its real rest frames
    # instead of assuming they are the same as the Blender rest frames.
    from mathutils import Quaternion as Q
    path=next((CANON.parents[2]).glob(f'PlanA*/{actor}.vrm'))
    with path.open('rb') as f:
        f.seek(12)
        size,kind=struct.unpack('<I4s',f.read(8))
        assert kind==b'JSON'
        gltf=json.loads(f.read(size))
    rotations={}
    def visit(i,parent):
        node=gltf['nodes'][i]
        x,y,z,w=node.get('rotation',(0,0,0,1))
        q=parent@Q((w,x,y,z))
        rotations[i]=q
        for child in node.get('children',[]): visit(child,q)
    for i in gltf['scenes'][gltf.get('scene',0)]['nodes']:visit(i,Q((1,0,0),math.pi/2))
    human=gltf['extensions']['VRMC_vrm']['humanoid']['humanBones']
    return [rotations[human[n]['node']].inverted() for n in BONES]

def export(id,actor,channels,clock=lambda f:f):
    import bpy
    s=bpy.context.scene
    a=s.objects[actor]
    shape=s.objects['Performance'].data.shape_keys.key_blocks
    assert len(set(channels))==len(channels) and 'Blink' in channels
    assert set(channels)<=set(FACE[CAST.index(actor)].split()+['Blink','BlinkLeft','BlinkRight'])
    # Sample armature-space deviation from bind, factor parent deviation out.
    # This avoids Euler conversion and VRM importer-specific bone rolls.
    bones=[a.pose.bones[n] for n in BONES]
    inv=vrm_bind(actor)
    parent=[BONES.index(b.parent.name) if b.parent else -1 for b in bones]
    buf=bytearray(struct.pack('<4siiiif',b'FK01',CAST.index(actor),FPS,end(id),len(channels),seconds(id)))
    for n in BONES+channels: buf.extend(n.encode('ascii')+b'\0')
    marks=[]
    for f in range(1,end(id)+1):
        t=clock(f)
        s.frame_set(int(t),subframe=t-int(t))
        shift=bones[0].matrix.translation-bones[0].bone.head_local
        mark=[]
        for n in ('leftEye','rightHand','rightIndexDistal','leftFoot'):
            v=a.pose.bones[n].matrix.translation-bones[0].matrix.translation
            mark.extend((-v.x,v.z,-v.y))
        marks.append(' '.join(f'{v:.7f}' for v in mark))
        row=[-shift.x,shift.z,-shift.y]
        delta=[b.matrix.to_quaternion()@r for b,r in zip(bones,inv)]
        for q,j in zip(delta,parent):
            if j>=0: q=delta[j].inverted()@q
            q.normalize()
            row.extend((q.x,-q.z,q.y,q.w))
        row.extend(shape[n].value for n in channels)
        assert all(map(math.isfinite,row))
        buf.extend(struct.pack('<%df'%len(row),*row))
    out=folder(id)
    out.mkdir(parents=True,exist_ok=True)
    (out/(actor+'.bytes')).write_bytes(buf)
    (out/(actor+'.marks')).write_text('\n'.join(marks),'ascii')
    print(id,actor,end(id),len(buf))
def camera(id,keys):
    folder(id).mkdir(parents=True,exist_ok=True)
    fields='f role x y z aimX aimY aimZ fov'.split()
    data=[dict(zip(fields,k,strict=True)) for k in keys]
    (folder(id)/'camera.json').write_text(json.dumps(dict(keys=data),indent=1),'utf8')

def validate(id):
    src=folder(id)
    for i,actor in enumerate(CAST):
        b=(src/(actor+'.bytes')).read_bytes()
        tag,role,fps,n,k,span=struct.unpack_from('<4siiiif',b)
        assert (tag,role,fps,n)==(b'FK01',i,FPS,end(id)) and abs(span-seconds(id))<.001 and 0<k<64
        *names,data=b[24:].split(b'\0',len(BONES)+k)
        names=[s.decode() for s in names]
        assert names[:len(BONES)]==BONES
        face=names[len(BONES):]
        assert 'Blink' in face and len(set(face))==k and set(face)<=set(FACE[i].split()+['Blink','BlinkLeft','BlinkRight'])
        width=3+4*len(BONES)+k
        assert len(data)==4*n*width
        for row in struct.iter_unpack('<%df'%width,data):
            assert all(map(math.isfinite,row)) and min(row[-k:])>=0 and max(row[-k:])<=1
            assert all(abs(sum(v*v for v in row[j:j+4])-1)<.001 for j in range(3,width-k,4))
    cam=src/'camera.json'
    if cam.exists():
        keys=json.loads(cam.read_text('utf8'))['keys']
        assert keys[0]['f']==1
        prev=0
        for key in keys:
            assert set(key)==set('f role x y z aimX aimY aimZ fov'.split()) and all(map(math.isfinite,key.values()))
            assert prev<key['f']<=end(id) and key['role'] in range(3) and 10<=key['fov']<=80
            prev=key['f']
    print('PASS',id,round(seconds(id),4),end(id))

if __name__=='__main__':
    args=sys.argv[1:]
    if args==['plan']:
        for name in ('summer','dusk','night','endings'):
            plan=[dict(id=id,actor=CAST[l['who']],text=l['text'],seconds=seconds(id),last=end(id),edits=EDITS.get(id,[]))
                  for id,l in LINES.items() if lane(id)==name]
            (HERE/name/'plan.json').write_text(json.dumps(plan,ensure_ascii=False,indent=2),'utf8')
    else:
        cmd,*ids=args
        assert cmd in ('check','publish') and ids
        if ids==['all']: ids=list(LINES)
        for id in ids: validate(id)
        if cmd=='publish':
            for id in ids:
                dst=CANON/'Hand'/lane(id)/id
                dst.mkdir(parents=True,exist_ok=True)
                for name in [a+'.bytes' for a in CAST]+['camera.json']:
                    src=folder(id)/name
                    if src.is_file(): (dst/name).write_bytes(src.read_bytes())
                    elif (dst/name).exists(): raise ValueError(f'Stale camera in {dst}')
