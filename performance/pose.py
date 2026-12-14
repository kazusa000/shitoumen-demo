"""FK pose chart helpers adapted from the provided astra.py. Coordinates in mm."""
import bpy, math
from mathutils import Vector as V, Matrix as M, Quaternion as Q

def bind(actor,last_frame):
 global a,p,s,last,pivot,stop
 s=bpy.context.scene
 a=s.objects[actor]
 p=a.pose.bones
 pivot=origin('leftUpperArm').copy()
 pivot.x=0
 last={}
 stop=last_frame
 s.frame_start=1
 s.frame_end=stop
 s.render.fps=30
 s.render.fps_base=1
 a.animation_data_clear()
 s.objects['Performance'].data.shape_keys.animation_data_clear()
 for pb in p:
  pb.rotation_mode='QUATERNION'
  pb.matrix_basis=M.Identity(4)
 for shape in s.objects['Performance'].data.shape_keys.key_blocks: shape.value=0

def times(*charts,step):
 return sorted(set([1,stop]+[k[0] for chart in charts for k in chart]+list(range(1,stop+1,step))))

def face(curves,eyes):
 for f,x,y in eyes:
  for side in ['right','left']:delta(f,side+'Eye',rz(x)@rx(y))
 shapes=s.objects['Performance'].data.shape_keys.key_blocks
 for n,keys in curves.items():
  for f,v in keys:
   shapes[n].value=v
   shapes[n].keyframe_insert('value',frame=f,group=n)

X,Y,Z=[V(v) for v in [(1,0,0),(0,1,0),(0,0,1)]]
def rx(t):return Q(X,math.radians(t))
def ry(t):return Q(Y,math.radians(t))
def rz(t):return Q(Z,math.radians(t))
def att(yaw,pitch,roll):return rz(yaw)@rx(pitch)@ry(roll)
def bone(n):return p[n].bone
def basis(n):return bone(n).matrix_local.to_quaternion()
def origin(n):return bone(n).head_local
last={}
def key(f,n,q):
 q.normalize()
 if n in last and last[n].dot(q)<0:q.negate()
 last[n]=q.copy()
 pb=p[n];pb.rotation_quaternion=q;pb.keyframe_insert('rotation_quaternion',frame=f,group=n)
def delta(f,n,q):
 r=basis(n);key(f,n,r.inverted()@q@r)
# interpolate the authored pose charts with smooth monotonic tangents, no overshoot
def sample(t,keys):
 if t<=keys[0][0]:return keys[0][1:]
 if t>=keys[-1][0]:return keys[-1][1:]
 i=next(i for i,k in enumerate(keys) if t<=k[0])
 a,b=keys[i-1:i+1]
 if t==b[0]:return b[1:]
 h=b[0]-a[0];u=(t-a[0])/h
 def tangent(i,j):
  if i==0 or i==len(keys)-1:return 0
  l,k,r=keys[i-1:i+2]
  m=(k[j]-l[j])/(k[0]-l[0]);n=(r[j]-k[j])/(r[0]-k[0])
  return 0 if m*n<=0 else 2*m*n/(m+n)
 return [a[j]+(b[j]-a[j])*u*u*(3-2*u)+h*u*(1-u)*((1-u)*tangent(i-1,j)-u*tangent(i,j))for j in range(1,len(a))]
def frameq(v,normal): # positive X along limb, Z along dorsal normal
 x=v.normalized();y=normal.cross(x).normalized()
 return M((x,y,x.cross(y))).transposed().to_quaternion()
def bend(base,tip,pole,U,L):
 v=tip-base;d=min(U+L-.00025,v.length);d=max(d,abs(U-L)+.001)
 e=v.normalized();k=(pole-e*e.dot(pole)).normalized()
 along=(U*U-L*L+d*d)/(2*d);height=math.sqrt(max(0,U*U-along*along))
 mid=along*e+height*k
 return mid.normalized(),(e*d-mid).normalized()
