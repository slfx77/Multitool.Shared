// SPDX-License-Identifier: 0BSD
//
// Palette light programs: the light, row-table, post and decode stages of classic software renderers, evaluated per
// vertex, per pixel or per instance from data in one ByteAddressBuffer arena (ScenePaletteLightGpuData). The arithmetic
// is ScenePaletteLightEvaluator's, term for term: integer kinds in int with floor division, QuadraticFalloff in precise
// float32 in the evaluator's order. Every row and arena address is clamped to its table or record, independently of
// validation, because a root SRV carries no bounds. No includes; one program, uniform branches on per-draw flags.
// Division and modulus run on unsigned magnitudes (the strict policy refuses signed ones) with the sign applied after,
// so every quotient keeps the evaluator's floor or truncation. int arithmetic wraps in 32 bits, which the evaluator
// reproduces. Every function returns once (the strict policy refuses a return after an early return).

#ifndef PL_INT0
#define PL_INT0 0
#endif
#ifndef PL_INT1
#define PL_INT1 0
#endif
#ifndef PL_POSITION
#define PL_POSITION 0
#endif

cbuffer DrawConstants : register(b0)
{
    row_major float4x4 ViewProjection;
    float4 EngineX;
    float4 EngineY;
    float4 EngineZ;
    float3 EyeWorld;
    uint DrawFlags;
    float3 ForwardWorld;
    uint StateIndex;
    float3 EyeEngine;
    uint MaterialOffset;
    uint FaceTableOffset;
    uint PlacementFaceOffset;
    uint PlacementLightOffset;
    uint InstanceWord;
    int InstanceRow;
    int InstanceLevel;
    uint InstanceFlags;
    uint CaptureWidth;
};

ByteAddressBuffer Arena : register(t0);
RWByteAddressBuffer Capture : register(u0);

static const uint NoneWord = 0xFFFFFFFFu;
static const float IntegerBound = 16777215.0;

struct VertexInput
{
    float3 Position : POSITION;
    float2 Uv : TEXCOORD0;
#if PL_INT0
    int4 Int0 : PALINT0;
#endif
#if PL_INT1
    int4 Int1 : PALINT1;
#endif
#if PL_POSITION
    float3 MeshPosition : PALPOS0;
#endif
};

struct PixelInput
{
    float4 Position : SV_Position;
    centroid float2 Uv : TEXCOORD0;
    centroid float3 Engine : TEXCOORD1;
    centroid float Depth : TEXCOORD2;
    centroid float LightPerspective : TEXCOORD3;
    noperspective centroid float LightLinear : TEXCOORD4;
    centroid float3 MeshPosition : TEXCOORD5;
};

uint Word(uint offset)
{
    return Arena.Load(offset);
}

int SWord(uint offset)
{
    return asint(Arena.Load(offset));
}

uint ByteAt(uint offset)
{
    return (Arena.Load(offset & ~3u) >> ((offset & 3u) * 8u)) & 0xFFu;
}

uint HalfAt(uint offset)
{
    return (Arena.Load(offset & ~3u) >> ((offset & 2u) * 8u)) & 0xFFFFu;
}

int FloorBounded(float value)
{
    return (int)clamp(floor(value), -IntegerBound, IntegerBound);
}

// |value| as an unsigned magnitude; the most negative int gives 2^31.
uint Magnitude(int value)
{
    return value < 0 ? 0u - asuint(value) : asuint(value);
}

// floor(numerator / denominator) for a nonzero denominator: the unsigned quotient of the magnitudes, negated and moved
// one down when the signs differ and the division is inexact.
int FloorDivide(int numerator, int denominator)
{
    uint n = Magnitude(numerator);
    uint d = Magnitude(denominator);
    uint quotient = n / d;
    uint remainder = n - quotient * d;
    int result = asint(quotient);
    if ((numerator < 0) != (denominator < 0)) result = -asint(quotient) - (remainder != 0u ? 1 : 0);
    return result;
}

