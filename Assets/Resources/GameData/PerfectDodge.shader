Shader "Hidden/AstralEchoes/PerfectDodge"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "PlayerMask"
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex MaskVertex
            #pragma fragment MaskFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 MaskVertex(float3 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS);
            }
            half4 MaskFragment() : SV_Target { return 1; }
            ENDHLSL
        }
        Pass
        {
            Name "TimeBreak"
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            TEXTURE2D_X(_DodgePlayerMask);
            float4 _Dodge;
            float _Palette;

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                half4 src = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                float player = SAMPLE_TEXTURE2D_X(_DodgePlayerMask, sampler_LinearClamp, uv).r;
                float t = _Dodge.z;
                float weight = smoothstep(0, .075, t) * smoothstep(0, .25, _Dodge.w);
                float2 center = _Dodge.xy;
                #if UNITY_UV_STARTS_AT_TOP
                    center.y = 1-center.y;
                #endif
                float2 aspect = float2(_ScreenParams.x/_ScreenParams.y,1);
                float dist = length((uv-center)*aspect);
                float wave = abs(dist - t * 1.92);
                float ring = (1-smoothstep(.001,.009,wave)) + .36*(1-smoothstep(.01,.066,wave));
                ring *= 1-smoothstep(.12,.61,t);
                float2 p = 2*uv-1;
                float edge = max(abs(p.x),abs(p.y));
                float angle = atan2(p.y,p.x);
                float pulse = sin(5*angle + t*3 + 8*edge);
                float glow = smoothstep(.61,1.07,edge)*(.63+.22*pulse);
                float strand = abs(edge-.964+.016*sin(7*angle+t*3)+.013*pulse);
                glow += .54*(1-smoothstep(.001,.005,strand)) * smoothstep(-.3,.86,pulse);
                float3 tint = float3(1,.21,.54);
                float3 grade = 1;
                if (_Palette > 2.5) { tint=float3(.12,.83,1); grade=float3(.4,.88,1.32); }
                else if (_Palette > 1.5) { tint=float3(1,.43,.69); grade=float3(1.45,.66,.96); }
                else if (_Palette > .5) { tint=float3(.49,.19,1); grade=float3(.58,.46,1.53); }
                float luma = dot(src.rgb,float3(.2126,.7152,.0722));
                float3 world = _Palette < .5 ? luma*.82 : lerp(luma.xxx,src.rgb,.42)*grade;
                float3 rgb = lerp(world,src.rgb,player);
                rgb += (tint*.48+.047)*glow + ring*(tint*.54+.165);
                return half4(lerp(src.rgb,rgb,weight),src.a);
            }
            ENDHLSL
        }
    }
}
