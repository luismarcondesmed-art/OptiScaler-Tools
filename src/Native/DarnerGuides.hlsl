// Corrects what DLSS Enabler is told about a frame, so a driving car is not drawn a second time on the road beneath it.
// The interpolator inside DLSS Enabler (FSR's) compares a place's depth with the previous frame's as if the camera had not moved. Road that
// has just come out from under the car is then taken for the car, whose bumper and plate are painted on it. A car's shadow has a second problem:
// it lies on the road and has the road's motion, but travels with the car.
//   Depth:   what stands still gets its distance from the previous camera.
//   Vectors: where the picture contradicts the road's motion and agrees with that of a moving object nearby, the latter is used.
// The defect and both remedies were first described by Darner for its own FSR path (native/docs/PC_RENDER.md, GPL-3.0-or-later).
#define ROOT "RootConstants(num32BitConstants=24,b0),DescriptorTable(SRV(t0,numDescriptors=8),UAV(u0,numDescriptors=6)),StaticSampler(s0,filter=FILTER_MIN_MAG_LINEAR_MIP_POINT,addressU=TEXTURE_ADDRESS_CLAMP,addressV=TEXTURE_ADDRESS_CLAMP)"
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
Texture2D<uint> movers : register(t6);  // a moving point of each tile, packed; 0: none
Texture2D<uint> nearest : register(t7); // the nearest of them in each direction, side by side for each tile
RWTexture2D<float> depthOut : register(u0);
RWTexture2D<float2> vectorsOut : register(u1);
RWTexture2D<float> brightness : register(u2);
RWTexture2D<uint> travelsOut : register(u3); // 1: follows a moving object although it lies on something still
RWTexture2D<uint> moversOut : register(u4);
RWTexture2D<uint> nearestOut : register(u5);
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

// Whether the vector is what the camera's own movement gives. A game's vectors are not exact. With a narrow limit neighbouring pixels were judged
// differently, and the generator made dark dots of that; what really moves is far beyond this one.
bool StandsStill(int2 at, float2 motion, out float previousDepth)
{
    float2 uv = (at + 0.5) / size;
    float4 p = mul(float4(uv.x * 2 - 1, 1 - uv.y * 2, depthIn.Load(int3(at, 0)), 1), toPrevious);
    previousDepth = saturate(p.z / p.w);
    float2 expected = (float2(p.x, -p.y) / p.w * 0.5 + 0.5 - uv) * size;
    return p.w > 0 && distance(expected, motion) < 2 + 0.2 * length(expected);
}

// Difference between the surroundings now and in the previous picture. x: relative, so that it also works at night. y: of the pattern alone, each
// picture by its own average. A lamp that flickers changes x wherever its light falls, whatever moves there, but not y.
float2 Mismatch(int2 at, float2 motion)
{
    uint w, h;
    before.GetDimensions(w, h);
    float difference = 0, sumA = 0.002, sumB = 0.002;
    float a[9], b[9];
    uint n = 0;
    [unroll] for (int y = -1; y <= 1; y++)
        [unroll] for (int x = -1; x <= 1; x++)
        {
            int2 p = clamp(at + int2(x, y) * 2, 0, (int2) size - 1);
            a[n] = now.Load(int3(p, 0));
            b[n] = before.SampleLevel(linearClamp, clamp(p + 0.5 + motion, 0.5, size - 0.5) / float2(w, h), 0);
            difference += abs(a[n] - b[n]);
            sumA += a[n];
            sumB += b[n];
            n++;
        }
    float pattern = 0;
    [unroll] for (n = 0; n < 9; n++) pattern += abs(a[n] / sumA - b[n] / sumB);
    return float2(difference / (sumA + sumB), pattern * 0.5);
}

// What leaves the picture has no vector in the next one, so the generator treats a strip along the edges in its own way. With the corrected depth the
// strip's inner border became visible, like a pane laid around the picture. There the depth stays as it is; no car is ever hidden behind the edge.
bool Leaves(int2 at, float2 motion)
{
    float2 next = at + 0.5 - motion * 1.5;
    return any(next < 0) || any(next >= size);
}

// Whether something that moves by itself hid this place in the previous picture. It moves little on the screen, so its present place is used.
bool WasHidden(int2 at, float2 motion)
{
    int2 then = (int2) (at + 0.5 + motion);
    float ignored;
    return all(then >= 0) && all(then < (int2) size) && !StandsStill(then, Motion(then), ignored);
}

static const uint Tile = 16, Directions = 6;

// Moving objects are looked for once per tile. With a ray-traced picture's noise nearly every pixel contradicts its motion, and a search of its own
// for each cost more than a millisecond.
[RootSignature(ROOT)]
[numthreads(8, 8, 1)]
void Movers(uint3 id : SV_DispatchThreadID)
{
    uint found = 0, moving = 0;
    [loop] for (int i = 0; i < 16; i++)
    {
        int2 at = id.xy * Tile + int2(i & 3, i >> 2) * 4 + 2;
        float ignored;
        if (all(at < (int2) size) && !StandsStill(at, Motion(at), ignored))
        {
            found = (at.y << 16 | at.x) + 1;
            moving++;
        }
    }
    moversOut[id.xy] = moving >= 3 ? found : 0; // a single one is an error in the vectors
}

