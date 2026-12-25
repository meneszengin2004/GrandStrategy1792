shader_type canvas_item;

// Grand Strategy 1792 — Faz 2 Sonsuz Çözünürlüklü Vektör Kara, Fiziki Arazi & Harita Modları Shader'ı
// - UV.x = prov_id, UV.y = country_id -> 0ms vilayet & ülke vurgusu!
// - terrain_atlas_tex (R=Yükseklik, G=Kuraklık/Çöl, B=Orman, A=Soğuk/Tundra) ile gerçek zamanlı NW hillshading.
// - Küçük ada & dar yarımadalarda SDF koyulaşma düzeltmesi (narrow_damp).
// - 5 Harita Modu: 0=Siyasi, 1=Fiziki/Arazi, 2=Diplomatik, 3=Ekonomi, 4=Kültür/Din.

uniform sampler2D sdf_atlas_tex     : filter_linear, repeat_enable;
uniform sampler2D terrain_atlas_tex : filter_linear, repeat_enable;
uniform sampler2D country_lut_tex   : filter_nearest, repeat_disable; // 256x16 (4096 vilayet)
uniform sampler2D grain_tex         : filter_linear, repeat_enable;

uniform vec2 world_size = vec2(8000.0, 5000.0);
uniform float top_margin = 280.0;
uniform float zoom_level = 1.06;
uniform int map_mode = 0; // 0=Political, 1=Terrain, 2=Diplomatic, 3=Economy, 4=CultureReligion
uniform int hovered_id = -1;
uniform int selected_id = -1;
uniform int selected_country_id = -1;
uniform vec2 terrain_texel = vec2(0.00048828, 0.00074019);

varying vec2 v_map_uv;
varying float v_prov_id;
varying float v_country_id;

const vec3 PARCHMENT_CREAM = vec3(0.896, 0.862, 0.774);
const vec3 DESERT_PAPER    = vec3(0.868, 0.832, 0.738);
const vec3 INK_SEPIA       = vec3(0.145, 0.105, 0.068);
const vec3 SELECT_GOLD     = vec3(0.935, 0.775, 0.405);
const vec3 COUNTRY_GLOW    = vec3(0.995, 0.955, 0.815);

// 19. yüzyıl fiziksel atlas biyom paleti
const vec3 BIO_PLAINS      = vec3(0.768, 0.785, 0.635);
const vec3 BIO_FOREST      = vec3(0.495, 0.612, 0.448);
const vec3 BIO_STEPPE      = vec3(0.818, 0.768, 0.596);
const vec3 BIO_DESERT      = vec3(0.888, 0.816, 0.652);
const vec3 BIO_HIGHLAND    = vec3(0.672, 0.588, 0.486);
const vec3 BIO_SNOW        = vec3(0.922, 0.916, 0.882);

vec4 fetch_lut_color(int prov_id) {
    float x = (float(prov_id % 256) + 0.5) / 256.0;
    float y = (float(prov_id / 256) + 0.5) / 16.0;
    return texture(country_lut_tex, vec2(x, y));
}

void vertex() {
    v_map_uv = vec2(
        VERTEX.x / world_size.x,
        (VERTEX.y + top_margin) / (world_size.y + top_margin)
    );
    v_prov_id = UV.x;
    v_country_id = UV.y;
}