// value / divisor truncated toward zero (C#'s integer division), for a positive divisor.
int TruncateDivide(int value, uint divisor)
{
    uint quotient = Magnitude(value) / divisor;
    return value < 0 ? -asint(quotient) : asint(quotient);
}

// The floor modulus of x by a positive period, in [0, period).
int WrapModulo(int x, int period)
{
    uint p = asuint(period);
    uint m = Magnitude(x) - (Magnitude(x) / p) * p;
    int result = asint(m);
    if (x < 0 && m != 0u) result = period - asint(m);
    return result;
}

int Octagonal(int a, int b)
{
    uint ua = Magnitude(a);
    uint ub = Magnitude(b);
    return asint(max(ua, ub) + min(ua, ub) / 4u);
}

float AxisOf(float3 value, uint axis)
{
    return axis == 0u ? value.x : (axis == 1u ? value.y : value.z);
}

float3 ToEngine(float3 world)
{
    float4 p = float4(world, 1.0);
    return float3(dot(p, EngineX), dot(p, EngineY), dot(p, EngineZ));
}

// Header word helpers.
uint StateCount() { return Word(4u); }
uint ScalarSlots() { return Word(8u); }
uint TableSlots() { return Word(12u); }
uint SetSlots() { return Word(16u); }
uint PaletteSlots() { return Word(20u); }

int Scalar(uint slot)
{
    uint state = min(StateIndex, StateCount() - 1u);
    return SWord(Word(24u) + (state * ScalarSlots() + min(slot, ScalarSlots() - 1u)) * 4u);
}

uint TableRecord(uint slot)
{
    uint state = min(StateIndex, StateCount() - 1u);
    return Word(28u) + (state * TableSlots() + min(slot, TableSlots() - 1u)) * 16u;
}

uint SetRecord(uint slot)
{
    uint state = min(StateIndex, StateCount() - 1u);
    return Word(32u) + (state * SetSlots() + min(slot, SetSlots() - 1u)) * 16u;
}

uint PaletteOffset(uint slot)
{
    uint state = min(StateIndex, StateCount() - 1u);
    return Word(Word(36u) + (state * PaletteSlots() + min(slot, PaletteSlots() - 1u)) * 4u);
}

// Per-stage inputs.
struct Inputs
{
    uint Triangle;
    int4 Int0;
    int4 Int1;
    float3 MeshPosition;
};

int FaceValue(uint table, uint slot, uint component, uint primitiveId)
{
    int value = 0;
    if (table != NoneWord)
    {
        uint count = Word(table);
        uint record = table + 4u + min(slot, count - 1u) * 8u;
        uint components = max(Word(record + 4u), 1u);
        value = SWord(Word(record) + (primitiveId * components + min(component, components - 1u)) * 4u);
    }

    return value;
}

int Component4(int4 value, uint component)
{
    return component == 0u ? value.x : (component == 1u ? value.y : (component == 2u ? value.z : value.w));
}

int ReadReference(uint reference, uint offset, Inputs inputs)
{
    uint kind = reference >> 24;
    uint slot = (reference >> 8) & 0xFFFFu;
    uint component = (reference & 0xFFu) + offset;
    int value = 0;
    if (kind == 2u) value = FaceValue(FaceTableOffset, slot, component, inputs.Triangle);
    else if (kind == 3u) value = FaceValue(PlacementFaceOffset, slot, component, inputs.Triangle);
    else if (kind == 4u) value = Component4(slot == 0u ? inputs.Int0 : inputs.Int1, component);
    return value;
}

int ReadValue(uint at, Inputs inputs)
{
    uint kind = Word(at);
    uint payload = Word(at + 4u);
    int value = 0;
    if (kind == 0u) value = asint(payload);
    else if (kind == 1u) value = Scalar(payload);
    else if (kind != 0xFFu) value = ReadReference((kind << 24) | payload, 0u, inputs);
    return value;
}

