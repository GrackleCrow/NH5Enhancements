// our own: sets a whole-number texture to 0 (Unity's GL.Clear is made for colours)
RWTexture2D<int> rw_t : register(u0);
[numthreads(8, 8, 1)] void CS(uint3 id : SV_DispatchThreadID) { rw_t[id.xy] = 0; }