void fragment() {
    vec2 uv = vec2(fract(v_map_uv.x), clamp(v_map_uv.y, 0.0005, 0.9995));
    int prov_id = int(round(v_prov_id));
    int country_id = int(round(v_country_id));

    vec4 sdf_sample = texture(sdf_atlas_tex, uv);
    float coast_sdf = sdf_sample.r; // >0.5 kara içi
    float country_d = sdf_sample.g; // 0.0 = ülke sınırı/kıyı, 1.0 = iç bölge

    // --- 1. PARŞÖMEN KAĞIT DOKUSU ---
    float g1 = texture(grain_tex, uv * vec2(14.0, 9.0)).r;
    float g2 = texture(grain_tex, uv * vec2(42.0, 26.0) + vec2(0.41, 0.23)).r;
    float paper = mix(g1, g2, 0.48);

    vec2 eps = vec2(0.0014, 0.0022);
    float h_l = texture(grain_tex, uv * vec2(11.0, 7.0) - vec2(eps.x, 0.0)).r;
    float h_r = texture(grain_tex, uv * vec2(11.0, 7.0) + vec2(eps.x, 0.0)).r;
    float h_u = texture(grain_tex, uv * vec2(11.0, 7.0) - vec2(0.0, eps.y)).r;
    float h_d = texture(grain_tex, uv * vec2(11.0, 7.0) + vec2(0.0, eps.y)).r;
    float paper_slope = clamp(((h_l - h_r) + (h_u - h_d)) * 2.6, -1.0, 1.0);

    // --- 2. FİZİKİ ARAZİ (TERRAIN ATLAS + GERÇEK ZAMANLI NW HILLSHADING) ---
    vec4 terr = texture(terrain_atlas_tex, uv);
    float elev = terr.r;
    float arid = terr.g;
    float veg  = terr.b;
    float cold = terr.a;

    // Heightmap türevinden kuzeybatı (NW) yönlü kabartma gölgelemesi (hillshading)
    vec2 tx = terrain_texel * 1.45;
    float t_l = texture(terrain_atlas_tex, vec2(uv.x - tx.x, uv.y)).r;
    float t_r = texture(terrain_atlas_tex, vec2(uv.x + tx.x, uv.y)).r;
    float t_u = texture(terrain_atlas_tex, vec2(uv.x, clamp(uv.y - tx.y, 0.0005, 0.9995))).r;
    float t_d = texture(terrain_atlas_tex, vec2(uv.x, clamp(uv.y + tx.y, 0.0005, 0.9995))).r;
    vec3 surf_n = normalize(vec3((t_l - t_r) * 14.5, (t_u - t_d) * 14.5, 1.0));
    vec3 sun_dir = normalize(vec3(-0.62, -0.70, 0.64));
    float hill_dot = dot(surf_n, sun_dir);
    float hill_delta = clamp((hill_dot - 0.64) * 1.65, -0.34, 0.34);

    // Biyom karışımı (ova -> orman -> bozkır -> çöl -> yayla/kaya -> kar/tundra)
    vec3 terrain_col = BIO_PLAINS;
    terrain_col = mix(terrain_col, BIO_FOREST, smoothstep(0.18, 0.82, veg) * 0.86);
    float steppe_w = smoothstep(0.18, 0.48, arid) * (1.0 - smoothstep(0.55, 0.80, arid));
    terrain_col = mix(terrain_col, BIO_STEPPE, steppe_w * 0.78);
    float desert_w = smoothstep(0.42, 0.82, arid);
    // Çölde çok ince rüzgar kumulu dokusu
    float dune = sin(uv.x * 520.0 + uv.y * 280.0 + g1 * 3.0) * 0.5 + 0.5;
    vec3 desert_sand = BIO_DESERT * mix(0.975, 1.025, dune);
    terrain_col = mix(terrain_col, desert_sand, desert_w * 0.92);
    terrain_col = mix(terrain_col, BIO_HIGHLAND, smoothstep(0.42, 0.78, elev) * 0.72);
    float snow_w = smoothstep(0.46, 0.86, max(cold, smoothstep(0.72, 0.94, elev)));
    terrain_col = mix(terrain_col, BIO_SNOW, snow_w * 0.88);

    // Kabartma ışığını araziye uygula
    vec3 terrain_shaded = terrain_col * (1.0 + hill_delta * 0.66);

    // --- 3. KÜÇÜK ADA & DAR YARIMADA SDF KOYULAŞMA DÜZELTMESİ ---
    // Dar adalarda (Ege, Dalmaçya, Mora, güney İtalya) coast_sdf 0.5'e yakın kaldığı için
    // koyu kenar pigmentini yumuşatarak adaların kararmasını engelliyoruz.
    float land_depth = clamp((coast_sdf - 0.5) * 2.0, 0.0, 1.0);
    float narrow_damp = smoothstep(0.004, 0.062, land_depth);

    // --- 4. HARİTA MODU RENK KARIŞIMI ---
    vec3 land_col = DESERT_PAPER;

    if (map_mode == 1) {
        // FİZİKİ / ARAZİ MODU: %100 fiziki biyom + güçlü hillshading, sınırda çok hafif siyasi ipucu
        land_col = terrain_shaded;
        if (prov_id >= 2) {
            vec3 pol_hint = fetch_lut_color(prov_id).rgb;
            float border_band = (1.0 - smoothstep(0.0, 0.16, country_d)) * mix(0.45, 1.0, narrow_damp);
            land_col = mix(land_col, pol_hint, border_band * 0.22);
        }
    } else if (prov_id >= 2) {
        vec3 rich_col = fetch_lut_color(prov_id).rgb;

        if (map_mode == 0) {
            // SİYASİ MOD: Aydınlık Victoria 3 suluboya + yaklaştıkça beliren fiziki kabartma
            vec3 interior_col = mix(rich_col, PARCHMENT_CREAM, 0.42);
            vec3 edge_pigment = mix(rich_col * 0.97, rich_col * 0.84, narrow_damp);

            float wc_jitter = (paper - 0.5) * 0.055;
            float wc_d = clamp(country_d + wc_jitter, 0.0, 1.0);
            float wc_soft  = (1.0 - smoothstep(0.0, 0.38, wc_d)) * mix(0.40, 1.0, narrow_damp);
            float wc_crisp = (1.0 - smoothstep(0.0, 0.12, wc_d)) * mix(0.30, 1.0, narrow_damp);
            vec3 pol_col = mix(interior_col, edge_pigment, wc_soft * 0.48 + wc_crisp * 0.26);

            // Yakınlaştıkça (1.35x -> 3.8x) fiziki arazi & kabartma yumuşakça belirir
            float zoom_relief = smoothstep(1.35, 3.85, zoom_level);
            float biome_mix = mix(0.08, 0.34, zoom_relief);
            float hill_str  = mix(0.20, 0.46, zoom_relief);
            land_col = mix(pol_col, terrain_col, biome_mix) * (1.0 + hill_delta * hill_str);
        } else {
            // DİPLOMATİK (2) / EKONOMİ (3) / KÜLTÜR-DİN (4): Temiz tematik renk + hafif kabartma
            vec3 interior_col = mix(rich_col, PARCHMENT_CREAM, 0.20);
            vec3 edge_pigment = mix(rich_col * 0.96, rich_col * 0.82, narrow_damp);
            float wc_soft = (1.0 - smoothstep(0.0, 0.28, country_d)) * mix(0.40, 1.0, narrow_damp);
            land_col = mix(interior_col, edge_pigment, wc_soft * 0.42);
            land_col *= (1.0 + hill_delta * 0.26);
        }
    } else {
        // Sahipsiz / Sömürgeleştirilmemiş kara (Sahra, Arabistan içi, Avustralya içi vb.):
        // Siyasi modda bile harika bir fiziki parşömen arazi görünümü!
        land_col = mix(DESERT_PAPER, terrain_shaded, 0.68);
    }

    // Kıyı içi çok hafif gölge (dar adalarda yumuşatılmış -> kararma yok!)
    float inland_shadow = (1.0 - smoothstep(0.5, 0.530, coast_sdf)) * mix(0.30, 1.0, narrow_damp);
    land_col = mix(land_col, INK_SEPIA, inland_shadow * 0.10);

    // --- 5. ÜLKE ÇAPINDA VURGU + HOVER + SEÇİLİ VİLAYET ---
    if (selected_country_id > 0 && country_id == selected_country_id && prov_id != selected_id) {
        land_col = mix(land_col, COUNTRY_GLOW, 0.15);
    }
    if (prov_id >= 2 && prov_id == hovered_id) {
        land_col = mix(land_col, vec3(0.99, 0.96, 0.87), 0.17);
    }
    if (prov_id >= 2 && prov_id == selected_id) {
        land_col = mix(land_col, SELECT_GOLD, 0.26);
    }

    // Temiz ince pamuk kağıt dokusu + çok hafif kabartma
    land_col *= mix(0.955, 1.045, paper);
    land_col += paper_slope * 0.011;

    COLOR = vec4(land_col, 1.0);
}