// Light records: 8 words. Eye-attached lights sit at the engine eye plus their offset.
float3 LightPosition(uint light)
{
    float3 position = asfloat(uint3(Word(light), Word(light + 4u), Word(light + 8u)));
    return Word(light + 28u) == 1u ? EyeEngine + position : position;
}

bool InEyeRange(float3 position, int range)
{
    bool inside = true;
    if (range >= 0)
    {
        int d = Octagonal(FloorBounded(position.x) - FloorBounded(EyeEngine.x),
            FloorBounded(position.z) - FloorBounded(EyeEngine.z));
        inside = d < range;
    }

    return inside;
}

int StepRow(uint term, float3 at3, Inputs inputs)
{
    int threshold = ReadValue(term + 12u, inputs);
    int unlit = ReadValue(term + 20u, inputs);
    int penalty = ReadValue(term + 28u, inputs);
    uint bits = Word(term + 8u);
    uint firstAxis = bits & 3u;
    uint secondAxis = (bits >> 2) & 3u;
    int side = -1;
    int plane = 0;
    uint inner = Word(term + 92u);
    if (inner != NoneWord)
    {
        side = ReadReference(inner, 0u, inputs);
        plane = ReadReference(inner, 1u, inputs);
    }

    int first = FloorBounded(AxisOf(at3, firstAxis));
    int second = FloorBounded(AxisOf(at3, secondAxis));
    uint setSlot = Word(term + 4u);
    uint setRecord = SetRecord(setSlot);
    uint lights = Word(setRecord);
    uint count = lights == NoneWord ? 0u : Word(setRecord + 4u);
    int range = SWord(setRecord + 8u);
    bool found = false;
    int minimum = 0;
    for (uint index = 0u; index < count; index++)
    {
        uint light = lights + index * 32u;
        float3 position = LightPosition(light);
        if (!InEyeRange(position, range)) continue;
        int lightFirst = FloorBounded(AxisOf(position, firstAxis));
        int lightSecond = FloorBounded(AxisOf(position, secondAxis));
        int d = Octagonal(lightFirst - first, lightSecond - second);
        int r = SWord(light + 12u);
        int h = TruncateDivide(r, 2u);
        if (d > r) continue;
        uint step = max(1u, h > 0 ? asuint(h) / 13u : 0u);
        int v = d < h ? 0 : 1 + asint(asuint(d - h) / step);
        if (v >= threshold) continue;
        bool isInner = (side == 0 && lightSecond >= plane) || (side == 1 && lightFirst < plane) ||
                       (side == 2 && lightSecond < plane) || (side == 3 && lightFirst >= plane);
        if (isInner)
        {
            v += penalty;
            if (v >= threshold) v = unlit;
        }

        minimum = found ? min(minimum, v) : v;
        found = true;
    }

    return found && minimum < threshold ? minimum : unlit;
}

int RampRow(uint term, float3 at3, Inputs inputs)
{
    int m = ReadValue(term + 36u, inputs);
    int cap = ReadValue(term + 44u, inputs);
    int scale = ReadValue(term + 52u, inputs);
    uint bits = Word(term + 8u);
    uint firstAxis = bits & 3u;
    uint secondAxis = (bits >> 2) & 3u;
    int first = FloorBounded(AxisOf(at3, firstAxis));
    int second = FloorBounded(AxisOf(at3, secondAxis));
    uint setRecord = SetRecord(Word(term + 4u));
    uint lights = Word(setRecord);
    uint count = lights == NoneWord ? 0u : Word(setRecord + 4u);
    int range = SWord(setRecord + 8u);
    for (uint index = 0u; index < count; index++)
    {
        uint light = lights + index * 32u;
        float3 position = LightPosition(light);
        if (!InEyeRange(position, range)) continue;
        int d = Octagonal(FloorBounded(AxisOf(position, firstAxis)) - first,
            FloorBounded(AxisOf(position, secondAxis)) - second);
        int r = SWord(light + 12u);
        int h = TruncateDivide(r, 2u);
        if (h == 0) continue;
        if (d < h)
        {
            m = 0;
            break;
        }

        if (d < r) m = min(m, FloorDivide(scale * (d - h), h));
    }

    return min(m, cap);
}

