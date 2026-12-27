// Corrects what DLSS Enabler is told about a frame, so a driving car is not drawn a second time on the road beneath it.
// The interpolator inside DLSS Enabler (FSR's) compares a place's depth with the previous frame's as if the camera had not moved. Road that
// has just come out from under the car is then taken for the car, whose bumper and plate are painted on it. A car's shadow has a second problem:
// it lies on the road and has the road's motion, but travels with the car.
//   Depth:   what stands still gets its distance from the previous camera.
//   Vectors: where the picture contradicts the road's motion and agrees with that of a moving object nearby, the latter is used.
// The defect and both remedies were first described by Darner for its own FSR path (native/docs/PC_RENDER.md, GPL-3.0-or-later).
#define ROOT "RootConstants(num32BitConstants=24,b0),DescriptorTable(SRV(t0,numDescriptors=6),UAV(u0,numDescriptors=4)),StaticSampler(s0,filter=FILTER_MIN_MAG_LINEAR_MIP_POINT,addressU=TEXTURE_ADDRESS_CLAMP,addressV=TEXTURE_ADDRESS_CLAMP)"
cbuffer Frame : register(b0)
{
    row_major float4x4 toPrevious;
    float2 size;         // used part of the depth and vector textures, in pixels
    float2 toPixels;     // motion vector to pixels
    float2 pictureScale; // used part of the picture, 0..1
    uint hasPrevious;
    uint unused;
};
Texture2D<float> depthIn : register(t0);
Texture2D<float2> vectorsIn : register(t1);
Texture2D<float4> picture : register(t2);
Texture2D<float> now : register(t3);
Texture2D<float> before : register(t4);
Texture2D<uint> travels : register(t5);
RWTexture2D<float> depthOut : register(u0);
RWTexture2D<float2> vectorsOut : register(u1);
RWTexture2D<float> brightness : register(u2);
RWTexture2D<uint> travelsOut : register(u3); // 1: follows a moving object although it lies on something still
SamplerState linearClamp : register(s0);

[RootSignature(ROOT)]
[numthreads(8, 8, 1)]
void Brightness(uint3 id : SV_DispatchThreadID)
{
    if (any(id.xy >= (uint2) size)) return;
    float3 c = max(picture.SampleLevel(linearClamp, (id.xy + 0.5) / size * pictureScale, 0).rgb, 0);
    brightness[id.xy] = min(dot(c, float3(0.25, 0.5, 0.25)), 100);
}

float2 Motion(int2 at) { return vectorsIn.Load(int3(at, 0)) * toPixels; }

// Whether the vector is what the camera's own movement gives.
bool StandsStill(int2 at, float2 motion, out float previousDepth)
{
    float2 uv = (at + 0.5) / size;
    float4 p = mul(float4(uv.x * 2 - 1, 1 - uv.y * 2, depthIn.Load(int3(at, 0)), 1), toPrevious);
    previousDepth = saturate(p.z / p.w);
    float2 expected = (float2(p.x, -p.y) / p.w * 0.5 + 0.5 - uv) * size;
    return p.w > 0 && distance(expected, motion) < 1 + 0.05 * length(expected);
}

static const int Reach = 30; // hundredths of the picture's height

// Relative difference between the surroundings now and in the previous picture. Relative, so that it also works at night.
float Mismatch(int2 at, float2 motion)
{
    uint w, h;
    before.GetDimensions(w, h);
    float difference = 0, sum = 0.004;
    [unroll] for (int y = -1; y <= 1; y++)
        [unroll] for (int x = -1; x <= 1; x++)
        {
            int2 p = clamp(at + int2(x, y) * 2, 0, (int2) size - 1);
            float a = now.Load(int3(p, 0));
            float b = before.SampleLevel(linearClamp, clamp(p + 0.5 + motion, 0.5, size - 0.5) / float2(w, h), 0);
            difference += abs(a - b);
            sum += a + b;
        }
    return difference / sum;
}

[RootSignature(ROOT)]
[numthreads(8, 8, 1)]
void Correct(uint3 id : SV_DispatchThreadID)
{
    if (any(id.xy >= (uint2) size)) return;
    int2 at = id.xy;
    float depth = depthIn.Load(int3(at, 0)), previousDepth;
    float2 vector_ = vectorsIn.Load(int3(at, 0)), motion = vector_ * toPixels;
    bool still = StandsStill(at, motion, previousDepth);
    depthOut[at] = still ? previousDepth : depth;
    vectorsOut[at] = vector_;
    travelsOut[at] = 0;
    if (!still || hasPrevious == 0 || dot(motion, motion) < 4) return;
    float own = Mismatch(at, motion);
    if (own < 0.03) return;
    static const int2 directions[6] = { int2(0, -1), int2(-1, -1), int2(1, -1), int2(-1, 0), int2(1, 0), int2(0, 1) };
    float pace = max(size.y / 100, 1), best = own * 0.45;
    [loop] for (int d = 0; d < 6; d++)
        [loop] for (int i = 1; i <= Reach; i++)
        {
            int2 there = at + directions[d] * (int) (i * pace);
            if (any(there < 0) || any(there >= (int2) size)) break;
            float ignored;
            float2 moves = Motion(there);
            if (StandsStill(there, moves, ignored)) continue;
            float with = Mismatch(at, moves);
            if (with < best)
            {
                best = with;
                depthOut[at] = depth;
                vectorsOut[at] = vectorsIn.Load(int3(there, 0));
                travelsOut[at] = 1;
            }
            break;
        }
}

// The inside of a shadow is too even to tell its motion. What lies between a moving object and a travelling edge below it travels, too.
[RootSignature(ROOT)]
[numthreads(8, 8, 1)]
void Fill(uint3 id : SV_DispatchThreadID)
{
    if (any(id.xy >= (uint2) size) || hasPrevious == 0) return;
    int2 at = id.xy;
    float ignored;
    float2 motion = Motion(at);
    if (travels.Load(int3(at, 0)) != 0 || dot(motion, motion) < 4 || !StandsStill(at, motion, ignored)) return;
    int pace = max((int) (size.y / 100), 1);
    bool edge = false;
    [loop] for (int down = 1; down <= Reach && !edge; down++)
        edge = travels.Load(int3(at + int2(0, down * pace), 0)) != 0;
    if (!edge) return;
    [loop] for (int up = 1; up <= Reach; up++)
    {
        int2 there = at - int2(0, up * pace);
        if (there.y < 0) return;
        if (StandsStill(there, Motion(there), ignored)) continue;
        depthOut[at] = depthIn.Load(int3(at, 0));
        vectorsOut[at] = vectorsIn.Load(int3(there, 0));
        return;
    }
}
