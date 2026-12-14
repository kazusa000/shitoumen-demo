"""Run with plain Python and numpy after export. Check motion, framing and continuity."""
from pathlib import Path
import numpy as np, struct, json,sys
sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
import takes as t
def unit(a): return a/np.linalg.norm(a,axis=-1,keepdims=True)
def angle(a,b): return np.rad2deg(2*np.arccos(np.clip(abs((a*b).sum(-1)),0,1)))
last={}
shots=json.loads((Path(__file__).with_name('plan.json')).read_text('utf8'))
for line in shots:
 id=line['id']
 assert (t.folder(id)/'camera.json').is_file(),id
 n=t.end(id)
 keys=json.loads((t.folder(id)/'camera.json').read_text())['keys']
 keys=np.array([[k[a] for a in 'f role x y z aimX aimY aimZ fov'.split()]for k in keys])
 i=np.searchsorted(keys[:,0],np.arange(1,n+1),side='right')-1
 a=keys[i];b=keys[np.minimum(i+1,len(keys)-1)]
 u=((1+np.arange(n)-a[:,0])/np.maximum(1,b[:,0]-a[:,0])*(a[:,1]==b[:,1]))[:,None]
 cam=a+(b-a)*u*u*(3-2*u)
 lens=cam[:,2:5]
 front=unit(cam[:,5:8]-lens)
 side=unit(np.cross([0,1,0],front))
 up=np.cross(front,side)
 for role,actor in enumerate(t.CAST):
  tag=id+actor[0]
  raw=(t.folder(id)/(actor+'.bytes')).read_bytes()
  k=struct.unpack_from('<i',raw,16)[0]
  data=np.frombuffer(raw[24:].split(b'\0',54+k)[-1],'<f').reshape(n,-1)
  q=data[:,3:219].astype(float).reshape(n,54,4)
  q=q/np.linalg.norm(q,axis=2,keepdims=True)
  speed=angle(q[1:],q[:-1])
  for j in np.nonzero(speed.max(0)>18)[0]:
   print('FAST',tag,t.BONES[j],speed[:,j].argmax()+2,round(speed[:,j].max(),1))
  key=(role,id.endswith('B'))
  # The two witnesses have no memory of the discharge after the warp.
  if key in last and not (id=='50' and role in (1,2)):
   d=angle(q[0],last[key])
   if d.max()>1: print('CUT',tag,t.BONES[d.argmax()],round(d.max(),2))
  last[key]=q[-1]
  m=np.loadtxt(t.folder(id)/(actor+'.marks')).reshape(n,4,3)
  assert np.isfinite(m).all()
  if tag in ('54M','60M'):
   foot=m[:,3]+data[:,:3]
   assert np.max(np.ptp(foot,axis=0))<.0005,(tag,'planted foot')
  x,y,z,yaw,scale,hips=[(-.44,.008,.758,132,1.04,.944),(1.02,.005,1.22,-126,.955,.943),(.85,.003,.018,-125,1.025,.8733)][role]
  if role==2 and id in ('54','60'):x,z,yaw=-1.56,-1.27,92
  if role==2 and id in ('63','64'):x,z,yaw=.56,-1.46,-70
  if role and id in ('47','48'):x,z,yaw=(.97,1.235,-96) if role==1 else (.83,-.028,-53)
  c,s=np.cos(np.deg2rad(yaw)),np.sin(np.deg2rad(yaw))
  points=(m+(data[:,:3]+[0,hips,0])[:,None,:])@np.array([[c,0,-s],[0,1,0],[s,0,c]])*scale+[x,y,z]
  def project(point):
   D=point-lens
   h=2*np.tan(np.deg2rad(cam[:,8]/2))*(front*D).sum(-1)
   return .5+.5625*(side*D).sum(-1)/h,.5-(up*D).sum(-1)/h
  X,Y=project(points[:,0])
  visible=(cam[:,1]==role)
  bad=np.where(visible&((X<.1)|(X>.9)|(Y<.19)|(Y>.54)))[0]
  if len(bad):print('FRAME',tag,bad[0]+1,bad[-1]+1,'x',X[bad].min().round(2),X[bad].max().round(2),'y',Y[bad].min().round(2),Y[bad].max().round(2))
  if tag in sys.argv:
   for j in range(0,n,12):
    print(tag,j+1,'eye',points[j,0].round(2),'proj',round(X[j],2),round(Y[j],2),'finger',*[round(r[j],2) for r in project(points[:,2])])

