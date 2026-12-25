shader_type canvas_item;

// Grand Strategy 1792 — Faz 1.5 Victoria 3 Hibrit GPU Kağıt Atlas Shader'ı (1 Draw Call)
// - Temiz, aydınlık 19. yüzyıl pamuk parşömen kağıdı + canlı suluboya ülke iç kenar şeritleri
// - İnce gravür kıyı dalga çizgileri (zebra bantları olmadan!) + zarif deniz ızgarası
// - Keskin ülke/vilayet/kıyı çizgileri ayrı tek draw-call vektör şerit mesh'inden gelir (sıfır bulanıklık!)

uniform sampler2D province_id_tex : filter_nearest, repeat_disable;
uniform sampler2D sdf_atlas_tex   : filter_linear, repeat_disable;
uniform sampler2D country_lut_tex : filter_nearest, repeat_disable; // 256x16 (4096 vilayet)
uniform sampler2D grain_tex       : filter_linear, repeat_enable;

uniform float time_sec = 0.0;
uniform float zoom_level = 1.06;
uniform int hovered_id = -1;
uniform int selected_id = -1;

// Victoria 3 / 19. yüzyıl müze baskısı taşbaskı (lithography) paleti
const vec3 OCEAN_DEEP      = vec3(0.218, 0.302, 0.348);
const vec3 OCEAN_MID       = vec3(0.282, 0.374, 0.416);
const vec3 OCEAN_WARM_MID  = vec3(0.335, 0.422, 0.452);
const vec3 OCEAN_SHALLOW   = vec3(0.455, 0.535, 0.540);
const vec3 PARCHMENT_CREAM = vec3(0.882, 0.846, 0.752);
const vec3 DESERT_PAPER    = vec3(0.862, 0.824, 0.728);
const vec3 INK_SEPIA       = vec3(0.145, 0.105, 0.068);
const vec3 SELECT_GOLD     = vec3(0.925, 0.765, 0.395);

vec4 fetch_lut_color(int prov_id) {
    float x = (float(prov_id % 256) + 0.5) / 256.0;
    float y = (float(prov_id / 256) + 0.5) / 16.0;
    return texture(country_lut_tex, vec2(x, y));
}

