"""用 Blender 4.5 的后台模式构建 DeepSeek 游戏模型，源文件不变。
-- bake   重新烘焙单张颜色图集
-- final  导出游戏文件和大图
-- verify 独立回读 FBX 并检查权重及动画
"""
from pathlib import Path
from collections import Counter
import sys
import math
import json
import re
import bpy
import bmesh
from mathutils import Matrix, Vector
from math import pi, cos, sin, radians, sqrt

base=Path(__file__).resolve().parents[2]
art=base/'ArtSource'
source=art/'DeepSeek-FaceV2'/'DeepSeek.blend'
out=art/'DeepSeek-Game'
draft=base/'Builds'/'DeepSeekLowStudy'
for d in (out,draft):
    d.mkdir(parents=True,exist_ok=True)
atlas=out/'DeepSeek_Albedo.png'
args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
final='final' in args
U=1.88/4.28
V=Vector
tau=2*pi
bpy.context.preferences.filepaths.save_version=0

# 美术图集的底边为 v=0。左侧是可投影细节，右侧 4 × 8 格色板用于色块和发色渐变。
panels={'face':(384,534,361,1.75),'skirt':(384,22,315,.52),
        'shirt':(195,318,334,1.30),'shoes':(574,319,347,0),'shine':(896,746,112,2.1)}
def flat_uv(region,p):
    x,y,k,z=panels[region]
    return x+p.x*k,y+(p.z-z)*k

