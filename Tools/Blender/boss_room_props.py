# 사장실 화면 3D 물건 6개와 방 (Blender 5.0): blender -b -P boss_room_props.py -- <fbx 폴더> <미리보기 폴더 또는 ->
# 부품마다 한 색(팔레트 한 칸)이라 UV 이음새로 버텍스가 늘지 않는다. 앞 = -Y, 위 = +Z, 단위 m.
import bpy, bmesh, math, os, sys
from mathutils import Matrix, Vector

out, shots = sys.argv[sys.argv.index('--') + 1:][:2]
COLORS = dict(wood='E9B683', wood2='C98A5C', cream='FFF3DF', navy='4A4260', purple='B79CEB', purple2='8B74C9', coral='FF9A6B', red='F0605F',
              yellow='FFCB52', gold='F0A93C', mint='9ADDBB', green='93CF7C', green2='6DB56A', sky='93DDF2', blue='5FAAE8', grey='CFC9DB',
              floor='E3C49D', plank='D3B189', wall='F6E8D6', rug='F3B7A0', rug2='F9CDB8')
NAMES = list(COLORS)
CELL = 16

def palette():
    w = CELL * len(NAMES)
    img = bpy.data.images.new('BossRoom_Palette', w, CELL)
    row = []
    for n in NAMES:
        row += ([int(COLORS[n][i:i + 2], 16) / 255 for i in (0, 2, 4)] + [1.0]) * CELL
    img.pixels = row * CELL
    img.filepath_raw = os.path.join(out, 'BossRoom_Palette.png')
    img.file_format = 'PNG'
    img.save()
    return img

class Prop:
    def __init__(self):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new('UVMap')

    def add(self, part, color, m):
        """part(bmesh)를 m으로 옮겨 한 색으로 합친다."""
        part.normal_update()
        u = (NAMES.index(color) + .5) / len(NAMES)
        new = {v: self.bm.verts.new(m @ v.co) for v in part.verts}
        for f in part.faces:
            face = self.bm.faces.new([new[v] for v in f.verts])
            face.smooth = True
            for l in face.loops: l[self.uv].uv = (u, .5)
        part.free()

    def box(self, at, size, color, r=.06, seg=1, rot=(0, 0, 0), taper=1.0):
        """둥근 상자. at = 가운데. taper = 윗면 배율."""
        b = bmesh.new()
        bmesh.ops.create_cube(b, size=1)
        for v in b.verts:
            k = taper if v.co.z > 0 else 1
            v.co = Vector((v.co.x * size[0] * k, v.co.y * size[1] * k, v.co.z * size[2]))
        r = min(r, min(size) * .49)
        if r > 0: bmesh.ops.bevel(b, geom=list(b.edges), offset=r, segments=seg, profile=.5, affect='EDGES')
        self.add(b, color, place(at, rot))

    def strip(self, at, size, color):
        """위만 보이는 납작한 띠 — 옆면이 없어 모서리 선이 안 그려진다."""
        b = bmesh.new()
        bmesh.ops.create_grid(b, x_segments=1, y_segments=1, size=.5)
        self.add(b, color, Matrix.Translation(at) @ Matrix.Diagonal((*size, 1, 1)))

    def lathe(self, at, profile, color, n=12, rot=(0, 0, 0), scale=(1, 1, 1)):
        """(반지름, 높이) 목록을 돌린다. 반지름 0 = 한 점."""
        b = bmesh.new()
        rings = []
        for r, z in profile:
            if r == 0: rings.append([b.verts.new((0, 0, z))])
            else: rings.append([b.verts.new((math.cos(i / n * math.tau) * r, math.sin(i / n * math.tau) * r, z)) for i in range(n)])
        for a, c in zip(rings, rings[1:]):
            for i in range(n):
                j = (i + 1) % n
                f = [a[i % len(a)], a[j % len(a)], c[j % len(c)], c[i % len(c)]]
                f = list(dict.fromkeys(f))
                if len(f) > 2: b.faces.new(f)
        self.add(b, color, place(at, rot) @ Matrix.Diagonal((*scale, 1)))

    def disc(self, at, r, h, color, n=12, bevel=.03, **k):
        """모서리가 둥근 원기둥. at = 밑면 가운데."""
        self.lathe(at, [(0, 0), (r - bevel, 0), (r, bevel), (r, h - bevel), (r - bevel, h), (0, h)], color, n, **k)

    def ball(self, at, r, color, n=8, rings=4, **k):
        self.lathe(at, [(max(0, math.sin(i / rings * math.pi)) * r if 0 < i < rings else 0, -math.cos(i / rings * math.pi) * r) for i in range(rings + 1)], color, n, **k)

    def finish(self, name, mat):
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        for f in self.bm.faces:  # 띠는 안팎이 없어 뒤집힐 수 있다
            if f.normal.z < 0 and all(e.is_boundary for e in f.edges): f.normal_flip()
        me = bpy.data.meshes.new(name)
        self.bm.to_mesh(me)
        self.bm.free()
        me.materials.append(mat)
        ob = bpy.data.objects.new(name, me)
        bpy.context.collection.objects.link(ob)
        w = ob.modifiers.new('WeightedNormal', 'WEIGHTED_NORMAL')  # 넓은 면은 평평하게, 모서리만 둥글게 보이도록
        w.weight = 100
        return ob