// QuadraticFalloff over the registered ordinals, which name the set's (or placement's) stored lights.
int QuadraticRegistered(uint term, int light, float3 at, Inputs inputs, uint lights, uint available, int range,
    bool placementFrame, bool less, bool sumThenTruncate, uint permutationCount, bool hasMaximum, int maximum)
{
    uint registration = Word(term + 96u);
    uint registered = Word(term + 100u);
    uint visited[5] = { 0u, 0u, 0u, 0u, 0u };
    float squared[5] = { 0.0, 0.0, 0.0, 0.0, 0.0 };
    uint count = 0u;
    for (uint component = 0u; component < min(registered, 5u); component++)
    {
        int ordinal = ReadReference(registration, component, inputs);
        if (ordinal < 0) break;
        // An ordinal indexes the stored list; the eye range then applies to the light it names.
        if ((uint)ordinal < available &&
            (placementFrame || InEyeRange(LightPosition(lights + (uint)ordinal * 32u), range)))
        {
            visited[count] = lights + (uint)ordinal * 32u;
            count++;
        }
    }

    precise float sum = 0.0;
    int running = light;
    for (uint index = 0u; index < count; index++)
    {
        float3 position = LightPosition(visited[index]);
        precise float dx = position.x - at.x;
        precise float dy = position.y - at.y;
        precise float dz = position.z - at.z;
        precise float xy = dx * dx + dy * dy;
        squared[index] = xy + dz * dz;
    }

    bool permute = permutationCount == count && count > 0u;
    for (uint index2 = 0u; index2 < count; index2++)
    {
        uint lamp = visited[index2];
        uint source = permute ? Word(term + 108u + index2 * 4u) : index2;
        precise float d2 = squared[min(source, 4u)];
        precise float r2 = asfloat(Word(lamp + 16u));
        bool inside = less ? d2 < r2 : d2 <= r2;
        if (!inside) continue;
        precise float falloff = asfloat(Word(lamp + 24u)) * d2;
        precise float contribution = asfloat(Word(lamp + 20u)) - falloff;
        if (sumThenTruncate)
        {
            sum = contribution + sum;
            continue;
        }

        running += (int)contribution;
        if (hasMaximum && running > maximum) running = maximum;
    }

    return sumThenTruncate ? light + (int)sum : running;
}

// QuadraticFalloff over every light of the source, in order.
int QuadraticAll(uint term, int light, float3 at, uint lights, uint available, int range, bool placementFrame,
    bool less, bool sumThenTruncate, uint permutationCount, bool hasMaximum, int maximum)
{
    precise float sum = 0.0;
    int running = light;
    // A permutation applies only when exactly that many lights are visited, so it is evaluated over at most five
    // lights here as well.
    uint seen = 0u;
    uint ordered[5] = { 0u, 0u, 0u, 0u, 0u };
    for (uint index3 = 0u; index3 < available; index3++)
    {
        uint lamp = lights + index3 * 32u;
        float3 position = LightPosition(lamp);
        if (!placementFrame && !InEyeRange(position, range)) continue;
        if (seen < 5u) ordered[seen] = lamp;
        seen++;
    }

    bool permuteAll = permutationCount == seen && seen > 0u && seen <= 5u;
    uint visitedCount = 0u;
    for (uint index4 = 0u; index4 < available; index4++)
    {
        uint lamp = lights + index4 * 32u;
        float3 position = LightPosition(lamp);
        if (!placementFrame && !InEyeRange(position, range)) continue;
        uint other = lamp;
        if (permuteAll) other = ordered[min(Word(term + 108u + visitedCount * 4u), 4u)];
        visitedCount++;
        float3 otherPosition = LightPosition(other);
        precise float dx = otherPosition.x - at.x;
        precise float dy = otherPosition.y - at.y;
        precise float dz = otherPosition.z - at.z;
        precise float xy = dx * dx + dy * dy;
        precise float d2 = xy + dz * dz;
        precise float r2 = asfloat(Word(lamp + 16u));
        bool inside = less ? d2 < r2 : d2 <= r2;
        if (!inside) continue;
        precise float falloff = asfloat(Word(lamp + 24u)) * d2;
        precise float contribution = asfloat(Word(lamp + 20u)) - falloff;
        if (sumThenTruncate)
        {
            sum = contribution + sum;
            continue;
        }

        running += (int)contribution;
        if (hasMaximum && running > maximum) running = maximum;
    }

    return sumThenTruncate ? light + (int)sum : running;
}