def swatch(i):
    return 768+(i%4)*64, (i//4)*128

def palette():
    global inks,swatches
    needed=['杏仁奶','雾蓝 · 1','雾蓝 · 2','雾蓝 · 3','雾蓝 · 4','刘海 · 矢车菊蓝','刘海 · 柔光',
            '鲸蓝 · 鳍','鲸白','蓝缎','海蓝宝石','午夜蓝','裙边','领结 · 缎面','贝壳白','牛奶白','冰紫',
            '香槟金','橡胶','玛丽珍']
    inks=[next(m for m in bpy.data.materials if m.name.startswith(key)) for key in needed]
    swatches={m.name:i for i,m in enumerate(inks)}

def emission(m):
    nodes=m.node_tree.nodes
    bs=next(n for n in nodes if n.type=='BSDF_PRINCIPLED')
    output=next(n for n in nodes if n.type=='OUTPUT_MATERIAL')
    em=nodes.new('ShaderNodeEmission')
    color=bs.inputs['Base Color']
    if color.is_linked:
        m.node_tree.links.new(color.links[0].from_socket,em.inputs[0])
    else:
        em.inputs[0].default_value=color.default_value
    m.node_tree.links.new(em.outputs[0],output.inputs[0])

def bake():
    sc=bpy.context.scene
    # 直接用高模原件和无光照材质投到正交相机，避免眼睛、围裙的层间串色。
    src=sc.collection.children[0]
    for col in sc.collection.children:
        col.hide_render=True
    stage=bpy.data.collections.new('图集投影')
    sc.collection.children.link(stage)
    mats={}
    def panel(ob,region,offset):
        c=ob.copy()
        c.parent=None
        c.data=ob.data.copy()
        c.modifiers.clear()
        stage.objects.link(c)
        x,y,k,z=panels[region]
        c.matrix_world=Matrix.Translation((x,offset,y-k*z))@Matrix.Scale(k/U,4)@ob.matrix_world
        for i,m in enumerate(ob.data.materials):
            if m.name not in mats:
                new=m.copy()
                emission(new)
                mats[m.name]=new
            c.data.materials[i]=mats[m.name]
    for o in src.children[0].objects:
        panel(o,'face',-1300)
    for o in src.children[4].objects:
        if not o.name.startswith('颈部'):
            panel(o,'shirt',0)
    for o in src.children[6].objects:
        if not o.name.startswith(('裙底','衬裙')):
            panel(o,'skirt',0)
    for o in src.children[7].objects:
        if not o.name.startswith('小腿'):
            panel(o,'shoes',0)
    def board(name,coords,color):
        x0,y0,x1,y1,off=coords
        me=bpy.data.meshes.new(name)
        me.from_pydata([(x0,off,y0),(x1,off,y0),(x1,off,y1),(x0,off,y1)],[],[(0,1,2,3)])
        c=bpy.data.objects.new(name,me)
        stage.objects.link(c)
        m=bpy.data.materials.new(name)
        m.use_nodes=True
        nt=m.node_tree
        em=nt.nodes.new('ShaderNodeEmission')
        nt.links.new(em.outputs[0],nt.nodes.get('Material Output').inputs[0])
        if isinstance(color,tuple):
            em.inputs[0].default_value=color
        else:
            ramp=next((n for n in color.node_tree.nodes if n.type=='VALTORGB'),None)
            if ramp:
                mapped=nt.nodes.new('ShaderNodeValToRGB')
                curve=mapped.color_ramp
                curve.interpolation=ramp.color_ramp.interpolation
                curve.elements.remove(curve.elements[-1])
                for i,elem in enumerate(ramp.color_ramp.elements):
                    if name=='额发':
                        t=(746+(elem.position*4.4-2.1)*112-y0)/(y1-y0)
                    else:
                        t=(elem.position*4.4-.65)/3.8
                    new=curve.elements.new(t) if i else curve.elements[0]
                    new.position=t
                    new.color=elem.color
                coord=nt.nodes.new('ShaderNodeTexCoord')
                sep=nt.nodes.new('ShaderNodeSeparateXYZ')
                nt.links.new(coord.outputs['Generated'],sep.inputs[0])
                nt.links.new(sep.outputs[2],mapped.inputs[0])
                nt.links.new(mapped.outputs[0],em.inputs[0])
            else:
                em.inputs[0].default_value=color.diffuse_color
        me.materials.append(m)
    board('底色',(0,0,1024,1024,700),inks[11])
    board('皮肤',(0,516,768,1024,-700),inks[0])
    for i,m in enumerate(inks):
        x,y=swatch(i)
        board(f'色板 {i}',(x,y,x+64,y+128,-2400),m)
    board('额发',(768,688,1024,1024,-2000),inks[5])
    for o in src.children[1].objects:
        if o.name.startswith('刘海 · 光斑'):
            panel(o,'shine',-2400)
    cam=bpy.data.objects.new('纹理投影',bpy.data.cameras.new('纹理投影'))
    stage.objects.link(cam)
    cam.location=(512,-4096,512)
    cam.rotation_euler=(pi/2,0,0)
    cam.data.type='ORTHO'
    cam.data.ortho_scale=1024
    cam.data.clip_end=8192
    sc.camera=cam
    sc.render.engine='CYCLES'
    sc.cycles.device='CPU'
    sc.cycles.samples=6
    sc.cycles.use_denoising=False
    sc.cycles.max_bounces=0
    sc.render.resolution_percentage=100
    sc.render.resolution_x=sc.render.resolution_y=1024
    sc.render.filter_size=1
    sc.view_settings.view_transform='Standard'
    sc.view_settings.exposure=0
    sc.render.filepath=str(atlas)
    bpy.ops.render.render(write_still=True)

def open_source():
    bpy.ops.wm.open_mainfile(filepath=str(source))
    palette()
    return bpy.context.scene

if __name__=='__main__' and 'verify' not in args and 'compare' not in args:
    sc=open_source()
    if 'bake' in args or not atlas.exists():
        bake()
        sc=open_source()


# 将大幅面彩绘、分区渐变和固定色统一分配给 UV0。UV1 为旧 Worker 的表情坐标。
verts=[]
faces=[]
uv=[]
uvface=[]
weights=[]
shape=[]
stats=Counter()
def clamp(x):
    return min(1,max(0,x))

def skinning(group,p):
    side='L' if p.x>0 else 'R'
    def mix(a,b,t):
        t=clamp(t)
        t=t*t*(3-2*t)
        return {k:v for k,v in ((a,1-t),(b,t)) if v>1e-6}
    if group=='torso':
        return mix('Hips','Spine',(p.z-1.197)/.42)
    if group=='sleeve':
        t=(abs(p.x)-.485)*2.65+(-p.y-.119)*1.31
        return mix(f'UpperArm.{side}',f'Forearm.{side}',t)
    if group=='hand':
        return {f'Forearm.{side}':1}
    if group=='leg':
        if p.z<.38:
            return mix(f'Foot.{side}',f'Shin.{side}',(p.z-.205)/.16)
        return mix(f'Shin.{side}',f'Thigh.{side}',(p.z-.456)/.306)
    if group=='foot':
        return {f'Foot.{side}':1}
    if group=='Hair':
        return {'Head':1}
    return {group:1}

def record(name,points,polys,group,style,materials=None):
    offset=len(verts)
    for pt in points:
        w=skinning(group,pt)
        if group=='foot' and pt.z<.006:
            pt.z=0
        verts.append(pt*U)
        weights.append(w)
    for k,fi in enumerate(polys):
        q=sum((points[i] for i in fi),V())/len(fi)
        area=style(q,k) if callable(style) else style
        faces.append(tuple(offset+i for i in fi))
        stats[name]+=len(fi)-2
        for idx in fi:
            p=points[idx]
            if isinstance(area,str):
                a,b=flat_uv(area,p)
                if area=='shine':
                    a=max(786,min(1006,a))
                if area=='face':
                    b=max(534,min(1008,b))
                elif area=='shirt':
                    b=min(505,max(322,b))
                elif area=='skirt':
                    b=min(301,max(36,b))
                elif area=='shoes':
                    b=min(465,max(321,b))
            else:
                x,y=swatch(area)
                a=x+32+9*p.x+1.7*p.y
                b=y+(max(5,min(123,(p.z-.65)/3.8*128)) if area in range(1,6) else 64+4.1*p.z+2*p.y)
            uv.append((a/1024,b/1024))
            if area=='face':
                uvface.append((.5+p.x*.436,.609375+(p.z-2.353)*.667))
            else:
                uvface.append((.0,.0))
            shape.append((1.0,1.0 if area==0 or area=='face' else 0.0,1.0 if area=='face' else 0.0,1.0))

def solid(name,pts,fs,group,selector):
    # 统一连通实体绕序，材质按原来的面序保留。
    bm=bmesh.new()
    vs=[bm.verts.new(p) for p in pts]
    for f in fs:
        bm.faces.new([vs[i] for i in f])
    bm.verts.index_update()
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    record(name,[v.co.copy() for v in bm.verts],[tuple(v.index for v in f.verts) for f in bm.faces],group,selector)
    bm.free()

def connect(count,n):
    f=[]
    for i in range(count-1):
        for j in range(n):
            a=i*n+j
            b=i*n+(j+1)%n
            f.append((a,b,b+n,a+n))
    # 两端用三角扇形封口
    f.extend([(0,j+1,j) for j in range(1,n-1)])
    k=(count-1)*n
    f.extend([(k,k+j,k+j+1) for j in range(1,n-1)])
    return f

def round_part(name,group,n,profile,selector,wave=None):
    vs=[]
    for i,(z,x,y,rx,ry) in enumerate(profile):
        for j in range(n):
            a=tau*j/n
            r,d=wave(i,a) if wave else (0,0)
            vs.append(V((x+(rx+r)*sin(a),y-(ry+r)*cos(a),z+d)))
    solid(name,vs,connect(len(profile),n),group,selector)

def face_shell():
    n=20
    vs=[]
    levels=[1.787,1.84,1.943,2.099,2.28,2.432,2.557,2.73,2.953,3.25,3.47]
    def sp(x):
        return math.copysign(abs(x)**(2/2.32),x)
    for z in levels:
        t=(z-2.76)/.986
        b=2.79 if t<0 else 2.08
        r=max(0,1-abs(t)**b)**(1/b)
        advance=.029+.202/(1+math.exp((z-2.507)*12))
        for j in range(n):
            a=tau*j/n
            vs.append(V((r*.997*sp(sin(a)),-r*.864*sp(cos(a))-advance,z)))
    solid('Head',vs,connect(len(levels),n),'Head',lambda q,k:'face' if q.y<-.29 and q.z<2.943 else 0)

def shell_parts():
    # 胸衣、裙子和鞋子采用连续截面，弯腰、换腿时保持拓扑一致。
    round_part('Dress','torso',14,[
        (1.256,0,0,.448,.355),(1.386,0,0,.47,.401),
        (1.548,0,0,.532,.417),(1.708,0,0,.516,.381),(1.807,0,0,.327,.255)],
        lambda q,k:'shirt' if q.y<-.011 else 11)
    round_part('Neck','Spine',8,[(1.694,0,0,.202,.186),(1.888,0,0,.225,.193)],0)
    profile=[(.485,0,0,1.028,.895),(.505,0,0,1.105,.953),(.594,0,0,.962,.831),
             (.618,0,0,.995,.864),(.814,0,-.02,.866,.772),(1.047,0,-.024,.682,.588),
             (1.219,0,-.019,.478,.404),(1.367,0,0,.456,.384)]
    def fold(i,a):
        return (cos(12*a)*(.032 if i<=4 else .012),cos(12*a)*.015 if i<4 else 0)
    def skirts(q,k):
        band=k//24
        if band<2 or band>=7:
            return 14 if band!=2 else 12
        if q.y<-.04:
            return 'skirt'
        return 13 if band==6 else 11
    round_part('Skirt','Hips',24,profile,skirts,fold)
    for s in [-1,1]:
        x=.253*s
        round_part('Leg','leg',8,[(z,x,dy,r,r) for z,r,dy in [
            (.163,.143,0),(.348,.163,0),(.357,.146,0),
            (.557,.167,.022),(.73,.168,.043),(.996,.156,.04)]],
            lambda q,k:15 if q.z<.35 else 0)
        round_part('Shoe','foot',10,[(z,x,y,rx,ry) for z,y,rx,ry in [
            (0,-.068,.165,.232),(.047,-.064,.19,.263),(.131,-.07,.193,.259),
            (.189,-.05,.168,.213),(.207,-.031,.129,.166)]],
            lambda q,k:'shoes' if q.y<-.096 and q.z>.04 else (18 if q.z<.05 else 19))
        # 掌心和指尖收为连续的圆手套轮廓，独立保留拇指。
        vs=[]
        for x0,y,z,r,t in [(.805,-.326,1.24,.082,.071),(.923,-.417,1.189,.112,.083),
                           (1.029,-.479,1.159,.122,.079),(1.097,-.493,1.16,.096,.061),
                           (1.138,-.506,1.17,.041,.029)]:
            for j in range(7):
                a=tau*j/7
                vs.append(V((s*x0,y+t*cos(a),z+r*sin(a))))
        solid('Mittens',vs,connect(5,7),'hand',0)

def headband():
    # 每个波峰有独立外轮廓，不再保留高模的三道滚边。
    vs=[]
    count=37
    for i in range(count):
        a=(2*i/(count-1)-1)*1.385
        h=(.172 if i%3==0 else .218)*(.76+.24*cos(a))
        for r,d in [(-.061,-.158),(h,-.083),(h+.012,.068),(-.055,.146)]:
            vs.append(V(((1.168+r)*sin(a),.011-.189*cos(a)+d,2.768+(1.061+r)*cos(a))))
    solid('Headdress',vs,connect(count,4),'Head',14)

def simplified(ob,target,part,bone,mat=None):
    # 各个发束独立折叠，避免发尖和旁边的卷发粘连。
    dec=ob.copy()
    dec.data=ob.data
    dec.modifiers.clear()
    sc.collection.objects.link(dec)
    dec.hide_set(False)
    count=sum(len(p.vertices)-2 for p in dec.data.polygons)
    mod=dec.modifiers.new('Triangle budget','DECIMATE')
    mod.ratio=max(.001,min(1,(target+1)/count))
    mod.use_collapse_triangulate=True
    dg=bpy.context.evaluated_depsgraph_get()
    low=dec.evaluated_get(dg).data
    bm=bmesh.new()
    bm.from_mesh(low)
    bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.00012)
    bmesh.ops.dissolve_degenerate(bm,edges=list(bm.edges),dist=.00005)
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.verts.index_update()
    co=[(ob.matrix_world@v.co)/U for v in bm.verts]
    fs=[tuple(v.index for v in f.verts) for f in bm.faces]
    if mat is None:
        mat=swatches[ob.data.materials[0].name]
    record(part,co,fs,bone,mat)
    bm.free()
    bpy.data.objects.remove(dec,do_unlink=True)

