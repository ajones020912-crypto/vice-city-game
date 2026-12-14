# Recolours copies of Rocketbox textures for the lead characters (run in a folder holding m/ = Male_Adult_16/Textures,
# f/ = Female_Party_01/Textures): man's tee -> light blue; woman's tank -> grey, hair -> brown.
import numpy as np
from PIL import Image
def load(p): return np.asarray(Image.open(p).convert('RGBA')).astype(np.float32)/255
def save(a,p): Image.fromarray((np.clip(a,0,1)*255).astype(np.uint8),'RGBA').save(p)
def hsv(a):
    r,g,b=a[...,0],a[...,1],a[...,2]; mx=a[...,:3].max(-1); mn=a[...,:3].min(-1); d=mx-mn+1e-6
    h=np.where(mx==r,((g-b)/d)%6,np.where(mx==g,(b-r)/d+2,(r-g)/d+4))*60
    return h,(mx-mn)/(mx+1e-6),mx
def lum(a): return a[...,0]*.3+a[...,1]*.59+a[...,2]*.11
def tint(a,mask,col):
    L=lum(a); m=mask[...,None]; new=np.array(col)[None,None,:]*(L/max(1e-3,L[mask].mean()))[...,None]
    a[...,:3]=a[...,:3]*(1-m)+np.clip(new,0,1)*m
a=load('m/m019_body_color.tga'); H,W=a.shape[:2]; y,x=np.mgrid[0:H,0:W]/np.array([H,W])[:,None,None]; h,s,v=hsv(a)
region=((x>.33)&(x<.67)&(y<.87))|(((x<.33)|(x>.67))&(y>.43)&(y<.6))
tint(a,region&(h>190)&(h<250)&(s>.25),(0.56,0.78,0.88)); save(a,'m/m019_body_color.tga')
a=load('f/f010_body_color.tga'); H,W=a.shape[:2]; y,x=np.mgrid[0:H,0:W]/np.array([H,W])[:,None,None]; h,s,v=hsv(a)
tint(a,(s<.15)&(v>.45)&(y<.83)&(a[...,3]>.5),(0.55,0.55,0.57)); save(a,'f/f010_body_color.tga')
for fn in ['f/f010_head_color.tga','f/f010_opacity_color.tga']:
    a=load(fn); h,s,v=hsv(a); mask=(h>30)&(h<60)&(s>.18)&(v>.25)
    a[...,:3]=np.where(mask[...,None],a[...,:3]*np.array([.42,.30,.22]),a[...,:3]); save(a,fn)
