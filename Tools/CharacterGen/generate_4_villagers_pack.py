#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""generate_4_villagers_pack.py — Aethervale: Realm & Harvest (Unity 6.6 URP, glTFast).
4 warga: baker 1.72 m, apothecary 1.66 m, blacksmith 1.78 m, scholar 1.70 m.
glTF 2.0 binary | +Y up | +Z forward | 1 unit = 1 m | pivot kaki (0,0,0), min.y=0
22 path node identik kontrak VillageLifeController | 1200-2400 tris | winding CCW outward.
Hanya stdlib. Jalankan: python generate_4_villagers_pack.py [--outdir .]
Hasil: 4 .glb + 4 manifest di Assets/Art/Characters/MedievalVillager/ + Aethervale_4Villagers_Package.zip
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
KINDS = [("baker",1.72),("apothecary",1.66),("blacksmith",1.78),("scholar",1.70)]

# ---------- matematika ----------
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

# ---------- geometri low-poly (solid tertutup, flat shading, CCW outward) ----------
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
    def box(self,m,c,s,rz=0.0,rx=0.0):
        hx,hy,hz=s[0]/2,s[1]/2,s[2]/2
        az,ax=math.radians(rz),math.radians(rx)
        cz,sz,ca,sa=math.cos(az),math.sin(az),math.cos(ax),math.sin(ax)
        def P(x,y,z):
            y2,z2=y*ca-z*sa,y*sa+z*ca
            return (c[0]+x*cz-y2*sz,c[1]+x*sz+y2*cz,c[2]+z2)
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

# ---------- palet PBR: (nama, hex sRGB, metallic, roughness, skala emissive) ----------
def palette(kind):
    base=[("M_Wool_Trousers","#5A5044",0,.95,0),("M_Leather_Belt","#4A3220",0,.70,0),
          ("M_Leather_Boots","#5C3D22",0,.65,0),("M_Skin","#DDA982",0,.80,0),
          ("M_Eyes","#201A14",0,.40,0),("M_Metal_Buckle","#B08D3E",.85,.35,0)]
    if kind=="baker":
        return [("M_Linen_Tunic","#BE8F6A",0,.90,0),("M_Linen_Trim","#8F6844",0,.90,0),
                ("M_Chef_Hat","#F2EAD8",0,.85,0),("M_Apron_Linen","#F2EAD8",0,.92,0),
                ("M_Hair","#5A4028",0,.85,0)]+base
    if kind=="apothecary":
        return [("M_Linen_Tunic","#A291B5",0,.90,0),("M_Linen_Trim","#6E5F80",0,.90,0),
                ("M_Hood_Cape","#5E7A52",0,.88,0),("M_Potion_Teal","#5FE0C8",0,.25,.35),
                ("M_Potion_Amber","#F2B45C",0,.30,.30),("M_Potion_Violet","#B78BE0",0,.30,.30),
                ("M_Cork","#8A6B45",0,.80,0),("M_Pouch_Leather","#6B4A2A",0,.75,0),
                ("M_Hair","#3E2A18",0,.85,0)]+base
    if kind=="blacksmith":
        return [("M_Linen_Tunic","#8A7A66",0,.90,0),("M_Linen_Trim","#5E5244",0,.90,0),
                ("M_Apron_Leather","#5A3E26",0,.60,0),("M_Pauldron_Iron","#6E6A66",.80,.45,0),
                ("M_Gauntlet_Leather","#4E3620",0,.65,0),("M_Hair","#2E2018",0,.85,0)]+base
    return [("M_Linen_Tunic","#D8CDB4",0,.90,0),("M_Linen_Trim","#8C7B54",0,.90,0),
            ("M_Velvet_Cap","#50629E",0,.75,0),("M_Gold_Trim","#C9A84C",.70,.40,0),
            ("M_Feather","#EDE6D6",0,.85,0),("M_Parchment","#E9DDBE",0,.90,0),
            ("M_Pouch_Leather","#6B4A2A",0,.75,0),("M_Hair","#4A3320",0,.85,0)]+base