int Quadratic(uint term, int light, int baseValue, float3 at3, Inputs inputs, uint flags)
{
    uint skip = Word(term + 60u);
    int result = light;
    if (skip == 0xFFu || baseValue < ReadValue(term + 60u, inputs))
    {
        uint bits = Word(term + 8u);
        bool placementFrame = ((bits >> 4) & 1u) != 0u;
        bool less = ((bits >> 5) & 1u) != 0u;
        bool sumThenTruncate = ((bits >> 6) & 3u) == 0u;
        uint permutationCount = (bits >> 8) & 7u;
        uint lights;
        uint available;
        int range = -1;
        float3 at = at3;
        if (placementFrame)
        {
            lights = PlacementLightOffset == NoneWord ? NoneWord : PlacementLightOffset + 4u;
            available = PlacementLightOffset == NoneWord ? 0u : Word(PlacementLightOffset);
            at = inputs.MeshPosition;
        }
        else
        {
            uint setRecord = SetRecord(Word(term + 4u));
            lights = Word(setRecord);
            available = lights == NoneWord ? 0u : Word(setRecord + 4u);
            range = SWord(setRecord + 8u);
        }

        bool hasMaximum = ((flags >> 18) & 1u) != 0u;
        int maximum = SWord(MaterialOffset + 40u);
        result = Word(term + 96u) != NoneWord
            ? QuadraticRegistered(term, light, at, inputs, lights, available, range, placementFrame, less,
                sumThenTruncate, permutationCount, hasMaximum, maximum)
            : QuadraticAll(term, light, at, lights, available, range, placementFrame, less, sumThenTruncate,
                permutationCount, hasMaximum, maximum);
    }

    return result;
}

int GridBonus(uint term, Inputs inputs)
{
    int size = ReadValue(term + 84u, inputs);
    uint bits = Word(term + 8u);
    uint firstAxis = bits & 3u;
    uint secondAxis = (bits >> 2) & 3u;
    uint bonusCount = (bits >> 12) & 15u;
    int cameraFirst = FloorDivide(FloorBounded(AxisOf(EyeEngine, firstAxis)), max(size, 1));
    int cameraSecond = FloorDivide(FloorBounded(AxisOf(EyeEngine, secondAxis)), max(size, 1));
    uint cell = Word(term + 104u);
    int cellFirst = ReadReference(cell, 0u, inputs);
    int cellSecond = ReadReference(cell, 1u, inputs);
    int cellDistance = max(abs(cellFirst - cameraFirst), abs(cellSecond - cameraSecond));
    return cellDistance < (int)bonusCount ? SWord(term + 128u + (uint)cellDistance * 4u) : 0;
}

