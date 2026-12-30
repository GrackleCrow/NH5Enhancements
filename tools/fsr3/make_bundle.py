"""Packs the compiled passes (build/out/*.dxbc + *.txt) as ComputeShader assets into an asset bundle Unity 2017.4.37 loads.
No Unity editor needed: 2017.4 stores a compute shader as DXBC plus a table of what sits in which slot."""
import UnityPy, os, re, sys, copy, hashlib
from UnityPy.helpers.Tpk import get_typetree_node
B, OUT = sys.argv[1:3]
G = os.environ.get('GAME', os.path.expanduser('~/.local/share/Steam/steamapps/common/NASCAR Heat 5')) + '/NASCARHeat5_Data/'
PASS = 'prepare_inputs luma_pyramid shading_change_pyramid shading_change prepare_reactivity luma_instability accumulate rcas clear'.split()
CNT = {'bindpoint': -1, 'offset': -1}
def res(name, bind): return {'name': name, 'generatedName': '<noninit>', 'bindPoint': bind, 'counter': dict(CNT)}
def shader(p):
    txt = open(f'{B}/{p}.txt', 'rb').read().decode('latin1'); code = open(f'{B}/{p}.dxbc', 'rb').read()
    tex, out, smp, cbs, bufs = [], [], [], [], []
    for m in re.finditer(r'^// (\w+)\s+(sampler|texture|UAV|cbuffer)\s+\S+\s+\S+\s+(?:cb|[stu])(\d+)\s+1 *$', txt, re.M):
        n, k, s = m.group(1), m.group(2), int(m.group(3))
        if k == 'sampler': smp.append({'sampler': {'s_PointClamp': 84, 's_LinearClamp': 85}[n], 'bindPoint': s})      # as in the game's own PrepareMotionBlur
        elif k == 'texture': tex.append(res(n, -65536 | s))
        elif k == 'UAV': out.append(res(n, s)); assert s < 8, (p, n)
        else: cbs.append(res(n, s))
    for m in re.finditer(r'^// cbuffer (\w+)\r?\n// \{(.*?)^// \}', txt, re.M | re.S):
        ps = [{'name': a, 'type': 0, 'offset': int(o), 'arraySize': 0, 'rowCount': 1, 'colCount': 4} for a, o in re.findall(r'float4 (\w+);\s+// Offset:\s*(\d+)', m.group(2))]
        bufs.append({'name': m.group(1), 'byteSize': 16 * len(ps), 'params': ps})
    assert {b['name'] for b in bufs} == {c['name'] for c in cbs}, p
    tg = [int(x) for x in re.search(r'dcl_thread_group (\d+), (\d+), (\d+)', txt).groups()]
    print(p, len(code), 'textures', len(tex), 'outputs', len(out), 'samplers', len(smp), 'constants', [b['byteSize'] for b in bufs], 'group', tg)
    kern = {'name': 'CS', 'cbs': cbs, 'textures': tex, 'builtinSamplers': smp, 'inBuffers': [], 'outBuffers': out, 'code': list(code), 'threadGroupSize': tg}
    return {'m_Name': 'fsr3_' + p, 'variants': [{'targetRenderer': 2, 'targetLevel': 0, 'kernels': [kern], 'constantBuffers': bufs, 'resourcesResolved': True}]}
env = UnityPy.load(G + 'StreamingAssets/PC/AssetBundles/pacecar.rab')
bundle = next(iter(env.files.values())); sf = next(f for f in bundle.files.values() if hasattr(f, 'objects'))
game = next(iter(UnityPy.load(G + 'resources.assets').files.values()))
ab = next(o for o in sf.objects.values() if o.type.name == 'AssetBundle'); other = next(o for o in sf.objects.values() if o.type.name == 'Transform')
# the type: same hash as in the game's own files, plus its description
node = get_typetree_node(72, (2017, 4, 37, 1))
def fix(n):
    n.m_TypeFlags = 1 if n.m_Type == 'Array' else 0
    if n.m_Version is None: n.m_Version = 1
    for c in n.m_Children: fix(c)
fix(node)
ty = copy.copy(next(t for t in sf.types if t.class_id == 4)); ty.class_id = 72; ty.old_type_hash = next(t for t in game.types if t.class_id == 72).old_type_hash; ty.node = node
abty = next(t for t in sf.types if t.class_id == 142); sf.types[:] = [abty, ty]
objs = []
for i, p in enumerate(PASS):
    o = copy.copy(other); o.path_id = 101 + i; o.type_id = 1; o.class_id = 72; o.serialized_type = ty; o.type = type(o.type)(72); o.data = b''
    o.save_typetree(shader(p)); objs.append(o)
ab.type_id = 0; t = ab.read_typetree()
t['m_Name'] = t['m_AssetBundleName'] = 'fsr3'; t['m_PreloadTable'] = [{'m_FileID': 0, 'm_PathID': o.path_id} for o in objs]
t['m_Container'] = [(f'assets/fsr3_{p}.compute', {'preloadIndex': i, 'preloadSize': 1, 'asset': {'m_FileID': 0, 'm_PathID': 101 + i}}) for i, p in enumerate(PASS)]
t['m_Dependencies'] = []; ab.save_typetree(t)
sf.externals[:] = []
sf.objects.clear()
for o in [ab] + objs: sf.objects[o.path_id] = o
cab = 'CAB-' + hashlib.md5(b'nh5_fsr3').hexdigest(); old = sf.name; sf.name = cab
for k in list(bundle.files):
    if k.endswith('.resS'): bundle.files.pop(k)
    elif k == old: bundle.files[cab] = bundle.files.pop(k)
sf.unity_version = '2017.4.37f1'; bundle.version_engine = '2017.4.37f1'
data = bundle.save(packer='lz4'); open(OUT, 'wb').write(data)
# read it back
e = UnityPy.load(OUT); n = 0
for o in e.objects:
    if o.type.name == 'ComputeShader':
        d = o.read_typetree(); p = d['m_Name'][5:]; assert bytes(d['variants'][0]['kernels'][0]['code']) == open(f'{B}/{p}.dxbc', 'rb').read(); n += 1
assert n == len(PASS); print('bundle', len(data), 'bytes,', n, 'shaders read back identical')