# ---------- parameter tubuh per profesi (meter) ----------
def params(kind):
    P=dict(baker=dict(hip=.90,sp=.12,ch=.16,nk=.19,hd=.07,shx=.22,shy=.15,ua=.26,fa=.24,hand=.10,
                      lx=.095,ul=.42,sh=.35,hem=.64,hemx=.225,hemz=.145,wx=.19,wz=.128,cxh=.195,czh=.135,
                      sleeve=-.16,armr=.070,forr=.052,handw=.036,legr=.085,sry=.115,ey=.114,by=.136),
           apothecary=dict(hip=.86,sp=.11,ch=.15,nk=.18,hd=.07,shx=.205,shy=.14,ua=.24,fa=.22,hand=.095,
                      lx=.09,ul=.40,sh=.34,hem=.52,hemx=.235,hemz=.15,wx=.18,wz=.122,cxh=.185,czh=.13,
                      sleeve=-.19,armr=.066,forr=.048,handw=.034,legr=.080,sry=.113,ey=.112,by=.134),
           blacksmith=dict(hip=.94,sp=.13,ch=.18,nk=.21,hd=.07,shx=.26,shy=.16,ua=.28,fa=.26,hand=.11,
                      lx=.105,ul=.44,sh=.37,hem=.68,hemx=.25,hemz=.16,wx=.215,wz=.145,cxh=.235,czh=.15,
                      sleeve=-.18,armr=.085,forr=.058,handw=.042,legr=.095,sry=.122,ey=.120,by=.142),
           scholar=dict(hip=.89,sp=.12,ch=.16,nk=.19,hd=.07,shx=.21,shy=.15,ua=.25,fa=.23,hand=.10,
                      lx=.095,ul=.42,sh=.35,hem=.46,hemx=.245,hemz=.155,wx=.18,wz=.122,cxh=.185,czh=.13,
                      sleeve=-.21,armr=.068,forr=.050,handw=.035,legr=.082,sry=.116,ey=.116,by=.138))[kind]
    return P

