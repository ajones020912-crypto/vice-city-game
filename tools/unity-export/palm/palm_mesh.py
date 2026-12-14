# Builds palm.glb: node palm_lod0 / palm_lod1, origin at the trunk base, trunk bending towards +X (local),
# 7 m to the crown like the browser game's palm (PALM.top = [1.1, 7]).
import numpy as np, math, json, struct, random, io
from PIL import Image
def build(lod):
    rnd=random.Random(3)
    prims={'bark':[], 'frond':[], 'dead':[], 'nut':[]}
    def add(mat,V,N,UV,I): prims[mat].append((np.array(V,np.float32),np.array(N,np.float32),np.array(UV,np.float32),np.array(I,np.uint32)))
    H,bend=7.0,1.1
    def axis(t): return np.array([bend*t*t,H*t,0.0])
    sides,rings=(12,26) if lod==0 else (6,8)
    V=[];N=[];UV=[];I=[];arc=0;prev=None
    for r in range(rings+1):
        t=r/rings; c=axis(t); tan=axis(min(1,t+1e-3))-axis(max(0,t-1e-3)); tan/=np.linalg.norm(tan)
        side=np.cross(tan,[0,0,1]); side/=np.linalg.norm(side); up=np.cross(side,tan)
        rad=0.3-0.13*t+0.16*math.exp(-t*16)+0.012*math.sin(t*90)
        if prev is not None: arc+=np.linalg.norm(c-prev)
        prev=c
        for k in range(sides+1):
            a=k/sides*2*math.pi; d=side*math.cos(a)+np.array([0,0,1.0])*math.sin(a)
            d=d-tan*np.dot(d,tan); d/=np.linalg.norm(d)
            V.append(c+d*rad); N.append(d); UV.append([k/sides*2,arc/1.0])
    for r in range(rings):
        for k in range(sides):
            a=r*(sides+1)+k; b=a+sides+1
            I+= [a,b,a+1, a+1,b,b+1]
    add('bark',V,N,UV,I)
    top=axis(1.0)
    # crown shaft: short dark cone of frond bases
    V=[];N=[];UV=[];I=[]
    cs=10 if lod==0 else 5
    for r,(y,rad) in enumerate([(-0.25,0.2),(0.25,0.34),(0.55,0.28),(0.75,0.12)]):
        for k in range(cs+1):
            a=k/cs*2*math.pi; d=np.array([math.cos(a),0,math.sin(a)])
            V.append(top+[0,y,0]+d*rad); N.append(d); UV.append([k/cs,0.3+r*0.1])
    for r in range(3):
        for k in range(cs):
            a=r*(cs+1)+k; b=a+cs+1; I+=[a,b,a+1,a+1,b,b+1]
    add('bark',V,N,UV,I)
    # fronds
    nlive=16 if lod==0 else 9; seg=14 if lod==0 else 6
    def frond(mat,az,elev,L,droop,width,fold):
        V=[];N=[];UV=[];I=[]
        dirh=np.array([math.cos(az),0,math.sin(az)]); lat=np.array([-math.sin(az),0,math.cos(az)])
        p=top+np.array([0,0.6,0])+dirh*0.15; th=elev; ds=L/seg
        for s in range(seg+1):
            u=s/seg
            fwd=dirh*math.cos(th)+np.array([0,1.0,0])*math.sin(th)
            upv=np.cross(lat,fwd); upv/=np.linalg.norm(upv)
            w=width*(0.25+0.75*min(1,u*6))
            f=fold*(0.6+0.4*u)
            for a in (-1,0,1):
                pos=p+lat*a*w*math.cos(f)-upv*abs(a)*w*math.sin(f)
                V.append(pos); N.append(upv); UV.append([u,0.5+0.5*a])
            p=p+fwd*ds; th-=droop*ds*(0.4+1.6*u)
        for s in range(seg):
            a=s*3;b=a+3
            I+=[a,b,a+1,a+1,b,b+1, a+1,b+1,a+2,a+2,b+1,b+2]
        add(mat,V,N,UV,I)
    for i in range(nlive):
        az=i/nlive*2*math.pi+rnd.uniform(-.15,.15); tier=(i*7)%nlive/nlive
        frond('frond',az,math.radians(70-75*tier+rnd.uniform(-8,8)),rnd.uniform(3.8,4.6),rnd.uniform(0.18,0.3)+0.1*tier,rnd.uniform(0.85,1.0),math.radians(rnd.uniform(18,30)))
    if lod==0:
        for i in range(4):
            az=rnd.uniform(0,2*math.pi)
            frond('dead',az,math.radians(-60+rnd.uniform(-10,10)),rnd.uniform(2.8,3.4),0.08,0.6,math.radians(40))
        # coconuts
        V=[];N=[];UV=[];I=[]
        for c in range(7):
            a=c/7*2*math.pi+rnd.uniform(-.2,.2); ctr=top+np.array([math.cos(a)*0.32,0.2+rnd.uniform(-.1,.08),math.sin(a)*0.32])
            base=len(V); n1,n2=6,8
            for y in range(n1+1):
                ph=math.pi*y/n1
                for x in range(n2+1):
                    th=2*math.pi*x/n2; d=np.array([math.sin(ph)*math.cos(th),math.cos(ph)*1.1,math.sin(ph)*math.sin(th)])
                    V.append(ctr+d*0.12); N.append(d/np.linalg.norm(d)); UV.append([x/n2,y/n1])
            for y in range(n1):
                for x in range(n2):
                    a0=base+y*(n2+1)+x;b0=a0+n2+1; I+=[a0,a0+1,b0,a0+1,b0+1,b0]
        add('nut',V,N,UV,I)
    out={}
    for m,parts in prims.items():
        if not parts: continue
        Vs=[];Ns=[];Us=[];Is=[];off=0
        for V,N,U,Iq in parts: Vs.append(V);Ns.append(N);Us.append(U);Is.append(Iq+off);off+=len(V)
        out[m]=(np.concatenate(Vs),np.concatenate(Ns),np.concatenate(Us),np.concatenate(Is))
    return out