def striped(ob,n,cols,rows,blue,lower):
    # 沿色带边界重新取样，尾鳍和鲸耳不会因普通减面而出现锯齿。
    raw=ob.data.vertices
    last=len(raw)//n-1
    width=len(cols)
    pts=[(ob.matrix_world@raw[n*i+j].co)/U for i in rows for j in cols]
    for h,i in enumerate([0,last]):
        start=h*(len(rows)-1)*width
        center=sum(pts[start:start+width],V())/width
        scale=.18 if raw[n*i].co.length>0 and ob.name.startswith('鲸鳍') else .35
        ring=1 if h==0 else len(rows)-2
        other=ring*width
        c2=sum(pts[other:other+width],V())/width
        for j in range(width):
            pts[start+j]=center+(pts[other+j]-c2)*scale
    group='Head' if ob.name.startswith('鲸鳍') else 'Hips'
    solid('Fin' if group=='Head' else 'Whale',pts,connect(len(rows),width),group,
          lambda q,k:8 if k<width*(len(rows)-1) and k%width in lower else blue)

def accessories(cast):
    costs={'宝蓝 · 发顶':152,'贴颊 · 月牙鬓发':66,'斜分 · 外层':84,'斜分 · 内层':58,
        '鬓角 · 水涡':56,'额发 · 鲸浪':90,'额发 · 右分叉':48,'额发 · 左分叉':40,
        '呆毛 · 涌泉':98,'后发 · 内层':60,'后发 · 耳后发片':46,'后发 · 侧浪':64,
        '后发 · 内侧反卷':52,'侧浪 · 翻飞':32,'侧浪 · 外翻卷':82,
        '后发 · 轮廓':58,'后发 · 潮水':66,'后发 · 中心水滴':78}
    for i,c in enumerate(list(cast.children)):
        for ob in list(c.objects):
            n=ob.name.split('.')[0]
            if i in (1,2) and n in costs:
                tone='shine' if n in ('额发 · 鲸浪','斜分 · 外层') else None
                simplified(ob,costs[n],'Hair','Head',tone)
            if n=='鲸鳍 · 羽耳':
                striped(ob,40,[0,6,12,16,20,24,28,34],[0,7,17,28,40,53,64],7,[2,3,4,5])
            if n=='鲸尾 · 弧形尾柄':
                striped(ob,40,[0,6,13,20,27,34],[0,6,10,15,20,24,28,32,36],7,[2,3])
            if n=='鲸尾 · 尾叶':
                if len(ob.data.vertices)>850:
                    striped(ob,32,[0,5,11,16,21,27],[0,6,11,17,22,26,30],7,[2,3])
                else:
                    striped(ob,32,[0,5,11,16,21,27],[0,5,10,15,20,24],7,[0,5])
            if n in ('海蓝发夹','海蓝发夹 · 飘带','海蓝发夹 · 结心'):
                simplified(ob,22 if n=='海蓝发夹' else 12,'Bow','Head')
            if n=='蓬蓬袖':
                simplified(ob,78,'Sleeves','sleeve')
            if n=='拇指':
                simplified(ob,20,'Mittens','hand')

            if n=='袖口 · 褶边':
                # 循环边缘按袖轴重建，去掉被手掌挡住的内侧。
                sign=1 if ob.location.x>0 else -1
                p=V((sign*.809,-.325,1.243))
                t=V((sign*.745,-.524,-.59)).normalized()
                u=t.cross(V((0,1,0))).normalized()
                v=t.cross(u)
                ring=[]
                for i in range(3):
                    for j in range(10):
                        a=tau*j/10
                        r=(.181,.201,.216+.026*(-1)**j)[i]
                        ring.append(p+t*[-.034,-.004,.078][i]+(u*cos(a)+v*sin(a))*r)
                solid('Cuffs',ring,connect(3,10),'hand',lambda q,k:17 if k<10 else 14)


