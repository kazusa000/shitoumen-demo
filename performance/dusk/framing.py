"""Optional small depth previews, using posed mesh triangles; never writes a .blend."""
import sys,bpy,math,numpy as np
from pathlib import Path
sys.dont_write_bytecode=True
here=Path(__file__).resolve().parent
sys.path[:0]=[str(here),str(here.parent)]
import pose as p,takes as t
from review import views,project
frames={17:[63,148,235],18:[18,64,134],19:[59,100,180],20:[18,60,130,202],21:[47,193],22:[26,188],23:[50,104],24:[45,173,248],25:[104,153],26:[27,116],27:[53,78,101,168],28:[13,112,222],29:[143,205],30:[75,121],31:[130,242],32:[24,145,256,331,355],33:[43,150],34:[74,193,205,238,290],35:[27,75,149,259],36:[31,91,188,220,232]}
w,h=208,117
depths={(n,f):np.full((h*w,),1.e6) for n,fr in frames.items() for f in fr}
colors={k:np.full((h*w,3),.055) for k in depths}
def draw(id,a,channels):
 n=int(id)
 r=t.CAST.index(a)
 x,y,z,yaw,scale=[(-.44,.00811,.758,132,1.04),(1.02,.00493,1.22,-126,.955),(.85,.00273,.018,-125,1.025)][r]
 if n==27 and r==1:x,z,yaw=-1.451,-1.237,92
 if n in (20,21):
  if r==1:x,z,yaw=.97,1.235,-96
  if r==2:x,z,yaw=.83,-.028,-53
 if n==19 and r==2:x,z,yaw=.85,1.31,-112
 if n==18 and r==2:x,z,yaw=-1.446,-1.209,92
 c,s=np.cos(np.radians(yaw)),np.sin(np.radians(yaw))
 R=np.array([[-c,0,s],[-s,0,-c],[0,1,0]])
 for f,start,role,v in views(n):
  if (n,f) not in depths:continue
  forward=v[3:6]-v[:3];forward/=np.linalg.norm(forward)
  if (np.array([x,1.2,z])-v[:3])@forward<-.55 and (n,r)!=(18,2):continue
  p.s.frame_set(f)
  dg=bpy.context.evaluated_depsgraph_get()
  for o in p.s.objects:
   if o.type!='MESH' or o.name in ('Cornea','Catchlight'):continue
   mesh=o.evaluated_get(dg).data
   xyz=np.empty((len(mesh.vertices),3),np.float32)
   mesh.vertices.foreach_get('co',xyz.ravel())
   pts=scale*xyz@R+[x,y,z]
   depth=(pts-v[:3])@forward
   uv=project(pts,v)*[w,h]
   tri=np.empty((len(mesh.loop_triangles),3),np.int32)
   mesh.loop_triangles.foreach_get('vertices',tri.ravel())
   uvw=uv[tri]
   lo=np.maximum(0,np.ceil(uvw.min(1)).astype(int))
   hi=np.minimum([w-1,h-1],np.floor(uvw.max(1)).astype(int))
   valid=(lo<=hi).all(1)&(depth[tri].min(1)>.04)
   tri,lo,hi=tri[valid],lo[valid],hi[valid]
   if not len(tri):continue
   A,B,C=pts[tri].transpose((1,0,2))
   normal=np.cross(B-A,C-A)
   normal/=np.maximum(1.e-10,np.linalg.norm(normal,axis=1)[:,None])
   light=.15+.85*abs(normal@(forward-[0,.4,0]))
   base={'Tresses':[[.045,.04,.05],[.3,.07,.045],[.05,.06,.12]][r],'Wardrobe':[[.65,.68,.72],[.48,.27,.15],[.14,.42,.71]][r],'Sunhat':[.86,.85,.77],'Performance':[1,.65,.48]}.get(o.name,[.1,.09,.08])
   width=hi[:,0]-lo[:,0]+1
   num=width*(hi[:,1]-lo[:,1]+1)
   ix=np.repeat(np.arange(len(tri)),num)
   offset=np.arange(len(ix))-np.repeat(np.cumsum(num)-num,num)
   X,Y=(lo[ix]+np.stack([offset%width[ix],offset//width[ix]],1)).T
   a0,b0,c0=uv[tri].transpose((1,0,2))
   bx,by=(b0-a0).T;cx,cy=(c0-a0).T
   det=bx*cy-cx*by+1.e-12
   u=((X-a0[ix,0])*cy[ix]-(Y-a0[ix,1])*cx[ix])/det[ix]
   v2=((Y-a0[ix,1])*bx[ix]-(X-a0[ix,0])*by[ix])/det[ix]
   mask=(u>=0)&(v2>=0)&(u+v2<=1)
   j=ix[mask];pixel=(X+Y*w)[mask]
   d=depth[tri[j]]
   zpix=d[:,0]+(d[:,1]-d[:,0])*u[mask]+(d[:,2]-d[:,0])*v2[mask]
   np.minimum.at(depths[n,f],pixel,zpix)
   near=zpix==depths[n,f][pixel]
   colors[n,f][pixel[near]]=light[j[near],None]*base
t.export=draw
sys.argv=['--',*t.CAST]
import stage
canvas=np.ones((10*h,6*w,4),np.float32)
for i,((n,f),pic) in enumerate(colors.items()):
 y,x=divmod(i,6)
 dst=canvas[y*h:y*h+h,x*w:x*w+w,:3]
 dst[:]=pic.reshape(h,w,3)
 dst[int(h*.76):]*=.23
 dst[0]=0;dst[:,0]=0
 if n in [19,29] and f>=t.seconds(str(n))*10.2:dst[12:91,137:192]*=.23
img=bpy.data.images.new('proof',width=6*w,height=10*h)
img.pixels.foreach_set(np.ascontiguousarray(canvas[::-1]).ravel())
img.filepath_raw=str(here/'proof.png')
img.file_format='PNG'
img.save()
