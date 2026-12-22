#if OPENGL
#define SV_POSITION POSITION
#define VS_SHADERMODEL vs_3_0
#define PS_SHADERMODEL ps_3_0
#else
#define VS_SHADERMODEL vs_4_0_level_9_1
#define PS_SHADERMODEL ps_4_0_level_9_1
#endif

float4x4 MatrixTransform;
float2 PixelSize;
float BlurTexels = 8;
float PremulTap = 0;

texture Texture;
sampler TextureSampler = sampler_state
{
    Texture = <Texture>;
    MinFilter = Point;
    MagFilter = Point;
    AddressU = Clamp;
    AddressV = Clamp;
};

texture MaskTexture;
sampler MaskSampler = sampler_state
{
    Texture = <MaskTexture>;
    MinFilter = Point;
    MagFilter = Point;
    AddressU = Clamp;
    AddressV = Clamp;
};

struct VSIn
{
    float4 Position : POSITION0;
    float4 Color : COLOR0;
    float2 Tex : TEXCOORD0;
};

struct VSOut
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR0;
    float2 Tex : TEXCOORD0;
};

VSOut VS(VSIn input)
{
    VSOut output = (VSOut)0;
    output.Position = mul(input.Position, MatrixTransform);
    output.Color = input.Color;
#if OPENGL
    output.Tex = float2(input.Tex.x, 1.0 - input.Tex.y);
#else
    output.Tex = input.Tex;
#endif
    return output;
}

float3 Desat(float3 color, float amount)
{
    float luma = dot(color, float3(0.30, 0.52, 0.18));
    return lerp(color, luma.xxx, amount);
}

float4 Blur(float2 uv, float radius)
{
    float2 px = PixelSize * radius;
    float4 color = tex2D(TextureSampler, uv) * 0.36;
    color += tex2D(TextureSampler, uv + float2(px.x, 0)) * 0.16;
    color += tex2D(TextureSampler, uv + float2(-px.x, 0)) * 0.16;
    color += tex2D(TextureSampler, uv + float2(0, px.y)) * 0.16;
    color += tex2D(TextureSampler, uv + float2(0, -px.y)) * 0.16;
    return color;
}

float4 PS(VSOut input) : COLOR
{
    float mask = tex2D(MaskSampler, input.Tex).r;
    float4 scene = tex2D(TextureSampler, input.Tex);
    if (mask < 0.30)
        return scene;

    if (mask < 0.50)
    {
        float3 color = lerp(scene.rgb, Blur(input.Tex, 2.0).rgb, 0.75);
        return float4(Desat(color, 0.40), 1);
    }

    if (mask < 0.70)
    {
        float3 color = Desat(Blur(input.Tex, 6.0).rgb, 0.80) * 0.75;
        return float4(color, 1);
    }

    if (mask < 0.90)
    {
        float luma = dot(scene.rgb, float3(0.30, 0.52, 0.18));
        float3 ink = lerp(float3(0.05, 0.05, 0.06), float3(0.16, 0.15, 0.14), saturate(luma * 1.4));
        return float4(ink, 1);
    }

    return float4(24.0 / 255.0, 22.0 / 255.0, 28.0 / 255.0, 1);
}

float4 SampleTap(float2 uv)
{
    float4 t = tex2D(TextureSampler, uv);
    return float4(lerp(t.rgb, t.rgb * t.a, PremulTap), t.a);
}

float4 Soft(float2 uv)
{
    float2 px = PixelSize * BlurTexels;
    float2 wide = px * 2;
    float4 acc = SampleTap(uv) * 0.20;
    acc += SampleTap(uv + float2(px.x, 0)) * 0.10;
    acc += SampleTap(uv + float2(-px.x, 0)) * 0.10;
    acc += SampleTap(uv + float2(0, px.y)) * 0.10;
    acc += SampleTap(uv + float2(0, -px.y)) * 0.10;
    acc += SampleTap(uv + float2(px.x, px.y)) * 0.05;
    acc += SampleTap(uv + float2(-px.x, px.y)) * 0.05;
    acc += SampleTap(uv + float2(px.x, -px.y)) * 0.05;
    acc += SampleTap(uv + float2(-px.x, -px.y)) * 0.05;
    acc += SampleTap(uv + float2(wide.x, 0)) * 0.05;
    acc += SampleTap(uv + float2(-wide.x, 0)) * 0.05;
    acc += SampleTap(uv + float2(0, wide.y)) * 0.05;
    acc += SampleTap(uv + float2(0, -wide.y)) * 0.05;
    return acc;
}

float4 PSBody(VSOut input) : COLOR
{
    return Soft(input.Tex);
}

float4 PSSprite(VSOut input) : COLOR
{
    return Soft(input.Tex) * input.Color;
}

technique Memory
{
    pass Pass0
    {
        VertexShader = compile VS_SHADERMODEL VS();
        PixelShader = compile PS_SHADERMODEL PS();
    }
}

technique Body
{
    pass Pass0
    {
        VertexShader = compile VS_SHADERMODEL VS();
        PixelShader = compile PS_SHADERMODEL PSBody();
    }
}

technique Sprite
{
    pass Pass0
    {
        VertexShader = compile VS_SHADERMODEL VS();
        PixelShader = compile PS_SHADERMODEL PSSprite();
    }
};