// The light value: base, terms, the one clamp.
int Light(float3 at3, float depth, Inputs inputs)
{
    uint material = MaterialOffset;
    uint flags = Word(material);
    uint baseCount = (flags >> 24) & 3u;
    uint termCount = (flags >> 26) & 7u;
    int sum = 0;
    for (uint index = 0u; index < baseCount; index++)
    {
        uint at = material + 52u + index * 12u;
        sum += ReadValue(at, inputs) << Word(at + 8u);
    }

    if (((flags >> 16) & 1u) != 0u) sum = min(sum, SWord(material + 32u));
    int light = sum;
    for (uint t = 0u; t < termCount; t++)
    {
        uint term = material + 160u + t * 160u;
        uint kind = Word(term);
        if (kind == 0u) light += StepRow(term, at3, inputs);
        else if (kind == 1u) light += RampRow(term, at3, inputs);
        else if (kind == 2u) light = Quadratic(term, light, sum, at3, inputs, flags);
        else if (kind == 3u)
        {
            int denominator = ReadValue(term + 76u, inputs);
            light -= FloorDivide(FloorBounded(depth) * ReadValue(term + 68u, inputs), denominator == 0 ? 1 : denominator);
        }
        else light += GridBonus(term, inputs);
    }

    if (((flags >> 17) & 1u) != 0u) light = max(light, SWord(material + 36u));
    if (((flags >> 18) & 1u) != 0u) light = min(light, SWord(material + 40u));
    return light;
}

int RowOf(int light, Inputs inputs)
{
    return (light >> Word(MaterialOffset + 12u)) + ReadValue(MaterialOffset + 44u, inputs);
}

uint TexelAt(float2 uv)
{
    uint material = MaterialOffset;
    uint flags = Word(material);
    uint info = Word(material + 16u);
    int width = max(SWord(info + 4u), 1);
    int height = max(SWord(info + 8u), 1);
    int x = FloorBounded(uv.x * (float)width);
    int y = FloorBounded(uv.y * (float)height);
    uint wrapU = (flags >> 20) & 3u;
    uint wrapV = (flags >> 22) & 3u;
    x = wrapU == 1u ? clamp(x, 0, width - 1) : WrapModulo(x, wrapU == 2u ? 2 * width : width);
    if (wrapU == 2u && x >= width) x = 2 * width - 1 - x;
    y = wrapV == 1u ? clamp(y, 0, height - 1) : WrapModulo(y, wrapV == 2u ? 2 * height : height);
    if (wrapV == 2u && y >= height) y = 2 * height - 1 - y;
    return ByteAt(Word(info) + (uint)(y * width + x));
}

uint CodeOf(uint texel, int row)
{
    uint material = MaterialOffset;
    uint flags = Word(material);
    uint code = texel;
    bool tabled = ((flags >> 6) & 1u) != 0u;
    bool raw = ((flags >> 5) & 1u) != 0u && row >= SWord(material + 8u);
    if (tabled && !raw)
    {
        uint table = TableRecord(Word(material + 20u));
        uint offset = Word(table);
        int rows = max(SWord(table + 4u), 1);
        uint columns = max(Word(table + 8u), 1u);
        uint layout = Word(table + 12u);
        uint clamped = (uint)clamp(row, 0, rows - 1);
        if ((layout & 15u) == 0u)
        {
            code = ByteAt(offset + clamped * 256u + (texel & 0xFFu));
        }
        else
        {
            uint column = min((texel & 0xFFu) >> ((layout >> 4) & 15u), columns - 1u);
            code = HalfAt(offset + (clamped * columns + column) * 2u);
        }
    }

    return code;
}

