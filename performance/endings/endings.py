"""Blender -b --factory-startup --python-exit-code 1 -P performance/endings/endings.py
Optional -- 47 48 ... selects takes. Source charts are edited in beats.py, in playback frames.
"""
import sys, bpy
from pathlib import Path
sys.dont_write_bytecode=True
HERE=Path(__file__).resolve().parent
sys.path[:0]=[str(HERE),str(HERE.parent)]
import pose as p, takes as t

# Wrist orientations in right chest space. Finger axis, back of hand, elbow pole, roll share.
palms={
 'promise':(.95,.06,.47,-.12,-1,.12,-1,.16,-1,.56),
 'reach':(-.24,-.99,.43,-.47,-.16,-1,-1,.06,-1,.6),
 'choice':(.19,-.36,1,-.46,-.91,-.21,-1,.1,-1,.58),
 'fold':(.56,-.1,.84,-1,-.48,.04,-1,.1,-1,.54),
 'rest':(-.06,-.22,-1,-1,-.28,0,-.56,1,0,.45),
 'low':(.07,-.24,-1,-1,-.28,0,-.55,1,0,.46),
 'lift':(.28,-.85,-.59,-1,-.4,-.17,-1,.76,-.38,.49),
 'lap':(.56,-.88,-.23,-.83,-.59,-.34,-1,.4,-.8,.51),
 'in':(.63,-.43,.66,-.83,-.7,0,-1,.12,-1,.54),
 'heart':(1,.08,.42,-.08,-1,.15,-1,.2,-1,.59),
 'chin':(.65,0,.94,-.68,-1,.1,-1,.07,-1,.58),
 'read':(.25,.01,1,-.42,-1,.05,-1,.14,-1,.56),
 'dial':(.3,-.4,.91,-.44,-1,-.3,-1,.16,-1,.56),
 'ear':(.12,.24,1,-1,-.15,.12,-.36,-.62,-1,.54),
 'temple':(.16,.66,1,-1,-.33,.32,-.32,-.76,-1,.53),
 'claw':(.12,-.56,.87,-1,-.29,-.4,-1,.1,-1,.55),
 'halt':(-.21,-.19,1,-.42,1,.13,-1,.14,-1,.55),
 'guide':(-1,-.4,.54,-.58,-.91,-.1,-.85,.13,-1,.55),
 'guard':(.64,-.18,.92,-1,.64,.14,-1,.12,-1,.54),
 'edge':(.14,-1,.22,-1,-.12,-.2,-1,.14,-1,.53),
 'down':(.1,-1,-.21,-.32,-.22,1,-1,.18,-1,.56),
 'offer':(.14,-1,.38,-.55,-.22,-1,-1,.09,-1,.6),
 'out':(-.74,-.86,.24,-.39,-.06,-1,-1,.09,-1,.62),
 'fan':(-.67,-.49,.89,-.78,-.31,-.85,-1,.13,-1,.56),
 'side':(-.97,-.48,.35,-.28,-.09,-1,-1,.09,-1,.59),
 'waist':(.55,-.3,-1,-1,-.25,-.4,-1,.43,-.1,.48),
}
grips={
 'promise':(.31,.43,.52,.56,.45,.32),'reach':(.15,.26,.34,.43,.23,.58),
 'choice':(.49,.53,.58,.6,.34,.19),'fold':(.46,.61,.68,.74,.54,.22),'rest':(.26,.35,.43,.5,.31,.44),
 'slack':(.26,.35,.41,.52,.33,.41),'soft':(.16,.24,.31,.4,.26,.61),
 'curl':(.42,.56,.67,.72,.49,.32),'hold':(.6,.75,.81,.86,.61,.18),
 'fist':(.88,.94,.96,.93,.8,.1),'loose':(.31,.47,.54,.66,.42,.46),
 'stop':(.02,.04,.06,.12,.08,.62),'wide':(.02,.07,.13,.18,.07,1.31),
 'open':(.08,.14,.21,.32,.12,.9),'point':(.04,.64,.76,.83,.5,.38),
 'fine':(.09,.35,.46,.61,.29,.45),'phone':(.14,.21,.36,.63,.36,.45),
 'press':(.21,.26,.39,.66,.69,.34),'ache':(.32,.43,.48,.61,.3,.96),
 'strain':(.53,.59,.65,.79,.43,.78),'two':(.06,.09,.69,.78,.42,.83),
}
# Static expression swatches. Each beat controls the blend and can combine swatches.
swatches=[
 dict(calm='SeriousEyes65 BrowKnit22',decide='ResolveEyes89 BrowKnit68 CornersDown15',
      sly='SmirkEyes82 BrowLeft55 Crooked65',warm='JoyEyes64 CornersUp58 BrowRight20',
      laugh='LaughEyes88 CornersUp84',doubt='DisbeliefEyes80 BrowRight67 CornersDown30',
      lost='WorryEyes83 BrowRaise32 CornersDown52',tired='ExhaustedEyes88 BrowKnit44 CornersDown28',
      wince='PainEyes92 BrowKnit89 CornersDown56',alarm='FearEyes91 BrowRaise78 Constrict74 CornersDown48',
      hurt='HurtEyes84 BrowKnit54 CornersDown36',snap='RageEyes92 BrowKnit83 Constrict34',
      shock='WideEyes82 BrowRaise86 Constrict91 CornersDown35',narrow='Squint70 BrowKnit61'),
 dict(calm='KFocus65 KFocusBrow51 KPress34',sharp='KDefiant88 KDefiantBrow83 KPress63',
      stop='KFury88 KFuryBrow80 KClench67',shock='KAstonished91 KAstonishedBrow84 KIrisTight69 KGasp76',
      fear='KTerror90 KTerrorBrow87 KIrisTight89 KGasp80',hurt='KHurt79 KHurtBrow81 KFrown57',
      shy='KBashful82 KBashfulBrow66 KHalfSmile60',warm='KSmile76 KSmileBrow67 KSmileLip65',
      wary='KFocus73 KHurtBrow68 KTremble41',doubt='KAstonished53 KDefiantBrow69 KFrown52',
      brave='KDefiant72 KFocusBrow85 KHalfSmile55',soft='KBashful46 KHurtBrow42 KHalfSmile40'),
 dict(calm='LidRest56 BrowRest48 LipRest32',puzzled='LidConfused87 BrowConfused83 LipConfused71',
      lost='LidWorry89 BrowWorry81 LipWorry64',hurt='LidHurt82 BrowHurt88 LipHurt77',
      alarm='LidStartle86 BrowStartle89 LipStartle73 IrisTight50',fear='LidFear88 BrowFear88 LipFear78 IrisTight78',
      brave='LidScowl53 BrowScowl57 LipPurse61',dear='LidSmile64 BrowWorry58 LipSmile74',
      warm='LidSmile79 BrowSmile77 LipSmile76',joy='LidJoy94 BrowJoy91 LipJoy90',
      grin='LidSmile65 BrowJoy78 LipGrin89',tear='LidCry62 BrowCry74 LipCry53 Tears28')]
