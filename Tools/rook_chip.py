"""Blender background script. Generate the two inlays and rim print of a casino chip."""
import bpy, sys
# Pass -- --knight to bake a clean knight chip instead of the stained rook.
knight="--knight" in sys.argv
from pathlib import Path
import numpy as np
rng=np.random.default_rng(7131)
size=1024
v,u=np.mgrid[:size,:size]
x=(u+.5)/512-1
y=(v+.5)/512-1
a=np.arctan2(y,x)
r=np.hypot(x,y)
white=np.array([.948,.914,.828])
black=np.array([.068,.073,.081])
brass=np.array([.75,.58,.33])
def field(n):
    grid=rng.normal(size=(n+1,n+1))
    a,b=u*n/size,v*n/size
    i,j=a.astype(int),b.astype(int)
    a-=i;b-=j
    return (grid[j,i]*(1-a)+grid[j,i+1]*a)*(1-b)+(grid[j+1,i]*(1-a)+grid[j+1,i+1]*a)*b
def face(back):
    c=np.empty((size,size,4),dtype='f')
    rgb=c[:,:,:3]
    rgb[:]=black
    c[:,:,3]=(r<.998)
    def paint(mask,color): rgb[mask]=color
    def line(rad,width,color):paint(abs(r-rad)<width,color)
    # Eight pairs of edge inserts, continued onto the rolled outer edge.
    phi=abs((a+np.pi/8)%(np.pi/4)-np.pi/8)
    paint((r>.783)&((phi<.112)|(abs(phi-.164)<.019)),white)
    line(.755,.006,brass);line(.772,.003,brass);line(.737,.003,white*.6)
    paint((phi*1.5+abs(r-.862)<.041),black)
    paint((abs(phi-np.pi/8)*1.2+abs(r-.86)<.044),white)
    paint((r<.699)&(r>.645)&(np.cos(56*a)>.08),white)
    line(.617,.006,brass)
    paint(r<.601,white)
    line(.568,.004,black);line(.55,.0025,black)
    line(.525,.0035,brass)
    if back and knight:
        # Match the rook's brass offset, stepped foot and black silhouette.
        # Inset the eye and mane so they remain visible at inventory scale.
        def horse(x,y):
            z=abs(x)
            heights=[-.258,-.208,-.14,-.06,.02,.08,.15,.22,.27,.30,.32,.325]
            left=np.interp(y,heights,[-.207,-.185,-.123,-.038,.016,.035,.03,-.06,-.12,-.094,-.028,.016])
            right=np.interp(y,heights,[.23,.213,.217,.25,.264,.259,.247,.207,.15,.096,.056,.016])
            neck=(y>-.258)&(y<.325)&(x>left)&(x<right)
            levels=[-.055,-.04,.01,.045,.11,.16,.215,.25,.276,.30,.31]
            muzzle=np.interp(y,levels,[-.259,-.30,-.335,-.326,-.27,-.224,-.19,-.16,-.125,-.087,-.054])
            jaw=np.interp(y,levels,[-.22,-.193,-.175,-.121,-.015,.09,.14,.117,.088,.035,-.054])
            head=(y>-.055)&(y<.31)&(x>muzzle)&(x<jaw)
            ear=(y>.247)&(y<.392)&(x>-.134+.21*(y-.25))&(x<.006-.78*(y-.25))
            mane=(x>0)&(x<.22)&(abs(x-(.024+.62*(.29-y)-.94*(.29-y)**2))<.014)&(y>-.079)&(y<.285)
            base=(y<-.27)&(y>-.308)&(z<.25)|(y<-.318)&(y>-.366)&(z<.284)
            return ((head|neck|ear)&~mane)|base
        paint(horse(x-.009,y+.01),brass)
        paint(horse(x,y),black)
        paint(((x+.114)**2+(y-.192-.38*(x+.114))**2*2.3<.031**2)|
              ((x+.283)**2+(y-.026)**2<.013**2),white)
    elif back:
        # Rook, with cut merlons, a flared base and a carved arch.
        def tower(x,y):
            z=abs(x)
            top=(y>.19)&(y<.38)&(z<.267)&((y<.292)|(z>.173)|(z<.054))
            ledge=(y>.108)&(y<=.19)&(z<.171+(y-.108)*1.06)
            body=(y>-.208)&(y<.10)&(z<.156+.041*((.10-y)/.308)**2)
            trim=((y>-.256)&(y<-.216)&(z<.226))|((y>-.304)&(y<-.264)&(z<.25))
            foot=(y>-.366)&(y<-.313)&(z<.285)
            arch=((z<.047)&(y<-.086))|((x*x+(y+.086)**2)<.047**2)
            return top|ledge|(body&~arch)|trim|foot
        paint(tower(x-.009,y+.01),brass)
        paint(tower(x,y),black)
        paint((y>.191)&(y<.202)&(abs(x)<.218),white)
    else:
        # Guilloche and eight-point star. Nothing on this face identifies the chess piece.
        line(.465,.005,brass)
        for i in range(10):
            paint(abs(r-(.31+.11*np.cos(12*a+i*.13)))<.003,black*.8+brass*.2)
        paint(r<.205,white)
        paint(r<.114+.168*(1-abs(np.sin(4*a)))**3,black)
        paint(r<.048,brass)
        line(.174,.004,brass)
    wear=field(8)*.026+field(72)*.016+field(560)*.038
    rgb*=np.clip(1+wear,.62,1.16)[:,:,None]
    if knight:return np.clip(c,0,1)
    # Irregular patches with thin rubbed edges and satellite drops.
    stain=np.zeros_like(r)
    for cx,cy,sx,sy in ([(-.83,.41,.35,.30),(.69,-.63,.33,.21)] if back else
                         [(-.58,.40,.47,.34),(-.28,.22,.29,.24),(.59,-.65,.45,.27),(-.74,-.19,.21,.39)]):
        stain=np.maximum(stain,1-((x-cx)/sx)**2-((y-cy+.38*(x-cx))/sy)**2)
    dirt=field(8)*.21+field(27)*.18+field(160)*.108+field(256)*.042
    blood=np.clip((stain+dirt-.23)*2.8,0,1)*np.clip(stain*13,0,1)
    for i in range(240):
        cx,cy=rng.integers(10,1014,2)
        if back and abs(cx-512)<175 and abs(cy-512)<220:continue
        radius=rng.exponential(4)+1
        crop=np.s_[max(0,int(cy-radius*2)):int(cy+radius*2+1),max(0,int(cx-radius*2)):int(cx+radius*2+1)]
        dist=np.hypot((u[crop]-cx)*1.08,v[crop]-cy+.36*(u[crop]-cx))
        blood[crop]=np.maximum(blood[crop],np.clip(radius-dist+.5,0,1))
    dry=np.clip(.9+wear*2+dirt*.54,.55,1.35)
    wet=np.array([.455,.036,.046])*dry[:,:,None]
    wet+=((blood>.72)&(blood<.85))[:,:,None]*np.array([.19,.068,.038])
    amt=(blood*.94)[:,:,None]
    rgb[:]=rgb*(1-amt)+wet*amt
    return np.clip(c,0,1)
name="KnightChip" if knight else "BloodChip"
img=bpy.data.images.new(name,width=2048,height=1024,alpha=True)
img.pixels.foreach_set(np.concatenate((face(False),face(True)),axis=1).ravel())
img.filepath_raw=str(Path.cwd()/'Assets/Game/Resources'/(name+'.png'))
img.file_format='PNG'
img.save()