def setup_rig():
    with bpy.data.libraries.load(str(art/'Worker'/'Worker.blend'),link=False) as (src,dst):
        dst.objects=['Rig','Grip.L','Grip.R']
        dst.actions=['Idle','Move']
    rig=dst.objects[0]
    for o in dst.objects:
        sc.collection.objects.link(o)
    for a in dst.actions:
        a.use_fake_user=True
    sc.render.fps=30
    sc.render.fps_base=1
    sc.frame_start,sc.frame_end=1,73
    rig.animation_data_clear()
    for b in rig.pose.bones:
        b.matrix_basis=Matrix.Identity(4)
    bpy.context.view_layer.objects.active=rig
    rig.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    bones=rig.data.edit_bones
    # 保留关节路径、局部 +Y 骨轴与原工人的腿长。新角色的肩肘按泡袖定位。
    for b in bones:
        b.use_connect=False
    bones['Hips'].tail=(0,0,.636)
    bones['Spine'].head=(0,0,.636)
    bones['Spine'].tail=(0,0,.816)
    bones['Head'].head=(0,0,.816)
    bones['Head'].tail=(0,0,1.428)
    for s,t in [(-1,'R'),(1,'L')]:
        for name in ('Thigh','Shin','Foot'):
            b=bones[f'{name}.{t}']
            b.translate(V((s*(.253*U-.192),0,0)))
        # 膝骨有独立平移曲线。保留极小的横向间隔以免 FBX 导入器将它自动焊接到大腿末端。
        bones[f'Shin.{t}'].translate(V((s*.0005,0,0)))
        a,b=bones[f'UpperArm.{t}'],bones[f'Forearm.{t}']
        a.head=V((s*.403,-.028,1.604))*U
        a.tail=V((s*.677,-.198,1.381))*U
        b.head=a.tail
        b.tail=V((s*1.03,-.482,1.153))*U
    bpy.ops.object.mode_set(mode='OBJECT')
    bpy.context.view_layer.update()
    for ob,t,s in [(dst.objects[1],'L',1),(dst.objects[2],'R',-1)]:
        ob.parent=rig
        ob.parent_type='BONE'
        ob.parent_bone=f'Forearm.{t}'
        ob.matrix_parent_inverse=Matrix.Identity(4)
        ob.matrix_basis=Matrix.Identity(4)
        ob.location=(0,-.027,0)
        ob.empty_display_size=.023
    rig.show_in_front=False
    rig.data.display_type='STICK'
    bpy.context.view_layer.update()
    return rig