def place(at, rot):
    x, y, z = (math.radians(a) for a in rot)
    return Matrix.Translation(at) @ Matrix.Rotation(z, 4, 'Z') @ Matrix.Rotation(y, 4, 'Y') @ Matrix.Rotation(x, 4, 'X')

def desk(p, w, d, h, top, leg, drawer):
    p.box((0, 0, h - .08), (w, d, .16), top, .07, 2)
    p.box((w / 2 - .33, .02, (h - .16) / 2), (.5, d - .2, h - .16), leg, .06)
    p.box((-w / 2 + .17, .02, (h - .16) / 2), (.18, d - .2, h - .16), leg, .06)
    for i in range(2):
        z = h - .34 - i * .3
        p.box((w / 2 - .33, -d / 2 + .11, z), (.4, .06, .24), drawer, .03)
        p.ball((w / 2 - .33, -d / 2 + .06, z), .035, 'gold', 6, 3)

def mug(p, at, color, r=.1):
    p.disc(at, r, r * 2, color, 10, .02)

def computer():
    p = Prop()
    desk(p, 2.1, 1.1, .92, 'wood', 'cream', 'purple')
    p.disc((-.12, .12, .92), .26, .06, 'cream', 12, .025, scale=(1.2, 1, 1))
    p.box((-.12, .16, 1.04), (.16, .12, .2), 'grey', .04)
    p.box((-.12, .16, 1.57), (1.36, .24, .92), 'cream', .11, 2)
    p.box((-.12, .05, 1.6), (1.14, .08, .7), 'navy', .06)
    p.box((-.12, .0, 1.6), (1.04, .05, .6), 'sky', .05)
    for x, h, c in ((-.42, .2, 'cream'), (-.2, .32, 'yellow'), (.02, .26, 'mint'), (.24, .44, 'red')):
        p.box((x, -.035, 1.38 + h / 2), (.14, .05, h), c, .035)
    p.box((-.2, -.33, .95), (.86, .28, .07), 'cream', .03)
    for i in range(3): p.box((-.47 + i * .27, -.34, .99), (.22, .18, .04), 'purple', .015)
    p.ball((.42, -.32, .95), .1, 'cream', 8, 4, scale=(.75, 1.1, .6))
    mug(p, (.8, -.18, .92), 'coral', .12)
    p.box((.78, .28, .97), (.32, .4, .1), 'blue', .03, rot=(0, 0, 8))
    p.box((.78, .28, 1.06), (.3, .38, .09), 'yellow', .03, rot=(0, 0, -6))
    return p

