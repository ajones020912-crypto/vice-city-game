# Procedural palm textures: bark.png (tiles vertically, ringed trunk with leaf-base scars) and frond.png (RGBA,
# length along x, leaflets either side of the rachis).
import numpy as np, math, random
from PIL import Image, ImageDraw, ImageFilter
rng=np.random.default_rng(7); random.seed(7)
def noise(h,w,scale,oct=4):
    out=np.zeros((h,w))
    for o in range(oct):
        s=max(1,int(scale/(2**o))); g=rng.random((h//s+2,w//s+2))
        im=Image.fromarray((g*255).astype(np.uint8)).resize((w+2*s,h+2*s),Image.BICUBIC)
        out+=np.asarray(im,dtype=float)[s:s+h,s:s+w]/255/(2**o)
    return out/out.max()
# ---- bark 512x512, 4 rings per tile
H=W=512; y=np.arange(H)[:,None]/H; x=np.arange(W)[None,:]/W
n=noise(H,W,64); n2=noise(H,W,8,3)
ringpos=(y*8+0.03*np.sin(x*2*np.pi*1+1.3)+0.08*n)%1.0
ridge=np.exp(-((ringpos-0.5)/0.12)**2)          # raised leaf-scar ring
groove=np.exp(-((ringpos-0.92)/0.06)**2)
fibre=0.5+0.5*np.sin(x*2*np.pi*48+n*6)          # vertical fibres
h=0.55*ridge-0.45*groove+0.12*fibre*(1-ridge)+0.25*n2
base=np.array([0.47,0.42,0.36]); dark=np.array([0.27,0.23,0.19]); light=np.array([0.66,0.62,0.55])
c=base[None,None,:]*(0.8+0.35*n[...,None])
c=c*(1-groove[...,None]*0.3)+light*ridge[...,None]*0.18*(0.6+0.4*n2[...,None])
c=c*(0.92+0.1*fibre[...,None])
Image.fromarray((np.clip(c,0,1)**(1/1.0)*255).astype(np.uint8)).save('bark.png')
# normal from height
hy,hx=np.gradient(h); nrm=np.dstack([-hx*6,hy*6,np.ones_like(h)]); nrm/=np.linalg.norm(nrm,axis=2,keepdims=True)
Image.fromarray(((nrm*0.5+0.5)*255).astype(np.uint8)).save('bark_n.png')
# ---- frond 1024x256: x = 0 at the trunk, 1 at the tip; y = across (0.5 rachis)
FW,FH=2048,512; img=Image.new('RGBA',(FW,FH),(0,0,0,0)); d=ImageDraw.Draw(img)
def lerp(a,b,t): return tuple(int(a[i]+(b[i]-a[i])*t) for i in range(len(a)))
n_leaf=88
for side in (-1,1):
    for i in range(n_leaf):
        t=0.06+0.93*i/n_leaf+random.uniform(-.004,.004)
        if random.random()<0.06: continue               # torn gaps
        prof=math.sin(math.pi*(0.08+0.9*t))**0.7         # leaflet length along the frond
        L=(0.47*FH)*prof*random.uniform(.85,1.05)
        ang=math.radians(random.uniform(48,62))          # swept towards the tip
        x0=t*FW; y0=FH/2+side*6
        x1=x0+math.cos(ang)*L*1.0; y1=y0+side*math.sin(ang)*L
        wid=FH*0.022*(0.7+0.5*prof)
        # leaflet: narrow lanceolate polygon with a slight curve
        pts_l=[];pts_r=[]
        for k in range(13):
            u=k/12; px=x0+(x1-x0)*u+side*0*u; py=y0+(y1-y0)*u+ (8*u*u)*side
            ww=wid*math.sin(math.pi*min(1,u*1.05))**0.6*(1-0.85*u**3)
            dx,dy=(x1-x0),(y1-y0); ln=math.hypot(dx,dy); nx,ny=-dy/ln,dx/ln
            pts_l.append((px+nx*ww,py+ny*ww)); pts_r.append((px-nx*ww,py-ny*ww))
        g=random.uniform(0,1)
        col=lerp((52,98,38),(86,128,46),g); tip=lerp((120,128,58),(150,140,70),random.random())
        d.polygon(pts_l+pts_r[::-1],fill=col+(255,))
        # dry tip
        if random.random()<0.45:
            m=len(pts_l)-3; d.polygon(pts_l[m:]+pts_r[m:][::-1],fill=tip+(255,))
        # midrib
        d.line([(x0,y0),(x0+(x1-x0)*.9,y0+(y1-y0)*.9)],fill=lerp(col,(150,170,90),.5)+(255,),width=2)
# rachis
d.line([(0,FH/2),(FW,FH/2)],fill=(120,118,70,255),width=10)
d.line([(0,FH/2-3),(FW,FH/2-3)],fill=(150,148,95,255),width=3)
# shading noise in colour, keep alpha
a=np.asarray(img).astype(float); nn=noise(FH,FW,48)
a[...,:3]*=(0.68+0.34*nn[...,None])
img=Image.fromarray(np.clip(a,0,255).astype(np.uint8),'RGBA')
img.resize((1024,256),Image.LANCZOS).save('frond.png')
# dead frond (brown)
b=np.asarray(img).astype(float); g=b[...,:3].mean(-1,keepdims=True)
b[...,:3]=g*np.array([1.25,0.95,0.6])*0.95
Image.fromarray(np.clip(b,0,255).astype(np.uint8),'RGBA').resize((1024,256),Image.LANCZOS).save('frond_dead.png')
print('ok')