def make_mesh(rig, character='DeepSeek'):
    me=bpy.data.meshes.new(f'{character}Body')
    me.from_pydata(verts,[],faces)
    for name,coords in [('Albedo',uv),('Expression',uvface)]:
        layer=me.uv_layers.new(name=name)
        layer.data.foreach_set('uv',[v for x in coords for v in x])
    me.uv_layers.active_index=0
    me.uv_layers[0].active_render=True
    mask=me.color_attributes.new(name='Shape',type='BYTE_COLOR',domain='CORNER')
    mask.data.foreach_set('color',[v for x in shape for v in x])
    bm=bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.triangulate(bm,faces=list(bm.faces),quad_method='BEAUTY')
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS')
    bm.to_mesh(me)
    bm.free()
    me.update()
    me.polygons.foreach_set('use_smooth',[True]*len(me.polygons))
    assert len(me.vertices)==len(weights),(len(me.vertices),len(weights))
    if me.validate(verbose=True):
        raise ValueError('Mesh validation changed geometry')
    body=bpy.data.objects.new(f'{character}Body',me)
    sc.collection.objects.link(body)
    body.parent=rig
    vgs={b.name:body.vertex_groups.new(name=b.name) for b in rig.data.bones}
    for i,bind in enumerate(weights):
        for bone,factor in bind.items():
            vgs[bone].add([i],factor,'REPLACE')
    mod=body.modifiers.new('Rig','ARMATURE')
    mod.object=rig
    mod.use_deform_preserve_volume=False
    mat=bpy.data.materials.new(f'{character}Worker')
    mat.use_nodes=True
    tree=mat.node_tree
    p=tree.nodes.get('Principled BSDF')
    p.inputs['Roughness'].default_value=.60
    p.inputs['Specular IOR Level'].default_value=.13
    p.inputs['Emission Strength'].default_value=.168
    im=tree.nodes.new('ShaderNodeTexImage')
    im.location=(-420,310)
    im.image=bpy.data.images.load(str(atlas))
    im.image.colorspace_settings.name='sRGB'
    tree.links.new(im.outputs['Color'],p.inputs['Base Color'])
    tree.links.new(im.outputs['Color'],p.inputs['Emission Color'])
    me.materials.append(mat)
    return body,im.image

