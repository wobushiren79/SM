"""DeepSeek 鲸鱼娘。Blender 4.5 后台建模与棚拍，所有造型由曲面和网格构成。"""
import bpy
import bmesh
import math
import sys
from pathlib import Path
from math import sin, cos, pi, sqrt, exp, atan2, radians
from mathutils import Vector, Matrix

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
sc = bpy.context.scene
args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
base = Path(__file__).resolve().parents[2]
out = base / 'ArtSource' / 'DeepSeek'
draft = base / 'Builds' / 'DeepSeekStudy'
for p in [out, draft]:
    p.mkdir(parents=True, exist_ok=True)
final = 'final' in args
calm = 'calm' in args
if calm:
    out = base / 'ArtSource' / 'DeepSeek-FaceV2'
    out.mkdir(parents=True, exist_ok=True)
tau = 2*pi
V = Vector
unit = 1.88/(4.28 if calm else 4.39)

def group(name, parent=None):
    col = bpy.data.collections.new(name)
    (parent or sc.collection).children.link(col)
    return col

cast = group('DeepSeek  |  鲸鱼娘')
studio = group('Studio  |  摄影棚')
parts = [group(f'{i+1:02}  {name}', cast) for i, name in enumerate(
    ['脸部 · 表情','刘海 · 鬓发','长卷发','发箍 · 鲸鳍','上衣 · 领结','手臂 · 袖口',
     '裙装 · 围裙','腿部 · 皮鞋','鲸尾','背部蝴蝶结'])]
col = cast

def empty(name, loc, parent=None):
    ob = bpy.data.objects.new(name, None)
    col.objects.link(ob)
    ob.empty_display_type = 'PLAIN_AXES'
    ob.empty_display_size = .19
    ob.location = loc
    if parent:
        ob.parent = parent
    return ob

root = empty('DeepSeek · 脚底原点', (0,0,0))
head = empty('Head · 头部旋转', (0,0,2.05), root)
pivot = root

def linear(h):
    if not isinstance(h, str):
        return h
    rgb = [int(h[k:k+2],16)/255 for k in range(0,6,2)]
    return tuple(c/12.92 if c < .04045 else ((c+.055)/1.055)**2.4 for c in rgb) + (1,)

def paint(name, hexval, rough=.48, spec=.28, glow=.0, metal=0, ramp=None, axis='Generated'):
    m = bpy.data.materials.new(name)
    m.diffuse_color = linear(hexval)
    m.use_nodes = True
    tree = m.node_tree
    bs = tree.nodes.get('Principled BSDF')
    bs.inputs['Roughness'].default_value = rough
    bs.inputs['Specular IOR Level'].default_value = spec
    bs.inputs['Metallic'].default_value = metal
    bs.inputs['Base Color'].default_value = linear(hexval)
    bs.inputs['Emission Color'].default_value = linear(hexval)
    bs.inputs['Emission Strength'].default_value = glow
    if ramp:
        def node(kind,x,y):
            n = tree.nodes.new(kind)
            n.location = (x,y)
            return n
        l = tree.links.new
        if axis == 'Cheek':
            value = node('ShaderNodeAttribute',-650,20)
            value.attribute_name = 'distance'
            channel = value.outputs['Fac']
        else:
            tex = node('ShaderNodeTexCoord',-1030,10)
            if axis=='Object':
                tex.object=root
            separate = node('ShaderNodeSeparateXYZ',-815,10)
            l(tex.outputs[axis],separate.inputs[0])
            channel = separate.outputs[2]
            if axis == 'Object':
                norm = node('ShaderNodeMath',-600,10)
                norm.operation = 'DIVIDE'
                norm.inputs[1].default_value = 4.4
                l(channel,norm.inputs[0])
                channel = norm.outputs[0]
        cr = node('ShaderNodeValToRGB',-360,30)
        l(channel,cr.inputs[0])
        cr.color_ramp.interpolation='EASE'
        cr.color_ramp.elements.remove(cr.color_ramp.elements[1])
        for i,(z,h) in enumerate(ramp):
            f = z/4.4 if axis=='Object' else z
            e = cr.color_ramp.elements.new(f) if i else cr.color_ramp.elements[0]
            e.position = f
            e.color = linear(h)
        for socket in ['Base Color','Emission Color']:
            l(cr.outputs['Color'],bs.inputs[socket])
    return m

skin = paint('杏仁奶 · 肌肤','FFE0CC',.56,.18,.30)
blush = paint('蜜桃腮红','FFD7C4',.56,.18,.30,ramp=[(0,'FF938A'),(.36,'FFA395'),(1,'FFE0CC')],axis='Cheek')
cheekink = paint('红晕细线','F88781',.6,.1,.23)
ink = paint('乌梅 · 睫毛','1B112B',.43,.10,.15)
brow = paint('眉','49334C',.52,.15,.24)
sclera = paint('眼白','FFF8F2',.47,.13,.54)
iris = paint('潮汐虹膜','3285E2',.24,.16,.48,ramp=[(0,'8EFFFF'),(.17,'55C9FF'),(.39,'3887E6'),(.68,'2E479E'),(1,'131939')])
pupil = paint('蓝墨 · 瞳孔','141935',.33,.13,.24,ramp=[(0,'274696'),(.48,'121D49'),(1,'0F1128')])
ice = paint('冰蓝反光','94F9FF',.3,.18,.65)
glint = paint('星光','FFFFFF',.27,.16,1.25)
lip = paint('樱桃唇线','612742',.45,.12,.20)
mouth = paint('微笑','A83D51',.55,.12,.25)
tongue = paint('蜜桃糖','FF918D',.5,.14,.35)
navy = paint('午夜蓝 · 洋装','212952',.59,.27,.07)
pleat = paint('裙边 · 绀青','354273',.5,.25,.08)
satin = paint('领结 · 缎面','203268',.34,.36,.065)
sole = paint('橡胶鞋底','141B37',.58,.22)
leather = paint('玛丽珍 · 靛蓝漆皮','242E58',.265,.36,.055)
pearl = paint('贝壳白 · 花边','FFF9F5',.49,.29,.125)
milk = paint('牛奶白 · 围裙','FDF9FF',.58,.24,.145)
lace = paint('冰紫 · 里衬','D9E0FF',.52,.24,.11)
gold = paint('香槟金','FFC773',.305,.42,.095,.63)
logo = paint('鲸蓝 · 刺绣','286CF0',.49,.19,.15)
aqua = paint('蓝缎 · 发饰','4097EB',.31,.37,.1)
gem = paint('海蓝宝石','2387D5',.18,.48,.16,.26)
fin = paint('鲸蓝 · 鳍','2F4688',.43,.30,.07)
belly = paint('鲸白 · 腹','DCEAFF',.44,.25,.13)
hairs = [
    paint(f'浪花渐变 · {i+1}',colors[2],.405,.265,.085,ramp=list(zip([.75,1.53,2.23,3.15,3.96],colors)),axis='Object')
    for i,colors in enumerate([
    ['87CCFF','527ED3','2D468F','344F99','405DAB'],
    ['6BACF7','4469BE','253E82','2C458E','38529E'],
    ['9FDFFF','6596E8','3656A4','3857A8','4769BE'],
    ['84C9FF','4E77C6','293D7D','31498A','38519C']])]
streak = paint('靛蓝 · 高光','6387D1',.40,.23,.09,ramp=[(.9,'AADEFF'),(1.84,'7BA6F6'),(2.7,'4769BC'),(3.29,'5877C9'),(3.9,'4665B3')],axis='Object')

if calm:
    # 截图中的靛蓝发根和雾蓝发梢。降低额头附近的镜面反光。
    hairs=[paint(f'雾蓝 · {i+1}',colors[3],.504,.185,.099,
           ramp=list(zip([.75,1.58,2.11,2.42,2.95,3.95],colors)),axis='Object')
           for i,colors in enumerate([
           ['87C2FF','547AC7','354D87','4A5A83','3A4B7C','364F87'],
           ['72ADF7','385BB0','2B4079','34477B','283D77','2D427C'],
           ['9AD9FF','6191DA','365294','3C5990','384C8F','405993'],
           ['8ABFFF','4263B7','30477C','475980','384975','324780']])]
    fringe=paint('刘海 · 矢车菊蓝','415689',.522,.162,.105,
        ramp=[(2.25,'5A638C'),(2.50,'5B5F80'),(2.89,'3F4D79'),(3.68,'394D85')],axis='Object')

def link(ob):
    col.objects.link(ob)
    if pivot:
        ob.parent=pivot
        if pivot==head:
            ob.matrix_parent_inverse=Matrix.Translation(-head.location)
    return ob