def map_board():
    p = Prop()
    p.box((0, 0, 1.25), (2.3, .16, 1.62), 'wood', .08, 2)
    p.box((0, -.07, 1.25), (2.04, .08, 1.36), 'sky', .04)
    def land(x, z, r, c, sx=1, n=12, turn=0): p.disc((x, -.09, z), r, .07, c, n, .025, rot=(90, turn, 0), scale=(sx, 1, 1))
    land(-.55, 1.42, .33, 'green', 1.15); land(-.33, 1.2, .24, 'green'); land(-.78, 1.13, .15, 'green2')
    land(.52, 1.05, .3, 'yellow', 1.3, turn=15); land(.62, 1.62, .2, 'purple', 1.35); land(-.2, .78, .11, 'mint', 1.4)
    for i, (x, z) in enumerate(((-.28, 1.45), (-.1, 1.5), (.08, 1.47), (.22, 1.36), (.33, 1.24))):
        p.disc((x, -.1, z), .035, .03, 'cream', 6, .01, rot=(90, 0, 0))
    def pin(x, z, c):
        p.lathe((x, -.14, z), [(0, 0), (.1, .16), (.13, .25), (.09, .35), (0, .38)], c, 8)
        p.ball((x, -.25, z + .25), .05, 'cream', 6, 3)
    pin(-.55, 1.4, 'red'); pin(.5, 1.05, 'red'); pin(.64, 1.6, 'blue')
    p.ball((-1.05, 0, 2.06), .1, 'gold', 8, 4); p.ball((1.05, 0, 2.06), .1, 'gold', 8, 4)
    return p

def center_table():
    p = Prop()
    p.box((0, 0, .62), (2.3, 1.7, .18), 'wood', .08, 2)
    for x in (-.92, .92):
        for y in (-.62, .62): p.lathe((x, y, 0), [(0, 0), (.08, 0), (.13, .53), (0, .53)], 'wood2', 8)
    p.box((0, 0, .74), (2.06, 1.46, .1), 'green', .05)
    p.box((0, -.42, .795), (2.0, .34, .02), 'grey', .008)
    for i in range(4): p.box((-.72 + i * .48, -.42, .81), (.22, .05, .012), 'cream', .004)
    p.box((-.42, .22, 1.0), (.92, .7, .42), 'cream', .06)  # 센터
    p.box((-.42, .22, 1.26), (1.04, .82, .15), 'coral', .07, 2)
    p.box((-.42, .22, 1.37), (.6, .46, .12), 'red', .05)
    for x in (-.62, -.22): p.box((x, -.14, .93), (.3, .06, .26), 'purple2', .03)
    p.box((.5, .4, .93), (.44, .4, .28), 'purple', .05); p.box((.5, .4, 1.1), (.52, .48, .1), 'purple2', .045)
    p.box((.3, -.42, .97), (.42, .26, .26), 'cream', .05)  # 트럭
    p.box((.6, -.42, .93), (.2, .25, .19), 'blue', .05)
    for x in (.2, .58):
        p.disc((x, -.53, .855), .06, .06, 'navy', 8, .015, rot=(90, 0, 0))
    for x, y, r in ((.88, .52, .13), (.86, .06, .11), (-.93, -.1, .1)):
        p.lathe((x, y, .78), [(.03, 0), (.03, .14)], 'wood2', 5); p.ball((x, y, .98), r, 'green2', 8, 4, scale=(1, 1, 1.15))
    return p