def frame(width,height,span,az=13,el=8,x=.428,z=2.15):
    cam=sc.camera
    cam.data.ortho_scale=span*U
    az,el=radians(az),radians(el)
    d=V((sin(az)*cos(el),-cos(az)*cos(el),sin(el)))
    cam.location=(V((x,0,z))+d*22)*U
    cam.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler()
    sc.render.resolution_x=width
    sc.render.resolution_y=height

def render(path,alpha=False):
    sc.render.film_transparent=alpha
    sc.render.image_settings.file_format='PNG'
    sc.render.image_settings.color_mode='RGBA' if alpha else 'RGB'
    bpy.data.objects['无缝地面'].visible_camera=not alpha
    sc.render.filepath=str(path)
    bpy.ops.render.render(write_still=True)

def inspect(body,rig):
    me=body.data
    bm=bmesh.new()
    bm.from_mesh(me)
    bad=sum(1 for e in bm.edges if not e.is_manifold)
    deg=sum(1 for f in bm.faces if f.calc_area()<1e-11)
    bm.free()
    result={'mesh':me.name,'triangles':len(me.loop_triangles),'vertices':len(me.vertices),
            'materials':len(me.materials),'nonManifold':bad,'zeroArea':deg,
            'boneCount':len(rig.data.bones),'maxInfluences':max(len(v.groups) for v in me.vertices),
            'weightError':round(max(abs(1-sum(g.weight for g in v.groups)) for v in me.vertices),7),
            'uv':list(me.uv_layers.keys()),'shape':list(me.color_attributes.keys()),
            'actions':[a.name for a in bpy.data.actions]}
    print('QA',result,flush=True)
    return result

def make_low():
    cast=sc.collection.children[0]
    face_shell()
    shell_parts()
    headband()
    accessories(cast)
    print('BUDGET',stats,flush=True)
    sc.collection.children.unlink(cast)
    # 避免高模的对象和材质写入新文件。
    bpy.data.orphans_purge(do_recursive=True)
    bpy.ops.object.select_all(action='DESELECT')
    rig=setup_rig()
    body,img=make_mesh(rig)
    result=inspect(body,rig)
    sc.render.use_persistent_data=True
    sc.cycles.samples=22 if final else 6
    sc.cycles.use_denoising=True
    prefs=bpy.context.preferences.addons['cycles'].preferences
    prefs.compute_device_type='OPTIX'
    prefs.get_devices()
    for d in prefs.devices:
        d.use=d.type=='OPTIX'
    if any(d.use for d in prefs.devices):
        sc.cycles.device='GPU'
    if final:
        publish(body,rig,img,result)
    else:
        frame(848,776,5.38)
        render(draft/'Check.png')
        frame(713,724,5.29,180,0,.306)
        render(draft/'Back.png')
        rig.animation_data_create().action=bpy.data.actions['Move']
        sc.frame_set(7)
        frame(742,710,5.55,42,17,.38)
        render(draft/'Move.png')




def reset_rig(rig):
    rig.animation_data_create().action=None
    for b in rig.pose.bones:
        b.matrix_basis=Matrix.Identity(4)
    bpy.context.view_layer.update()

def action(rig,act):
    reset_rig(rig)
    rig.animation_data.action=act
    if act.slots:
        rig.animation_data.action_slot=act.slots[0]
    sc.frame_set(int(act.frame_range[0]))