// The post's level (or pointer address); -1 when no post applies.
int PostLevel(float depth, Inputs inputs)
{
    uint material = MaterialOffset;
    uint flags = Word(material);
    int result = -1;
    if (((flags >> 7) & 1u) != 0u)
    {
        uint kind = (flags >> 8) & 3u;
        uint level = material + 88u;
        uint table = TableRecord(Word(material + 24u));
        if (kind == 0u)
        {
            int z = FloorBounded(depth);
            int start = ReadValue(level + 16u, inputs);
            if (z > start)
            {
                int address = ReadValue(level, inputs) - ReadValue(level + 8u, inputs) * (z - start);
                int tableLength = max(SWord(table + 4u), 1) * 256;
                result = ((flags >> 14) & 1u) == 0u ? clamp(address, 0, tableLength - 1)
                    : clamp(address, 0, tableLength - 256);
            }
        }
        else if (kind == 1u)
        {
            int start = ReadValue(level + 16u, inputs);
            int farDepth = ReadValue(level + 24u, inputs);
            if (start != -1 && start < farDepth && depth > (float)start)
            {
                if (depth >= (float)farDepth)
                {
                    result = 0;
                }
                else
                {
                    precise float k = 3840.0 / (float)(farDepth - start);
                    precise float scaled = k * ((float)start - depth);
                    int fog = (int)scaled + ReadValue(level + 32u, inputs);
                    result = (fog & ReadValue(level + 40u, inputs)) >> (uint)ReadValue(level + 48u, inputs);
                }
            }
        }
        else
        {
            int z2 = FloorBounded(depth);
            int scaled2 = (z2 * ReadValue(level + 64u, inputs)) >> (uint)ReadValue(level + 48u, inputs);
            result = clamp(scaled2, 0, ReadValue(level + 56u, inputs));
        }
    }

    return result;
}

uint ApplyPost(uint code, int level)
{
    uint material = MaterialOffset;
    uint flags = Word(material);
    uint result = code;
    if (((flags >> 7) & 1u) != 0u && level >= 0)
    {
        uint kind = (flags >> 8) & 3u;
        uint table = TableRecord(Word(material + 24u));
        uint offset = Word(table);
        int rows = max(SWord(table + 4u), 1);
        if (kind == 0u)
        {
            result = ((flags >> 14) & 1u) == 0u ? ByteAt(offset + ((uint)level >> 8) * 256u + (code & 0xFFu))
                : ByteAt(offset + (uint)level + (code & 0xFFu));
        }
        else if (kind == 1u)
        {
            uint f = (uint)clamp(level, 0, 31);
            uint red = Word(offset + (f * 32u + ((code >> 10) & 31u)) * 4u);
            uint green = Word(offset + 4096u + (f * 32u + ((code >> 5) & 31u)) * 4u);
            uint blue = Word(offset + 8192u + (f * 32u + (code & 31u)) * 4u);
            result = (red | green | blue) & 0xFFFFu;
        }
        else
        {
            result = HalfAt(offset + ((uint)clamp(level, 0, rows - 1) * 4096u + (code & 0xFFFu)) * 2u);
        }
    }

    return result;
}

uint3 Decode(uint code)
{
    uint material = MaterialOffset;
    uint kind = (Word(material) >> 12) & 3u;
    uint3 color;
    if (kind == 0u)
    {
        uint entry = Word(PaletteOffset(Word(material + 28u)) + (code & 0xFFu) * 4u);
        color = uint3(entry & 0xFFu, (entry >> 8) & 0xFFu, (entry >> 16) & 0xFFu);
    }
    else if (kind == 1u)
    {
        uint3 v = uint3((code >> 10) & 31u, (code >> 5) & 31u, code & 31u);
        color = (v << 3) | (v >> 2);
    }
    else
    {
        color = uint3((code >> 8) & 15u, (code >> 4) & 15u, code & 15u) * 17u;
    }

    return color;
}

float ToOutput(uint value)
{
    return (DrawFlags & 16u) != 0u ? (float)value / 255.0 : asfloat(Word(Word(40u) + value * 4u));
}