def paid_shop():
    p = Prop()
    p.box((0, 0, .42), (1.9, .9, .84), 'purple', .09, 2)
    p.box((0, -.03, .88), (2.06, 1.06, .14), 'cream', .06, 2)
    p.box((0, -.46, .44), (1.2, .06, .5), 'cream', .05)
    p.lathe((0, -.49, .44), [(0, -.17), (.19, .04), (.12, .14), (0, .14)], 'sky', 6, scale=(1, .35, 1))
    for x in (-.86, .86): p.disc((x, .2, .92), .06, 1.15, 'wood2', 8, .02)
    for i in range(5):  # 차양
        x, c = -.88 + i * .44, 'cream' if i % 2 else 'red'
        p.box((x, .05, 2.12), (.44, 1.24, .12), c, .04, rot=(18, 0, 0))
        p.ball((x, -.53, 1.91), .22, c, 8, 4, scale=(1, .3, .75))
    p.lathe((-.48, -.28, .95), [(0, 0), (.3, .3), (.2, .46), (0, .46)], 'sky', 6)  # 보석
    for i, (x, y) in enumerate(((.12, -.2), (.15, -.18), (.11, -.21), (.14, -.19))): p.disc((x, y, .95 + i * .085), .19, .08, 'yellow' if i % 2 else 'gold', 10, .02)
    p.disc((.33, -.42, .95), .15, .07, 'yellow', 10, .02)
    p.box((.64, -.05, 1.12), (.36, .36, .34), 'mint', .05); p.box((.64, -.05, 1.12), (.09, .38, .36), 'red', .02)
    for s in (-1, 1): p.ball((.64 + s * .09, -.05, 1.34), .09, 'red', 6, 3, scale=(1, .6, .7))
    return p

def order_phone():
    p = Prop()
    p.lathe((0, 0, 0), [(0, 0), (.44, 0), (.46, .06), (.18, .14), (.13, .3), (.17, .5), (0, .5)], 'wood2', 12)
    p.disc((0, 0, .48), .92, .14, 'wood', 20, .05)
    p.disc((0, 0, .61), .74, .03, 'cream', 20, .012)
    p.box((0, .02, .84), (1.06, .84, .4), 'red', .13, 2, taper=.74)
    p.disc((0, -.27, .9), .25, .07, 'cream', 12, .025, rot=(66, 0, 0))
    for i in range(8):
        a = math.radians(i * 40 - 50)
        m = place((0, -.27, .9), (66, 0, 0)) @ Vector((math.cos(a) * .17, math.sin(a) * .17, .065))
        p.disc(m, .035, .015, 'navy', 6, .005, rot=(66, 0, 0))
    p.disc(place((0, -.27, .9), (66, 0, 0)) @ Vector((0, 0, .06)), .085, .03, 'yellow', 8, .01, rot=(66, 0, 0))
    for x in (-.24, .24): p.box((x, .12, 1.08), (.12, .3, .16), 'cream', .04)
    p.box((0, .12, 1.25), (.86, .2, .17), 'red', .08, 2)  # 수화기
    for x in (-.47, .47): p.lathe((x, .12, 1.06), [(0, 0), (.17, 0), (.2, .06), (.17, .2), (.08, .28), (0, .29)], 'red', 14)
    return p

def staff_desk():
    p = Prop()
    p.box((-.5, .78, .62), (.72, .66, .18), 'purple', .08, 2)  # 의자
    p.box((-.5, 1.08, 1.14), (.74, .18, .84), 'purple', .09, 2)
    p.disc((-.5, .78, .1), .07, .46, 'navy', 8, .02); p.disc((-.5, .78, 0), .32, .1, 'navy', 10, .035)
    desk(p, 2.2, 1.0, .88, 'wood', 'mint', 'cream')
    p.box((-.5, -.12, .91), (.62, .72, .05), 'wood2', .025, rot=(0, 0, 6))  # 이력서 판
    p.box((-.5, -.14, .945), (.52, .58, .03), 'cream', .012, rot=(0, 0, 6))
    p.box((-.535, .2, .97), (.24, .1, .07), 'gold', .03, rot=(0, 0, 6))
    p.disc((-.63, .0, .955), .085, .02, 'coral', 8, .008)
    for y, w in ((-.02, .2), (-.18, .4), (-.29, .4)): p.box((-.39 if w < .3 else -.48, y, .965), (w, .045, .015), 'grey', .005, rot=(0, 0, 6))
    p.box((.62, .22, .93), (.86, .44, .1), 'navy', .04)  # 서류철
    for i, c in enumerate(('blue', 'yellow', 'coral', 'mint', 'purple2')): p.box((.3 + i * .16, .22, 1.2), (.14, .38, .52 - (i % 2) * .07), c, .04)
    mug(p, (.12, .3, .88), 'red', .11)
    for x, r, c in ((.09, 8, 'yellow'), (.16, -10, 'blue')): p.box((x, .3, 1.14), (.045, .045, .34), c, .015, rot=(0, r, 0))
    p.lathe((.5, -.24, .88), [(0, 0), (.14, 0), (.14, .06), (.05, .1), (.08, .22), (0, .27)], 'red', 10)  # 도장
    return p