def test_actions(body,rig):
    result={}
    for act in bpy.data.actions:
        lo,hi=[round(f) for f in act.frame_range]
        action(rig,act)
        frames=[]
        errors=[]
        heights=[]
        for i in range(lo,hi+1):
            sc.frame_set(i)
            dg=bpy.context.evaluated_depsgraph_get()
            ob=body.evaluated_get(dg)
            pts=[ob.matrix_world@v.co for v in ob.data.vertices]
            if any(not math.isfinite(x) for p in pts for x in p):
                raise ValueError('Nonfinite position')
            heights.append(min(p.z for p in pts))
            for side in ['L','R']:
                grip=bpy.data.objects[f'Grip.{side}'].matrix_world.translation
                dist=min((p-grip).length for p in pts)
                errors.append(dist)
            if i in (lo,hi):
                frames.append(pts)
        result[act.name]={'frames':[lo,hi],'duration':(hi-lo)/sc.render.fps,
            'closure':round(max((x-y).length for x,y in zip(*frames)),6),
            'lowestZ':[round(min(heights),5),round(max(heights),5)],
            'maxGripToNearestVertex':round(max(errors),5)}
    reset_rig(rig)
    return result

def export_fbx(body,rig,character='DeepSeek'):
    reset_rig(rig)
    bpy.ops.object.select_all(action='DESELECT')
    for ob in [rig,body,bpy.data.objects['Grip.L'],bpy.data.objects['Grip.R']]:
        ob.select_set(True)
    bpy.context.view_layer.objects.active=rig
    status=bpy.ops.export_scene.fbx(
        filepath=str(out/f'{character}Game.fbx'),use_selection=True,
        object_types={'ARMATURE','MESH','EMPTY'},apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z',axis_up='Y',colors_type='LINEAR',use_mesh_modifiers=True,
        add_leaf_bones=False,bake_anim=True,bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True,bake_anim_force_startend_keying=True,
        bake_anim_simplify_factor=0,path_mode='STRIP')
    assert 'FINISHED' in status

def game_pose(rig,n):
    action(rig,bpy.data.actions['Move'])
    sc.frame_set(n)