[RootSignature(ROOT)]
[numthreads(8, 8, 1)]
void Nearest(uint3 id : SV_DispatchThreadID)
{
    static const int2 directions[Directions] = { int2(0, -1), int2(-1, -1), int2(1, -1), int2(-1, 0), int2(1, 0), int2(0, 1) };
    int2 tiles = ((uint2) size + Tile - 1) / Tile;
    int reach = (uint) (size.y * 0.3) / Tile + 1; // up to 0.3 of the picture's height
    for (uint d = 0; d < Directions; d++)
    {
        uint found = 0;
        [loop] for (int i = d == 0 ? 0 : 1; i <= reach && found == 0; i++)
        {
            int2 there = (int2) id.xy + directions[d] * i;
            if (any(there < 0) || any(there >= tiles)) break;
            found = movers.Load(int3(there, 0));
        }
        nearestOut[int2(id.x * Directions + d, id.y)] = found;
    }
}

int2 Point(uint packed) { return int2((packed - 1) & 0xffff, (packed - 1) >> 16); }
uint NearestMover(int2 at, int direction) { uint2 tile = (uint2) at / Tile; return nearest.Load(int3(tile.x * Directions + direction, tile.y, 0)); }

[RootSignature(ROOT)]
[numthreads(8, 8, 1)]
void Correct(uint3 id : SV_DispatchThreadID)
{
    if (any(id.xy >= (uint2) size)) return;
    int2 at = id.xy;
    float depth = depthIn.Load(int3(at, 0)), previousDepth;
    float2 vector_ = vectorsIn.Load(int3(at, 0)), motion = vector_ * toPixels;
    bool still = StandsStill(at, motion, previousDepth);
    float depthThen = still && !Leaves(at, motion) && NearestMover(at, 0) != 0 ? previousDepth : depth;
    uint travelling = 0;
    [branch] if (still && hasPrevious != 0 && dot(motion, motion) >= 4)
    {
        float best = -1, ownPattern = 0;
        float2 tried = 1e9;
        [loop] for (uint d = 0; d < Directions; d++)
        {
            uint packed = NearestMover(at, d);
            if (packed == 0) continue;
            float2 its = vectorsIn.Load(int3(Point(packed), 0)), moves = its * toPixels;
            if (distance(moves, tried) < 0.5) continue; // the same object once more
            tried = moves;
            if (best < 0)
            {
                float2 own = Mismatch(at, motion);
                if (own.x < 0.03 || own.y < 0.02) break;
                // A place that has just come into view differs from the previous picture whatever it does, so that proves little.
                bool hidden = WasHidden(at, motion);
                if (hidden && (NearestMover(at, 3) != 0 || NearestMover(at, 4) != 0)) break; // beside the object, not beneath it
                best = own.x * (hidden ? 0.2 : 0.45);
                ownPattern = own.y * (hidden ? 0.3 : 0.7);
            }
            float2 with = Mismatch(at, moves);
            if (with.x < best && with.y < ownPattern)
            {
                best = with.x;
                depthThen = depth;
                vector_ = its;
                travelling = 1;
            }
        }
    }
    depthOut[at] = depthThen;
    vectorsOut[at] = vector_;
    travelsOut[at] = travelling;
}

// How many of the 25 places around it travel. The picture's noise and flickering lights make single pixels seem to.
uint Travelling(int2 at)
{
    uint n = 0;
    [unroll] for (int y = -2; y <= 2; y++)
        [unroll] for (int x = -2; x <= 2; x++) n += travels.Load(int3(at + int2(x, y), 0));
    return n;
}
static const uint Enough = 15;

// The shadow of a car is wide. Where sunlight meets the shade of a tree, only narrow patches seem to travel; they drew stripes down the road.
bool Wide(int2 at)
{
    static const float slopes[4] = { 0, -0.45, 0.45, 1 }; // its edge is slanted when the car is seen from the side
    int apart = max((int) (size.y / 100), 1) * 2;
    bool wide = false;
    [loop] for (uint s = 0; s < 4 && !wide; s++)
    {
        uint n = 0;
        [unroll] for (int x = -4; x <= 4; x++) n += travels.Load(int3(at + int2(x * apart, x * apart * slopes[s]), 0));
        wide = n >= 6;
    }
    return wide;
}

// The neighbours decide together. The inside of a shadow is too even to tell its motion: what lies between a moving object and a travelling edge
// below it travels, too.
[RootSignature(ROOT)]
[numthreads(8, 8, 1)]
void Fill(uint3 id : SV_DispatchThreadID)
{
    if (any(id.xy >= (uint2) size) || hasPrevious == 0) return;
    int2 at = id.xy;
    uint above = NearestMover(at, 0);
    bool travelling = travels.Load(int3(at, 0)) != 0;
    if (travelling && Travelling(at) >= Enough && Wide(at)) return;
    float previousDepth;
    float2 motion = Motion(at);
    if (travelling)
    {
        StandsStill(at, motion, previousDepth);
        depthOut[at] = Leaves(at, motion) ? depthIn.Load(int3(at, 0)) : previousDepth;
        vectorsOut[at] = vectorsIn.Load(int3(at, 0));
    }
    if (above == 0 || dot(motion, motion) < 4 || !StandsStill(at, motion, previousDepth)) return;
    // A tile at the object's side holds some of it, too. Only what is straight below it counts.
    int2 over = int2(at.x, Point(above).y), higher = int2(at.x, max(over.y - (int) Tile, 0));
    if (StandsStill(over, Motion(over), previousDepth) && StandsStill(higher, Motion(higher), previousDepth)) return;
    int pace = max((int) (size.y / 100), 1);
    [loop] for (int down = 1; down <= 30; down++)
        if (travels.Load(int3(at + int2(0, down * pace), 0)) != 0 && Travelling(at + int2(0, down * pace)) >= Enough && Wide(at + int2(0, down * pace)))
        {
            depthOut[at] = depthIn.Load(int3(at, 0));
            vectorsOut[at] = vectorsIn.Load(int3(Point(above), 0));
            return;
        }
}
