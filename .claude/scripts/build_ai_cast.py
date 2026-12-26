"""批量生成游戏用 AI 角色。通过 run-python.ps1 执行本脚本，参数为角色名，默认全选。
需要 Blender 4.5（PATH 或 BLENDER_EXE），PowerShell 7 和 Windows 的 System.Drawing。
"""
from pathlib import Path
import importlib
import math
import os
import shutil
import subprocess
import sys
from math import sin, cos, pi, radians
from collections import Counter
import json

ROOT = Path(__file__).resolve().parents[2]
HERE = Path(__file__).resolve().parent
TYPES = {'GPT':'ai_sun_dragon','Claude':'ai_sun_dragon','Gemini':'ai_star_bat','Grok':'ai_star_bat',
         'Kimi':'ai_moon_fan','Qwen':'ai_moon_fan','GLM':'ai_fox'}
# 根部、发梢、亮面、暗面、衣料、包边、强调色、金属、两眼虹膜
DESIGNS = {
    'GPT':'F5F2FF B4A4E0 FFFFFF D4CDEB F6F4FF C9BBED 805ABE DDB878 9474CF 9474CF',
    'Claude':'F37440 FFA352 FF9E58 CA482A FBF0DF 402832 E86C2A F2BC61 E38220 E38220',
    'Gemini':'566ACA EEA0FF 8796EE 4349A0 302958 F5EAFE A453C4 F5C589 DB3D96 E68F1E',
    'Grok':'FFF0BD F4B682 FFF8DE E6BD7D 312333 AC1139 870B2F EFB16B 2987E2 2987E2',
    'Kimi':'F3EBFF 97AEF0 FFF9FF C9C4E9 252857 FFF6FB 676AB5 F8CB88 7368DA 7368DA',
    'Qwen':'6476D8 92B9FF 9CAEF7 454F9F 263366 FFF9F0 5578DA F5C484 3A5BC6 3A5BC6',
    'GLM':'2B263A 5069C7 473E58 19172B 242332 FFFBFF 37458C B9C9DE 79758E 79758E'}
if __name__ == '__main__' and '--in-blender' not in sys.argv:
    binary = os.environ.get('BLENDER_EXE') or shutil.which('blender')
    if not binary:
        raise SystemExit('请在 BLENDER_EXE 中指定本机的 Blender 路径。')
    subprocess.run([binary, '-b', '--factory-startup', '--python-exit-code', '1', '-P', str(Path(__file__).resolve()),
                    '--', '--in-blender', *sys.argv[1:]], check=True)
    sys.exit()

import bpy
import bmesh
from mathutils import Vector as V, Euler
sys.path.insert(0,str(HERE))
sys.dont_write_bytecode = True
import optimize_deepseek as base