def publish(body,rig,img,result):
    assert result['triangles']<=4620 and not result['zeroArea'] and not result['nonManifold']
    assert result['weightError']<.0001 and result['maxInfluences']<=4
    result['animation']=test_actions(body,rig)
    result['parts']=dict(stats)
    print('Animation test',result['animation'],flush=True)
    (out/'MeshStats.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
    export_fbx(body,rig)
    img.pack()
    img.filepath='//DeepSeek_Albedo.png'
    sc.name='DeepSeek · 游戏低模'
    for t in list(bpy.data.texts):
        bpy.data.texts.remove(t)
    guide=bpy.data.texts.new('模型说明.txt')
    guide.write("""DeepSeek 游戏低模
在动作编辑器中切换 Idle 和 Move。身体和头发共用一个蒙皮网格与一张 1024 × 1024 贴图。
UV0 为图集，UV1 为表情坐标。顶点色 G 标记皮肤，B 标记脸部前方。
头发、帽饰和衣裙随整模移动。握点仍在两根前臂下。FBX 不包含相机与地面。
依据用户截图和同人三视图在第二版基础上减面，来源及授权说明在 README.md。
""")
    sc.render.filepath='//DeepSeekGame.png'
    frame(1260,1160,5.36)
    sc.render.use_persistent_data=False
    action(rig,bpy.data.actions['Idle'])
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active=body
    body.select_set(True)
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D':
                sp=area.spaces.active
                sp.shading.type='SOLID'
                sp.shading.color_type='TEXTURE'
                sp.shading.light='STUDIO'
                sp.shading.show_cavity=False
                sp.overlay.show_overlays=False
                sp.region_3d.view_location=(.095,0,.935)
                sp.region_3d.view_distance=3.6
    sc.cycles.device='CPU'
    bpy.ops.wm.save_as_mainfile(filepath=str(out/'DeepSeekGame.blend'),compress=True)
    sc.render.use_persistent_data=True
    sc.cycles.device='GPU'
    reset_rig(rig)
    render(out/'DeepSeekGame.png')
    frame(1200,1100,5.50,28,17,.409)
    render(out/'GameView.png',True)
    frame(64,64,64*4.28/49.6,28,17,.409)
    render(out/'GameSize.png',True)
    if 'walk' in args:
        animate(rig)

def animate(rig):
    # 以 30 Hz 保持项目中原有的完整动画周期。
    sc.render.use_persistent_data=True
    sc.render.film_transparent=False
    bpy.data.objects['无缝地面'].visible_camera=True
    sc.render.image_settings.color_mode='RGB'
    sc.render.image_settings.file_format='FFMPEG'
    sc.render.ffmpeg.format='MPEG4'
    sc.render.ffmpeg.codec='H264'
    sc.render.ffmpeg.constant_rate_factor='HIGH'
    sc.render.use_file_extension=False
    sc.render.filepath=str(out/'Move.mp4')
    sc.cycles.samples=5
    sc.cycles.device='GPU'
    frame(768,688,5.66,37,17,.405)
    action(rig,bpy.data.actions['Move'])
    a=rig.animation_data.action
    for f in a.fcurves:
        f.modifiers.new(type='CYCLES')
    sc.frame_start,sc.frame_end=1,72
    bpy.ops.render.render(animation=True)

def verify_fbx(character='DeepSeek'):
    global sc
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc=bpy.context.scene
    sc.render.fps=30
    bpy.ops.import_scene.fbx(filepath=str(out/f'{character}Game.fbx'),use_anim=True,
        automatic_bone_orientation=False,colors_type='LINEAR',ignore_leaf_bones=False,
        use_image_search=False)
    body=next(o for o in sc.objects if o.type=='MESH')
    rig=next(o for o in sc.objects if o.type=='ARMATURE')
    result=inspect(body,rig)
    result['objects']=[o.name for o in sc.objects]
    result['texture']=[Path(bpy.path.abspath(im.filepath)).name for im in bpy.data.images if im.source=='FILE' and im.filepath]
    print('Round trip',result['objects'],result['texture'],flush=True)
    for ob in sc.objects:
        print(ob.name,ob.type,ob.parent and ob.parent.name,ob.parent_bone)
    assert len([o for o in sc.objects if o.type=='MESH'])==1
    assert result['materials']==1 and result['triangles']<=4620
    assert result['weightError']<1e-4 and result['maxInfluences']<=4
    assert len(result['uv'])==2 and len(result['shape'])==1
    assert len(result['actions'])==2
    assert result['texture'] and atlas.name in result['texture']
    assert all(bpy.data.objects[f'Grip.{t}'].parent_bone==f'Forearm.{t}' for t in ['L','R'])
    result['animation']=test_actions(body,rig)
    print('Motion',result['animation'],flush=True)
    assert all(clip['closure']<1e-4 and max(map(abs,clip['lowestZ']))<.006 for clip in result['animation'].values())
    (out/'FbxCheck.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')

def comparison():
    global sc
    bpy.ops.wm.open_mainfile(filepath=str(out/'DeepSeekGame.blend'))
    sc=bpy.context.scene
    rig=bpy.data.objects['Rig']
    reset_rig(rig)
    body=bpy.data.objects['DeepSeekBody']
    bpy.context.view_layer.update()
    with bpy.data.libraries.load(str(source),link=False) as (src,dst):
        dst.collections=[c for c in src.collections if c.startswith('DeepSeek')]
    hi=bpy.data.objects.new('左 · 第二版原始模型',None)
    hi.instance_type='COLLECTION'
    hi.instance_collection=dst.collections[0]
    sc.collection.objects.link(hi)
    hi.location=(-5.02*U,0,0)
    wire=bpy.data.objects.new('右 · 游戏网格',body.data.copy())
    sc.collection.objects.link(wire)
    wire.location=(5.02*U,0,0)
    for ob in [hi,rig,wire]:
        ob.rotation_euler[2]=radians(-13)
    mat=bpy.data.materials.new('拓扑预览')
    mat.use_nodes=True
    tree=mat.node_tree
    wire.data.materials.clear()
    wire.data.materials.append(mat)
    node=tree.nodes.new('ShaderNodeWireframe')
    node.use_pixel_size=True
    node.inputs[0].default_value=1.0
    mix=tree.nodes.new('ShaderNodeMixRGB')
    mix.inputs[1].default_value=(.254,.419,.631,1)
    mix.inputs[2].default_value=(.008,.017,.054,1)
    tree.links.new(node.outputs[0],mix.inputs[0])
    tree.links.new(mix.outputs[0],tree.nodes['Principled BSDF'].inputs[0])
    for ob in sc.objects:
        if ob.type=='LIGHT':
            center=V((0,0,2.16))*U
            f=3.75
            ob.location=center+(ob.location-center)*f
            ob.data.energy*=f*f
            ob.data.size*=f
    frame(2520,846,15.47,0,8,.425,2.145)
    prefs=bpy.context.preferences.addons['cycles'].preferences
    prefs.compute_device_type='OPTIX'
    prefs.get_devices()
    for d in prefs.devices:
        d.use=d.type=='OPTIX'
    if any(d.use for d in prefs.devices):
        sc.cycles.device='GPU'
    sc.cycles.samples=20
    sc.cycles.adaptive_threshold=.018
    render(out/'Comparison.png')

if __name__=='__main__':
    if 'verify' in args:
        verify_fbx()
    elif 'compare' in args:
        comparison()
    else:
        make_low()

