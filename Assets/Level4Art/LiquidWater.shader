// Liquid look for the merged water render (replaces the look of MetaballWater.shader, same setup).
// Use it on the material in MetaballWater's "Water Material" field.
//   - Translucent body, so the background shows through the water
//   - Lighter near the surface, deeper blue further down
//   - Bright line along the top surface, light (not dark) rim
//   - Bubbles drifting up inside deeper water (procedural: no texture needed)
//   - Contaminated water: drops tinted pink/purple/red are drawn in the "Contaminated Water" colours
// Works in URP (it is a UI shader drawn on MetaballWater's full-screen image).
Shader "UI/LiquidWater"
{
    Properties
    {
        [PerRendererData] _MainTex ("Water Render", 2D) = "black" {}

        [Header(Shape)]
        _Cutoff ("Cutoff (blob size)", Range(0.05, 1.5)) = 0.4
        _Softness ("Edge Softness", Range(0.001, 0.2)) = 0.05
        _MergePixels ("Merge Radius (px) - blends nearby drops", Range(0, 16)) = 5

        [Header(Body)]
        _WaterColor ("Shallow Color (alpha = see-through)", Color) = (0.24, 0.66, 0.97, 0.72)
        _DeepColor ("Deep Color (alpha = see-through)", Color) = (0.07, 0.36, 0.82, 0.88)
        _DepthPixels ("Depth To Full Deep (px)", Range(4, 80)) = 28
        _DropColorAmount ("Use Drop Colors (foam)", Range(0, 1)) = 0

        [Header(Edges)]
        _RimColor ("Rim Color", Color) = (0.62, 0.88, 1, 1)
        _RimWidth ("Rim Width", Range(0.0, 0.4)) = 0.04
        _SurfaceColor ("Top Surface Color", Color) = (0.82, 0.96, 1, 1)
        _SurfaceThickness ("Top Surface Thickness (px)", Range(0, 12)) = 2

        [Header(Bubbles)]
        _BubbleColor ("Bubble Color (alpha = strength)", Color) = (0.85, 0.97, 1, 0.75)
        _BubbleDensity ("Bubble Density", Range(0, 1)) = 0.28
        _BubbleScale ("Bubble Grid (cells per screen height)", Range(4, 60)) = 22
        _BubbleSize ("Bubble Size", Range(0.1, 0.9)) = 0.45
        _BubbleSpeed ("Bubble Rise Speed", Range(0, 2)) = 0.35

        [Header(Contaminated Water)]
        _ContamDetect ("Detect Strength (raise if tinted drops stay blue)", Range(0.5, 10)) = 3
        _ContamColor ("Contaminated Shallow Color", Color) = (0.62, 0.95, 0.18, 0.8)
        _ContamDeepColor ("Contaminated Deep Color", Color) = (0.27, 0.62, 0.06, 0.92)
        _ContamRimColor ("Contaminated Rim Color", Color) = (0.82, 1, 0.55, 1)
        _ContamSurfaceColor ("Contaminated Surface Color", Color) = (0.9, 1, 0.65, 1)
        _ContamBubbleColor ("Contaminated Bubble Color", Color) = (0.92, 1, 0.7, 0.85)
        _ContamBubbleDensity ("Contaminated Bubble Density", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct v2f     { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Cutoff, _Softness, _MergePixels, _DepthPixels, _DropColorAmount, _RimWidth, _SurfaceThickness;
            float _BubbleDensity, _BubbleScale, _BubbleSize, _BubbleSpeed;
            float4 _WaterColor, _DeepColor, _RimColor, _SurfaceColor, _BubbleColor;
            float _ContamDetect, _ContamBubbleDensity;
            float4 _ContamColor, _ContamDeepColor, _ContamRimColor, _ContamSurfaceColor, _ContamBubbleColor;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            // The water render, softened over a small disc so drops that are close together blend into
            // one shape before the edge is drawn. Works even if the drops use hard-edged circle sprites.
            float4 Field(float2 uv)
            {
                float2 r = _MainTex_TexelSize.xy * _MergePixels;
                float4 raw = tex2D(_MainTex, uv);
                float4 sum = raw * 0.2;
                sum += tex2D(_MainTex, uv + float2( r.x,  0.0)) * 0.1;
                sum += tex2D(_MainTex, uv + float2(-r.x,  0.0)) * 0.1;
                sum += tex2D(_MainTex, uv + float2( 0.0,  r.y)) * 0.1;
                sum += tex2D(_MainTex, uv + float2( 0.0, -r.y)) * 0.1;
                sum += tex2D(_MainTex, uv + r * float2( 0.707,  0.707)) * 0.1;
                sum += tex2D(_MainTex, uv + r * float2(-0.707,  0.707)) * 0.1;
                sum += tex2D(_MainTex, uv + r * float2( 0.707, -0.707)) * 0.1;
                sum += tex2D(_MainTex, uv + r * float2(-0.707, -0.707)) * 0.1;
                return max(sum, raw);   // a lone drop keeps its own shape instead of being blurred away
            }

            // How much water one depth sample sees, 0..1. A soft ramp instead of a yes/no,
            // so the colour fades with depth instead of stepping in bands.
            float WaterAmount(float2 uv) { return smoothstep(_Cutoff * 0.5, _Cutoff * 1.2, tex2D(_MainTex, uv).a); }

            // Tiny per-pixel offset (0..1) that shifts the depth samples, so any leftover steps turn into
            // a fine grain you can't see instead of stripes.
            float Jitter(float2 pixel) { return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715)))); }

            float4 frag (v2f i) : SV_Target
            {
                float4 s = Field(i.uv);
                float a = s.a;                                    // summed blob strength

                float inside = smoothstep(_Cutoff, _Cutoff + _Softness, a);
                if (inside <= 0.0) discard;

                float2 texel = _MainTex_TexelSize.xy;

                // --- Depth: how much water is above this pixel (0 = at the surface, 1 = deep) ---
                float jitter = Jitter(floor(i.uv * _MainTex_TexelSize.zw));
                float depth = 0.0;
                [unroll] for (int k = 0; k < 8; k++)
                    depth += WaterAmount(i.uv + float2(0, texel.y * _DepthPixels * (k + 0.25 + jitter) / 8.0));
                depth = smoothstep(0.0, 1.0, depth / 8.0);

                float3 dropCol = saturate(s.rgb / max(a, 0.001));          // average colour of the drops here

                // --- Contaminated water: drops tinted pink / purple / red (red higher than green) ---
                // The tint is only a marker. The colours you actually see come from the
                // "Contaminated Water" settings on the material, so you can pick any colour there.
                float contam = saturate((dropCol.r - dropCol.g) * _ContamDetect);

                float4 body = lerp(_WaterColor, _DeepColor, depth);
                body = lerp(body, lerp(_ContamColor, _ContamDeepColor, depth), contam);
                float3 col = lerp(body.rgb, body.rgb * dropCol * 1.6, _DropColorAmount);
                float alpha = body.a;

                // --- Light rim around the edge (Where's My Water style, not a dark outline) ---
                float core = smoothstep(_Cutoff, _Cutoff + _RimWidth, a);
                float4 rimCol = lerp(_RimColor, _ContamRimColor, contam);
                col = lerp(rimCol.rgb, col, core);
                alpha = lerp(rimCol.a, alpha, core);

                // --- Bright line on the top surface: no water a few pixels above ---
                float above = Field(i.uv + float2(0, texel.y * _SurfaceThickness)).a;
                float surface = 1.0 - smoothstep(_Cutoff, _Cutoff + _Softness, above);
                float4 surfCol = lerp(_SurfaceColor, _ContamSurfaceColor, contam);
                col = lerp(col, surfCol.rgb, surface * surfCol.a);
                alpha = max(alpha, surface * surfCol.a);

                // --- Bubbles rising inside deeper water ---
                float aspect = _MainTex_TexelSize.z / max(_MainTex_TexelSize.w, 1.0);
                float2 bp = float2(i.uv.x * aspect, i.uv.y) * _BubbleScale;
                bp.y -= _Time.y * _BubbleSpeed;
                float2 cell = floor(bp);
                float2 f = frac(bp);
                // (no branch here: fwidth must run for every pixel)
                float hasBubble = step(Hash(cell), lerp(_BubbleDensity, _ContamBubbleDensity, contam));
                float2 c = 0.3 + 0.4 * float2(Hash(cell + 1.7), Hash(cell + 3.1));
                float r = _BubbleSize * 0.5 * (0.5 + 0.5 * Hash(cell + 5.3));
                float d = length(f - c);
                float w = max(fwidth(d) * 1.5, 0.01);
                float ring = (1.0 - smoothstep(r - w, r + w, d))                // inside the outer edge
                           * smoothstep(r * 0.7 - w, r * 0.7 + w, d);           // outside the inner edge
                // Clean water: bubbles only in deeper water. Contaminated water: bubbles all the way to the top,
                // so it reads as different even for colour-blind players.
                float bubbleArea = max(smoothstep(0.35, 0.7, depth), contam);
                float bubble = hasBubble * ring * bubbleArea * core;
                float4 bubbleCol = lerp(_BubbleColor, _ContamBubbleColor, contam);
                col = lerp(col, bubbleCol.rgb, bubble * bubbleCol.a);
                alpha = max(alpha, bubble * bubbleCol.a);

                return float4(col, alpha * inside * i.color.a);
            }
            ENDCG
        }
    }
}