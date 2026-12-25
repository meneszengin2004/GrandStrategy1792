shader_type canvas_item;

// Grand Strategy 1792 — Faz 2 Yatay Sarmalı (3x Wrap) GPU Okyanus & Gravür Kıyı Shader'ı (1 Draw Call)
// 180° Pasifik sınırında %100 kesintisiz (dikişsiz) geçiş, 1px anti-aliased gravür kıyı dalgaları.
uniform sampler2D sdf_atlas_tex : filter_linear, repeat_enable;
uniform sampler2D grain_tex     : filter_linear, repeat_enable;

uniform float time_sec = 0.0;
uniform float wrap_repeats = 3.0;

const vec3 OCEAN_DEEP      = vec3(0.214, 0.298, 0.344);
const vec3 OCEAN_MID       = vec3(0.278, 0.370, 0.412);
const vec3 OCEAN_WARM_MID  = vec3(0.332, 0.418, 0.448);
const vec3 OCEAN_SHALLOW   = vec3(0.458, 0.538, 0.540);
const vec3 PARCHMENT_CREAM = vec3(0.885, 0.848, 0.754);

void fragment() {
    // Sürekli X koordinatı: 3x dünya genişliği boyunca türev (fwidth) kırılması olmadan sarar
    vec2 uv_cont = vec2(UV.x * wrap_repeats, clamp(UV.y, 0.0005, 0.9995));
    vec2 uv = vec2(fract(uv_cont.x), uv_cont.y);

    float coast_sdf = texture(sdf_atlas_tex, uv_cont).r; // 0.5 = kıyı, <0.5 = okyanus

    // Yatayda dikişsiz pamuk parşömen kağıt dokusu (tam sayı tekrar katları)
    float g1 = texture(grain_tex, uv_cont * vec2(14.0, 9.0)).r;
    float g2 = texture(grain_tex, uv_cont * vec2(40.0, 25.0) + vec2(0.41, 0.23)).r;
    float paper = mix(g1, g2, 0.48);

    // 180° boylamında dikişsiz, periyodik okyanus derinlik geçişi
    float lat_grad = 1.0 - abs(uv.y - 0.44) * 1.40;
    float lon_grad = 0.5 + 0.5 * cos((uv.x - 0.52) * 6.2831853);
    float depth = clamp(lat_grad * 0.70 + lon_grad * 0.30, 0.0, 1.0);

    vec3 ocean = mix(OCEAN_DEEP, OCEAN_MID, smoothstep(0.0, 0.72, depth));
    ocean = mix(ocean, OCEAN_WARM_MID, smoothstep(0.45, 1.0, depth) * 0.42);

    // Sığ kıta sahanlığı aydınlığı
    float ocean_dist = clamp((0.5 - coast_sdf) * 2.0, 0.0, 1.0);
    ocean = mix(OCEAN_SHALLOW, ocean, smoothstep(0.0, 0.36, ocean_dist));

    // fwidth tabanlı 1px keskinliğinde gravür kıyı dalga çizgileri
    float ring_coord = ocean_dist * 18.0 - time_sec * 0.035;
    float ring_d = abs(fract(ring_coord) - 0.5);
    float ring_fw = max(fwidth(ring_coord), 0.025);
    float ring_line = 1.0 - smoothstep(0.0, ring_fw * 1.35, ring_d);
    float ring_fade = smoothstep(0.012, 0.035, ocean_dist) * (1.0 - smoothstep(0.06, 0.26, ocean_dist));
    ocean = mix(ocean, PARCHMENT_CREAM * 0.90, ring_line * ring_fade * 0.16);

    // Zarif kesikli enlem/boylam deniz atlası ızgarası (sürekli uv_cont ile dikişsiz)
    float lon_cell = fract(uv_cont.x * 24.0);
    float lat_cell = fract(uv_cont.y * 12.0);
    float lon_line = 1.0 - smoothstep(0.0, max(fwidth(uv_cont.x * 24.0) * 1.15, 0.002), min(lon_cell, 1.0 - lon_cell));
    float lat_line = 1.0 - smoothstep(0.0, max(fwidth(uv_cont.y * 12.0) * 1.15, 0.002), min(lat_cell, 1.0 - lat_cell));
    float dash_x = step(0.35, fract(uv_cont.x * 240.0));
    float dash_y = step(0.35, fract(uv_cont.y * 160.0));
    float grid_mask = max(lon_line * dash_y, lat_line * dash_x);
    ocean = mix(ocean, PARCHMENT_CREAM, grid_mask * 0.095);

    // 18 * 2*PI = 113.0973355 -> 180° sınırında sıfır dalga kırılması
    float wave_warp = sin(uv_cont.x * 113.0973355 + g1 * 1.8) * 1.15;
    float hatch = sin((uv.y * 560.0 + wave_warp) + time_sec * 0.06) * 0.5 + 0.5;
    ocean += (hatch - 0.5) * 0.007;
    ocean *= mix(0.955, 1.045, paper);

    COLOR = vec4(ocean, 1.0);
}
