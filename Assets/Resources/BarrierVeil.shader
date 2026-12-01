// The paper strip of a barrier that holds Dudu (CrayonBarrierLook): it breathes at its edges,
// soft bands of light run down it, and small glints drift down and twinkle. Its colour and
// fade come from the vertex colour (SpriteRenderer.color); _Size is the strip in metres so the
// pattern keeps its scale on any wall, _Flash brightens it when Dudu walks into it.
Shader "DrawAndGo/BarrierVeil"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Size ("Size in metres (x, y)", Vector) = (0.6, 6, 0, 0)
        _Flash ("Flash", Float) = 0
        _Seed ("Seed", Float) = 0
        _FlowSpeed ("Flow speed (m/s)", Float) = 0.55
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "BarrierVeil"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _Size;
                float _Flash;
                float _Seed;
                float _FlowSpeed;
            CBUFFER_END

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y;
                float2 size = max(_Size.xy, float2(0.01, 0.01));
                float2 m = input.uv * size;            // metres from the bottom left
                float across = input.uv.x - 0.5;       // -0.5 .. 0.5

                // Edges that breathe in and out, unevenly up the strip.
                float wobble = sin(m.y * 2.3 + t * 1.6 + _Seed) * 0.035 + sin(m.y * 5.7 - t * 2.4 + _Seed * 1.7) * 0.014;
                float halfWidth = 0.47 + wobble / size.x;
                float edge = 1.0 - smoothstep(halfWidth - 0.2, halfWidth, abs(across));

                // Soft bands of light running down, two speeds over each other.
                float flowA = sin((m.y + t * _FlowSpeed) * 2.2 + across * 1.6 + _Seed) * 0.5 + 0.5;
                float flowB = sin((m.y + t * _FlowSpeed * 0.6) * 5.1 - across * 2.5 + _Seed * 3.1) * 0.5 + 0.5;
                float light = lerp(0.72, 1.32, flowA * 0.7 + flowB * 0.3);
                float middle = 1.0 - 0.35 * smoothstep(0.0, 0.5, abs(across));

                // Small glints drifting down and twinkling, one in a few cells.
                float2 grid = float2(m.x * 6.0, (m.y + t * _FlowSpeed * 0.8) * 4.0);
                float2 cell = floor(grid);
                float2 inCell = frac(grid) - 0.5;
                float pick = Hash(cell + _Seed);
                float twinkle = pow(saturate(sin(t * 2.6 + pick * 37.0)), 8.0) * step(0.62, pick);
                float glint = twinkle * saturate(1.0 - length(inCell * float2(1.0, 1.3)) * 2.6);

                float3 rgb = input.color.rgb * light * middle + glint * 0.9 + _Flash * 0.35;
                float alpha = input.color.a * edge * (0.7 + 0.3 * flowA) * (1.0 + _Flash * 0.9) + glint * 0.7 * edge * input.color.a;
                return half4(rgb, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