def build(kind):
    P=params(kind); F=kind
    hip=P["hip"]; spine=hip+P["sp"]; chest=spine+P["ch"]; neck=chest+P["nk"]; head=neck+P["hd"]
    shoulder=chest+P["shy"]; knee=hip-.02-P["ul"]; ankle=knee-P["sh"]
    ly=lambda w:w-chest
    root=N("Root"); hips=root.add(N("Hips",(0,hip,0)))
    spine_n=hips.add(N("Spine",(0,P["sp"],0))); chest_n=spine_n.add(N("Chest",(0,P["ch"],0)))

    # ---- Torso_Tunic: tunik + trim + busana profesi ----
    tb=MB()
    tb.stack("M_Linen_Tunic",[(ly(P["hem"]),P["hemx"],P["hemz"]),(ly(hip),P["wx"]+.010,P["wz"]+.008),
        (ly(spine),P["wx"],P["wz"]),(ly(chest+.06),P["cxh"]-.010,P["czh"]-.002),
        (ly(shoulder),P["cxh"],P["czh"]),(ly(neck+.015),.082,.092)])
    tb.frustum("M_Linen_Trim",ly(P["hem"]),ly(P["hem"]+.05),P["hemx"]+.006,P["hemz"]+.006,P["hemx"]+.004,P["hemz"]+.004)
    tb.frustum("M_Linen_Trim",ly(neck-.01),ly(neck+.03),.090,.100,.082,.092)
    if kind=="baker":  # bib apron putih-krem + tali bahu
        tb.frustum("M_Apron_Linen",-.30,.12,.16,.013,.12,.012,cz=.143)
        tb.box("M_Apron_Linen",(-.085,.19,0),(.034,.028,.24))
        tb.box("M_Apron_Linen",(.085,.19,0),(.034,.028,.24))
    elif kind=="apothecary":  # mantel bahu pendek
        tb.stack("M_Hood_Cape",[(-.04,.29,.185),(.12,.285,.18),(.20,.09,.10)])
        tb.frustum("M_Linen_Trim",-.04,-.01,.294,.189,.291,.186)
    elif kind=="blacksmith":  # bib kulit tebal + tali silang X
        tb.frustum("M_Apron_Leather",-.32,.12,.18,.014,.14,.013,cz=.140)
        tb.box("M_Leather_Belt",(0,-.06,.162),(.05,.44,.016),rz=32)
        tb.box("M_Leather_Belt",(0,-.06,.162),(.05,.44,.016),rz=-32)
    else:  # scholar: kerah tinggi + jubah bahu trim emas + bros
        tb.cylinder("M_Velvet_Cap",.17,.26,.075,.078,seg=12)
        tb.cylinder("M_Gold_Trim",.245,.265,.078,.081,seg=12)
        tb.stack("M_Velvet_Cap",[(-.08,.24,.165),(.10,.225,.15),(.18,.088,.095)])
        tb.frustum("M_Gold_Trim",-.08,-.05,.244,.169,.241,.166)
        tb.box("M_Gold_Trim",(0,.16,.085),(.03,.03,.015))
    chest_n.add(N("Torso_Tunic",mb=tb))

    # ---- Neck ----
    nb=MB(); nb.cylinder("M_Skin",-.03,.075,.052,.055,seg=8)
    neck_n=chest_n.add(N("Neck",(0,P["nk"],0),mb=nb))

    # ---- Head: wajah + rambut + topi profesi (ikut menoleh) ----
    hb=MB()
    srx=.118 if kind=="blacksmith" else .112
    hb.ellipsoid("M_Skin",(0,.09,.004),(srx,P["sry"],.115),12,8)
    hb.frustum("M_Skin",.055,.095,.020,.016,.014,.012,cz=.118)
    for s in(-1,1):
        hb.box("M_Eyes",(s*.046,P["ey"],.107),(.026,.030,.022))
        hb.box("M_Hair",(s*.046,P["by"],.103),(.036,.011,.020))
        hb.box("M_Skin",(s*(srx-.001),.084,0),(.022,.048,.038))
    if kind=="baker":  # toque mengembang: band + silinder + puff (puncak lokal .28 -> 1.72)
        hb.ellipsoid("M_Hair",(0,.095,-.02),(.115,.100,.118),10,6)
        hb.cylinder("M_Linen_Trim",.150,.185,.118,.121,seg=12)
        hb.cylinder("M_Chef_Hat",.185,.240,.122,.125,seg=12)
        hb.ellipsoid("M_Chef_Hat",(.012,.215,-.005),(.138,.065,.138),12,6)
    elif kind=="apothecary":  # tudung herbalis runcing rendah (puncak .29 -> 1.66)
        hb.ellipsoid("M_Hair",(0,.09,-.02),(.113,.095,.116),10,5)
        hb.ellipsoid("M_Hood_Cape",(0,.155,-.02),(.126,.085,.128),12,6)
        hb.cylinder("M_Linen_Trim",.130,.150,.124,.126,cz=-.02,seg=12)
        hb.frustum("M_Hood_Cape",.16,.235,.095,.095,.045,.045,cz=-.045)
        hb.frustum("M_Hood_Cape",.235,.29,.045,.045,.010,.010,cz=-.045)
    elif kind=="blacksmith":  # headband kulit + rambut terikat + kuncir + janggut (bun .25 -> 1.78)
        hb.ellipsoid("M_Hair",(0,.105,-.015),(.122,.112,.122),10,6)
        hb.ellipsoid("M_Hair",(0,.225,-.035),(.045,.025,.045),8,5)
        hb.cylinder("M_Leather_Belt",.155,.185,.125,.125,cz=-.005,seg=12)
        hb.box("M_Hair",(0,.07,-.145),(.05,.30,.04),rx=14)
        hb.frustum("M_Hair",-.04,.06,.055,.035,.075,.050,cz=.075)
    else:  # scholar: chaperon beludru + pita emas + bulu hias (puncak .27 -> 1.70)
        hb.ellipsoid("M_Hair",(0,.095,-.018),(.114,.100,.117),10,6)
        hb.frustum("M_Hair",-.03,.03,.030,.018,.040,.024,cz=.090)
        hb.ellipsoid("M_Velvet_Cap",(0,.175,-.005),(.130,.058,.130),12,6)
        hb.cylinder("M_Gold_Trim",.150,.175,.127,.127,seg=12)
        hb.box("M_Feather",(.09,.2038,-.018),(.014,.132,.032),rz=-10)
        hb.box("M_Gold_Trim",(.078,.150,-.014),(.010,.040,.010),rz=-10)
    neck_n.add(N("Head",(0,P["hd"],0),mb=hb))

    # ---- Lengan (+ pauldron kiri pandai besi, manset gauntlet) ----
    for s,side in((1,"Left"),(-1,"Right")):
        ub=MB(); ar=P["armr"]
        ub.ellipsoid("M_Linen_Tunic",(0,.005,0),(ar+.006,.066,ar+.006),8,5)
        ub.frustum("M_Linen_Tunic",P["sleeve"],.02,ar-.012,ar-.012,ar,ar)
        ub.frustum("M_Linen_Trim",P["sleeve"]-.005,P["sleeve"]+.015,ar-.009,ar-.009)
        if kind=="blacksmith" and side=="Left":  # pauldron satu bahu
            ub.ellipsoid("M_Pauldron_Iron",(0,.03,0),(.105,.075,.105),10,6)
            ub.cylinder("M_Leather_Belt",-.01,.015,.108,.108,seg=12)
            ub.box("M_Pauldron_Iron",(0,.075,0),(.09,.03,.14))
            ub.box("M_Metal_Buckle",(.06,.055,.06),(.016,.016,.016))
            ub.box("M_Metal_Buckle",(-.06,.055,-.06),(.016,.016,.016))
        arm=chest_n.add(N(side+"Arm",(s*P["shx"],P["shy"],0),rot=qz(s*7.0),mb=ub))
        fb=MB(); fr=P["forr"]
        fb.frustum("M_Skin",-(P["fa"]-.005),.10,fr-.012,fr-.012,fr,fr)
        if kind=="blacksmith":  # manset gauntlet tebal
            fb.cylinder("M_Gauntlet_Leather",-(P["fa"]-.01),-(P["fa"]-.06),fr+.006,fr+.006,seg=10)
            fb.cylinder("M_Pauldron_Iron",-(P["fa"]+.002),-(P["fa"]-.015),fr+.008,fr+.008,seg=10)
        low=arm.add(N(side+"LowerArm",(0,-P["ua"],0),mb=fb))
        hn=MB(); hw=P["handw"]
        hn.frustum("M_Skin",-P["hand"],0,hw-.006,.022,hw,.026,cz=.004)
        low.add(N(side+"Hand",(0,-P["fa"],0),mb=hn))

    # ---- Belt_Pouch: sabuk + apron pinggang + botol/perkamen ----
    bb=MB()
    bb.cylinder("M_Leather_Belt",-.028,.028,P["wx"]+.022,P["wz"]+.020,seg=10)
    bb.box("M_Metal_Buckle",(0,0,P["wz"]+.026),(.06,.045,.016))
    if kind=="baker":  # rok apron panjang + saku depan
        bb.frustum("M_Apron_Linen",-.50,.02,.20,.016,.165,.015,cz=.150)
        bb.box("M_Linen_Trim",(0,-.20,.168),(.16,.11,.012))
    elif kind=="apothecary":  # 3 botol ramuan bercahaya + kantong herbal
        for cx,m in((-.05,"M_Potion_Teal"),(-.115,"M_Potion_Amber"),(-.18,"M_Potion_Violet")):
            bb.cylinder(m,-.105,-.035,.021,.021,cx=cx,cz=.150,seg=8)
            bb.cylinder("M_Cork",-.035,-.008,.010,.012,cx=cx,cz=.150,seg=6)
            bb.box("M_Leather_Belt",(cx,-.015,.148),(.016,.05,.014))
        bb.frustum("M_Pouch_Leather",-.12,-.02,.05,.04,cx=.16,cz=.12)
    elif kind=="blacksmith":  # rok apron kulit tebal
        bb.frustum("M_Apron_Leather",-.44,0,.19,.018,.16,.016,cz=.150)
        bb.box("M_Pauldron_Iron",(0,-.10,.168),(.10,.08,.010))
    else:  # scholar: gulungan perkamen + pita + kantong buku
        bb.box("M_Parchment",(.14,-.06,.13),(.036,.16,.036),rz=90)
        bb.box("M_Linen_Trim",(.14,-.06,.13),(.042,.022,.042),rz=90)
        bb.box("M_Pouch_Leather",(-.16,-.08,.08),(.09,.12,.05))
        bb.box("M_Parchment",(-.16,-.025,.08),(.08,.015,.042))
    hips.add(N("Belt_Pouch",(0,.06,0),mb=bb))

    # ---- Kaki + boot (sol dasar tepat y=0 dunia) ----
    for s,side in((1,"Left"),(-1,"Right")):
        ul=MB(); lr=P["legr"]
        ul.frustum("M_Wool_Trousers",-(P["ul"]+.01),.03,lr-.017,lr-.005,lr,lr+.010)
        leg=hips.add(N(side+"Leg",(s*P["lx"],-.02,0),mb=ul))
        sn=MB(); sn.frustum("M_Wool_Trousers",-(P["sh"]-.04),.02,.054,.060,.066,.072)
        low=leg.add(N(side+"LowerLeg",(0,-P["ul"],0),mb=sn))
        foot=low.add(N(side+"Foot",(0,-P["sh"],0)))
        bt=MB(); fcy=-ankle+.0575; scy=-ankle+.01
        bt.cylinder("M_Leather_Boots",fcy,.055,.058,.066,.072,.078,seg=8,cb=False)
        bt.cylinder("M_Leather_Boots",.035,.058,.075,.081,seg=8)
        bt.frustum("M_Leather_Boots",fcy-.0375,fcy+.0375,.055,.130,cz=.055)
        bt.frustum("M_Leather_Belt",scy-.01,scy+.01,.060,.135,cz=.055)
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
    mats=[]
    for m,h,mt,rg,es in pal:
        md={"name":m,"pbrMetallicRoughness":{"baseColorFactor":lin(h),"metallicFactor":mt,"roughnessFactor":rg}}
        if es>0: md["emissiveFactor"]=[round(c*es,5) for c in lin(h)[:3]]
        mats.append(md)
    g={"asset":{"version":"2.0","generator":"generate_4_villagers_pack.py 1.0"},"scene":0,
       "scenes":[{"name":"MedievalVillager","nodes":[0]}],"nodes":nodes,"meshes":meshes,
       "materials":mats,"accessors":accs,"bufferViews":bvs,"buffers":[{"byteLength":len(bin_)}]}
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
            "generator":"generate_4_villagers_pack.py v1.0","game":"Aethervale: Realm & Harvest","fileSizeBytes":size},
        "conventions":{"units":"1 unit = 1 meter","upAxis":"+Y","forwardAxis":"+Z",
            "rootPivot":"(0,0,0) di tanah, di antara telapak kaki","rig":"rigid hierarchy, pivot di sendi",
            "handedness":"glTF right-handed (+X = kiri karakter); glTFast mirror otomatis ke Unity"},
        "boundsWorld":{"min":[round(v,6)+0.0 for v in bmin],"max":[round(v,6)+0.0 for v in bmax]},
        "heightMeters":round(bmax[1]-bmin[1],4),
        "triangleCount":stats["triangles"],"vertexCount":stats["vertices"],
        "materials":[{"name":m,"baseColorHexSrgb":h,"metallic":mt,"roughness":rg,"emissiveScale":es,
                      "baseColorFactorLinear":lin(h)} for m,h,mt,rg,es in pal],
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
        fl=struct.unpack_from("<%df"%(a["count"]*3),buf,bv["byteOffset"])
        return [fl[k:k+3] for k in range(0,len(fl),3)]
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
                a,b,c=pos[k],pos[k+1],pos[k+2]; vol+=dot(a,cross(b,c))/6.0; tris+=1
                for v in (a,b,c):
                    rv=qrot(q,v)
                    for j in range(3):
                        w=t[j]+rv[j]
                        if w<bmin[j]: bmin[j]=w
                        if w>bmax[j]: bmax[j]=w
            assert vol>1e-9,"Winding terbalik pada "+mesh["name"]
    h=bmax[1]-bmin[1]
    assert abs(bmin[1])<1e-6,"min.y != 0"; assert abs(h-expect_h)<2e-3,"tinggi meleset: %.4f"%h
    assert 1200<=tris<=2400,"triangle di luar budget: %d"%tris
    mn=[m["name"] for m in g["materials"]]
    assert "M_Linen_Tunic" in mn and "M_Linen_Trim" in mn
    return {"paths":len(got),"tris":tris,"height":round(h,4),"miny":bmin[1],"materials":mn}

