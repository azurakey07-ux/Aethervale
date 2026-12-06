#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""generate_new_villagers.py — Aethervale: Realm & Harvest (Unity 6 URP, glTFast).
Membuat medieval_farmer.glb (1.74 m) & medieval_artisan.glb (1.68 m):
+Y up, +Z forward, 1 unit = 1 m, pivot kaki (0,0,0), 22 path node sesuai kontrak
VillageLifeController (Root + 21 bagian). Stdlib saja, output deterministik.
Jalankan:  python generate_new_villagers.py  [--outdir out]
Hasil: 2 .glb + 2 manifest + README + Aethervale_NewVillagers_Package.zip
"""
import argparse, hashlib, json, math, os, struct, zipfile

PATHS = ["Root","Root/Hips","Root/Hips/Spine","Root/Hips/Spine/Chest",
 "Root/Hips/Spine/Chest/Torso_Tunic","Root/Hips/Spine/Chest/Neck",
 "Root/Hips/Spine/Chest/Neck/Head",
 "Root/Hips/Spine/Chest/LeftArm","Root/Hips/Spine/Chest/LeftArm/LeftLowerArm",
 "Root/Hips/Spine/Chest/LeftArm/LeftLowerArm/LeftHand",
 "Root/Hips/Spine/Chest/RightArm","Root/Hips/Spine/Chest/RightArm/RightLowerArm",
 "Root/Hips/Spine/Chest/RightArm/RightLowerArm/RightHand",
 "Root/Hips/Belt_Pouch","Root/Hips/LeftLeg","Root/Hips/LeftLeg/LeftLowerLeg",
 "Root/Hips/LeftLeg/LeftLowerLeg/LeftFoot","Root/Hips/LeftLeg/LeftLowerLeg/LeftFoot/Boot_Left",
 "Root/Hips/RightLeg","Root/Hips/RightLeg/RightLowerLeg",
 "Root/Hips/RightLeg/RightLowerLeg/RightFoot","Root/Hips/RightLeg/RightLowerLeg/RightFoot/Boot_Right"]

# ---------- matematika vektor / quaternion ----------
def sub(a,b): return (a[0]-b[0],a[1]-b[1],a[2]-b[2])
def cross(a,b): return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])
def dot(a,b): return a[0]*b[0]+a[1]*b[1]+a[2]*b[2]
def nrm(a):
    l=math.sqrt(dot(a,a)); return (a[0]/l,a[1]/l,a[2]/l) if l>1e-12 else (0.0,0.0,0.0)
def qmul(a,b):
    ax,ay,az,aw=a; bx,by,bz,bw=b
    return (aw*bx+ax*bw+ay*bz-az*by,aw*by-ax*bz+ay*bw+az*bx,
            aw*bz+ax*by-ay*bx+az*bw,aw*bw-ax*bx-ay*by-az*bz)
def qrot(q,v):
    x,y,z,w=q; vx,vy,vz=v
    tx,ty,tz=2*(y*vz-z*vy),2*(z*vx-x*vz),2*(x*vy-y*vx)
    return (vx+w*tx+y*tz-z*ty,vy+w*ty+z*tx-x*tz,vz+w*tz+x*ty-y*tx)
def qz(deg):
    r=math.radians(deg); return (0.0,0.0,math.sin(r/2),math.cos(r/2))
def quad(a,b,c,d): return [(a,b,c),(a,c,d)]

# ---------- geometri low-poly (flat shading, solid tertutup, winding CCW outward) ----------
class MB:
    def __init__(self): self.prims={}
    def add(self,m,t): self.prims.setdefault(m,[]).extend(t)
    def frustum(self,m,y0,y1,hx0,hz0,hx1=None,hz1=None,cx=0.0,cz=0.0,cb=True,ct=True):
        hx1=hx0 if hx1 is None else hx1; hz1=hz0 if hz1 is None else hz1
        b=[(cx-hx0,y0,cz+hz0),(cx+hx0,y0,cz+hz0),(cx+hx0,y0,cz-hz0),(cx-hx0,y0,cz-hz0)]
        t=[(cx-hx1,y1,cz+hz1),(cx+hx1,y1,cz+hz1),(cx+hx1,y1,cz-hz1),(cx-hx1,y1,cz-hz1)]
        r=quad(b[0],b[1],t[1],t[0])+quad(b[1],b[2],t[2],t[1])+quad(b[2],b[3],t[3],t[2])+quad(b[3],b[0],t[0],t[3])
        if ct: r+=quad(t[0],t[1],t[2],t[3])
        if cb: r+=quad(b[3],b[2],b[1],b[0])
        self.add(m,r)
    def box(self,m,c,s,rz=0.0):
        hx,hy,hz=s[0]/2,s[1]/2,s[2]/2
        a=math.radians(rz); ca,sa=math.cos(a),math.sin(a)
        P=lambda x,y,z:(c[0]+x*ca-y*sa,c[1]+x*sa+y*ca,c[2]+z)
        b=[P(-hx,-hy,hz),P(hx,-hy,hz),P(hx,-hy,-hz),P(-hx,-hy,-hz)]
        t=[P(-hx,hy,hz),P(hx,hy,hz),P(hx,hy,-hz),P(-hx,hy,-hz)]
        self.add(m,quad(b[0],b[1],t[1],t[0])+quad(b[1],b[2],t[2],t[1])+quad(b[2],b[3],t[3],t[2])
                 +quad(b[3],b[0],t[0],t[3])+quad(t[0],t[1],t[2],t[3])+quad(b[3],b[2],b[1],b[0]))
    def stack(self,m,secs,cx=0.0,cz=0.0):
        for (y0,a0,b0),(y1,a1,b1) in zip(secs,secs[1:]):
            self.frustum(m,y0,y1,a0,b0,a1,b1,cx,cz,False,False)
        y0,a0,b0=secs[0]; y1,a1,b1=secs[-1]
        self.add(m,quad((cx-a0,y0,cz-b0),(cx+a0,y0,cz-b0),(cx+a0,y0,cz+b0),(cx-a0,y0,cz+b0)))
        self.add(m,quad((cx-a1,y1,cz+b1),(cx+a1,y1,cz+b1),(cx+a1,y1,cz-b1),(cx-a1,y1,cz-b1)))
    def cylinder(self,m,y0,y1,rx0,rz0,rx1=None,rz1=None,cx=0.0,cz=0.0,seg=10,cb=True,ct=True):
        rx1=rx0 if rx1 is None else rx1; rz1=rz0 if rz1 is None else rz1
        pb,pt=[],[]
        for i in range(seg):
            th=2*math.pi*i/seg; s,c=math.sin(th),math.cos(th)
            pb.append((cx+rx0*s,y0,cz+rz0*c)); pt.append((cx+rx1*s,y1,cz+rz1*c))
        r=[]; cbp,ctp=(cx,y0,cz),(cx,y1,cz)
        for i in range(seg):
            j=(i+1)%seg
            r+=quad(pb[i],pb[j],pt[j],pt[i])
            if ct: r.append((ctp,pt[i],pt[j]))
            if cb: r.append((cbp,pb[j],pb[i]))
        self.add(m,r)
    def ellipsoid(self,m,c,r,seg=10,rings=6):
        cx,cy,cz=c; rx,ry,rz=r
        P=lambda phi,th:(cx+rx*math.sin(phi)*math.sin(th),cy+ry*math.cos(phi),cz+rz*math.sin(phi)*math.cos(th))
        t=[]
        for j in range(rings):
            p0,p1=math.pi*j/rings,math.pi*(j+1)/rings
            for i in range(seg):
                t0,t1=2*math.pi*i/seg,2*math.pi*(i+1)/seg
                t+=quad(P(p0,t0),P(p1,t0),P(p1,t1),P(p0,t1))
        self.add(m,t)

def tris_to_arrays(tris):
    pos,nr=[],[]
    for a,b,c in tris:
        n=nrm(cross(sub(b,a),sub(c,a)))
        if n==(0.0,0.0,0.0): continue
        for p in (a,b,c): pos.extend(p); nr.extend(n)
    return pos,nr

class N:
    def __init__(self,name,t=(0.0,0.0,0.0),rot=None,mb=None):
        self.name=name; self.t=tuple(t); self.rot=rot; self.mb=mb; self.kids=[]
    def add(self,c): self.kids.append(c); return c

# ---------- palet material PBR (hex sRGB, metallic, roughness) ----------
def palette(kind):
    if kind=="farmer":
        return [("M_Linen_Tunic","#CBB287",0,.90),("M_Linen_Trim","#9A7B4F",0,.90),
                ("M_Straw_Hat","#D9BC6E",0,.85),("M_Apron_Canvas","#A8977A",0,.92),
                ("M_Seed_Pouch","#8A6B3F",0,.80),("M_Wool_Trousers","#6B5D4A",0,.95),
                ("M_Leather_Belt","#4A3220",0,.70),("M_Leather_Boots","#5C3D22",0,.65),
                ("M_Skin","#DDA982",0,.80),("M_Hair","#4A3320",0,.85),
                ("M_Eyes","#201A14",0,.40),("M_Metal_Buckle","#B08D3E",.85,.35)]
    return [("M_Linen_Tunic","#A9B4B0",0,.90),("M_Linen_Trim","#6E7B76",0,.90),
            ("M_Beret_Wool","#B0603C",0,.85),("M_Apron_Leather","#7A4E2C",0,.60),
            ("M_Satchel_Leather","#8A5A32",0,.70),("M_Tool_Metal","#8E8E92",.90,.35),
            ("M_Wool_Trousers","#5A5044",0,.95),("M_Leather_Belt","#4A3220",0,.70),
            ("M_Leather_Boots","#5C3D22",0,.65),("M_Skin","#D9A57C",0,.80),
            ("M_Hair","#33241A",0,.85),("M_Eyes","#201A14",0,.40),("M_Metal_Buckle","#B08D3E",.85,.35)]

# ---------- perakitan karakter (semua ukuran meter; topi/rambut di node Head) ----------
def build(kind):
    F=kind=="farmer"
    P=dict(farmer=dict(hip=.90,sp=.12,ch=.17,nk=.20,hd=.07,shx=.225,shy=.15,ua=.26,fa=.24,hand=.10,
                       lx=.095,ul=.42,sh=.35,hem=.66,hemx=.225,hemz=.145,wx=.19,wz=.128,
                       cxh=.195,czh=.135,sleeve=-.17,sry=.115,ey=.114,by=.136),
           artisan=dict(hip=.87,sp=.11,ch=.16,nk=.19,hd=.07,shx=.215,shy=.15,ua=.25,fa=.23,hand=.10,
                        lx=.095,ul=.40,sh=.34,hem=.62,hemx=.215,hemz=.14,wx=.185,wz=.125,
                        cxh=.19,czh=.132,sleeve=-.20,sry=.118,ey=.118,by=.142))[kind]
    hip=P["hip"]; spine=hip+P["sp"]; chest=spine+P["ch"]; neck=chest+P["nk"]; head=neck+P["hd"]
    shoulder=chest+P["shy"]; knee=hip-.02-P["ul"]; ankle=knee-P["sh"]
    ly=lambda w:w-chest

    root=N("Root"); hips=root.add(N("Hips",(0,hip,0)))
    spine_n=hips.add(N("Spine",(0,P["sp"],0))); chest_n=spine_n.add(N("Chest",(0,P["ch"],0)))

    tb=MB()  # tunik + trim
    tb.stack("M_Linen_Tunic",[(ly(P["hem"]),P["hemx"],P["hemz"]),(ly(hip),P["wx"]+.010,P["wz"]+.008),
        (ly(spine),P["wx"],P["wz"]),(ly(chest+.06),P["cxh"]-.010,P["czh"]-.002),
        (ly(shoulder),P["cxh"],P["czh"]),(ly(neck+.015),.082,.092)])
    tb.frustum("M_Linen_Trim",ly(P["hem"]),ly(P["hem"]+.05),P["hemx"]+.006,P["hemz"]+.006,P["hemx"]+.004,P["hemz"]+.004)
    tb.frustum("M_Linen_Trim",ly(neck-.01),ly(neck+.03),.090,.100,.082,.092)
    if not F:  # rompi/celemek kulit + tali selempang (di Torso_Tunic)
        tb.frustum("M_Apron_Leather",-.34,.12,.17,.014,.13,.013,cz=.145)
        tb.box("M_Apron_Leather",(-.085,.19,0),(.036,.03,.25))
        tb.box("M_Apron_Leather",(.085,.19,0),(.036,.03,.25))
        tb.box("M_Satchel_Leather",(-.025,-.07,.158),(.045,.46,.018),rz=-38.5)
        tb.box("M_Satchel_Leather",(.10,.155,.06),(.045,.03,.20))
    chest_n.add(N("Torso_Tunic",mb=tb))

    nb=MB(); nb.cylinder("M_Skin",-.03,.075,.052,.055,seg=8)
    if F:  # neckerchief petani
        nb.cylinder("M_Linen_Trim",-.02,.03,.062,.066,seg=8)
        nb.box("M_Linen_Trim",(0,-.015,.062),(.05,.045,.03))
    neck_n=chest_n.add(N("Neck",(0,P["nk"],0),mb=nb))

    hb=MB()  # kepala + wajah + rambut + topi (semua ikut gerak Head)
    hb.ellipsoid("M_Skin",(0,.09,.004),(.112,P["sry"],.115),12,8)
    hb.frustum("M_Skin",.055,.095,.020,.016,.014,.012,cz=.118)
    for s in(-1,1):
        hb.box("M_Eyes",(s*.046,P["ey"],.107),(.026,.030,.022))
        hb.box("M_Hair",(s*.046,P["by"],.103),(.036,.011,.020))
        hb.box("M_Skin",(s*.111,.084,0),(.022,.048,.038))
    if F:
        hb.ellipsoid("M_Hair",(0,.10,-.02),(.116,.100,.118),10,6)
        hb.cylinder("M_Straw_Hat",.145,.165,.265,.280,seg=18)                 # brim lebar
        hb.cylinder("M_Straw_Hat",.160,.280,.125,.128,.105,.108,seg=14)       # crown -> puncak 1.74
        hb.cylinder("M_Linen_Trim",.165,.195,.131,.134,seg=14)                # pita topi
        hb.box("M_Linen_Trim",(.105,.195,.085),(.009,.08,.009))               # tangkai gandum
        hb.ellipsoid("M_Straw_Hat",(.105,.245,.085),(.013,.028,.013),6,4)     # bulir gandum
    else:
        hb.ellipsoid("M_Hair",(0,.095,-.018),(.115,.105,.118),10,6)
        hb.ellipsoid("M_Beret_Wool",(.018,.225,-.008),(.155,.048,.152),14,6)  # beret miring
        hb.cylinder("M_Beret_Wool",.268,.280,.014,.014,seg=6)                 # nub -> puncak 1.68
        hb.frustum("M_Hair",.045,.062,.038,.014,.030,.012,cz=.117)            # kumis
    neck_n.add(N("Head",(0,P["hd"],0),mb=hb))

    for s,side in((1,"Left"),(-1,"Right")):  # glTF: +X = sisi kiri karakter
        ub=MB()
        ub.ellipsoid("M_Linen_Tunic",(0,.005,0),(.076,.066,.076),8,5)
        ub.frustum("M_Linen_Tunic",P["sleeve"],.02,.058,.058,.070,.070)
        ub.frustum("M_Linen_Trim",P["sleeve"]-.005,P["sleeve"]+.015,.061,.061)
        arm=chest_n.add(N(side+"Arm",(s*P["shx"],P["shy"],0),rot=qz(s*7.0),mb=ub))
        fb=MB(); fb.frustum("M_Skin",-(P["fa"]-.005),.10,.040,.040,.052,.052)
        low=arm.add(N(side+"LowerArm",(0,-P["ua"],0),mb=fb))
        hn=MB(); hn.frustum("M_Skin",-P["hand"],0,.030,.022,.036,.026,cz=.004)
        low.add(N(side+"Hand",(0,-P["fa"],0),mb=hn))

    bb=MB()  # sabuk + apron pinggang + tas/kantong (di Belt_Pouch)
    bb.cylinder("M_Leather_Belt",-.028,.028,P["wx"]+.022,P["wz"]+.020,seg=10)
    bb.box("M_Metal_Buckle",(0,0,P["wz"]+.026),(.06,.045,.016))
    if F:
        bb.frustum("M_Apron_Canvas",-.42,.02,.19,.018,.16,.016,cz=.150)
        bb.box("M_Apron_Canvas",(0,-.16,.168),(.14,.10,.012))
        for s in(-1,1):
            bb.frustum("M_Seed_Pouch",-.115,-.02,.048,.034,cx=s*.165,cz=.155)
            bb.frustum("M_Leather_Belt",-.045,-.015,.052,.037,cx=s*.165,cz=.158)
    else:
        bb.frustum("M_Apron_Leather",-.34,0,.175,.014,.15,.013,cz=.142)
        bb.box("M_Satchel_Leather",(-.19,-.10,.02),(.09,.14,.13))
        bb.box("M_Leather_Belt",(-.19,-.045,.02),(.095,.05,.135))
        bb.box("M_Metal_Buckle",(-.19,-.075,.088),(.03,.025,.012))
        bb.box("M_Satchel_Leather",(.215,-.09,.05),(.022,.16,.022))
        bb.box("M_Tool_Metal",(.215,-.005,.05),(.075,.035,.030))
        bb.box("M_Leather_Belt",(.208,.005,.05),(.03,.05,.026))
        bb.frustum("M_Apron_Leather",-.115,-.02,.042,.030,cx=.12,cz=.148)
    hips.add(N("Belt_Pouch",(0,.06,0),mb=bb))

    for s,side in((1,"Left"),(-1,"Right")):
        ul=MB(); ul.frustum("M_Wool_Trousers",-(P["ul"]+.01),.03,.068,.075,.085,.095)
        leg=hips.add(N(side+"Leg",(s*P["lx"],-.02,0),mb=ul))
        sn=MB(); sn.frustum("M_Wool_Trousers",-(P["sh"]-.04),.02,.054,.060,.066,.072)
        low=leg.add(N(side+"LowerLeg",(0,-P["ul"],0),mb=sn))
        foot=low.add(N(side+"Foot",(0,-P["sh"],0)))
        bt=MB(); fcy=-ankle+.0575; scy=-ankle+.01
        bt.cylinder("M_Leather_Boots",fcy,.055,.058,.066,.072,.078,seg=8,cb=False)
        bt.cylinder("M_Leather_Boots",.035,.058,.075,.081,seg=8)
        bt.frustum("M_Leather_Boots",fcy-.0375,fcy+.0375,.055,.130,cz=.055)
        bt.frustum("M_Leather_Belt",scy-.01,scy+.01,.060,.135,cz=.055)  # sol: dasar tepat y=0
        foot.add(N("Boot_"+side,mb=bt))
    return root

# ---------- ekspor GLB ----------
def s2l(c): return c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4
def lin(h):
    h=h.lstrip("#"); return [round(s2l(int(h[i:i+2],16)/255),5) for i in(0,2,4)]+[1.0]

def export_glb(root,pal,path):
    bin_=bytearray(); bvs=[]; accs=[]; nodes=[]; meshes=[]; stats={"triangles":0,"vertices":0}
    mi={m[0]:i for i,m in enumerate(pal)}
    def acc(fl,mm=False):
        while len(bin_)%4: bin_.append(0)
        off=len(bin_); d=struct.pack("<%df"%len(fl),*fl); bin_.extend(d)
        bvs.append({"buffer":0,"byteOffset":off,"byteLength":len(d),"target":34962})
        a={"bufferView":len(bvs)-1,"componentType":5126,"count":len(fl)//3,"type":"VEC3"}
        if mm: a["min"]=[min(fl[k::3]) for k in range(3)]; a["max"]=[max(fl[k::3]) for k in range(3)]
        accs.append(a); return len(accs)-1
    def walk(n):
        i=len(nodes); nd={"name":n.name}
        if n.t!=(0.0,0.0,0.0): nd["translation"]=list(n.t)
        if n.rot: nd["rotation"]=list(n.rot)
        nodes.append(nd)
        if n.mb and n.mb.prims:
            pr=[]
            for m,tris in n.mb.prims.items():
                pos,nr=tris_to_arrays(tris)
                if not pos: continue
                pr.append({"attributes":{"POSITION":acc(pos,True),"NORMAL":acc(nr)},"material":mi[m],"mode":4})
                stats["triangles"]+=len(pos)//9; stats["vertices"]+=len(pos)//3
            if pr: nd["mesh"]=len(meshes); meshes.append({"name":n.name+"_Mesh","primitives":pr})
        ch=[walk(c) for c in n.kids]
        if ch: nd["children"]=ch
        return i
    walk(root)
    g={"asset":{"version":"2.0","generator":"generate_new_villagers.py 1.0"},"scene":0,
       "scenes":[{"name":"MedievalVillager","nodes":[0]}],"nodes":nodes,"meshes":meshes,
       "materials":[{"name":m,"pbrMetallicRoughness":{"baseColorFactor":lin(h),"metallicFactor":mt,"roughnessFactor":rg}} for m,h,mt,rg in pal],
       "accessors":accs,"bufferViews":bvs,"buffers":[{"byteLength":len(bin_)}]}
    js=json.dumps(g,separators=(",",":")).encode(); js+=b" "*((4-len(js)%4)%4)
    bn=bytes(bin_); bn+=b"\x00"*((4-len(bn)%4)%4)
    with open(path,"wb") as f:
        f.write(struct.pack("<III",0x46546C67,2,12+8+len(js)+8+len(bn)))
        f.write(struct.pack("<II",len(js),0x4E4F534A)); f.write(js)
        f.write(struct.pack("<II",len(bn),0x004E4942)); f.write(bn)
    return stats,12+8+len(js)+8+len(bn)

def world_info(root):
    info={}; bmin=[1e9]*3; bmax=[-1e9]*3
    def rec(n,pq,pt,par,path):
        q=qmul(pq,n.rot or (0,0,0,1)); rt=qrot(pq,n.t)
        t=(pt[0]+rt[0],pt[1]+rt[1],pt[2]+rt[2]); info[n.name]=(n,t,par,path)
        if n.mb:
            for tris in n.mb.prims.values():
                for tri in tris:
                    for v in tri:
                        rv=qrot(q,v)
                        for k in range(3):
                            w=t[k]+rv[k]
                            if w<bmin[k]: bmin[k]=w
                            if w>bmax[k]: bmax[k]=w
        for c in n.kids: rec(c,q,t,n.name,path+"/"+c.name)
    rec(root,(0,0,0,1),(0,0,0),None,root.name)
    return info,bmin,bmax

def manifest(kind,root,pal,stats,bmin,bmax,gp,size):
    info,_,_=world_info(root)
    return {"asset":{"name":"medieval_"+kind,"file":os.path.basename(gp),"format":"glTF 2.0 binary",
            "generator":"generate_new_villagers.py v1.0","game":"Aethervale: Realm & Harvest","fileSizeBytes":size},
        "conventions":{"units":"1 unit = 1 meter","upAxis":"+Y","forwardAxis":"+Z",
            "rootPivot":"(0,0,0) di tanah, di antara telapak kaki","rig":"rigid hierarchy, pivot di sendi",
            "handedness":"glTF right-handed (+X = kiri karakter); glTFast mirror otomatis ke Unity"},
        "boundsWorld":{"min":[round(v,6) for v in bmin],"max":[round(v,6) for v in bmax]},
        "heightMeters":round(bmax[1]-bmin[1],4),
        "triangleCount":stats["triangles"],"vertexCount":stats["vertices"],
        "materials":[{"name":m,"baseColorHexSrgb":h,"metallic":mt,"roughness":rg,"baseColorFactorLinear":lin(h)} for m,h,mt,rg in pal],
        "skeleton":[{"name":n.name,"parent":par,"unityPath":path,
                     "localPosition":[round(v,5) for v in n.t],"worldPivot":[round(v,5) for v in t],
                     "hasMesh":bool(n.mb and n.mb.prims),"materials":list(n.mb.prims) if n.mb else []}
                    for n,t,par,path in info.values()],
        "nodeContract":{"expectedPaths":PATHS,"count":len(PATHS)},
        "license":"CC0 — aset prosedural orisinal"}

# ---------- verifikasi mandiri dari file .glb tersimpan ----------
def verify(path,expect_h):
    raw=open(path,"rb").read()
    mg,ver,total=struct.unpack("<III",raw[:12]); assert mg==0x46546C67 and ver==2 and total==len(raw)
    jl,jt=struct.unpack("<II",raw[12:20]); assert jt==0x4E4F534A
    g=json.loads(raw[20:20+jl]); bo=20+jl
    bl,bt=struct.unpack("<II",raw[bo:bo+8]); assert bt==0x004E4942
    buf=raw[bo+8:bo+8+bl]
    def rd(i):
        a=g["accessors"][i]; bv=g["bufferViews"][a["bufferView"]]
        o=bv["byteOffset"]; n=a["count"]*3
        fl=struct.unpack_from("<%df"%n,buf,o)
        return [fl[k:k+3] for k in range(0,n,3)]
    got=[]; wtr={}
    def walk(i,pq,pt,pfx):
        n=g["nodes"][i]; p=(pfx+"/" if pfx else "")+n["name"]; got.append(p)
        q=qmul(pq,tuple(n.get("rotation",(0,0,0,1)))); rt=qrot(pq,tuple(n.get("translation",(0,0,0))))
        t=(pt[0]+rt[0],pt[1]+rt[1],pt[2]+rt[2])
        if "mesh" in n: wtr[n["mesh"]]=(q,t)
        for c in n.get("children",[]): walk(c,q,t,p)
    for r in g["scenes"][g["scene"]]["nodes"]: walk(r,(0,0,0,1),(0,0,0),"")
    assert sorted(got)==sorted(PATHS),"Path node tidak sesuai kontrak 22 path!"
    bmin=[1e9]*3; bmax=[-1e9]*3; tris=0
    for mi,mesh in enumerate(g["meshes"]):
        q,t=wtr[mi]
        for pr in mesh["primitives"]:
            pos=rd(pr["attributes"]["POSITION"]); assert len(pos)%3==0
            vol=0.0
            for k in range(0,len(pos),3):
                a,b,c=pos[k],pos[k+1],pos[k+2]; vol+=dot(a,cross(b,c))/6.0
                tris+=1
                for v in (a,b,c):
                    rv=qrot(q,v)
                    for j in range(3):
                        w=t[j]+rv[j]
                        if w<bmin[j]: bmin[j]=w
                        if w>bmax[j]: bmax[j]=w
            assert vol>1e-9,"Winding terbalik pada "+mesh["name"]
    h=bmax[1]-bmin[1]
    assert abs(bmin[1])<1e-6,"min.y != 0"; assert abs(h-expect_h)<2e-3,"tinggi meleset"
    assert 1200<=tris<=2200,"triangle di luar budget"
    mn=[m["name"] for m in g["materials"]]
    assert "M_Linen_Tunic" in mn and "M_Linen_Trim" in mn
    return {"paths":len(got),"tris":tris,"height":round(h,4),"miny":bmin[1],"materials":mn}

README="""# Aethervale: Realm & Harvest — Paket 2 Warga Baru
medieval_farmer.glb (1.74 m, topi jerami + apron kanvas + kantong benih)
medieval_artisan.glb (1.68 m, beret + apron kulit + tas selempang + palu sabuk)