class Form:
    """所有截面都使用建模空间，输出时按同一倍率缩放到矿工骨架。"""
    def __init__(self,name):
        self.name=name
        root,end,light,dark,cloth,trim,accent,metal,self.eye,self.eye2=DESIGNS[name].split()
        self.keys = ['skin','hair','light','dark','tip','shadow','cloth','trim','accent','metal','white','ink']
        self.palette = ['FFE0CC',root,light,dark,end,dark,cloth,trim,accent,metal,'FFF8FA','201A2C']

    def color(self,c):
        if not isinstance(c,str):
            return c
        if c in self.keys:
            return self.keys.index(c)
        if c in ('face','skirt','shirt','shoes'):
            return c
        c=c.strip('#').upper()
        if c not in self.palette:
            assert len(c)==6 and len(self.palette)<32,(self.name,c,self.palette)
            self.palette.append(c)
        return self.palette.index(c)

    def part(self,pts,fs,color,bone,kind):
        col=self.color(color)
        base.solid(kind,[V(p) for p in pts],fs,bone,col)

    def tube(self,points,color,n=6,bone='Head',axis=(0,1,0)):
        path=[V(p[:3]) for p in points]
        pts=[]
        last=None
        for i,p in enumerate(path):
            t=(path[min(i+1,len(path)-1)]-path[max(i-1,0)]).normalized()
            width=t.cross(V(axis))
            if width.length<.02:
                width=t.orthogonal() if last is None else last-t*last.dot(t)
            width.normalize()
            if last is not None and width.dot(last)<0:
                width=-width
            last=width
            depth=width.cross(t).normalized()
            rx,ry=points[i][3:]
            for j in range(n):
                a=2*pi*j/n
                pts.append(p+width*(rx*cos(a))+depth*(ry*sin(a)))
        self.part(pts,base.connect(len(path),n),color,bone,'Locks')

    def orb(self,center,radii,color,n=8,rows=4,bone='Head',rot=(0,0,0)):
        mat=Euler(tuple(radians(a) for a in rot)).to_matrix()
        pts=[]
        rx,ry,rz=radii
        for i in range(rows):
            v=pi*((i+.22)/(rows-.56)-.5)
            for j in range(n):
                u=2*pi*j/n
                pts.append(V(center)+mat@V((rx*cos(v)*cos(u),ry*cos(v)*sin(u),rz*sin(v))))
        self.part(pts,base.connect(rows,n),color,bone,'Gems')

    def plate(self,points,color,depth=.05,bone='Head'):
        pts=list(points)+[(x,y+depth,z) for x,y,z in points]
        n=len(points)
        faces=base.connect(2,n)[:n]
        faces.extend([tuple(range(n)),tuple(range(n,2*n))])
        self.part(pts,faces,color,bone,'Filigree')

    def star(self,center,r,color,count=4,inner=.38,depth=.05,bone='Head',angle=0):
        x,y,z=center
        pts=[]
        for i in range(2*count):
            a=radians(angle)+i*pi/count
            radius=r if not i%2 else r*inner
            pts.append((x+radius*sin(a),y,z+radius*cos(a)))
        self.plate(pts,color,depth,bone)

    def loft(self,profile,color,n=12,bone='Head'):
        base.round_part('Loft',bone,n,profile,self.color(color))

    def cap(self):
        pts=[]
        n=20
        for j in range(7):
            for i in range(n):
                a=2*pi*i/n
                front=cos(a)
                z0=2.27+(.64 if front>0 else .34)*front
                # 前额的底发收至刘海根部，在两鬓过渡回原外轮廓，避免两束之间露出横边。
                z0+=.415*max(0.,front)**2
                angle=.105+(math.acos((z0-2.83)/1.13)-.105)*j/6
                r=sin(angle)*(1+.012*sin(7*a+.14*j))
                pts.append((1.17*r*sin(a),.04-1.01*r*cos(a),2.83+1.13*cos(angle)))
        # 内圈收进头壳，以免底面跨过脸部。
        for x,y,z in pts[-n:]:
            pts.append((.73*x,.73*y,z+.15))
        self.part(pts,base.connect(8,n),'hair','Head','Cap')

    def body(self):
        name=self.name
        base.face_shell()
        self.cap()
        base.round_part('Coat','torso',12,[(1.19,0,0,.45,.375),(1.36,0,0,.47,.395),
            (1.54,0,0,.53,.425),(1.706,0,0,.51,.381),(1.808,0,0,.31,.26)],
            lambda p,k:'shirt' if p.y<-.02 else 6)
        self.loft([(1.68,0,0,.2,.18),(1.9,0,0,.203,.19)],0,8,'Spine')
        # 内衬和裙缘连续成环。不同款式的长度、蓬度、前后落差、拼片独立设置。
        bottom,spread,train={
            'GPT':(.49,1.03,.27),'Claude':(.42,1.06,.06),'Gemini':(.68,.86,.06),
            'Grok':(.55,1.08,.16),'Kimi':(.49,1.03,.085),'Qwen':(.54,1.01,.04),'GLM':(.51,.99,.02)}[name]
        profile=[(bottom,0,0,spread*.82,spread*.7),(bottom+.018,0,0,spread,spread*.86),
                 (bottom+.102,0,0,spread*.926,spread*.80),(bottom+.119,0,0,spread*.98,spread*.852),
                 (.986,0,-.02,.73,.626),(1.225,0,-.01,.485,.413),(1.342,0,0,.46,.386)]
        def wave(i,a):
            f=1 if i<=3 else (.33 if i==4 else .05)
            return (.031*f*cos(10*a),f*(.02*cos(10*a)+train*max(0,cos(a))**3))
        def textile(p,k):
            band=k//20
            if band<2:
                return 7 if name=='Grok' else 10
            if band==2:
                return 9 if name in ['Grok','Qwen','Claude'] else 7
            return 'skirt' if p.y<-.03 else 6
        base.round_part('Skirt','Hips',20,profile,textile,wave)
        for s in [-1,1]:
            x=.253*s
            stockings={'GLM':11,'Grok':self.color('694858'),'Kimi':7,'Claude':10,'Qwen':0,'GPT':10,'Gemini':10}
            base.round_part('Leg','leg',7,[(z,x,dy,r,r) for z,r,dy in [
                (.16,.143,0),(.339,.165,0),(.385,.149,0),(.557,.164,.022),(.73,.168,.043),(.996,.156,.04)]],
                lambda q,k:stockings[name] if q.z<.54 or name in ['Grok','GLM'] else 0)
            base.round_part('Shoe','foot',9,[(z,x,y,rx,ry) for z,y,rx,ry in [
                (0,-.068,.165,.232),(.047,-.064,.19,.263),(.131,-.07,.193,.259),
                (.189,-.05,.168,.213),(.207,-.031,.129,.166)]],
                lambda q,k:'shoes' if q.y<-.096 and q.z>.04 else (11 if q.z<.05 else 6))
            puffs=name in ['Claude','Kimi','GLM','GPT']
            sleeve=10 if puffs else 6
            # 肩与手腕相切的袖管，腕口和手分开蒙皮。
            self.tube([(s*.37,-.028,1.61,.14,.14),(s*.488,-.08,1.52,.23 if puffs else .18,.20),
                       (s*.637,-.166,1.404,.218,.214),(s*.78,-.3,1.274,.154 if puffs else .257,.182)],
                      sleeve,8,'sleeve')
            cuff={'Grok':10,'Gemini':10,'Claude':10,'GPT':7,'Qwen':6,'Kimi':10,'GLM':10}[name]
            self.tube([(s*.743,-.274,1.313,.17,.178),(s*.82,-.338,1.234,.208,.198)],cuff,8,'hand')
            self.tube([(s*.77,-.288,1.28,.18,.19),(s*.805,-.323,1.253,.19,.2)],8 if name in ('Claude','Kimi','GLM') else 9,8,'hand')
            self.tube([(s*.82,-.344,1.23,.08,.072),(s*.968,-.436,1.17,.128,.112),
                       (s*1.065,-.49,1.154,.102,.09),(s*1.131,-.504,1.159,.045,.04)],0,7,'hand')
            self.orb((s*.938,-.526,1.203),(.073,.068,.064),0,5,3,'hand')

    def textures(self):
        # 参数值只包含角色名与十六进制色号，输出 1024 × 1024 两张原创游戏图集。
        cmd=[shutil.which('pwsh') or 'pwsh','-NoProfile','-ExecutionPolicy','Bypass','-File',
             str(HERE/'draw-ai-cast.ps1'),self.name,','.join(self.palette),self.eye,self.eye2]
        subprocess.run(cmd,check=True)

