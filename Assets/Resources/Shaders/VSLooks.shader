// The ten looks, ported from the web build's post shader. Runs as a URP Full Screen Pass after post-processing.
// Works in display (sRGB) space like the original; input is the tonemapped frame, output goes back to linear.
// 0 STUDIO 1 DRAFT 2 RISO 3 GRAPHITE 4 MATRIX 5 OIL 6 GHOST 7 VINYL 8 GLYPH 9 PIXEL
Shader "VoidStunts/Looks"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Blend Off Cull Off
        Pass
        {
            Name "Looks"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float _VS_From, _VS_To, _VS_WipeR, _VS_Flash, _VS_LineAmt;
            float4 _VS_WipeC; float4 _VS_Volt; float _VS_Pixel; float4 _VS_Mist; float4 _VS_MistC; float _VS_LookAmt; float _VS_Lightning;

            static float2 RES; static float DPR;
            static float3 COL; static float LINE, L, SKY, VOLTM, R;

            float h12(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float vn(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3. - 2. * f); return lerp(lerp(h12(i), h12(i + float2(1, 0)), f.x), lerp(h12(i + float2(0, 1)), h12(i + float2(1, 1)), f.x), f.y); }
            float2 fmodp(float2 x, float y) { return x - y * floor(x / y); }
            float3 sceneAt(float2 uv) { return LinearToSRGB(saturate(SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb)); }
            float rawDepth(float2 uv) { return SampleSceneDepth(uv); }
            float isSky(float2 uv)
            {
                float d = rawDepth(uv);
                #if UNITY_REVERSED_Z
                    return step(d, 1e-6);
                #else
                    return step(0.999999, d);
                #endif
            }
            float rz(float2 uv) { return 1.0 / max(LinearEyeDepth(rawDepth(uv), _ZBufferParams), 0.01); }
            float lum(float3 c) { return dot(c, float3(.299, .587, .114)); }
            float voltOf(float3 c) { return smoothstep(.22, .45, c.g - c.b) * smoothstep(.35, .6, c.r); }
            float2 rotA(float2 p, float c, float s) { return float2(c * p.x + s * p.y, -s * p.x + c * p.y); }   // GLSL mat2(c,-s,s,c) * p
            float2 rotAi(float2 p, float c, float s) { return float2(c * p.x - s * p.y, s * p.x + c * p.y); }  // transpose
            float bayer(float2 p)
            {
                float2 q = fmodp(floor(p), 4.); float i = q.x + q.y * 4.;
                static const float B[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
                return B[(int)i];
            }
            float3 pal16(float3 c)
            {
                static const float3 P[16] = { float3(.05,.045,.11), float3(.11,.1,.22), float3(.18,.17,.34), float3(.29,.25,.46), float3(.43,.36,.6), float3(.62,.48,.7),
                    float3(.86,.55,.67), float3(.95,.71,.62), float3(1.,.85,.63), float3(1.,.96,.86), float3(.95,.55,.24), float3(.75,.3,.24),
                    float3(.2,.4,.45), float3(.36,.62,.64), float3(.62,.84,.75), float3(.83,1.,0.) };
                float3 best = P[0]; float bd = 9.;
                [unroll] for (int i = 0; i < 16; i++) { float3 d = (c - P[i]) * float3(.9, 1.2, .7); float e = dot(d, d); if (e < bd) { bd = e; best = P[i]; } }
                return best;
            }

            // ---------- shared painters ----------
            float eyeD(float2 uv) { return 1. / rz(uv); }
            // a cell's average colour (3×3 taps): stable pixels, no texture grain or shimmer
            float3 cellAvg(float2 cc, float cell)
            {
                float3 a = 0; float q = cell / 3.;
                [unroll] for (int y = -1; y <= 1; y++) [unroll] for (int x = -1; x <= 1; x++) a += sceneAt((cc + float2(x, y) * q) / RES);
                return a / 9.;
            }
            // brush smear along a slowly turning flow field; near things (the car, the road at your wheels) are barely touched
            float3 smear(float2 px, float len, out float2 dir, out float near)
            {
                near = 1. - smoothstep(9., 45., eyeD(px / RES));
                float fa = vn(px / (46. * DPR)) * 6.2832 + vn(px / (130. * DPR)) * 3.;
                dir = float2(cos(fa), sin(fa)) * 2.1 * DPR * len * (1. - near * .85);
                float3 acc = 0; [unroll] for (int i = -3; i <= 3; i++) acc += sceneAt((px + dir * (float)i) / RES); return acc / 7.;
            }
            float3 ramp4(float q, float3 p0, float3 p1, float3 p2, float3 p3) { return q < .34 ? lerp(p0, p1, q / .34) : q < .68 ? lerp(p1, p2, (q - .34) / .34) : lerp(p2, p3, (q - .68) / .32); }
            float3 oil(float2 px, float2 uv, float3 p0, float3 p1, float3 p2, float3 p3, float3 skyLo, float3 skyHi, float3 accent)
            {
                float2 dir; float near; float3 acc = smear(px, 1., dir, near);
                float l = lum(acc), q = floor(l * 5. + .5) / 5.; q = lerp(q, l, .45);
                float3 c = lerp(ramp4(q, p0, p1, p2, p3), acc * float3(1.06, .98, .9), .3);
                float sn = vn(px / (70. * DPR) + float2(_Time.y * .015, 0.));
                c = lerp(c, lerp(skyLo, skyHi, smoothstep(.2, 1., uv.y)) + (sn - .5) * .08, SKY);
                float stroke = vn(float2(dot(px, float2(dir.y, -dir.x)) / (1.6 * DPR), dot(px, dir) / (14. * DPR + .001)));
                c *= .95 + stroke * .09 * (1. - near); c += (vn(px / (1.4 * DPR)) - .5) * .035 * (1. - near);
                c = lerp(c, p0 * .7, LINE * .5 * (1. - SKY) * (.55 + .45 * vn(px / (5. * DPR))));
                c = lerp(c, accent, VOLTM * .8);
                // keep the car and the road at your wheels sharp and in their own colours, just warmed into the painting
                float3 crisp = COL * lerp(float3(1., 1., 1.), (p2 + p3) * .55, .18);
                return lerp(c, (crisp - .5) * 1.06 + .5, near * .78);
            }
            float3 pixelOut(float3 c, float2 cc, float cell, float3 ink, float amt)
            {
                // outlines from depth only (never from texture), so the road doesn't crawl
                float d0 = rz(cc / RES), dx = rz((cc + float2(cell, 0.)) / RES), dy = rz((cc + float2(0., cell)) / RES);
                float edge = step(.12, (abs(d0 - dx) + abs(d0 - dy)) / d0) * (1. - isSky(cc / RES));
                return lerp(c, ink, edge * amt);
            }

            float3 look(float m, float2 px, float2 uv)
            {
                float3 volt = _VS_Volt.rgb;
                if (m < .5) return lerp(COL, float3(.07, .07, .07), LINE * .2 * _VS_LineAmt); // STUDIO
                if (m < 1.5) // OIL · DUSK
                    return oil(px, uv, float3(.1, .15, .16), float3(.24, .36, .37), float3(.71, .52, .3), float3(.95, .88, .72), float3(.9, .78, .58), float3(.33, .47, .5), float3(.93, .47, .2));
                if (m < 2.5) // OIL · ROSE — tuned to EMBER
                    return oil(px, uv, float3(.13, .08, .15), float3(.42, .24, .35), float3(.87, .5, .47), float3(.99, .87, .74), float3(.98, .66, .55), float3(.46, .3, .5), float3(.98, .55, .7));
                if (m < 3.5) // GOUACHE — flat opaque paint that keeps the scene's own colours
                {
                    float2 dir; float near; float3 acc = smear(px, .7, dir, near);
                    float3 hsvq = floor(acc * 7. + .5) / 7.; float3 c = lerp(hsvq, acc, .3);
                    c = lerp(c, lerp(c, float3(lum(c), lum(c), lum(c)), -.15), 1.);   // a little richer
                    float paper = vn(px / (2.2 * DPR)) * .5 + vn(px / (9. * DPR)) * .5; c *= .965 + paper * .06 * (1. - near);
                    c = lerp(c, c * float3(.35, .3, .38), LINE * .45 * (1. - SKY));
                    return lerp(c, (COL - .5) * 1.05 + .5, near * .75);
                }
                if (m < 4.5) // IMPASTO — thick strokes catching the light
                {
                    float2 dir; float near; float3 acc = smear(px, 1.7, dir, near);
                    float2 nrm = float2(dir.y, -dir.x) / max(length(dir), 1e-3) * 2. * DPR;
                    float relief = lum(sceneAt((px + nrm) / RES)) - lum(sceneAt((px - nrm) / RES));
                    float ridge = vn(float2(dot(px, nrm) / (2.4 * DPR * DPR), dot(px, dir) / (22. * DPR + .001)));
                    float3 c = acc * float3(1.05, .99, .93);
                    c *= 1. + (relief * 1.4 + (ridge - .5) * .22) * (1. - near) * (1. - SKY * .6);
                    c = floor(c * 9. + .5) / 9. * .35 + c * .65;
                    c = lerp(c, c * .45, LINE * .45 * (1. - SKY));
                    return lerp(c, (COL - .5) * 1.05 + .5, near * .78);
                }
                if (m < 5.5) { // GRAPHITE
                    float3 bg = lerp(float3(.2, .2, .205), float3(.11, .11, .115), smoothstep(0., 1.05, R));
                    float gc = 9. * DPR; float2 gg = fmodp(px + gc * .5, gc) - gc * .5;
                    bg += (1. - smoothstep(.5 * DPR, 1.05 * DPR, length(gg))) * .075 * (1. - smoothstep(.45, 1.15, R) * .7);
                    float3 c = lerp(float3(.07, .07, .07) + COL * .3, bg, SKY);
                    c = lerp(c, float3(.93, .93, .93), LINE * .7 * (1. - SKY));
                    return lerp(c, COL, max(VOLTM, smoothstep(.93, 1., L)));
                }
                if (m < 6.5 || m > 8.5) { // PIXEL · DUSK (16 colours, light ordered dither) and PIXEL · CHUNKY (bigger cells, no dither)
                    bool chunky = m > 8.5; float cell = (chunky ? 5. : 3.) * DPR; float2 cid = floor(px / cell), cc = (cid + .5) * cell;
                    float3 s = cellAvg(cc, cell); float sk = isSky(cc / RES);
                    float3 g = lerp(s * float3(1.02, .95, 1.08), s * s * float3(1.1, .9, 1.2) + float3(.04, .02, .08), .35);
                    g = lerp(g, lerp(float3(.98, .72, .6), float3(.34, .27, .5), smoothstep(.3, 1., cc.y / RES.y)) * (.92 + .1 * lum(s)), sk * .7);
                    if (!chunky) g += (bayer(cid) / 16. - .47) * .05;
                    float3 c = pal16(g);
                    c = pixelOut(c, cc, cell, float3(.05, .045, .11), .85);
                    return lerp(c, float3(.83, 1., 0.), voltOf(s) * .9);
                }
                if (m < 7.5) { // PIXEL · SOFT — the scene's own colours in flat steps, no dither, outlines only on silhouettes
                    float cell = 3. * DPR; float2 cid = floor(px / cell), cc = (cid + .5) * cell;
                    float3 s = cellAvg(cc, cell);
                    float Y = dot(s, float3(.25, .5, .25)), Co = dot(s, float3(.5, 0., -.5)), Cg = dot(s, float3(-.25, .5, -.25));
                    Y = floor(Y * 14. + .5) / 14.; Co = floor(Co * 10. + .5) / 10.; Cg = floor(Cg * 10. + .5) / 10.;
                    float3 c = saturate(float3(Y + Co - Cg, Y + Cg, Y - Co - Cg));
                    return pixelOut(c, cc, cell, c * float3(.3, .26, .36), .9);
                }
                { // PIXEL · NEON — a night palette: deep navy and teal, hot magenta and volt highlights, glowing outlines
                    float cell = 3. * DPR; float2 cid = floor(px / cell), cc = (cid + .5) * cell;
                    float3 s = cellAvg(cc, cell); float l = lum(s);
                    static const float3 P[8] = { float3(.03, .03, .08), float3(.06, .08, .18), float3(.1, .2, .3), float3(.15, .38, .45), float3(.55, .2, .55), float3(.95, .35, .65), float3(.98, .8, .7), float3(.83, 1., .1) };
                    float t = saturate(l * 1.15) * 6.; int i = (int)floor(t + .5); i = clamp(i, 0, 6);
                    float warm = saturate((s.r - s.b) * 3.);
                    float3 c = (i >= 4 && warm < .3) ? P[3] : P[i];
                    if (warm > .45 && l > .35) c = P[5];
                    c = lerp(c, P[1] * 1.2 + float3(.02, .02, .05) * (cc.y / RES.y), isSky(cc / RES) * .8);
                    c = pixelOut(c, cc, cell, float3(.25, .85, .85), .6);
                    return lerp(c, P[7], voltOf(s));
                }
            }

            // how much of each look shows: paintings and pixels in full (they protect the car themselves), graphite a touch softer
            float lookAmt(float m) { return m < .5 ? .6 : (m > 4.5 && m < 5.5) ? .8 : 1.; }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                RES = _BlitTexture_TexelSize.zw; DPR = max(1., min(RES.x, RES.y) / 400.);
                float2 px = uv * RES; float asp = RES.x / RES.y;
                // PIXEL render mode: the camera already renders ~300 rows (URP render scale + point upscale), so this pass works on
                // real pixels: no snapping here, just a 1-pixel outline and a gentle posterize below.
                bool PIX = _VS_Pixel > .5;
                COL = sceneAt(uv);
                R = length((uv - .5) * float2(asp, 1.) * float2(1., .82));
                L = lum(COL); VOLTM = voltOf(COL); SKY = isSky(uv);
                float2 o = (PIX ? float2(1., 1.) : float2(DPR * 1.1, DPR * 1.1)) / RES;
                float w0 = rz(uv), wl = rz(uv - float2(o.x, 0.)), wr = rz(uv + float2(o.x, 0.)), wd = rz(uv - float2(0., o.y)), wu = rz(uv + float2(0., o.y));
                float crease = (abs(wl + wr - 2. * w0) + abs(wd + wu - 2. * w0)) / w0;
                float sil = (abs(wr - wl) + abs(wu - wd)) / w0;
                float nearW = 1. - smoothstep(.004, .0016, w0);
                float el = abs(lum(sceneAt(uv - float2(o.x, 0.))) - lum(sceneAt(uv + float2(o.x, 0.)))) + abs(lum(sceneAt(uv - float2(0., o.y))) - lum(sceneAt(uv + float2(0., o.y))));
                LINE = saturate(max(smoothstep(.01, .04, crease) * nearW, smoothstep(.05, .16, sil)) + smoothstep(.2, .4, el) * .3);
                // looks are a seasoning, not a replacement: blend them back toward the real frame
                float3 c = lerp(COL, look(_VS_From, px, uv), lookAmt(_VS_From));
                if (_VS_Mist.x > 0 && SKY < .5)
                {
                    // height mist: exponential density below _VS_Mist.y, integrated along the view ray (camera → pixel)
                    float dz = rawDepth(uv);
                    #if !UNITY_REVERSED_Z
                    dz = lerp(UNITY_NEAR_CLIP_VALUE, 1, dz);   // WebGL / GL: depth is 0…1, clip space −1…1
                    #endif
                    float3 wp = ComputeWorldSpacePosition(uv, dz, UNITY_MATRIX_I_VP);
                    float3 cp = _WorldSpaceCameraPos; float dist = length(wp - cp), f = _VS_Mist.z;
                    float y0 = cp.y - _VS_Mist.y, dy = wp.y - cp.y, k = dy / f;
                    float I = dist * exp(-max(y0, -40.) / f) * (abs(k) > 1e-3 ? (1. - exp(-k)) / k : 1.);
                    float m = 1. - exp(-_VS_Mist.x * max(I, 0.));
                    c = lerp(c, _VS_MistC.rgb, saturate(m) * .92);
                }
                if (PIX)
                {
                    // the dusk.png recipe: a real lit frame at ~300 rows (URP), reduced to a limited set of flat colours, no dithering.
                    // Quantize in YCoCg: brightness in ~20 steps, colour in coarse steps, so every atmosphere keeps its own hues.
                    float Y = dot(c, float3(.25, .5, .25)), Co = dot(c, float3(.5, 0., -.5)), Cg = dot(c, float3(-.25, .5, -.25));
                    Y = floor(Y * 20. + .5) / 20.; Co = floor(Co * 14. + .5) / 14.; Cg = floor(Cg * 14. + .5) / 14.;
                    c = saturate(float3(Y + Co - Cg, Y + Cg, Y - Co - Cg));
                    // only the car (the nearest thing on screen) gets a hairline outline, so it always reads against the city
                    float edgeN = max(max(w0 - wl, w0 - wr), max(w0 - wd, w0 - wu)) / w0;
                    float nearCar = 1. - smoothstep(11., 16., 1. / w0);
                    c = lerp(c, c * float3(.35, .3, .38), smoothstep(.25, .45, edgeN) * nearCar * (1. - SKY) * .8);
                }
                if (_VS_WipeR > 0.)
                {
                    float dd = distance(px, _VS_WipeC.xy), w = 1. - smoothstep(_VS_WipeR - 22. * DPR, _VS_WipeR, dd);
                    if (w > 0.) c = lerp(c, lerp(COL, look(_VS_To, px, uv), lookAmt(_VS_To)), w);
                    float ring = 1. - smoothstep(0., 1.4 * DPR, abs(dd - _VS_WipeR + 11. * DPR));
                    c = lerp(c, _VS_Volt.rgb, ring * .35);
                }
                if (_VS_From > .5 || _VS_WipeR > 0.) c *= lerp(.95, 1., smoothstep(1.25, .45, length((uv - .5) * float2(asp * .9, 1.))));
                c = lerp(c, float3(1, 1, 1), _VS_Flash * .15);
                c = lerp(c, float3(.86, .9, 1.), _VS_Lightning * (.1 + .3 * SKY));   // distant lightning lights the clouds most
                if (!PIX) c += (h12(px + frac(_Time.y) * 91.) - .5) * .01;
                return half4(SRGBToLinear(saturate(c)), 1);
            }
            ENDHLSL
        }
    }
}