void fragment() {
    vec2 uv = UV;
    vec4 id_sample  = texture(province_id_tex, uv);
    vec4 sdf_sample = texture(sdf_atlas_tex, uv);

    int prov_id = int(round(id_sample.r * 255.0)) + int(round(id_sample.g * 255.0)) * 256;
    float coast_sdf = sdf_sample.r;   // 0.5 = kıyı, >0.5 kara, <0.5 okyanus
    float country_d = sdf_sample.g;   // 0.0 = ülke sınırı/kıyı, 1.0 = iç bölge

    // Temiz, ince dokulu pamuk kağıt dokusu (kirli lekesiz)
    float g1 = texture(grain_tex, uv * vec2(14.0, 9.0)).r;
    float g2 = texture(grain_tex, uv * vec2(40.0, 25.0) + vec2(0.41, 0.23)).r;
    float paper = mix(g1, g2, 0.48);

    // Çok hafif NW kağıt kabartma ışığı
    vec2 eps = vec2(0.0014, 0.0022);
    float h_l = texture(grain_tex, uv * vec2(11.0, 7.0) - vec2(eps.x, 0.0)).r;
    float h_r = texture(grain_tex, uv * vec2(11.0, 7.0) + vec2(eps.x, 0.0)).r;
    float h_u = texture(grain_tex, uv * vec2(11.0, 7.0) - vec2(0.0, eps.y)).r;
    float h_d = texture(grain_tex, uv * vec2(11.0, 7.0) + vec2(0.0, eps.y)).r;
    float paper_slope = clamp(((h_l - h_r) + (h_u - h_d)) * 2.8, -1.0, 1.0);

    float fw_coast = max(fwidth(coast_sdf), 0.0007);
    float is_land = smoothstep(0.5 - fw_coast, 0.5 + fw_coast, coast_sdf);

    // --- 1. OKYANUS + İNCE GRAVÜR KIYI ÇİZGİLERİ ---
    float lat_grad = 1.0 - abs(uv.y - 0.44) * 1.40;
    float lon_grad = 1.0 - abs(uv.x - 0.52) * 0.80;
    float depth = clamp(lat_grad * 0.66 + lon_grad * 0.34, 0.0, 1.0);

    vec3 ocean = mix(OCEAN_DEEP, OCEAN_MID, smoothstep(0.0, 0.72, depth));
    ocean = mix(ocean, OCEAN_WARM_MID, smoothstep(0.45, 1.0, depth) * 0.44);

    // Yumuşak kıta sahanlığı geçişi
    float ocean_dist = clamp((0.5 - coast_sdf) * 2.0, 0.0, 1.0);
    ocean = mix(OCEAN_SHALLOW, ocean, smoothstep(0.0, 0.34, ocean_dist));

    // Victoria 3 tarzı JİLET GİBİ İNCE paralel gravür kıyı çizgileri (kalın şerit değil!)
    float ripple_u = ocean_dist * 26.0 - time_sec * 0.05;
    float hairline = pow(clamp(abs(cos(ripple_u * 3.14159265)), 0.0, 1.0), 18.0);
    float ripple_fade = smoothstep(0.008, 0.030, ocean_dist) * (1.0 - smoothstep(0.04, 0.28, ocean_dist));
    ocean = mix(ocean, PARCHMENT_CREAM * 0.86, hairline * ripple_fade * 0.14);

    // Çok hafif kesikli enlem/boylam deniz atlası ızgarası
    float lon_cell = fract(uv.x * 24.0);
    float lat_cell = fract(uv.y * 12.0);
    float lon_line = 1.0 - smoothstep(0.0, max(fwidth(uv.x * 24.0) * 1.05, 0.0025), min(lon_cell, 1.0 - lon_cell));
    float lat_line = 1.0 - smoothstep(0.0, max(fwidth(uv.y * 12.0) * 1.05, 0.0025), min(lat_cell, 1.0 - lat_cell));
    float dash_x = step(0.35, fract(uv.x * 240.0));
    float dash_y = step(0.35, fract(uv.y * 160.0));
    float grid_mask = max(lon_line * dash_y, lat_line * dash_x);
    ocean = mix(ocean, PARCHMENT_CREAM, grid_mask * 0.09);

    // Çok ince okyanus gravür taraması + parşömen dokusu
    float wave_warp = sin(uv.x * 110.0 + g1 * 1.8) * 1.2;
    float hatch = sin((uv.y * 560.0 + wave_warp) + time_sec * 0.07) * 0.5 + 0.5;
    ocean += (hatch - 0.5) * 0.008;
    ocean *= mix(0.955, 1.045, paper);

    // --- 2. KARA + AYDINLIK VICTORIA 3 SULUBOYA İÇ KENAR ŞERİDİ ---
    vec3 land_col = DESERT_PAPER;
    if (prov_id >= 2) {
        vec3 rich_col     = fetch_lut_color(prov_id).rgb;
        // İç bölge aydınlık ve ferah parşömen tonu; sınırda kendi DOYGUN rengine yoğunlaşır (çamurlaşmaz!)
        vec3 interior_col = mix(rich_col, PARCHMENT_CREAM, 0.44);
        vec3 edge_pigment = rich_col * 0.90;

        float wc_jitter = (paper - 0.5) * 0.06;
        float wc_d = clamp(country_d + wc_jitter, 0.0, 1.0);
        float wc_soft  = 1.0 - smoothstep(0.0, 0.42, wc_d);
        float wc_crisp = 1.0 - smoothstep(0.0, 0.14, wc_d);
        land_col = mix(interior_col, edge_pigment, wc_soft * 0.48 + wc_crisp * 0.28);
    }

    // Kıyı içi çok hafif yumuşak gölge (çamur yapmadan derinlik verir)
    float inland_shadow = 1.0 - smoothstep(0.5, 0.532, coast_sdf);
    land_col = mix(land_col, INK_SEPIA, inland_shadow * 0.10);

    // Hover & Seçili Vilayet yumuşak vurgu (keskin altın çerçeve vektör katmandan gelir!)
    if (prov_id >= 2 && prov_id == hovered_id) {
        land_col = mix(land_col, vec3(0.99, 0.96, 0.87), 0.16);
    }
    if (prov_id >= 2 && prov_id == selected_id) {
        land_col = mix(land_col, SELECT_GOLD, 0.22);
    }

    // Temiz ince pamuk kağıt dokusu + çok hafif kabartma
    land_col *= mix(0.955, 1.045, paper);
    land_col += paper_slope * 0.012;

    // Kıyı çizgisi vektör mesh'te keskin çizildiği için burada sadece yumuşak kara/okyanus geçişi
    vec3 final_col = mix(ocean, land_col, is_land);
    COLOR = vec4(final_col, 1.0);
}
