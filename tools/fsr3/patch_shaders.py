"""Copies the FSR3Unity shaders (MIT, github.com/ndepoel/FSR3Unity) and changes what Unity 2017.4 cannot bind:
 - constants come in as plain float4s (SetVector), - mips as separate textures, - uint textures as int (RInt).
usage: patch_shaders.py SRC/Packages/fidelityfx.fsr/Shaders OUTDIR"""
import sys, os, re, shutil
src, out = sys.argv[1:3]
if os.path.exists(out): shutil.rmtree(out)
shutil.copytree(src, out, ignore=shutil.ignore_patterns('*.meta', 'fsr2', 'ffx_fsr2*'))
H = out + '/shaders/fsr3upscaler/ffx_fsr3upscaler_callbacks_hlsl.h'
t = open(H).read()
def sub(a, b, n=1):
    global t
    assert t.count(a) == n, (a, t.count(a)); t = t.replace(a, b)
def cb(name, new):
    global t
    t, n = re.subn(r'(cbuffer %s : [^\n{]*)\s*\{.*?\};' % name, lambda m: m.group(1) + '\n{\n' + new + '\n};', t, count=1, flags=re.S); assert n == 1, name
cb('cbFSR3Upscaler', '\n'.join('    float4 _F3%s;' % c for c in 'ABCDEFGHI'))
for a, b in [('iRenderSize','int2(_F3A.xy)'),('iPreviousFrameRenderSize','int2(_F3A.zw)'),('iUpscaleSize','int2(_F3B.xy)'),('iPreviousFrameUpscaleSize','int2(_F3B.zw)'),
             ('iMaxRenderSize','int2(_F3C.xy)'),('iMaxUpscaleSize','int2(_F3C.zw)'),('fDeviceToViewDepth','_F3D'),('fJitter','_F3E.xy'),('fPreviousFrameJitter','_F3E.zw'),
             ('fMotionVectorScale','_F3F.xy'),('fDownscaleFactor','_F3F.zw'),('fMotionVectorJitterCancellation','_F3G.xy'),('fTanHalfFOV','_F3G.z'),('fJitterSequenceLength','_F3G.w'),
             ('fDeltaTime','_F3H.x'),('fDeltaPreExposure','_F3H.y'),('fViewSpaceToMetersFactor','_F3H.z'),('fFrameIndex','_F3H.w'),('fVelocityFactor','_F3I.x')]:
    sub('return %s;' % a, 'return %s;' % b)