def png(path,mode=None):
    im=Image.open(path); bio=io.BytesIO()
    if im.mode=='RGBA': im.save(bio,'PNG',optimize=True); return bio.getvalue(),'image/png'
    im.convert('RGB').save(bio,'JPEG',quality=88); return bio.getvalue(),'image/jpeg'
bin_=bytearray(); views=[]; acc=[]
def view(data,target=None):
    global bin_
    while len(bin_)%4: bin_.append(0)
    views.append({'buffer':0,'byteOffset':len(bin_),'byteLength':len(data),**({'target':target} if target else {})}); bin_+=data; return len(views)-1
def accessor(arr,typ,comp,target):
    v=view(arr.tobytes(),target); a={'bufferView':v,'componentType':comp,'count':len(arr),'type':typ}
    if typ=='VEC3': a['min']=arr.min(0).tolist(); a['max']=arr.max(0).tolist()
    acc.append(a); return len(acc)-1
images=[];textures=[]
def tex(path):
    d,mime=png(path); images.append({'bufferView':view(d),'mimeType':mime}); textures.append({'source':len(images)-1,'sampler':0}); return len(textures)-1
mats={'bark':{'name':'palm_bark','pbrMetallicRoughness':{'baseColorTexture':{'index':tex('bark.png')},'metallicFactor':0,'roughnessFactor':0.9},'normalTexture':{'index':tex('bark_n.png')}},
      'frond':{'name':'palm_frond','pbrMetallicRoughness':{'baseColorTexture':{'index':tex('frond.png')},'metallicFactor':0,'roughnessFactor':0.7},'alphaMode':'MASK','alphaCutoff':0.45,'doubleSided':True},
      'dead':{'name':'palm_dead','pbrMetallicRoughness':{'baseColorTexture':{'index':tex('frond_dead.png')},'metallicFactor':0,'roughnessFactor':0.85},'alphaMode':'MASK','alphaCutoff':0.45,'doubleSided':True},
      'nut':{'name':'palm_nut','pbrMetallicRoughness':{'baseColorFactor':[0.1,0.085,0.03,1],'metallicFactor':0,'roughnessFactor':0.6}}}
mat_order=list(mats); meshes=[]; nodes=[]
for lod in (0,1):
    g=build(lod); prims=[]
    for m,(V,N,U,I) in g.items():
        prims.append({'attributes':{'POSITION':accessor(V,'VEC3',5126,34962),'NORMAL':accessor(N,'VEC3',5126,34962),'TEXCOORD_0':accessor(U,'VEC2',5126,34962)},'indices':accessor(I,'SCALAR',5125,34963),'material':mat_order.index(m)})
        print('lod',lod,m,len(V),'verts',len(I)//3,'tris')
    meshes.append({'name':'palm_lod%d'%lod,'primitives':prims}); nodes.append({'name':'palm_lod%d'%lod,'mesh':lod})
gl={'asset':{'version':'2.0','generator':'vice-city palm'},'scene':0,'scenes':[{'nodes':[0,1]}],'nodes':nodes,'meshes':meshes,
    'materials':[mats[m] for m in mat_order],'textures':textures,'images':images,'samplers':[{'magFilter':9729,'minFilter':9987,'wrapS':10497,'wrapT':10497}],
    'accessors':acc,'bufferViews':views,'buffers':[{'byteLength':len(bin_)}]}
while len(bin_)%4: bin_.append(0)
js=json.dumps(gl,separators=(',',':')).encode(); js+=b' '*((4-len(js)%4)%4)
glb=struct.pack('<III',0x46546C67,2,12+8+len(js)+8+len(bin_))+struct.pack('<II',len(js),0x4E4F534A)+js+struct.pack('<II',len(bin_),0x004E4942)+bytes(bin_)
open('palm.glb','wb').write(glb); print('palm.glb',len(glb))
