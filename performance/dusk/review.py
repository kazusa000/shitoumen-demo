"""Offline framing and continuity checks on a complete export. Plain Python + NumPy."""
import sys,json,struct
from pathlib import Path
import numpy as np
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
import takes as t

def points(n,a):
    role=t.CAST.index(a)
    file=t.folder(str(n))/a
    data=file.with_suffix('.bytes').read_bytes()
    k=struct.unpack_from('<i',data,16)[0]
    rows=np.frombuffer(data[24:].split(b'\0',54+k)[-1],'<f').reshape(-1,219+k)
    marks=np.loadtxt(file.with_suffix('.marks')).reshape(len(rows),4,3)
    rest=[[0,.944,0],[0,.943,-.015],[0,.873,-.010]][role]
    pos=marks+rows[:,None,:3]+np.array(rest)
    x,y,z,yaw,scale=[(-.44,.00811,.758,132,1.04),(1.02,.00493,1.22,-126,.955),(.85,.00273,.018,-125,1.025)][role]
    if n==27 and role==1:x,z,yaw=-1.451,-1.237,92
    if n in (20,21):
        if role==1:x,z,yaw=.97,1.235,-96
        if role==2:x,z,yaw=.83,-.028,-53
    if n==19 and role==2:x,z,yaw=.85,1.31,-112
    def world(v,x,z,yaw):
        c,s=np.cos(np.radians(yaw)),np.sin(np.radians(yaw))
        return scale*v@np.array([[c,0,-s],[0,1,0],[s,0,c]])+[x,y,z]
    out=world(pos,x,z,yaw)
    if n in (17,18) and role==2:
        i=227 if n==17 else 0
        out[i:]=world(pos[i:],-1.446,-1.209,92)
    return out,rows

def project(v,k):
    pos,aim=k[:3],k[3:6]
    f=aim-pos
    f/=np.linalg.norm(f)
    right=np.cross([0,1,0],f)
    right/=np.linalg.norm(right)
    up=np.cross(f,right)
    d=v-pos
    return .5+(d@np.array([right*9/16,-up]).T)/(2*np.tan(np.radians(k[6]/2))*(d@f)[...,None])

# Only these cuts are full-frame inserts, not an actor portrait.
inserts={18:{1,53},19:{191},20:{79},21:{71},22:{110,202},23:{1},24:{105,278},27:{18},34:{96}}
def views(n):
    keys=json.loads((t.folder(str(n))/'camera.json').read_text('utf8'))['keys']
    prev=None
    for i,k in enumerate(keys):
        next_k=keys[i+1] if i+1<len(keys) else None
        if prev!=k['role']:start=k['f']
        prev=k['role']
        def vec(key):return np.array([key[a] for a in 'x y z aimX aimY aimZ fov'.split()],float)
        a=vec(k)
        end=next_k['f'] if next_k else t.end(str(n))+1
        b=vec(next_k) if next_k and prev==next_k['role'] else a
        for f in range(k['f'],end):
            u=(f-k['f'])/(end-k['f'])
            yield f,start,prev,a+u*u*(3-2*u)*(b-a)

def review():
    previous={}
    for n in range(17,37):
        clips=[points(n,a) for a in t.CAST]
        for role,(ps,data) in enumerate(clips):
            assert np.isfinite(ps).all()
            assert len(ps)==t.end(str(n))
            q=data[:,3:219].reshape(len(data),54,4)
            if role in previous and (n,role) not in [(19,2),(27,1),(28,1)]:
                diff=abs((previous[role]*q[0]).sum(1))
                if diff.min()<.99999:print('Join',n,role,t.BONES[diff.argmin()],diff.min())
            previous[role]=q[-1]
            d=np.rad2deg(2*np.arccos(np.clip(abs((q[1:]*q[:-1]).sum(2)),0,1)))
            if (n,role)==(18,2):d[35]=0 # edit, hidden by reverse
            i,j=np.unravel_index(d.argmax(),d.shape)
            if d[i,j]>24:print('Fast joint',n,role,i+2,t.BONES[j],d[i,j])
        ranges={}
        for f,start,r,v in views(n):
            if start in inserts.get(n,set()):continue
            screen=project(clips[r][0][f-1],v)
            ranges.setdefault((start,r),[]).append(screen)
        for (start,r),frames in ranges.items():
            uv=np.array(frames)
            eyes=uv[:,0]
            print(n,start,t.CAST[r][0], 'eye x,y %',*(np.round(np.r_[eyes.min(0),eyes.max(0)]*100).astype(int).tolist()),
                'index y min',int(uv[:,2,1].min()*100))
if __name__=='__main__':review()