def spine(f,stamp=False):
 x,y,z,yaw,pitch,roll=sample(f,pelvis)
 h=att(yaw,pitch,roll)
 turn,bow,tilt,rp,re,lp,le=sample(f,body)
 c=att(turn,bow,tilt);g=att(*sample(f,head))
 offset=.001*V((x,y,z))
 if stamp:
  p['hips'].location=basis('hips').inverted()@offset;p['hips'].keyframe_insert('location',frame=f,group='hips')
 prev=Q();pos=origin('hips')+offset
 for n,q,nxt in [('hips',h,'spine'),('spine',h.slerp(c,.42),'chest'),('chest',h.slerp(c,.8),'upperChest'),('upperChest',c,'neck'),('neck',c.slerp(g,.37),'head'),('head',g,None)]:
  if stamp:delta(f,n,prev.inverted()@q)
  if n=='upperChest':center=pos+c@(pivot-origin(n))
  if nxt:pos=pos+q@(origin(nxt)-origin(n))
  prev=q
 return offset,h,c,center,g,pos
def stamp():
 for f in times(pelvis,body,head,step=8):
  offset,h,c,center,g,pos=spine(f,True)
  for side,sg in [('left',1),('right',-1)]:
   U,L,F=[side+n for n in ('UpperLeg','LowerLeg','Foot')]
   thigh=origin('hips')+offset+h@(origin(U)-origin('hips'))
   foot=origin(F)+V((.024*sg,-.027*sg,0))
   u,l=bend(thigh,foot,V((.20*sg,-1,0)),bone(U).length,bone(L).length)
   def legq(n,v):
    return frameq(v,V((sg*.14,-1,0)))@frameq((bone(n).tail_local-origin(n)),-Y).inverted()
   qu=legq(U,u);ql=legq(L,l)
   delta(f,U,h.inverted()@qu);delta(f,L,qu.inverted()@ql);delta(f,F,ql.inverted()@rz(sg*8))
 
 
 for sg,side,chart in [(-1,'right',right),(1,'left',left)]:
  sh,U,L,H=[side+n for n in ('Shoulder','UpperArm','LowerArm','Hand')]
  for f in times(chart,body,step=5):
   offset,h,c,center,g,pos=spine(f)
   pro,elev=sample(f,body)[3:5] if sg<0 else sample(f,body)[5:]
   sq=rz(-sg*pro)@ry(-sg*elev);delta(f,sh,sq)
   shoulder=origin(sh)-pivot+sq@(origin(U)-origin(sh))
   k=list(sample(f,chart));w=.001*V(k[:3])
   u,l=bend(shoulder,w,V(k[9:12]),bone(U).length,bone(L).length)
   normal=-sg*u.cross(l).normalized()
   qu=frameq(sg*u,normal)@frameq(sg*(bone(U).tail_local-origin(U)),Z).inverted()
   qh=frameq(sg*V(k[3:6]),V(k[6:9]))
   # distribute twist between wrist and forearm
   endN=qh@Z;twist=math.atan2(l.dot(normal.cross(endN)),normal.dot(endN))
   ql=frameq(sg*l,Q(l,k[12]*twist)@normal)@frameq(sg*(bone(L).tail_local-origin(L)),Z).inverted()
   delta(f,U,sq.inverted()@qu);delta(f,L,qu.inverted()@ql);delta(f,H,ql.inverted()@qh)
 for sg,side,grip in [(-1,"right",rg),(1,"left",lg)]:
  for f,*v in grip:
   for i,name in enumerate(['Index','Middle','Ring','Little']):
    for j,part in enumerate(['Proximal','Intermediate','Distal']):
     n=side+name+part
     delta(f,n,rz(sg*[-4,-1,3,7][i]*v[5]*(j==0))@ry(sg*([67,79,44][j]*v[i]+[4,-6,9,3][i]*(j==0))))
   for j,part in enumerate(['Metacarpal','Proximal','Distal']):
    t=v[4];delta(f,side+'Thumb'+part,rx([30,13,0][j]*t)@ry(sg*[3,5,12][j]*t)@rz(sg*([14,27,19][j]*t-4)))
 
 