def room():
    """바닥 · 벽 · 깔개 · 화분. 뒷벽 = y 7, 바닥은 카메라 쪽으로 y -12까지."""
    p = Prop()
    p.box((0, -2.5, -.05), (18, 19, .1), 'floor', 0)
    for x in range(-8, 9): p.strip((x, -2.5, .006), (.03, 19), 'plank')
    p.box((0, 7.05, 6), (18, .1, 12), 'wall', 0)
    p.box((0, 6.97, .15), (18, .08, .3), 'wood2', .03)
    p.strip((0, -.1, .02), (1.6, 8.1), 'rug2')  # 겹치면 AO가 아래 판을 어둡게 구워서 테두리는 네 띠로
    for s in (-1, 1): p.strip((s * .875, -.1, .02), (.15, 8.4), 'rug'); p.strip((0, -.1 + s * 4.125, .02), (1.6, .15), 'rug')
    p.lathe((.02, 6.35, 0), [(0, 0), (.21, 0), (.24, .05), (.29, .42), (.25, .46), (0, .44)], 'cream', 12)  # 화분
    for z, r in ((.42, .42), (.78, .34), (1.1, .24)): p.lathe((.02, 6.35, z), [(0, 0), (r * .8, 0), (r, .1), (r * .45, .42), (0, .48)], 'green2', 10)
    return p

bpy.ops.wm.read_factory_settings(use_empty=True)
os.makedirs(out, exist_ok=True)
mat = bpy.data.materials.new('M_BossRoom')
mat.use_nodes = True
tex = mat.node_tree.nodes.new('ShaderNodeTexImage')
tex.image = palette()
mat.node_tree.links.new(tex.outputs[0], mat.node_tree.nodes['Principled BSDF'].inputs[0])
mat.node_tree.nodes.active = tex

for name, make in dict(Computer=computer, Map=map_board, CenterTable=center_table, PaidShop=paid_shop, OrderPhone=order_phone, StaffDesk=staff_desk, Room=room).items():
    ob = make().finish(name, mat)
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    print('PROP', name, 'verts', len(ob.data.vertices), 'tris', sum(len(f.vertices) - 2 for f in ob.data.polygons))
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, f'BossRoom_{name}.fbx'), use_selection=True, object_types={'MESH'}, use_mesh_modifiers=True,
                             mesh_smooth_type='OFF', bake_anim=False, axis_forward='Z', axis_up='Y', bake_space_transform=True, apply_scale_options='FBX_SCALE_ALL')
    if shots != '-':
        sc = bpy.context.scene
        cam = sc.camera
        if cam is None:
            cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); sc.collection.objects.link(cam); sc.camera = cam
            cam.data.type = 'ORTHO'; cam.data.ortho_scale = 3.3
            cam.rotation_euler = (math.radians(62), 0, math.radians(30))
            sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'TEXTURE'; sc.display.shading.show_cavity = True
            sc.render.resolution_x = sc.render.resolution_y = 480; sc.view_settings.view_transform = 'Standard'
        cam.location = Vector((0, 0, 1.05)) + cam.rotation_euler.to_matrix() @ Vector((0, 0, 20))
        sc.render.filepath = os.path.join(shots, name + '.png')
        bpy.ops.render.render(write_still=True)
    ob.hide_render = True