Kontrak: glTF 2.0 binary | +Y up | +Z forward | 1 unit = 1 m | pivot kaki (0,0,0),
boundsWorld.min.y = 0 | 22 path node identik dengan VillageLifeController
(Root + 21 bagian; topi/rambut menyatu di node Head, apron/tas di Belt_Pouch/Torso_Tunic).
Material PBR warna solid tanpa tekstur; kain utama memakai M_Linen_Tunic & M_Linen_Trim.

Pasang: ekstrak zip ke root proyek Unity (folder Assets/ langsung menyatu).
.glb diimpor otomatis oleh glTFast yang sudah terpasang; drag ke scene,
MedievalVillagerSetup / VillageLifeController langsung mengenal nama node.

Regenerasi: python Tools/CharacterGen/generate_new_villagers.py
Skrip memverifikasi ulang setiap .glb (22 path, min.y=0, tinggi, budget 1200-2200 tri,
winding outward) dan mengemas ulang zip ini. Output deterministik. Lisensi: CC0.
"""

def main():
    ap=argparse.ArgumentParser(); ap.add_argument("--outdir",default="out"); a=ap.parse_args()
    rel="Assets/Art/Characters/MedievalVillager"
    dest=os.path.join(a.outdir,rel); os.makedirs(dest,exist_ok=True)
    entries=[]
    for kind,eh in(("farmer",1.74),("artisan",1.68)):
        root=build(kind); pal=palette(kind)
        gp=os.path.join(dest,"medieval_%s.glb"%kind)
        stats,size=export_glb(root,pal,gp)
        _,bmin,bmax=world_info(root)
        man=manifest(kind,root,pal,stats,bmin,bmax,gp,size)
        mp=os.path.join(dest,"medieval_%s_manifest.json"%kind)
        with open(mp,"w",encoding="utf-8") as f: json.dump(man,f,indent=2,ensure_ascii=False)
        rep=verify(gp,eh)
        print("[PASS] medieval_%s.glb | tinggi %.3f m | %d tris | %d/22 path | min.y=%.1e | %d material"
              %(kind,rep["height"],rep["tris"],rep["paths"],rep["miny"],len(rep["materials"])))
        print("       sha256:",hashlib.sha256(open(gp,"rb").read()).hexdigest())
        entries.append((rel+"/medieval_%s.glb"%kind,open(gp,"rb").read()))
        entries.append((rel+"/medieval_%s_manifest.json"%kind,open(mp,"rb").read()))
    entries.append(("Tools/CharacterGen/generate_new_villagers.py",open(os.path.abspath(__file__),"rb").read()))
    entries.append(("README.md",README.encode()))
    zp="Aethervale_NewVillagers_Package.zip"
    with zipfile.ZipFile(zp,"w",zipfile.ZIP_DEFLATED) as z:
        for arc,data in entries:
            zi=zipfile.ZipInfo(arc,date_time=(2026,11,30,0,0,0)); zi.external_attr=0o644<<16
            z.writestr(zi,data)
    print("[ZIP]",zp,os.path.getsize(zp),"bytes | sha256:",hashlib.sha256(open(zp,"rb").read()).hexdigest())

if __name__=="__main__":
    main()