def mesh(name,verts,faces,m,closed=False,sub=0,indices=None):
    me=bpy.data.meshes.new(name)
    me.from_pydata(verts,[],faces)
    if closed:
        bm=bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.to_mesh(me)
        bm.free()
    for mat in m if isinstance(m,(list,tuple)) else [m]:
        me.materials.append(mat)
    if indices is not None:
        me.polygons.foreach_set('material_index',indices)
    me.polygons.foreach_set('use_smooth',[True]*len(me.polygons))
    me.update()
    o=link(bpy.data.objects.new(name,me))
    if sub:
        mod=o.modifiers.new('圆润曲面','SUBSURF')
        mod.levels=mod.render_levels=sub
    return o

def strips(count,n,wrap=True,caps=False):
    f=[]
    for i in range(count-1):
        for j in range(n if wrap else n-1):
            a=i*n+j
            b=i*n+(j+1)%n
            f.append((a,b,b+n,a+n))
    if caps:
        f.extend([tuple(reversed(range(n))),tuple(range((count-1)*n,count*n))])
    return f

def ball(name,center,r,m,rot=None,n=24):
    center=V(center)
    mat=Matrix.Identity(3) if rot is None else rot
    h=n//2
    coords=[center+mat@V((r[0]*cos(pi*j/h)*sin(tau*i/n),-r[1]*cos(pi*j/h)*cos(tau*i/n),r[2]*sin(pi*j/h))) for j in range(-h//2+1,h//2) for i in range(n)]
    coords.extend([center+mat@V((0,0,-r[2])),center+mat@V((0,0,r[2]))])
    f=strips(h-1,n)
    k=(h-2)*n
    for i in range(n):
        j=(i+1)%n
        f.extend([(len(coords)-2,j,i),(k+i,k+j,len(coords)-1)])
    return mesh(name,coords,f,m)

def spline(rows,steps=5):
    out=[]
    for j in range(len(rows)-1):
        a,b,c,d=rows[max(0,j-1)],rows[j],rows[j+1],rows[min(len(rows)-1,j+2)]
        for k in range(steps):
            t=k/steps
            out.append(tuple(.5*(2*q+(r-p)*t+(2*p-5*q+4*r-s)*t*t+(3*(q-r)+s-p)*t**3) for p,q,r,s in zip(a,b,c,d)))
    out.append(tuple(rows[-1]))
    return out

def loft(name,rows,m,n=48,wave=None,sub=1):
    verts=[]
    for z,rx,ry,*offset in rows:
        x,y=(offset or (0,0))
        for j in range(n):
            a=tau*j/n
            w,d=wave(z,a) if wave else (0,0)
            verts.append((x+(rx+w)*sin(a),y-(ry+w)*cos(a),z+d))
    return mesh(name,verts,strips(len(rows),n,True,True),m,True,sub)

def tube(name,rows,m,n=12,steps=4,guide=(0,-1,0),stripe=None,profile=None,sub=0):
    # 沿空间曲线用连续截面放样。第四、五参数分别是可见宽度和厚度。
    path=spline(rows,steps)
    v=[]
    ids=[]
    prev=None
    for i,row in enumerate(path):
        point=V(row[:3])
        t=(V(path[min(len(path)-1,i+1)][:3])-V(path[max(0,i-1)][:3])).normalized()
        u=V(guide).cross(t).normalized()
        if prev is not None and u.dot(prev)<0:
            u=-u
        if u.length < .5:
            u=prev or V((1,0,0))
        prev=u
        b=t.cross(u).normalized()
        w=max(.001,row[3])
        d=max(.001,row[-1])
        for j in range(n):
            a=tau*j/n
            pos=point+u*(w*cos(a))+b*(d*sin(a))
            v.append(profile(i/(len(path)-1),a,pos,u,b,w,d) if profile else pos)
            if stripe and i<len(path)-1:
                ids.append(stripe(i/(len(path)-1),a+pi/n))
    return mesh(name,v,strips(len(path),n,True,True),m,True,sub,[*ids,0,0] if stripe else None)

def line(name,rows,m,r=.01,n=8,guide=(0,-1,0)):
    return tube(name,[(*row,r) if len(row)==3 else row for row in rows],m,n,4,guide)

def trim(o,thick=.014,bevel=.006):
    mod=o.modifiers.new('布料厚度','SOLIDIFY')
    mod.thickness=thick
    mod.offset=0
    if bevel:
        mod=o.modifiers.new('柔和包边','BEVEL')
        mod.width=bevel
        mod.segments=3
    return o


# 头部。所有表情片都按脸的截面贴合，在侧面也能正确转折。
col=parts[0]
pivot=head
def section(z):
    t=(z-2.76)/.986
    power=(2.79 if calm else 2.64) if t<0 else 2.08
    k=max(1e-9,1-abs(t)**power)**(1/power)
    return k*.997,k*.864

def cheek_curve(z):
    return .029+.202/(1+exp((z-2.507)*12))

def face(x,z,offset=0):
    rx,ry=section(z)
    y=-ry*max(0,1-abs(x/rx)**2.32)**(1/2.32)
    return (x,y-offset*.60-cheek_curve(z),z)

def spow(x,p):
    return math.copysign(abs(x)**p,x)

coords=[]
for j in range(1,80):
    z=2.76-.986*cos(pi*j/80)
    rx,ry=section(z)
    for i in range(128):
        a=tau*i/128
        coords.append((rx*spow(sin(a),2/2.32),-ry*spow(cos(a),2/2.32)-cheek_curve(z),z))
mesh('脸 · 圆颊',coords,strips(79,128,True,True),skin,True,1)

def patch(name,fn,m,n=56,h=8,fade=False):
    vs=[fn(0,0)]
    for j in range(1,h+1):
        vs.extend(fn(cos(tau*i/n)*j/h,sin(tau*i/n)*j/h) for i in range(n))
    fs=[(0,i+1,(i+1)%n+1) for i in range(n)]
    fs.extend(tuple(i+1 for i in reversed(f)) for f in strips(h,n))
    o=mesh(name,vs,fs,m)
    o.visible_shadow=False
    if fade:
        attr=o.data.attributes.new('distance','FLOAT','POINT')
        attr.data.foreach_set('value',[0]+[j/h for j in range(1,h+1) for i in range(n)])
    return o

def disk(name,x,z,w,h,m,off,slant=0,warp=None,fade=False,fn=face):
    def pos(u,v):
        if warp:
            u,v=warp(u,v)
        return fn(x+u*w,z+v*h+slant*u,off)
    return patch(name,pos,m,64 if w>.09 else 28,12 if w>.09 else 4,fade)

def pen(name,rows,m,d):
    o=tube(name,[(*face(x,z,d),w,min(w,.0065)) for x,z,w in rows],m,10,5)
    o.visible_shadow=False
    return o

if calm:
    # 以原截图鼻梁到下巴的距离定标。眼形按分层轮廓投影到面颊曲面。
    frame_px=.035
    def zz(y):
        return 1.774+(72.52-y+.85*min(1,max(0,(65-y)/3)))*frame_px

    def strip(name,path,shader,depth,s,axis='x'):
        # x 方向的每行定义横坐标及上下边缘，y 方向定义纵坐标及左右边缘。
        pts=spline(path,5)
        v=[]
        for a,lo,hi in pts:
            for i in range(17):
                b=lo+(hi-lo)*(i/16)
                dx,y=(a,b) if axis=='x' else (b,a)
                v.append(face(s*(.396+dx*frame_px),zz(y),depth))
        fs=strips(len(pts),17,False)
        if (s<0)==(axis=='x'):
            fs=[tuple(reversed(f)) for f in fs]
        ob=mesh(name,v,fs,shader)
        ob.visible_shadow=False
        return ob

    eyewhite=paint('眼白 · 薄雾','F6F1F3',.62,.07,.26,ramp=[
        (0,'F4E2DC'),(.36,'EBE4E2'),(.68,'DAD4DB'),(1,'8D889D')])
    outer=paint('虹膜 · 水墨轮廓','293245',.59,.045,.25,ramp=[
        (0,'A19C98'),(.19,'576174'),(.5,'293044'),(1,'171423')])
    sea=paint('虹膜 · 暮海','3B5372',.63,.06,.34,ramp=[
        (0,'B1BAB9'),(.18,'92ABBD'),(.30,'6D89AA'),(.47,'4D627F'),
        (.66,'2F4160'),(.84,'252D45'),(1,'272036')])
    navyeye=paint('瞳孔 · 墨蓝','1D304F',.63,.05,.24,ramp=[
        (0,'526784'),(.25,'29405C'),(.61,'19263D'),(1,'221E35')])
    lash=paint('眼线 · 紫檀','1A1423',.63,.06,.17,ramp=[
        (0,'564150'),(.40,'191628'),(.71,'14101C'),(1,'2B1F24')])
    shimmer=paint('眼神光 · 雾白','BAC6E4',.58,.05,.36)
    reflected=paint('虹膜 · 天光','AECBDD',.55,.05,.30)
    crease=paint('上睑线 · 淡褐','AC898D',.52,.09,.23)
    closed=paint('嘴角 · 豆沙色','C79C92',.68,.07,.22)
    flush=paint('腮红 · 薄樱','FFE1D6',.56,.18,.30,ramp=[
        (0,'FFC1B7'),(.34,'FFC8BF'),(.73,'FFDBCC'),(1,'FFE0CC')],axis='Cheek')
    for s in [-1,1]:
        def inkline(name,pts,m,d):
            pen(name,[(s*(.396+x*frame_px),zz(y),w*frame_px) for x,y,w in pts],m,d)
        disk('脸颊 · 淡粉',s*.505,zz(63.45),.227,.111,flush,.005,s*.011,fade=True)
        strip('眼白 · 放松的眼睑',[
            (51.77,-4.87,3.42),(52.5,-5.26,5.25),(53.95,-5.66,6.35),
            (56.4,-5.93,6.54),(58.46,-5.54,6.04),(60.4,-4.40,4.96),
            (61.6,-2.45,3.37),(62.02,-.98,1.67),(62.1,.14,.21)],
            eyewhite,.009,s,'y')
        strip('虹膜 · 上沿藏进睫毛',[
            (51.65,-3.54,3.43),(53.14,-4.12,3.99),(55.4,-4.28,4.22),
            (57.6,-4.12,4.08),(59.65,-3.67,3.58),(61.14,-2.46,2.46),
            (61.75,-1.07,1.12),(61.92,-.03,.028)],outer,.015,s,'y')
        strip('虹膜 · 蓝灰渐变',[
            (51.83,-3.04,2.81),(53.23,-3.58,3.43),(55.65,-3.72,3.63),
            (57.7,-3.56,3.51),(59.57,-3.10,3.12),(61.04,-2.08,2.07),
            (61.49,-1.05,1.04),(61.63,-.04,.07)],sea,.021,s,'y')
        strip('瞳孔 · 柔和下沿',[
            (51.82,-1.87,1.87),(53.2,-2.2,2.16),(55.33,-2.03,1.86),
            (57.11,-1.34,1.31),(57.84,-.73,.71),(58.11,-.03,.035)],
            navyeye,.027,s,'y')
        # 玻璃感收敛到虹膜上缘的一粒短高光。
        disk('眼神光 · 一点',s*.396+.023,zz(53.68),.028,.018,shimmer,.034,
             -.003,warp=lambda u,v:(u,v*(1+.16*u)))
        inkline('水雾反光',[(-2.48,59.33,.018),(-1.58,59.84,.095),
                (-.51,60.15,.11),(.49,60.23,.018)],reflected,.028)
        strip('上眼睑 · 平缓弧线',[
            (-6.42,53.22,53.29),(-5.89,52.3,52.94),(-4.55,51.04,52.49),
            (-2.22,50.45,52.29),(.84,50.21,52.26),(3.48,50.37,52.61),
            (5.68,51.06,53.56),(7.06,52.37,55.34),(7.98,53.92,56.57),
            (8.28,54.71,55.69),(8.42,55.04,55.10)],lash,.047,s)
        inkline('睫毛 · 垂落的眼尾',[(5.41,52.47,.14),(6.97,53.67,1.11),
            (7.45,55.42,.99),(7.15,57.34,.56),(6.22,58.72,.03)],lash,.049)
        inkline('睫毛 · 细翘',[(4.54,51.61,.025),(6.47,51.79,.53),
            (7.56,51.63,.29),(8.28,51.15,.015)],lash,.051)
        inkline('睫毛 · 短梢',[(3.31,51.0,.16),(4.24,50.7,.32),(4.94,49.84,.01)],lash,.051)
        inkline('眼褶 · 轻弧',[(-5.51,49.51,.012),(-3.02,49.01,.102),
                (.13,49.01,.15),(3.35,49.53,.094),(4.33,49.78,.02)],crease,.015)
        inkline('眉毛 · 静',[(-6.2,46.47,.08),(-3.88,46.05,.29),
                (-1.24,45.98,.306),(1.32,46.17,.202),(4.13,46.90,.011)],brow,.022)
    pen('闭口 · 小小的双弧',[(x*frame_px,zz(y),r*frame_px) for x,y,r in [
        (-2.44,65.39,.023),(-1.96,65.72,.176),(-1.09,65.86,.208),
        (0,65.40,.179),(1.09,65.86,.208),(1.96,65.72,.176),(2.44,65.39,.023)]],closed,.018)
else:
    for s in [-1,1]:
        x=s*.403
        z=2.304
        disk('面颊 · 柔粉',s*.633,2.068,.186,.099,blush,.004,s*.018,fade=True)
        for j in [-1,0,1]:
            a=s*(.63+j*.049)
            pen('面颊 · 小短线',[(a-s*.015,2.046,.003),(a,2.069,.005),(a+s*.012,2.09,.002)],cheekink,.011)
        disk('眼白',s*.427,z+.004,.275,.232,sclera,.012,s*.011,
             lambda u,v:(u,v*(1.10 if v>0 else .919)))
        disk('虹膜 · 外圈',x,z+.014,.201,.242,pupil,.019)
        disk('虹膜 · 碧蓝',x,z+.011,.184,.23,iris,.026)
        disk('大瞳孔',x,z+.052,.114,.169,pupil,.033)
        disk('蓝色反光',x,z-.101,.099,.064,iris,.037)
        pen('下弦月',[(x-.118,z-.139,.001),(x-.063,z-.171,.009),(x,z-.18,.013),(x+.064,z-.171,.008),(x+.106,z-.149,.001)],ice,.041)
        for i in [-1,1]:
            disk('鳞光',x+i*.139,z-.09,.013,.024,ice,.042,i*.009)
        for a,b,w,h,m in [(-.069,.134,.061,.072,glint),(.034,.174,.022,.023,glint),(.079,-.105,.028,.031,glint),(-.099,-.129,.014,.013,glint)]:
            disk('眼神光',x+a,z+b,w,h,m,.048)
        pen('上眼线',[(s*u,v,w) for u,v,w in [(.157,2.394,.002),(.21,2.492,.02),(.301,2.556,.035),(.42,2.58,.039),(.546,2.558,.041),(.649,2.483,.042),(.69,2.383,.032),(.666,2.317,.002)]],ink,.047)
        pen('眼尾',[(s*.591,2.524,.018),(s*.664,2.477,.041),(s*.74,2.487,.002)],ink,.046)
        pen('睫毛',[(s*.526,2.537,.008),(s*.588,2.566,.016),(s*.613,2.609,.001)],ink,.046)
        pen('眉毛',[(s*.233,2.787,.002),(s*.37,2.84,.015),(s*.517,2.837,.017),(s*.642,2.79,.001)],brow,.017)
        pen('双眼皮',[(s*.267,2.605,.001),(s*.431,2.644,.007),(s*.562,2.614,.001)],cheekink,.014)
    def smile(u,v):
        return (u*(1+.095*v),v*(.64 if v>0 else 1)+.18*u*u)
    disk('笑容 · 唇线',0,2.041,.144,.131,lip,.013,warp=smile)
    disk('笑容 · 内侧',0,2.041,.128,.116,mouth,.021,warp=smile)
    disk('舌尖',0,2.001,.111,.071,tongue,.029,warp=lambda u,v:(u,v*(.68 if v>0 else 1)+.32*u*u))
    disk('虎牙般的微笑',0,2.094,.092,.016,sclera,.032,warp=lambda u,v:(u,v+.38*u*u))
    disk('鼻尖星光',0,2.185,.014,.008,sclera,.008)

# 以头顶为极点的帽状发片，给刘海、发尾和后脑提供完整体积。
col=parts[1]
def dome(a,t):
    return V((1.176*sin(t)*sin(a),.046-1.045*sin(t)*cos(a),2.768+1.068*cos(t)))
vs=[]
for j in range(1,39):
    for i in range(100):
        a=tau*i/100
        edge=1.338+1.30/(1+exp(8.2*(cos(a)-.547)))
        vs.append(dome(a,edge*j/38))
mesh('宝蓝 · 发顶',vs,strips(38,100,True,True),hairs[1],True,1)

def lock(name,rows,tone=0,g=(0,-1,0),groove=0):
    def ridge(t,a,p,u,b,w,d):
        return p+b*(d*groove*sin(a)*cos(3*pi*cos(a))*sin(t*pi))
    mat=fringe if calm and name.startswith('额发') and tone==0 else hairs[tone]
    return tube(name,rows,mat,20,6,g,profile=ridge if groove else None,sub=1)

def groove(name,rows,mat=streak):
    return tube(name,rows,mat,8,5)

# 前额与两颊，左右分区但刻意打破镜像。
for s in [-1,1]:
    def side(rows):
        return [(s*x,y,z,w,d) for x,y,z,w,d in rows]
    lock('贴颊 · 月牙鬓发',side([
        (.32,-.405,3.62,.11,.082),(.713,-.521,3.389,.251,.16),
        (.937,-.542,2.941,.243,.222),(.979,-.508,2.471,.2,.183),
        (.896,-.565,2.169,.173,.147),(.759,-.655,1.99,.089,.091),
        (.599,-.673,1.927,.003,.004)]),1)
    lock('鬓发 · 碎梢',side([
        (.938,-.429,2.99,.149,.14),(1.088,-.367,2.564,.127,.171),
        (1.084,-.394,2.145,.087,.116),(.994,-.48,1.927,.002,.002)]),0)
    if calm:
        lock('斜分 · 外层',side([
            (.052,-.418,3.727,.031,.036),(.401,-.645,3.486,.208,.155),
            (.694,-.75,3.103,.238,.184),(.867,-.736,2.592,.179,.126),
            (.816,-.768,2.226,.132,.097),(.725,-.791,2.118,.079,.062),
            (.598,-.793,2.036,.002,.002)]),0,groove=.035)
        lock('斜分 · 内层',side([
            (.021,-.409,3.739,.042,.023),(.287,-.724,3.454,.201,.131),
            (.455,-.856,3.137,.164,.15),(.516,-.871,2.872,.152,.131),
            (.614,-.878,2.702,.112,.108),(.733,-.843,2.557,.06,.068),
            (.82,-.803,2.456,.003,.002)]),0 if s==1 else 3)
        lock('鬓角 · 小羽',side([(.784,-.765,2.831,.062,.051),(.773,-.825,2.568,.082,.063),
            (.742,-.824,2.271,.076,.062),(.690,-.837,2.123,.052,.042),
            (.556,-.826,2.046,.002,.002)]),3)
    else:
        lock('斜分 · 外层',side([
            (.052,-.418,3.727,.031,.036),(.401,-.645,3.486,.208,.155),
            (.713,-.746,3.103,.237,.184),(.897,-.742,2.592,.172,.118),
            (.861,-.743,2.226,.107,.076),(.686,-.784,2.062,.002,.002)]),0,groove=.044)
        lock('斜分 · 内层',side([
            (.005,-.416,3.719,.043,.021),(.267,-.717,3.449,.206,.137),
            (.465,-.848,3.132,.18,.155),(.592,-.858,2.868,.14,.124),
            (.73,-.824,2.689,.076,.078),(.783,-.812,2.541,.003,.002)]),0 if s==1 else 3)
        groove('鬓发 · 光丝',side([(.535,-.858,3.353,.001,.001),(.733,-.919,3.028,.013,.006),
            (.856,-.876,2.691,.011,.006),(.857,-.83,2.456,.001,.001)]))
    lock('鬓角 · 水涡',side([(.951,-.26,2.256,.185,.142),(.98,-.32,1.967,.171,.145),
        (.803,-.395,1.769,.142,.124),(.754,-.469,1.589,.094,.079),
        (.858,-.511,1.506,.046,.046),(.935,-.524,1.55,.001,.001)]),2)
if calm:
    lock('额发 · 右分叉',[(.044,-.399,3.749,.021,.02),(.104,-.768,3.463,.197,.141),
        (.151,-.939,3.114,.172,.129),(.145,-.966,2.875,.156,.123),
        (.139,-1,2.681,.128,.094),(.112,-1.044,2.493,.095,.073),
        (.012,-1.061,2.346,.001,.002)],1)
    lock('额发 · 左分叉',[(-.066,-.442,3.711,.016,.022),(-.217,-.819,3.353,.198,.148),
        (-.264,-.937,3.011,.157,.119),(-.277,-.966,2.771,.115,.094),
        (-.247,-.999,2.568,.104,.093),(-.199,-1.066,2.437,.054,.065),
        (-.144,-1.084,2.342,.002,.002)],0)
    lock('额发 · 鲸浪',[(.011,-.376,3.765,.024,.042),(-.039,-.724,3.545,.194,.117),
        (-.095,-.933,3.223,.241,.149),(-.116,-1.014,2.893,.226,.132),
        (-.096,-1.035,2.656,.209,.13),(-.066,-1.069,2.491,.149,.101),
        (-.027,-1.088,2.404,.091,.071),(.028,-1.095,2.35,.035,.034),(.074,-1.092,2.338,.001,.002)],0,groove=.023)
    lock('额发 · 细缕',[(-.247,-.977,3.17,.019,.02),(-.258,-1.074,2.891,.071,.057),
        (-.244,-1.128,2.686,.074,.041),(-.199,-1.137,2.493,.045,.04),(-.111,-1.123,2.376,.002,.001)],3)
    lock('额发 · 掠影',[(.145,-.953,3.152,.026,.013),(.184,-1.004,2.86,.065,.044),
        (.161,-1.045,2.659,.05,.038),(.099,-1.072,2.49,.034,.028),(.039,-1.074,2.385,.001,.002)],1)
else:
    lock('额发 · 右分叉',[(.013,-.387,3.763,.018,.02),(.097,-.763,3.49,.185,.158),
         (.195,-.926,3.115,.173,.146),(.225,-.964,2.812,.125,.118),
         (.17,-1.005,2.573,.076,.068),(.049,-1.05,2.505,.001,.002)],1)
    lock('额发 · 左分叉',[(-.064,-.488,3.692,.024,.02),(-.203,-.843,3.33,.195,.123),
         (-.252,-.971,3.038,.155,.124),(-.252,-.976,2.825,.108,.099),
         (-.198,-.981,2.639,.071,.068),(-.072,-1.031,2.508,.002,.002)],0)
    lock('额发 · 鲸浪',[(.011,-.376,3.758,.024,.042),(-.021,-.733,3.537,.197,.119),
         (-.045,-.955,3.209,.23,.153),(-.031,-1.006,2.883,.201,.154),
         (.018,-1.012,2.649,.129,.106),(.117,-1.065,2.543,.063,.068),
         (.195,-1.061,2.52,.002,.002)],0,groove=.026)
    groove('额发 · 光丝',[(-.117,-1.069,3.323,.001,.002),(-.149,-1.124,3.089,.014,.008),
           (-.132,-1.144,2.912,.01,.004),(-.082,-1.144,2.754,.001,.001)])
lock('呆毛 · 涌泉',[(.008,-.317,3.742,.011,.012),(.093,-.325,3.964,.076,.077),
    (.004,-.346,4.143 if calm else 4.197,.104,.097),(-.239,-.375,4.199 if calm else 4.298,.079,.079),
    (-.51,-.38,4.166 if calm else 4.237,.06,.058),(-.748,-.389,4.036 if calm else 4.074,.043,.039),
    (-.797,-.403,3.947,.029,.03),(-.765,-.41,3.907,.002,.002)],1)


if calm:
    # 在各自发束的细分曲面上铺设短反光，转到斜侧方时仍贴合刘海。
    shine=paint('刘海 · 柔光','596CA8',.59,.09,.10)
    bpy.context.view_layer.update()
    dg=bpy.context.evaluated_depsgraph_get()
    def flash(name,x,z,w,h,shear):
        ob=bpy.data.objects[name].evaluated_get(dg)
        def trace(u,v):
            x0=x+u*w+v*shear
            z0=z+v*h
            hit,p,no,i=ob.ray_cast(V((x0,-2,z0)),V((0,1,0)))
            if not hit:
                raise ValueError((name,x0,z0))
            return p+no*.0023
        patch('刘海 · 光斑',trace,shine,24,5)
    flash('额发 · 鲸浪',-.154,3.117,.037,.071,.013)
    flash('额发 · 鲸浪',-.078,3.154,.015,.039,-.003)
    flash('斜分 · 外层',-.746,3.151,.039,.081,.036)
    flash('斜分 · 外层',-.655,3.163,.017,.046,.019)
    flash('斜分 · 外层.001',.718,3.101,.028,.061,-.021)

# 摄影棚和正交镜头。尺寸按项目的脚底原点和身高统一缩放。
def setup():
    global pivot,col,cam
    root.scale=(unit,)*3
    pivot=None
    col=studio
    sc.render.engine='CYCLES'
    sc.cycles.max_bounces=5
    sc.cycles.diffuse_bounces=3
    sc.cycles.glossy_bounces=2
    sc.cycles.use_denoising=True
    sc.render.use_persistent_data=True
    sc.cycles.samples=36 if final else 5
    sc.cycles.adaptive_threshold=.03 if final else .1
    sc.render.resolution_percentage=100
    sc.render.image_settings.file_format='PNG'
    sc.render.image_settings.color_mode='RGB'
    sc.view_settings.view_transform='Khronos PBR Neutral'
    sc.view_settings.exposure=-.29
    sc.render.filepath='//DeepSeek.png'
    sc.world=bpy.data.worlds.new('天光')
    sc.world.use_nodes=True
    bg=sc.world.node_tree.nodes.get('Background')
    bg.inputs['Color'].default_value=linear('E1EBFF')
    bg.inputs['Strength'].default_value=.52
    nt=sc.world.node_tree
    camera_ray=nt.nodes.new('ShaderNodeLightPath')
    camera_ray.location=(-440,-200)
    mix=nt.nodes.new('ShaderNodeMixShader')
    mix.location=(170,70)
    paper=nt.nodes.new('ShaderNodeBackground')
    paper.inputs[0].default_value=linear('EBF4FF')
    paper.inputs[1].default_value=1.25
    paper.location=(-120,-210)
    nt.links.new(camera_ray.outputs[0],mix.inputs[0])
    nt.links.new(bg.outputs[0],mix.inputs[1])
    nt.links.new(paper.outputs[0],mix.inputs[2])
    nt.links.new(mix.outputs[0],nt.nodes.get('World Output').inputs[0])
    def lamp(name,pos,energy,size,rgb):
        data=bpy.data.lights.new(name,'AREA')
        data.energy=energy*unit**2
        data.shape='DISK'
        data.size=size*unit
        data.color=linear(rgb)[:3]
        ob=link(bpy.data.objects.new(name,data))
        ob.location=V(pos)*unit
        ob.rotation_euler=(V((0,0,2.1))*unit-ob.location).to_track_quat('-Z','Y').to_euler()
    lamp('Key · 柔光',(-4.4,-5.8,8.3),813,4.95,'FFF0DD')
    lamp('Fill · 冷光',(4.65,-3.25,4.5),303,4.9,'D8E5FF')
    lamp('Edge · 头发轮廓',(1.9,3.1,6.9),915,3.45,'DCEBFF')
    lamp('Pearl · 补光',(-.4,-4.1,1.6),93,3.9,'FFF1E8')
    floor=paint('雾蓝 · 棚拍背景','CCE0F3',.91,.13,.365)
    ground=mesh('无缝地面',[(-60,-60,-.002),(60,-60,-.002),(60,60,-.002),(-60,60,-.002)],[(0,1,2,3)],floor)
    cam=link(bpy.data.objects.new('Portrait · 正交镜头',bpy.data.cameras.new('正交镜头')))
    cam.data.type='ORTHO'
    sc.camera=cam
    studio.hide_select=True
    for item in studio.objects:
        if item!=cam:
            item.hide_set(True)
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D':
                s=area.spaces.active
                s.shading.type='SOLID'
                s.shading.color_type='MATERIAL'
                s.shading.light='STUDIO'
                s.shading.studio_light='paint.sl'
                s.shading.show_cavity=True
                s.shading.cavity_type='WORLD'
                s.shading.curvature_ridge_factor=.25
                s.overlay.show_overlays=False
                s.region_3d.view_distance=3.39
                s.region_3d.view_location=V((0,0,.96))
                s.region_3d.view_rotation=(V((-.24,1,-.14))).to_track_quat('-Z','Y')
                s.region_3d.view_perspective='ORTHO'
    bpy.context.view_layer.update()

def lens(w,h,span,az,el,z=2.16,x=0,y=0):
    az,el=radians(az),radians(el)
    vec=V((sin(az)*cos(el),-cos(az)*cos(el),sin(el)))
    cam.location=(V((x,y,z))+vec*22)*unit
    cam.rotation_euler=(-vec).to_track_quat('-Z','Y').to_euler()
    cam.data.ortho_scale=span*unit
    sc.render.resolution_x=w
    sc.render.resolution_y=h

def device():
    prefs=bpy.context.preferences.addons['cycles'].preferences
    if 'cpu' not in args:
        prefs.compute_device_type='OPTIX'
        prefs.get_devices()
        for d in prefs.devices:
            d.use=(d.type=='OPTIX')
        if any(d.use for d in prefs.devices):
            sc.cycles.device='GPU'
def render(path):
    device()
    sc.render.filepath=str(path)
    print(f'Rendering {path.name}',flush=True)
    bpy.ops.render.render(write_still=True)





# 后脑的连续发帘和分层浪卷
col=parts[2]
loft('后发 · 内层',[(.99,.63,.145,0,.76),(1.21,1.07,.255,0,.69),
    (1.55,1.19,.407,0,.632),(1.99,1.123,.539,0,.538),(2.41,1.104,.573,0,.42),
    (2.95,1.078,.582,0,.437),(3.41,.824,.465,0,.358),(3.658,.311,.213,0,.21)],hairs[1],64,sub=2)
for s in [-1,1]:
    def flip(rows):
        return [(s*x,y,z,w,d) for x,y,z,w,d in rows]
    lock('后发 · 耳后发片',flip([
        (.747,.228,3.51,.044,.049),(.969,.271,3.245,.158,.108),
        (1.091,.374,2.922,.243,.136),(1.122,.411,2.586,.271,.139),
        (1.158,.398,2.167,.258,.141),(1.239,.298,1.817,.171,.121),
        (1.376,.226,1.564,.081,.062),(1.372,.168,1.421,.002,.002)]),3,(s,0,0),.034)
    lock('后发 · 侧浪',flip([
        (.761,.189,3.229,.194,.24),(1.002,.254,2.664,.236,.31),
        (1.078,.23,2.126,.25,.358),(1.194,.204,1.742,.244,.31),
        (1.382,.181,1.357,.214,.26),(1.368,.112,1.044,.153,.17),
        (1.227,.063,.961,.066,.095),(1.133,.054,1.003,.002,.002)]),0,groove=.046)
    lock('后发 · 内侧反卷',flip([(.793,.409,2.472,.249,.265),
        (.857,.434,1.959,.318,.286),(1.025,.517,1.498,.293,.29),
        (1.095,.539,1.016,.226,.253),(.971,.492,.803,.134,.148),
        (.812,.438,.758,.066,.084),(.743,.426,.816,.002,.003)]),1)
    lock('侧浪 · 翻飞',flip([(1.059,.009,2.413,.036,.044),
        (1.163,.002,2.145,.101,.09),(1.352,-.017,1.901,.065,.063),
        (1.538,-.026,1.692,.047,.062),(1.55,-.027,1.52,.035,.038),
        (1.475,-.04,1.43,.027,.031),(1.407,-.042,1.441,.002,.002)]),1)
    lock('侧浪 · 外翻卷',flip([(1.019,.19,2.13,.088,.082),
        (1.171,.157,1.8,.155,.173),(1.39,.086,1.58,.131,.158),
        (1.544,-.044,1.289,.152,.161),(1.506,-.111,1.019,.119,.135),
        (1.576,-.157,.913,.091,.092),(1.706,-.153,.935,.039,.042),
        (1.742,-.138,1.026,.001,.002)]),2,groove=.045)
    lock('侧浪 · 流丝',flip([(.978,-.136,2.161,.016,.012),
        (1.071,-.151,1.815,.058,.071),(1.291,-.166,1.486,.042,.065),
        (1.305,-.173,1.292,.032,.041),(1.238,-.176,1.183,.002,.002)]),2)
    lock('后发 · 轮廓',flip([(.464,.508,3.524,.061,.093),(.732,.733,3.022,.219,.209),
        (.851,.72,2.493,.281,.232),(.867,.743,2.09,.305,.242),
        (.989,.799,1.692,.308,.214),(1.167,.767,1.336,.246,.204),
        (1.184,.653,1.046,.153,.154),(1.326,.568,.959,.062,.066),
        (1.412,.523,1.025,.002,.003)]),3,(0,1,0),.05)
    lock('后发 · 潮水',flip([(.09,.413,3.717,.055,.057),(.369,.877,3.313,.231,.128),
        (.415,.97,2.789,.336,.143),(.424,.988,2.182,.358,.169),
        (.585,1.001,1.658,.336,.212),(.696,.962,1.29,.306,.213),
        (.618,.855,.939,.231,.172),(.39,.78,.82,.126,.133),(.251,.733,.847,.002,.002)]),0,(0,1,0),.036)
lock('后发 · 中心水滴',[(0,.592,3.651,.068,.035),(-.042,1.02,3.148,.259,.109),
    (-.022,1.074,2.618,.351,.126),(.052,1.119,2.129,.368,.119),
    (.004,1.118,1.737,.331,.148),(-.112,1.099,1.373,.28,.155),
    (-.117,1.087,1.081,.203,.145),(.063,1.089,.858,.119,.112),(.231,1.03,.914,.004,.004)],1,(0,1,0),.042)

# 女仆发箍。两圈缎边和连续起伏的荷叶褶。
col=parts[3]
def band(a,r,d):
    return V(((1.168+r)*sin(a),.01-.189*cos(a)+d,2.768+(1.061+r)*cos(a)))

def arch(name,low,high,fn,m,n=128,h=8,thick=.021):
    v=[fn(low+(high-low)*i/n,j/h) for i in range(n+1) for j in range(h+1)]
    ob=mesh(name,v,strips(n+1,h+1,False),m,False,1)
    return trim(ob,thick,thick*.38)

arch('发带 · 靛色缎面',-1.43,1.43,lambda a,t:band(a,.016+.037*sin(pi*t),-.165+t*.322),navy)
arch('发带 · 褶底',-1.365,1.365,lambda a,t:band(a,.021+.073*sin(pi*t),-.086+t*.172),milk,128,10,.036)
for d in [-.143,.14]:
    line('发带 · 珍珠滚边',[band(-1.398+i*2.796/36,.048,d) for i in range(37)],pearl,.019,12)
for s in [-1,1]:
    def ruche(a,t):
        k=34*a
        w=(.5+.5*cos(k))**.45
        q=(.167+.082*w)*(.76+.24*cos(a))
        return band(a,.015+t*q,s*(.043+t*.066+(.012+.043*t)*cos(k))-.018*cos(a))
    arch('发箍 · 扇贝褶',-1.372,1.372,ruche,pearl,240,9,.029)
    line('发箍 · 扇贝边',[ruche(-1.372+i*2.744/204,1) for i in range(205)],milk,.010,8)

def bow(name,c,size,mat,knot,angle=0,yaw=0,has_tails=True):
    r=Matrix.Rotation(yaw,3,'Z')@Matrix.Rotation(angle,3,'Y')
    def tr(row):
        return (*tuple(V(c)+r@V(row[:3])*size),row[3]*size,row[4]*size)
    for s in [-1,1]:
        tube(name,[tr(row) for row in [
            (s*.04,0,0,.111,.103),(s*.438,.018,.047,.286,.182),
            (s*.824,.041,.092,.439,.239),(s*1.008,.052,.089,.386,.203),
            (s*1.085,.056,.076,.122,.083),(s*1.09,.056,.076,.004,.004)]],
            mat,16,4,r@V((0,-1,0)),sub=1)
        if has_tails:
            tube(f'{name} · 飘带',[tr(row) for row in [
                (s*.101,.102,-.04,.115,.078),(s*.27,.096,-.346,.175,.084),
                (s*.47,.05,-.69,.225,.071),(s*.606,.056,-.873,.24,.066),
                (s*.624,.063,-.90,.239,.044)]],mat,12,4,r@V((0,-1,0)),sub=1)
    ball(f'{name} · 结心',c,(.236*size,.272*size,.241*size),knot,r)

for s in [-1,1]:
    # 胸鳍的深蓝上缘和白色扇形下缘共用一条外轮廓。
    def flipper(u,a):
        taper=max(.0001,sin(pi*u))**.78
        w=.201*taper*(1.37-.81*u)
        z=2.788-.396*sin(u*pi*.531)
        y=-.276+.168*u
        lo=(.5-.5*cos(6*pi*u))**.7
        return s*(.978+.861*u),y+sin(a)*.171*taper,z+w*cos(a)-.064*lo*taper*max(.0,-cos(a))**2
    n=40
    h=64
    vs=[flipper(i/h,tau*j/n) for i in range(h+1) for j in range(n)]
    ids=[int(cos(tau*(j+.5)/n)<-.305) for i in range(h) for j in range(n)]
    mesh('鲸鳍 · 羽耳',vs,strips(h+1,n,True,True),[fin,belly],True,1,[*ids,0,0])
    # 小鳍点
    for i,t in enumerate([.42,.51]):
        c=V(flipper(t,-1.26))
        ball('鲸鳍斑点',c-V((0,.004,0)),(.03-i*.009,.011,.021-i*.005),aqua)
bow('海蓝发夹',(1.105,-.762,2.925),.228,aqua,gem,-.21,.645)
ball('发夹珠光',(1.131,-.812,2.949),(.011,.011,.012),glint)


# 洋装和围裙。整套服饰随身体造型，无装备槽。
pivot=root
col=parts[6]
def skirtR(z):
    t=max(0,(1.247-z)/.644)
    return .437+.536*t**.81

def skirtFold(z,a):
    amp=max(0,(1.26-z)/.68)
    return (.034*cos(12*a)+.009*cos(24*a))*amp,.016*cos(12*a)*amp

skrows=[.596,.605,.625,.674,.769,.923,1.07,1.187,1.215,1.263]
loft('钟形裙 · 十二褶',[(z,skirtR(z),skirtR(z)*.85) for z in skrows],navy,144,skirtFold)
def skirt_edge(a,z,w=0):
    r=skirtR(z)
    f,d=skirtFold(z,a)
    return ((r+f+w)*sin(a),-(r*.85+f+w)*cos(a),z+d)

for z,rad,m in [(.603,.016,pleat),(.663,.009,gold),(.682,.004,pleat)]:
    line('裙角 · 缎边',[skirt_edge(tau*j/144,z,.003) for j in range(145)],m,rad,8,(0,0,1))
def hem(a,t):
    k=24*a
    r=.773+t*.333+(.006+t*.026)*cos(k)+.017*cos(12*a)
    z=.675-.191*t+.013*t*cos(k)+.014*cos(12*a)
    return V((r*sin(a),-r*.856*cos(a),z))
arch('裙底 · 乳白荷叶边',0,tau,hem,pearl,288,6,.034)
line('裙底 · 薄紫滚边',[hem(tau*i/288,.96) for i in range(289)],lace,.012,8,(0,0,1))
loft('衬裙',[(.514,.982,.79),(.539,1.008,.804),(.676,.881,.692),(.839,.725,.611)],lace,72,sub=1)
loft('束腰 · 藏青缎带',[(1.207,.459,.392),(1.213,.476,.392),(1.286,.473,.389),
    (1.367,.457,.376),(1.383,.444,.36)],satin,64)
for z,rx,ry in [(1.22,.464,.391),(1.367,.453,.371)]:
    line('腰带 · 银边',[(rx*sin(tau*i/68),-ry*cos(tau*i/68),z) for i in range(69)],pleat,.008,8,(0,0,1))

def skirtFace(x,z,offset=0):
    r=skirtR(z)
    y=-r*.85*sqrt(max(.01,1-(x/r)**2))
    return (x,y-.068-offset,z)

def bib(u,t):
    x=(.349+.129*sin(1.966*t))*u
    z=1.219-t*(.292+.146*sqrt(max(0,1-u*u))+.011*(1-abs(u)))
    return skirtFace(x,z,.022+.006*cos(3*u*pi)*(1-t))

n,h=80,15
vs=[bib(sin(pi*(i/n-.5)),j/h) for i in range(n+1) for j in range(h+1)]
trim(mesh('围裙 · 贝壳形',vs,strips(n+1,h+1,False),milk,False,1),.028)
def apronEdge(q):
    if q<.2:
        return bib(-1,q*5)
    if q>.8:
        return bib(1,(1-q)*5)
    return bib(sin(pi*((q-.2)/.6-.5)),1)
edge=[apronEdge(i/160) for i in range(161)]
line('围裙 · 蕾丝压线',[(x,y-.016,z) for x,y,z in edge],lace,.012)
def frill(q,t):
    x,y,z=apronEdge(q)
    factor=.082+.022*cos(40*pi*q)
    rate=min(1,max(0,(1.233-z)*14))
    dx=x*1.8
    dz=-max(.0,1-abs(x)*1.8)*1.12 if z<.937 else 0
    qx=x+t*factor*dx*rate
    qz=z+t*factor*dz
    return skirtFace(qx,qz,.015+.028*t*cos(40*pi*q))
arch('围裙 · 花边',0,1,frill,pearl,220,6,.018)
for s in [-1,1]:
    for z in [1.256,1.33]:
        ball('腰扣 · 镀金',(s*.238,-.34,z),(.023,.015,.023),gold)
    for i,a in enumerate([.72,.95,1.26,1.48,1.77,2.05,2.38,2.71,3.0]):
        a*=s
        z=.742+.015*cos(12*a)
        r=.029 if i%2==0 else .018
        pt=V(skirt_edge(a,z,.005))
        u=V((cos(a),sin(a),0))
        v=V((-.60*sin(a),.60*cos(a),1))
        def star(p,q):
            return pt+(p*u+q*v*1.28)*r*(1-1.24*abs(p*q))
        patch('星屑金线',star,gold,24,4)

# 鲸鱼刺绣，分开绘制蓝色轮廓、腹部和水花。
def stitch(x,z,d):
    return skirtFace(x,z,.044+d)
def motif(name,rows,m,d):
    pts=spline(rows,6)
    vs=[]
    for x,b,t in pts:
        for i in range(10):
            vs.append(stitch(x,b+(t-b)*i/9,d))
    mesh(name,vs,strips(len(pts),10,False),m).visible_shadow=False
motif('围裙 · 鲸鱼',[
    (-.218,.966,.967),(-.212,.939,1.0),(-.186,.911,1.041),
    (-.132,.879,1.075),(-.048,.861,1.082),(.022,.866,1.051),
    (.088,.893,.997),(.133,.927,.981),(.177,.961,1.008),(.191,.997,1.012)],logo,.002)
motif('围裙 · 白肚皮',[
    (-.208,.953,.954),(-.19,.925,.947),(-.147,.897,.941),(-.085,.879,.936),
    (-.02,.875,.918),(.034,.884,.896),(.069,.897,.898)],pearl,.007)
disk('鲸鱼 · 眼睛',-.128,.969,.013,.012,pearl,.009,fn=stitch)
disk('鲸鱼 · 小鳍',.024,.916,.056,.023,logo,.013,-.028,fn=stitch)
for s in [-1,1]:
    disk('鲸鱼 · 尾鳍',.174+s*.038,1.018,.048,.023,logo,.011,s*.032,fn=stitch)
    disk('鲸鱼 · 水花',-.079+s*.047,1.13,.034,.014,logo,.009,s*.022,fn=stitch)
disk('鲸鱼 · 水珠',-.079,1.165,.014,.021,logo,.009,fn=stitch)

# 上衣
col=parts[4]
loft('颈部',[(1.648,.203,.173),(1.848,.204,.188),(1.998,.235,.214)],skin)
loft('洋装 · 胸衣',[(1.221,.399,.332),(1.336,.439,.355),(1.549,.505,.378),
    (1.722,.489,.337),(1.797,.354,.292),(1.823,.183,.163)],navy,64,sub=2)
def shirt(x,z,d=0):
    return x,-.384*sqrt(max(.02,1-(x/.505)**2))+.57*(z-1.51)**2-d,z
arch('前襟 · 象牙白',-1,1,lambda u,t:shirt(u*(.213+.059*t),1.355+.441*t,.015),milk,32,12)
for s in [-1,1]:
    def shoulder(t,v):
        z=1.366+t*.438+v*.015
        x=.296+.074*t+v*(.097+.019*cos(14*pi*t))
        return shirt(s*x,z,.031+.039*v*cos(14*pi*t))
    arch('肩带 · 飞边',0,1,shoulder,pearl,84,6)
    line('背带 · 白滚边',[shirt(s*(.281+t*.076),1.363+.421*t,.026) for t in [0,.27,.54,.81,1]],milk,.026,12)
    ball('领尖',(s*.127,-.328,1.735),(.184,.089,.107),pearl,Matrix.Rotation(s*.34,3,'Y'))
for z in [1.415,1.493,1.569]:
    ball('前襟 · 金扣',shirt(0,z,.034),(.017,.012,.017),gold)
bow('领结',(0,-.453,1.666),.214,satin,gold,0)
ball('领结 · 蓝宝石',(0,-.514,1.666),(.035,.022,.036),gem)
ball('领结 · 星点',(-.01,-.534,1.678),(.006,.004,.007),glint)
col=parts[9]
bow('束腰 · 后蝴蝶结',(0,.47,1.252),.369,pearl,milk,0,pi)


# 蓬袖、袖口与短手指
col=parts[5]
for s in [-1,1]:
    sleeve=[(.367,-.014,1.592,.129,.124),(.519,-.072,1.548,.226,.217),
        (.632,-.147,1.454,.238,.238),(.697,-.22,1.343,.203,.224),
        (.785,-.297,1.262,.173,.18),(.838,-.351,1.207,.147,.156)]
    tube('蓬蓬袖',[(s*x,y,z,w,d) for x,y,z,w,d in sleeve],navy,32,4,sub=1)
    p=V((s*.809,-.325,1.243))
    t=V((s*.745,-.524,-.59)).normalized()
    u=t.cross(V((0,1,0))).normalized()
    v=t.cross(u)
    def cuff(a,q):
        r=.168+.038*q+.02*q*cos(10*a)
        return p+t*(.08*q+.014*cos(10*a)*q)+(u*cos(a)+v*sin(a))*r
    arch('袖口 · 褶边',0,tau,cuff,pearl,112,6,.025)
    for q,m,w in [(-.041,pleat,.013),(-.017,gold,.006),(.016,milk,.026)]:
        line('袖口 · 包边',[p+t*q+(u*cos(tau*j/40)+v*sin(tau*j/40))*(.182-q*.31) for j in range(41)],m,w,8,t)
    def hand(rows):
        return [(s*x,y,z,w,d) for x,y,z,w,d in rows]
    tube('手掌',hand([(.828,-.333,1.231,.097,.104),(.905,-.4,1.194,.111,.099),
        (.99,-.466,1.159,.109,.08),(1.042,-.49,1.151,.08,.058),(1.05,-.495,1.15,.01,.02)]),skin,18,5,sub=1)
    for j in range(4):
        l=[.103,.13,.105,.076][j]
        z=1.219-j*.047
        y=-.478-.006*j
        tube('指尖',hand([(.98,y,z,.038,.056),(1.014+l*.48,y-.016,z+.01-.009*j,.037,.039),
             (1.008+l,y-.017,z+.022-.017*j,.026,.027),(1.022+l,y-.016,z+.023-.016*j,.002,.002)]),skin,12,4,sub=1)
    tube('拇指',hand([(.921,-.455,1.156,.056,.054),(.944,-.493,1.105,.053,.05),
        (.973,-.542,1.074,.044,.042),(.988,-.568,1.072,.01,.013)]),skin,14,4,sub=1)
# 小腿、花边袜和玛丽珍鞋
col=parts[7]
for s in [-1,1]:
    x=s*.253
    loft('小腿',[(z,rx,ry,x,y) for z,rx,ry,y in [
       (.13,.119,.121,0),(.227,.134,.137,0),(.392,.154,.158,0),
       (.581,.174,.194,.037),(.824,.179,.208,.059)]],skin)
    loft('短袜',[(z,r,r,x,-.007) for z,r in [(.06,.126),(.145,.14),(.231,.149),(.302,.155),(.328,.152)]],milk)
    def sock(a,t):
        r=.152+.025*t+.014*t*cos(11*a)
        return (x+r*sin(a),-.008-r*cos(a),.293+.064*t+.012*t*cos(11*a))
    arch('袜口 · 花边',0,tau,sock,milk,110,4,.014)
    for z,r in [(.28,.15),(.305,.154)]:
        line('短袜 · 滚边',[(x+r*sin(tau*i/36),-.007-r*cos(tau*i/36),z) for i in range(37)],lace,.008,8,(0,0,1))
    loft('皮鞋 · 厚底',[(z,r,d,x,-.057) for z,r,d in [
        (.002,.165,.225),(.004,.179,.245),(.036,.184,.249),(.059,.178,.246)]],sole,48)
    loft('皮鞋 · 圆头',[(z,r,d,x,y) for z,r,d,y in [
        (.044,.169,.241,-.056),(.077,.195,.258,-.067),(.148,.185,.249,-.067),
        (.179,.172,.228,-.067),(.197,.138,.173,-.04),(.186,.101,.141,-.013)]],leather,48,sub=2)
    arch('皮鞋 · 搭扣',-1.442,1.442,lambda a,t:(x+.182*sin(a),-.065-.057*t,.113+.114*cos(a)),leather,32,5,.023)
    ball('皮鞋 · 鞋扣',(x+s*.161,-.128,.172),(.033,.017,.033),gold)
    bow('鞋头小结',(x,-.300,.167),.069,satin,gold,0,0,False)

# 鲸尾从裙后弯向一侧，尾叶和白腹均为实体几何。
col=parts[8]
def whiteUnder(t,a):
    return int(cos(a)<-.38)
tube('鲸尾 · 弧形尾柄',[(.024,.458,.951,.189,.17),(.215,.911,.6,.223,.217),
    (.585,1.21,.389,.249,.267),(1.071,1.42,.399,.232,.255),
    (1.484,1.531,.616,.186,.212),(1.748,1.559,.924,.115,.133),
    (1.816,1.556,1.096,.091,.099)],[fin,belly],40,6,(0,-1,0),whiteUnder,sub=1)
for s in [-1,1]:
    rows=([(1.718,1.559,.878,.07,.072),(1.845,1.555,1.087,.145,.117),
        (2.015,1.551,1.204,.189,.126),(2.227,1.507,1.326,.148,.099),
        (2.385,1.461,1.502,.071,.048),(2.451,1.396,1.693,.005,.003)] if s==1 else
        [(1.779,1.557,.973,.087,.061),(1.726,1.596,1.18,.136,.111),
        (1.631,1.678,1.342,.161,.116),(1.539,1.786,1.503,.105,.08),
        (1.511,1.904,1.726,.005,.003)])
    tube('鲸尾 · 尾叶',rows,[fin,belly],32,6,(0,-1,0),
        lambda t,a:int(cos(a)*s<-.575),sub=1)

# 让每个部件的旋转中心落在自身几何中心。
for ob in cast.all_objects:
    if ob.type=='MESH':
        center=sum((V(p) for p in ob.bound_box),V((0,0,0)))/8
        ob.data.transform(Matrix.Translation(-center))
        ob.location=center

setup()
if 'test' in args:
    lens(859,782,5.34,13,8,2.148,.428)
    render(draft/'Look.png')
    lens(859,782,5.50,28,17,2.15,.409)
    render(draft/'Game.png')
    lens(859,782,5.34,180,0,2.15,.296)
    render(draft/'Back.png')
    lens(740,782,4.97,90,0,2.15,0,.31)
    render(draft/'Side.png')


def spin():
    # 相机围绕脚底原点匀速旋转。仅导出复核视频，原文件保持静态。
    device()
    sc.frame_start=1
    sc.frame_end=120
    sc.render.fps=24
    sc.cycles.samples=8
    sc.cycles.adaptive_threshold=.07
    sc.render.image_settings.file_format='FFMPEG'
    sc.render.ffmpeg.format='MPEG4'
    sc.render.ffmpeg.codec='H264'
    sc.render.ffmpeg.constant_rate_factor='HIGH'
    sc.render.ffmpeg.ffmpeg_preset='GOOD'
    sc.render.filepath=str(out/'DeepSeek-360.mp4')
    sc.render.use_file_extension=False
    def orbit(scene,*_):
        az=13+360*(scene.frame_current-1)/120
        lens(864,768,6.05,az,9,2.145)
    orbit(sc)
    bpy.app.handlers.frame_change_pre.append(orbit)
    try:
        bpy.ops.render.render(animation=True)
    finally:
        bpy.app.handlers.frame_change_pre.remove(orbit)

def save_model():
    lens(1512,1376,5.34,13,8,2.148,.428)
    sc.name='DeepSeek · 鲸鱼女仆'
    sc.render.use_persistent_data=False
    root['用途']='整模试样 · 含呆毛约 1.88 单位高 · 正面朝 Blender 的 −Y'
    root['材质预览']='按 F12 查看完整材质、棚拍灯光和正交构图'
    root['模型状态']='静态造型，保留细分和倒角。未做游戏低模、骨骼和动作。'
    notes=bpy.data.texts.new('关于模型.txt')
    if calm:
        notes.write("第二版按用户首张截图调整了眼睑、虹膜、嘴形、脸颊和额发。原图分辨率 102 × 109，嘴部的细小弧度为近似。\n")
    notes.write("""DeepSeek · 鲸鱼娘造型试样

F12 可重现主图。按小键盘 1 / 3 / Ctrl+1 查看正、侧、背。
在大纲视图中选择 DeepSeek 根节点即可整体移动。Head 控制头部和头发。
头部、服饰、手脚、鲸尾分组可调，衣帽随整模设计，不使用现有装备挂点。
模型高度包含呆毛。文件自带材质与灯光，无外部贴图依赖。
这是静态造型试样，尚未进行游戏拓扑优化、动画绑定和 Unity 接入。

造型依据
用户提供的蓝发鲸鱼娘截图，以及项目内 Builds/AIChibiReferences/01-DeepSeek 下的两版三视图。
鲸鱼娘原设 上善无形，女仆版 ZipZipPipe。三维造型重新制作，比例、表情、裙边和尾鳍有调整。
参考图来源
https://aigengtu.com/zh/meme/3969
https://selinlee.github.io/ai-moe-atlas/zh/chibi/
同人参考的商用授权未核实。公开发行前请核对原设及改编图的使用条件。
""")
    bpy.context.view_layer.objects.active=root
    root.select_set(True)
    bpy.context.view_layer.update()
    bpy.ops.wm.save_as_mainfile(filepath=str(out/'DeepSeek.blend'),compress=True)
    sc.render.use_persistent_data=True

def sheet(target,large=True):
    # 同一个模型的关联实例，严格正交投影，避免三个视角的比例漂移。
    for name,x,deg in [('侧面',4.5,-90),('背面',9.64,180)]:
        ob=empty(name,(x*unit,0,0))
        ob.instance_type='COLLECTION'
        ob.instance_collection=cast
        ob.rotation_euler[2]=radians(deg)
    center=V((4.82,0,2.15))*unit
    for ob in studio.objects:
        if ob.type=='LIGHT':
            f=3.35
            ob.location=center+(ob.location-V((0,0,2.1))*unit)*f
            ob.data.size*=f
            ob.data.energy*=f*f
    lens(2880 if large else 1440,1024 if large else 512,14.51,0,0,2.17,4.82)
    render(target)

def portrait(path,width=1020):
    # 模拟原图取景。保留原图中左右眼微小的投影高度差。
    ground=bpy.data.objects['无缝地面']
    ground.visible_camera=False
    lens(width,round(width*109/102),109/28.25,6.5,1.9,2.408,.101)
    cam.rotation_euler=(cam.rotation_euler.to_matrix()@Matrix.Rotation(-.029,3,'Z')).to_euler()
    render(path)
    ground.visible_camera=True

def compare_faces(target):
    # 只在独立预览里加载原模型，第二版 .blend 保持独立。
    global col,pivot
    original=base/'ArtSource'/'DeepSeek'/'DeepSeek.blend'
    with bpy.data.libraries.load(str(original),link=False) as (old,loaded):
        loaded.collections=[c for c in old.collections if c.startswith('DeepSeek')]
    prior=loaded.collections[0]
    col=studio
    pivot=None
    prev=empty('旧表情',(-1.934*unit,0,0))
    prev.instance_type='COLLECTION'
    prev.instance_collection=prior
    prev.scale=(unit/(1.88/4.39),)*3
    root.location.x=unit*1.934
    for ob in studio.objects:
        if ob.type=='LIGHT':
            f=2.07
            c=V((0,0,2.55))*unit
            ob.location=c+(ob.location-c)*f
            ob.data.size*=f
            ob.data.energy*=f*f
    lens(1780,760,7.8,0,0,2.817)
    render(target)

if 'checkface' in args:
    sc.cycles.samples=7
    portrait(draft/'Check.png',680)
    portrait(draft/'Small.png',102)
    lens(750,540,2.62,0,0,2.588)
    render(draft/'Front.png')
    lens(700,690,5.19,28,17,2.15,.433)
    render(draft/'Angle.png')
elif 'compare' in args:
    sc.cycles.samples=24
    compare_faces(out/'Before-After.png')
elif 'spin' in args:
    spin()
elif final:
    save_model()
    render(out/'DeepSeek.png')
    if calm:
        portrait(out/'Closeup.png',1020)
        portrait(out/'ReferenceSize.png',102)
        lens(1190,885,2.796,0,0,2.65)
        render(out/'Front.png')
    lens(1386,1260,5.5,28,17,2.15,.409)
    sc.render.film_transparent=True
    sc.render.image_settings.color_mode='RGBA'
    bpy.data.objects['无缝地面'].visible_camera=False
    render(out/'DeepSeek-Game.png')
    sc.render.film_transparent=False
    sc.render.image_settings.color_mode='RGB'
    bpy.data.objects['无缝地面'].visible_camera=True
    sheet(out/'DeepSeek-Views.png')
elif 'sheet' in args:
    sheet(draft/'Sheet.png',False)