README="""# Aethervale: Realm & Harvest — Paket 4 Warga Baru
medieval_baker.glb      1.72 m  toque mengembang + apron linen krem panjang + saku
medieval_apothecary.glb 1.66 m  tudung runcing + mantel bahu + 3 botol ramuan emissive
medieval_blacksmith.glb 1.78 m  headband + kuncir + pauldron kiri + apron kulit tali-X + gauntlet
medieval_scholar.glb    1.70 m  chaperon beludru + bulu + kerah tinggi trim emas + perkamen

Kontrak: glTF 2.0 binary | +Y up | +Z forward | 1 unit = 1 m | pivot kaki (0,0,0),
boundsWorld.min.y = 0 | 22 path node identik VillageLifeController | 1200-2400 tris/karakter.
Topi/rambut di node Head; apron/botol/perkamen di Torso_Tunic / Belt_Pouch.
Material utama M_Linen_Tunic & M_Linen_Trim; botol ramuan memakai emissiveFactor halus.

Pasang: ekstrak zip ke root proyek Unity; glTFast mengimpor otomatis; drag ke scene.
Regenerasi: python Tools/CharacterGen/generate_4_villagers_pack.py
Skrip memverifikasi ulang tiap .glb (22 path, min.y=0, tinggi, winding, budget) lalu
mengemas ulang zip ini. Output deterministik. Lisensi: CC0.
"""

def main():
    ap=argparse.ArgumentParser(); ap.add_argument("--outdir",default="."); a=ap.parse_args()
    rel="Assets/Art/Characters/MedievalVillager"
    dest=os.path.join(a.outdir,rel); os.makedirs(dest,exist_ok=True)
    entries=[]
    for kind,eh in KINDS:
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
    entries.append(("Tools/CharacterGen/generate_4_villagers_pack.py",open(os.path.abspath(__file__),"rb").read()))
    entries.append(("README.md",README.encode()))
    zp="Aethervale_4Villagers_Package.zip"
    with zipfile.ZipFile(zp,"w",zipfile.ZIP_DEFLATED) as z:
        for arc,data in entries:
            zi=zipfile.ZipInfo(arc,date_time=(2026,11,30,0,0,0)); zi.external_attr=0o644<<16
            z.writestr(zi,data)
    print("[ZIP]",zp,os.path.getsize(zp),"bytes | sha256:",hashlib.sha256(open(zp,"rb").read()).hexdigest())

if __name__=="__main__":
    main()