def studio(scene):
    # 贴图视口和三盏柔光灯便于打开工程后直接检查。
    def aim(o):
        o.rotation_euler=(V((0,0,.97))-o.location).to_track_quat('-Z','Y').to_euler()
    cam=bpy.data.objects.new('Portrait',bpy.data.cameras.new('Portrait'))
    scene.collection.objects.link(cam)
    cam.location=(1.7,-8,1.67)
    aim(cam)
    cam.data.type='ORTHO'
    cam.data.ortho_scale=2.37
    scene.camera=cam
    for index,(pos,power,size) in enumerate([((-3,-4,5),310,4),((3,-2,3),190,5),((2,2,4),285,3)]):
        lamp=bpy.data.lights.new(f'Softbox {index}','AREA')
        lamp.energy=power
        lamp.shape='DISK'
        lamp.size=size
        obj=bpy.data.objects.new(lamp.name,lamp)
        scene.collection.objects.link(obj)
        obj.location=pos
        aim(obj)
    scene.render.engine='CYCLES'
    scene.cycles.samples=12
    scene.cycles.use_denoising=True
    scene.view_settings.view_transform='Standard'
    scene.render.film_transparent=True
    scene.render.resolution_x=scene.render.resolution_y=1024
    scene.render.resolution_percentage=100
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type!='VIEW_3D': continue
            s=area.spaces.active
            s.shading.type='SOLID'
            s.shading.color_type='TEXTURE'
            s.shading.light='STUDIO'
            s.overlay.show_overlays=False
            s.region_3d.view_perspective='CAMERA'

def create(name):
    assert name in TYPES
    base.out=ROOT/'ArtSource'/f'{name}-Game'
    base.out.mkdir(exist_ok=True)
    base.atlas=base.out/f'{name}_Albedo.png'
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version=0
    base.sc=sc=bpy.context.scene
    for data in [base.verts,base.faces,base.uv,base.uvface,base.weights,base.shape,base.stats]:
        data.clear()
    cast=Form(name)
    cast.body()
    count=base.stats.total()
    importlib.import_module(TYPES[name]).build(cast,name)
    print(name,'BODY',count,'TOTAL',base.stats.total(),base.stats,flush=True)
    cast.textures()
    rig=base.setup_rig()
    body,img=base.make_mesh(rig,name)
    stats=base.inspect(body,rig)
    stats['parts']=dict(base.stats)
    stats['height']=max(v.co.z for v in body.data.vertices)
    stats['animation']=base.test_actions(body,rig)
    assert stats['nonManifold']==0 and stats['zeroArea']==0 and stats['triangles']<=4620,stats
    (base.out/'MeshStats.json').write_text(json.dumps(stats,ensure_ascii=False,indent=2),encoding='utf-8')
    base.export_fbx(body,rig,name)
    studio(sc)
    base.action(rig,bpy.data.actions['Idle'])
    img.pack()
    img.filepath=f'//{name}_Albedo.png'
    sc.name=f'{name} · 游戏整模'
    sc.render.filepath=f'//{name}Game.png'
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active=body
    body.select_set(True)
    bpy.ops.wm.save_as_mainfile(filepath=str(base.out/f'{name}Game.blend'),compress=True)
    base.verify_fbx(name)

if __name__=='__main__':
    names=sys.argv[sys.argv.index('--in-blender')+1:] or list(TYPES)
    for item in names:
        create(item)