def rows(s):
 return [part.split() for part in s.split('/') if part.strip()]

def hand(s,side):
 wrist=[]; fingers=[]
 for f,x,y,z,d,g in rows(s):
  v=list(palms[d])
  for i in [0,3,6]: v[i]*=side
  wrist.append((int(f),int(x)*side,int(y),int(z),*v,d in ('temple','ear')))
  fingers.append((int(f),*grips[g]))
 return wrist,fingers

def expression(role,s):
 result=[]
 for f,*mix in rows(s):
  val={}
  for term in mix:
   name,amt=term.split(':') if ':' in term else (term,'100')
   if name not in swatches[role]:
    assert name in t.FACE[role].split()
    val[name]=int(amt)/100
    continue
   for k in swatches[role][name].split():
    ch=k[:-2]
    val[ch]=min(1,val.get(ch,0)+int(k[-2:])*int(amt)/10000)
  result.append((int(f),val))
 return result

def lids(s):
 result=[]
 for spec in s.split():
  fields=list(map(int,spec.split(':')))
  f,hold,peak=fields+[0,100][len(fields)-1:]
  result.extend([(f-4,0),(f,peak/100)])
  if hold: result.append((f+hold,peak/100))
  result.append((f+hold+5,0))
 return result

charts={}
# DialogueEdit retains the initial cry. Catch the first jolt on the cry,
# suspend the reach in the breath, then meet the next syllable at frame 59.
def vertigo_frame(f):
 if f<=31:return f
 if f<=38:return 31+round((f-31)*22/7)
 if f<=47:return 53+round((f-38)*23/9)
 return f+29

