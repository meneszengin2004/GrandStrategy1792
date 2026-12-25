shader_type canvas_item;

// Grand Strategy 1792 — Faz 1.6 GPU Okyanus & Gravür Kıyı Taraması (1 Draw Call)
// Sonsuz çözünürlüklü vektör kara mesh'inin altında çizilir: sıfır pikselleşme, sıfır zebra halkası!
uniform sampler2D sdf_atlas_tex : filter_linear, repeat_disable;
uniform sampler2D grain_tex     : filter_linear, repeat_enable;

uniform float time_sec = 0.0;

// 19. yüzyıl müze baskısı taşbaskı (lithography) / Victoria 3 okyanus paleti
const vec3 OCEAN_DEEP      = vec3(0.214, 0.298, 0.344);
const vec3 OCEAN_MID       = vec3(0.278, 0.370, 0.412);
const vec3 OCEAN_WARM_MID  = vec3(0.332, 0.418, 0.448);
const vec3 OCEAN_SHALLOW   = vec3(0.458, 0.538, 0.540);
const vec3 PARCHMENT_CREAM = vec3(0.885, 0.848, 0.754);

void fragment() {
    vec2 uv = UV;
    float coast_sdf = texture(sdf_atlas_tex, uv).r; // 0.5 = kıyı, <0.5 = okyanus

    // Temiz ince pamuk parşömen kağıt dokusu
    float g1 = texture(grain_tex, uv * vec2(14.0, 9.0)).r;
    float g2 = texture(grain_tex, uv * vec2(40.0, 25.0) + vec2(0.41, 0.23)).r;
    float paper = mix(g1, g2, 0.48);

    // Kutuplardan ılıman kuşaklara yumuşak okyanus derinlik geçişi
    float lat_grad = 1.0 - abs(uv.y - 0.44) * 1.40;
    float lon_grad = 1.0 - abs(uv.x - 0.52) * 0.80;
    float depth = clamp(lat_grad * 0.66 + lon_grad * 0.34, 0.0, 1.0);

    vec3 ocean = mix(OCEAN_DEEP, OCEAN_MID, smoothstep(0.0, 0.72, depth));
    ocean = mix(ocean, OCEAN_WARM_MID, smoothstep(0.45, 1.0, depth) * 0.44);

    // Sığ kıta sahanlığı aydınlığı
    float ocean_dist = clamp((0.5 - coast_sdf) * 2.0, 0.0, 1.0);
    ocean = mix(OCEAN_SHALLOW, ocean, smoothstep(0.0, 0.36, ocean_dist));

    // fwidth tabanlı 1px keskinliğinde gravür kıyı dalga çizgileri (3-4 ince halka, moiré yok!)
    float ring_coord = ocean_dist * 18.0 - time_sec * 0.035;
    float ring_d = abs(fract(ring_coord) - 0.5);
    float ring_fw = max(fwidth(ring_coord), 0.025);
    float ring_line = 1.0 - smoothstep(0.0, ring_fw * 1.35, ring_d);
    float ring_fade = smoothstep(0.012, 0.035, ocean_dist) * (1.0 - smoothstep(0.06, 0.26, ocean_dist));
    ocean = mix(ocean, PARCHMENT_CREAM * 0.90, ring_line * ring_fade * 0.16);

    // Zarif kesikli enlem/boylam deniz atlası ızgarası
    float lon_cell = fract(uv.x * 24.0);
    float lat_cell = fract(uv.y * 12.0);
    float lon_line = 1.0 - smoothstep(0.0, max(fwidth(uv.x * 24.0) * 1.15, 0.002), min(lon_cell, 1.0 - lon_cell));
    float lat_line = 1.0 - smoothstep(0.0, max(fwidth(uv.y * 12.0) * 1.15, 0.002), min(lat_cell, 1.0 - lat_cell));
    float dash_x = step(0.35, fract(uv.x * 240.0));
    float dash_y = step(0.35, fract(uv.y * 160.0));
    float grid_mask = max(lon_line * dash_y, lat_line * dash_x);
    ocean = mix(ocean, PARCHMENT_CREAM, grid_mask * 0.095);

    // Çok hafif gravür deniz taraması + kağıt dokusu
    float wave_warp = sin(uv.x * 110.0 + g1 * 1.8) * 1.15;
    float hatch = sin((uv.y * 560.0 + wave_warp) + time_sec * 0.06) * 0.5 + 0.5;
    ocean += (hatch - 0.5) * 0.007;
    ocean *= mix(0.955, 1.045, paper);

    COLOR = vec4(ocean, 1.0);
}