cb('cbRCAS', '    float4 _F3R;'); sub('return rcasConfig;', 'return asuint(_F3R);')
cb('cbSPD', '    float4 _F3S;\n    float4 _F3T;')
sub('return mips;', 'return uint(_F3S.x);'); sub('return numWorkGroups;', 'return uint(_F3S.y);'); sub('return workGroupOffset;', 'return uint2(_F3S.zw);'); sub('return renderSize;', 'return uint2(_F3T.xy);')
# the mip chain -> three textures (only levels 0-2 are read)
sub('Texture2D<FfxFloat32x2> r_spd_mips : FFX_FSR3UPSCALER_DECLARE_SRV(FSR3UPSCALER_BIND_SRV_SPD_MIPS);', '\n'.join('Texture2D<FfxFloat32x2> r_spd_mips%d : register(t%d);' % (i, i) for i in range(3)))
sub('FfxUInt32 uLevels;\n    r_spd_mips.GetDimensions(uMipLevel, uWidth, uHeight, uLevels);', 'r_spd_mips0.GetDimensions(uWidth, uHeight);')
sub('return r_spd_mips.SampleLevel(s_LinearClamp, fUV, mipLevel);', '\n    '.join('if (mipLevel == %d) return r_spd_mips%d.SampleLevel(s_LinearClamp, fUV, 0);' % (i, i) for i in range(3)) + '\n    return 0;')
# signed instead of unsigned textures: the depths are positive floats, so the order of the bits is the same
sub('Texture2D<FfxUInt32> r_reconstructed_previous_nearest_depth', 'Texture2D<int> r_reconstructed_previous_nearest_depth')
t = t.replace('RWTexture2D<FfxUInt32> rw_reconstructed_previous_nearest_depth', 'RWTexture2D<int> rw_reconstructed_previous_nearest_depth')
sub('InterlockedMax(rw_reconstructed_previous_nearest_depth[iPxSample], uDepth);', 'InterlockedMax(rw_reconstructed_previous_nearest_depth[iPxSample], asint(uDepth));')
sub('InterlockedMin(rw_reconstructed_previous_nearest_depth[iPxSample], uDepth);', 'InterlockedMin(rw_reconstructed_previous_nearest_depth[iPxSample], asint(uDepth));')
sub('globallycoherent RWTexture2D<FfxUInt32>   rw_spd_global_atomic', 'globallycoherent RWTexture2D<int> rw_spd_global_atomic')
sub('InterlockedAdd(rw_spd_global_atomic[FfxInt32x2(0, 0)], 1, spdCounter);', 'int iOld; InterlockedAdd(rw_spd_global_atomic[FfxInt32x2(0, 0)], 1, iOld); spdCounter = uint(iOld);')
# level 5 is read back inside the pass: from a two-channel float texture that needs an optional DirectX 11 feature (typed UAV load of extra formats) older cards do not have, from one whole number it works on all of them
sub('globallycoherent RWTexture2D<FfxFloat32x2>  rw_spd_mip5 ', 'globallycoherent RWTexture2D<int>  rw_spd_mip5 ')
sub('    LOAD(5);\n', '    if (index == 5) { uint u = asuint(rw_spd_mip5[iPxPos]); return FfxFloat32x2(f16tof32(u & 0xffff), f16tof32(u >> 16)); }\n')
sub('    STORE(5);\n', '    if (index == 5) { rw_spd_mip5[iPxPos] = asint(f32tof16(outValue.x) | (f32tof16(outValue.y) << 16)); }\n')
# the same for the exposure of the last frame: read from a copy of its own (Fsr3.cs swaps two)
sub('    return rw_frame_info[FfxInt32x2(0, 0)];', '    return r_frame_info_before[FfxInt32x2(0, 0)];')
sub('RWTexture2D<FfxFloat32x4> rw_frame_info :', 'Texture2D<FfxFloat32x4> r_frame_info_before : register(t2);\nRWTexture2D<FfxFloat32x4> rw_frame_info :')
open(H, 'w').write(t)
# fewer than eight output slots per pass
P = out + '/shaders/ffx_fsr3upscaler_luma_pyramid_pass.hlsl'; s = open(P).read()
for a, b in [('MIPS_LEVEL_0', 7), ('MIPS_LEVEL_1', 8), ('MIPS_LEVEL_2', 9), ('MIPS_LEVEL_3', 10), ('MIPS_LEVEL_4', 11), ('MIPS_LEVEL_5', 2), ('FARTHEST_DEPTH_MIP1', 3)]:
    s, n = re.subn(r'(BIND_UAV_(?:SPD_)?%s\s+)\d+' % a, lambda m: m.group(1) + str(b), s); assert n, a
open(P, 'w').write(s)
print('patched')
# one file per pass, with everything it includes (the compiler's own include search does not follow folders)
def flat(path, seen):
    path = os.path.normpath(path)
    if path in seen and not path.endswith('ffx_fsr1.h'): return ''   # that one is meant to be read twice
    seen.add(path); o = []
    for line in open(path, errors='replace').read().split('\n'):
        m = re.match(r'\s*#\s*include\s+"([^"]+)"', line)
        if m:
            f = os.path.join(os.path.dirname(path), m.group(1))
            if os.path.exists(f): o.append(flat(f, seen)); continue
            o.append('// not found: ' + m.group(1)); continue
        if re.match(r'\s*#\s*pragma\s+(kernel|multi_compile)', line): continue
        o.append(line)
    return '\n'.join(o)
for p in sys.argv[3].split(','):
    open('%s/%s.hlsl' % (out, p), 'w').write(flat('%s/ffx_fsr3upscaler_%s_pass.compute' % (out, p), set()))