def take(id,actor,hips,chest,head,right,left,eyes,blink,face):
 role='OKM'.index(actor)
 tracks=[ [tuple(map(int,r)) for r in rows(c)] for c in (hips,chest,head,eyes)]
 tracks.extend([*hand(right,1),*hand(left,-1),lids(blink),expression(role,face)])
 if id=='49':
  tracks=[[(vertigo_frame(f),*key) for f,*key in track] for track in tracks]
 prev='46' if id[:2]=='47' else str(int(id[:2])-1)+id[2:]
 for i,(chart,n) in enumerate(zip(tracks,[7,8,4,3,15,7,15,7,2,2])):
  if not chart or chart[0][0]!=1:
   chart.insert(0,(1,0) if i==8 else (1,*charts[prev,role][i][-1][1:]))
  assert all(len(k)==n for k in chart) and all(a[0]<b[0] for a,b in zip(chart,chart[1:])) and chart[-1][0]<=t.end(id),(id,actor,i,chart)
 charts[id,role]=tracks

def sofa():
 # Sofa anchor is the seated hip center. Keep the two feet in front of it
 # through the weight transfer. Sample hips and legs together through the deep knee bend.
 p.last.clear()
 for f in range(1,p.stop+1):
  offset,h,*_=p.spine(f,True)
  for sg,side in [(1,'left'),(-1,'right')]:
   U,L,F=[side+n for n in ('UpperLeg','LowerLeg','Foot')]
   base=p.origin('hips')+offset+h@(p.origin(U)-p.origin('hips'))
   foot=p.origin(F)+p.V((.024*sg,-.337-.027*sg,0))
   u,l=p.bend(base,foot,p.V((sg*.20,-1,0)),p.bone(U).length,p.bone(L).length)
   def rot(n,d):
    return p.frameq(d,p.V((.14*sg,-1,0)))@p.frameq(p.bone(n).tail_local-p.origin(n),-p.Y).inverted()
   a,b=rot(U,u),rot(L,l)
   p.delta(f,U,h.inverted()@a)
   p.delta(f,L,a.inverted()@b)
   p.delta(f,F,b.inverted()@p.rz(sg*8))

def animate(id,role):
 actor=t.CAST[role]
 p.bind(actor,t.end(id))
 (p.pelvis,p.body,p.head,eyes,p.right,p.rg,p.left,p.lg,blink,face)=charts[id,role]
 curves={'Blink':blink}
 for n in sorted(set().union(*(v.keys() for f,v in face))):
  curves[n]=[(f,v.get(n,0)) for f,v in face]
 # The iris morph lives on the globe meshes. Give the sampler an in-memory
 # weight channel on Performance. VRM maps the name to the real eye meshes.
 obj=p.s.objects["Performance"]
 iris=("Constrict","KIrisTight","IrisTight")[role]
 if iris in curves and iris not in obj.data.shape_keys.key_blocks:
  obj.shape_key_add(name=iris,from_mix=False)
 # The temples and receiver are keyed relative to the head joint. Convert
 # these contact keys to chest coordinates before solving on the original rig.
 p.right=p.right.copy()
 p.left=p.left.copy()
 for arm in (p.right,p.left):
  fixed=[]
  for f,*w,contact in arm:
   if contact:
    _,_,c,center,g,pos=p.spine(f)
    inv=c.inverted()
    w[:3]=1000*(inv@(pos-center+g@(p.V(w[:3])*.001)))
    w[3:6]=inv@g@p.V(w[3:6])
    w[6:9]=inv@g@p.V(w[6:9])
   fixed.append((f,*w))
  arm[:]=fixed
 p.stamp()
 if id in ('54','60') and role==2: sofa()
 p.face(curves,eyes)
 t.export(id,actor,list(curves))

if __name__=='__main__':
 from beats import score
 from camera import shoot
 score(take)
 ids=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [id for id in t.LINES if t.lane(id)=='endings']
 assert all(t.lane(id)=='endings' for id in ids)
 for role,actor in enumerate(t.CAST):
  bpy.ops.wm.open_mainfile(filepath=str(t.ROOT/f'assets/{actor.lower()}/output/{actor}.blend'))
  for id in ids: animate(id,role)
 def publish_camera(id,keys):
  if id not in ids:return
  if id=='49':keys=[(vertigo_frame(f),*key) for f,*key in keys]
  t.camera(id,keys)
 shoot(publish_camera)
