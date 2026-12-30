// TC3 film scanout. GSState aligns the decoder sprite before upscaling.
// A source frame holds both fields. Keep even rows fixed across presents.
// Rebuild only combed lines, following diagonals where the two neighbouring
// rows agree better along an edge than straight across it.
float filmDistance(float3 a, float3 b)
{
    return dot(abs(a-b), float3(0.30f,0.55f,0.15f));
}

float4 ps_main0(PS_INPUT input) : SV_Target0
{
    const int scale = max(1, (int)round(ZrH.z / 448.0f));
    const int period = 2 * scale;
    const int gap = int(input.p.y) % period;
    const float4 src = Texture.SampleLevel(Sampler, input.t, 0);
    if (gap == 0) return src;
    // The game draws sharp captions in the matte after decoding. Some
    // tutorials use the entire frame so only bypass actual black bars.
    if (input.p.y < 67 * scale || input.p.y >= 381 * scale)
    {
        const float row = (input.p.y < 67 * scale ? 60.0f : 388.0f) / 448.0f;
        const float3 bars = Texture.SampleLevel(Sampler,float2(0.25f,row),0).rgb
                          + Texture.SampleLevel(Sampler,float2(0.50f,row),0).rgb
                          + Texture.SampleLevel(Sampler,float2(0.75f,row),0).rgb;
        if (max(bars.r,max(bars.g,bars.b)) < 0.01f) return src;
    }

    const float2 lineY = float2(0, scale * ZrH.y);
    const float2 top = input.t - float2(0, gap * ZrH.y);
    const float4 a = Texture.SampleLevel(Sampler, top - lineY, 0);
    const float4 b = Texture.SampleLevel(Sampler, top, 0);
    const float4 c = Texture.SampleLevel(Sampler, top + lineY, 0);
    const float4 d = Texture.SampleLevel(Sampler, top + 2 * lineY, 0);
    const float4 e = Texture.SampleLevel(Sampler, top + 3 * lineY, 0);
    // Keep an abrupt horizontal matte edge sharp.
    if ((max(a.r,max(a.g,a.b)) < 0.01f && max(b.r,max(b.g,b.b)) < 0.01f) ||
        (max(e.r,max(e.g,e.b)) < 0.01f && max(d.r,max(d.g,d.b)) < 0.01f))
        return src;
    const float3 mid = (c.rgb - b.rgb) * (c.rgb - d.rgb);
    const float3 upper = (b.rgb - a.rgb) * (b.rgb - c.rgb);
    const float3 lower = (d.rgb - c.rgb) * (d.rgb - e.rgb);
    const float3 comb = max(mid, max(upper, lower));
    const float weight = smoothstep(0.0003f, 0.003f, max(comb.r, max(comb.g, comb.b)));
    if (weight == 0) return src;

    const float2 dx = float2(1.0f/640.0f,0);
    const float4 bl = Texture.SampleLevel(Sampler, top - dx, 0);
    const float4 br = Texture.SampleLevel(Sampler, top + dx, 0);
    const float4 dl = Texture.SampleLevel(Sampler, top + 2 * lineY - dx, 0);
    const float4 dr = Texture.SampleLevel(Sampler, top + 2 * lineY + dx, 0);
    const float vertical = filmDistance(b.rgb,d.rgb);
    const float left = filmDistance(bl.rgb,dr.rgb);
    const float right = filmDistance(br.rgb,dl.rgb);
    const float4 diagonal = left < right ? (bl + dr)*0.5f : (br + dl)*0.5f;
    const float confidence = smoothstep(0.025f,0.14f,min(vertical,max(left,right))-min(left,right));
    const float4 middle = lerp((b+d)*0.5f,clamp(diagonal,min(b,d),max(b,d)),confidence);
    const float t = float(gap) / scale;
    const float4 filtered = t < 1 ? lerp(b,middle,t) : lerp(middle,d,t-1);
    return lerp(src, filtered, weight);
}