PixelInput VSPaletteLight(VertexInput input)
{
    PixelInput output;
    output.Position = mul(float4(input.Position, 1.0), ViewProjection);
    output.Uv = input.Uv;
    output.Engine = ToEngine(input.Position);
    output.Depth = dot(input.Position - EyeWorld, ForwardWorld) * asfloat(Word(44u));
    Inputs inputs;
    inputs.Triangle = 0u;
#if PL_INT0
    inputs.Int0 = input.Int0;
#else
    inputs.Int0 = int4(0, 0, 0, 0);
#endif
#if PL_INT1
    inputs.Int1 = input.Int1;
#else
    inputs.Int1 = int4(0, 0, 0, 0);
#endif
#if PL_POSITION
    inputs.MeshPosition = input.MeshPosition;
#else
    inputs.MeshPosition = float3(0.0, 0.0, 0.0);
#endif
    output.MeshPosition = inputs.MeshPosition;
    float light = 0.0;
    if ((DrawFlags & 1u) == 0u && (Word(MaterialOffset) & 3u) == 2u)
        light = (float)Light(output.Engine, output.Depth, inputs);
    output.LightPerspective = light;
    output.LightLinear = light;
    return output;
}

struct Shaded
{
    uint Texel;
    int Row;
    uint Code;
    float Light;
};

Shaded Evaluate(PixelInput input, uint primitiveId)
{
    Inputs inputs;
    inputs.Triangle = primitiveId;
    inputs.Int0 = int4(0, 0, 0, 0);
    inputs.Int1 = int4(0, 0, 0, 0);
    inputs.MeshPosition = input.MeshPosition;
    uint material = MaterialOffset;
    uint flags = Word(material);
    uint evaluation = flags & 3u;
    Shaded shaded;
    shaded.Texel = TexelAt(input.Uv);
    shaded.Light = 0.0;
    int row;
    if (evaluation == 1u && (InstanceFlags & 1u) != 0u)
    {
        row = InstanceRow;
    }
    else if (evaluation == 2u)
    {
        float interpolated = ((flags >> 2) & 1u) == 0u ? input.LightLinear : input.LightPerspective;
        shaded.Light = interpolated;
        row = RowOf((int)floor(interpolated), inputs);
    }
    else
    {
        int light = Light(input.Engine, input.Depth, inputs);
        shaded.Light = (float)light;
        row = RowOf(light, inputs);
    }

    shaded.Row = row;
    uint code = CodeOf(shaded.Texel, row);
    int level = -1;
    if (((flags >> 10) & 1u) != 0u)
        level = (InstanceFlags & 2u) != 0u ? InstanceLevel : -1;
    else
        level = PostLevel(input.Depth, inputs);
    shaded.Code = ApplyPost(code, level);
    return shaded;
}

float4 PSPaletteLight(PixelInput input, uint primitiveId : SV_PrimitiveID) : SV_Target
{
    uint flags = Word(MaterialOffset);
    Shaded shaded = Evaluate(input, primitiveId);
    if (((flags >> 4) & 1u) != 0u && shaded.Texel == Word(MaterialOffset + 4u)) discard;
    uint3 color = Decode(shaded.Code);
    if ((DrawFlags & 32u) != 0u && CaptureWidth != 0u)
    {
        uint slot = ((uint)input.Position.y * CaptureWidth + (uint)input.Position.x) * 32u;
        Capture.Store4(slot, asuint(float4(input.Engine, input.Depth)));
        Capture.Store4(slot + 16u, uint4(asuint(shaded.Light), shaded.Texel, asuint(shaded.Row), shaded.Code));
    }

    return float4(ToOutput(color.x), ToOutput(color.y), ToOutput(color.z), 1.0);
}

uint4 PSPaletteLightInspection(PixelInput input, uint primitiveId : SV_PrimitiveID, bool front : SV_IsFrontFace)
    : SV_Target
{
    uint faces = (DrawFlags >> 1) & 3u;
    if ((faces == 1u && !front) || (faces == 2u && front)) discard;
    uint flags = Word(MaterialOffset);
    if (((flags >> 4) & 1u) != 0u && TexelAt(input.Uv) == Word(MaterialOffset + 4u)) discard;
    uint depth = asuint(input.Position.z);
    return uint4(InstanceWord, primitiveId + 1u, depth, depth);
}
