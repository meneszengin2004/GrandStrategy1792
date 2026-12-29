shader_type spatial;
render_mode cull_back;

uniform sampler2D ids_tex : filter_nearest, repeat_disable;
uniform sampler2D lut_tex : source_color, filter_nearest, repeat_disable;
uniform sampler2D mode_lut : source_color, filter_nearest, repeat_disable;
uniform sampler2D rim_tex : filter_linear, repeat_disable;
uniform sampler2D terrain_tex : filter_linear, repeat_disable;
uniform sampler2D normal_tex : filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D coast_tex : filter_linear, repeat_disable;
uniform sampler2D bathy_tex : filter_linear, repeat_disable;
uniform sampler2D parchment_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D borders_tex : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D rivers_tex : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D ocean_details_tex : source_color, filter_linear_mipmap_anisotropic, repeat_disable;

uniform sampler2D detail_grass_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D detail_grass_norm : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D detail_rock_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D detail_rock_norm : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D detail_forest_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D detail_forest_norm : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D detail_sand_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D detail_sand_norm : filter_linear_mipmap_anisotropic, repeat_enable;
uniform float has_detail_tex = 0.0;
// 0.0 = legacy single-channel rim.png (fast 8-tap fallback)
// 1.0 = packed RGB rim.png (R=province SDF, G=national SDF, B=coast SDF -> 0 extra taps)
uniform float has_packed_rim = 0.0;

uniform vec2 map_size = vec2(800.0, 528.0);
uniform vec2 miller_bounds = vec2(1.754944, -1.095569);
uniform float height_scale = 5.8;
uniform float cam_dist = 180.0;
uniform int hovered_id = -1;
uniform int selected_id = -1;
uniform int map_mode = 0;
uniform float atlas_blend = 0.0;
uniform int atlas_debug = 0;
uniform float season_phase = 0.025;
uniform vec3 sun_dir = vec3(-0.59, 0.54, -0.59);
uniform float auto_paper_zoom = 1.0;
uniform float paper_zoom_start = 260.0;
uniform float paper_zoom_end = 420.0;

varying vec2 muv;
varying vec3 v_world_pos;

// Mesafe dokusu kodlamalari — tools/bake_map_sdf.py ile birebir ayni olmali
const float SHORE = 0.366;
const float SEA_RANGE_PX = 60.0;
const float NATION_RANGE_PX = 47.0;
const float COAST_RANGE_PX = 24.0;
const float UNITS_PER_PX = 0.1953; // 800 birim / 4096 px

// parchment_tile_2048.png ortalama lineer parlakligi
const float PARCH_MEAN = 0.604;

// ALBEDO lineer uzaydadir; goze gore (sRGB) secilen palet renkleri buradan gecer
vec3 srgb(vec3 c) {
    return pow(c, vec3(2.2));
}

int decode(vec4 c) {
    return int(c.r * 255.0 + 0.5) + int(c.g * 255.0 + 0.5) * 256;
}

float hash21(vec2 p) {
    p = fract(p * vec2(127.1, 311.7));
    p += dot(p, p + 34.53);
    return fract(p.x * p.y);
}

float vnoise(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = hash21(i);
    float b = hash21(i + vec2(1.0, 0.0));
    float c = hash21(i + vec2(0.0, 1.0));
    float d = hash21(i + vec2(1.0, 1.0));
    return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

float fbm3(vec2 p) {
    float v = 0.0;
    float a = 0.54;
    for (int i = 0; i < 3; i++) {
        v += a * vnoise(p);
        p = p * 2.07 + vec2(17.1, 31.7);
        a *= 0.48;
    }
    return v;
}

// Faz 2: Keskin dag sirtlari icin 2 oktavli sirt (ridged) gurultusu
float ridged2(vec2 p) {
    float r1 = 1.0 - abs(vnoise(p) * 2.0 - 1.0);
    r1 = r1 * r1;
    vec2 p2 = mat2(vec2(0.80, -0.60), vec2(0.60, 0.80)) * p * 2.18 + vec2(11.3, 27.9);
    float r2 = 1.0 - abs(vnoise(p2) * 2.0 - 1.0);
    r2 = r2 * r2;
    return clamp(r1 * 0.68 + r2 * 0.32, 0.0, 1.0);
}

// Faz 2: Victoria 3 tarzi organik tarla parselleri (dondurulmus ve hafif kivrilmis izgara)
vec3 farm_parcel_layer(vec2 wp, out float hedge_mask) {
    vec2 warp = vec2(vnoise(wp * 0.19), vnoise(wp * 0.19 + vec2(19.7, 8.3))) - 0.5;
    mat2 rot = mat2(vec2(0.88, -0.47), vec2(0.47, 0.88));
    vec2 p = rot * (wp * 0.92 + warp * 1.35);

    vec2 cell = floor(p);
    vec2 f = fract(p);

    float h1 = hash21(cell);
    float h2 = hash21(cell + vec2(37.2, 13.7));
    // Buyuk parselleri 2 alt seride bol
    float sub_split = step(0.48, h1);
    float edge_sub = sub_split * (1.0 - smoothstep(0.025, 0.075, abs(f.y - 0.5)));

    vec2 d_edge = min(f, 1.0 - f);
    float border = 1.0 - smoothstep(0.028, 0.085, min(d_edge.x, d_edge.y));
    hedge_mask = clamp(max(border, edge_sub * 0.72), 0.0, 1.0);

    // Parsel ici hafif surulmus iz (furrow) doku cizgileri
    float dir_sel = step(0.5, h2);
    float furrow_coord = mix(f.x, f.y, dir_sel);
    float furrow = 0.5 + 0.5 * sin(furrow_coord * 44.0 + h1 * 12.0);

    // 4 dogal ekin tonu: hasat sarisi, zeytin yesili, nadas kahvesi, soluk cayir
    vec3 crop_col = srgb(mix(vec3(0.40, 0.47, 0.24), vec3(0.58, 0.52, 0.29), h1));
    crop_col = mix(crop_col, srgb(vec3(0.50, 0.44, 0.28)), step(0.72, h2) * 0.65);
    crop_col *= 0.93 + 0.14 * furrow;
    return crop_col;
}

vec3 lookup_pol(int pid) {
    int cp = clamp(pid, 0, 4095);
    return texelFetch(lut_tex, ivec2(cp % 256, cp / 256), 0).rgb;
}

// 4-tap sub-pixel Hermite political color sampling without sea/unclaimed bleed
vec3 sample_pol_smooth(vec2 uv, vec2 id_sz, int fallback_id) {
    vec2 px = uv * id_sz - 0.5;
    vec2 p0 = floor(px);
    vec2 f = fract(px);
    f = f * f * (3.0 - 2.0 * f);

    vec2 inv_sz = 1.0 / id_sz;
    int i00 = decode(textureLod(ids_tex, (p0 + vec2(0.5, 0.5)) * inv_sz, 0.0));
    int i10 = decode(textureLod(ids_tex, (p0 + vec2(1.5, 0.5)) * inv_sz, 0.0));
    int i01 = decode(textureLod(ids_tex, (p0 + vec2(0.5, 1.5)) * inv_sz, 0.0));
    int i11 = decode(textureLod(ids_tex, (p0 + vec2(1.5, 1.5)) * inv_sz, 0.0));

    if (i00 == i10 && i00 == i01 && i00 == i11) {
        return lookup_pol(i00 >= 2 ? i00 : fallback_id);
    }

    vec3 fb = lookup_pol(fallback_id >= 2 ? fallback_id : max(max(i00, i10), max(i01, i11)));
    float w00 = (1.0 - f.x) * (1.0 - f.y) * ((i00 >= 2) ? 1.0 : 0.0);
    float w10 = f.x * (1.0 - f.y) * ((i10 >= 2) ? 1.0 : 0.0);
    float w01 = (1.0 - f.x) * f.y * ((i01 >= 2) ? 1.0 : 0.0);
    float w11 = f.x * f.y * ((i11 >= 2) ? 1.0 : 0.0);
    float wsum = w00 + w10 + w01 + w11;
    if (wsum < 0.0001) return fb;

    vec3 sum =
        ((i00 >= 2) ? lookup_pol(i00) : fb) * w00 +
        ((i10 >= 2) ? lookup_pol(i10) : fb) * w10 +
        ((i01 >= 2) ? lookup_pol(i01) : fb) * w01 +
        ((i11 >= 2) ? lookup_pol(i11) : fb) * w11;
    return sum / wsum;
}

float height_weight(float hA, float hB, float factor, float sharpness) {
    if (factor <= 0.001) return 0.0;
    if (factor >= 0.999) return 1.0;
    float a = (1.0 - factor) * (0.42 + hA * 0.58);
    float b = factor * (0.42 + hB * 0.58);
    float m = max(a, b) - sharpness;
    float wa = max(a - m, 0.0);
    float wb = max(b - m, 0.0);
    return wb / max(wa + wb, 0.0001);
}

// det_rgb lineer; mean_luma dokunun kendi ortalamasi, boylece detay biyomu koyulastirmaz
vec3 detail_modulate(vec3 base_biome, vec3 det_rgb, float strength, float mean_luma) {
    float det_luma = dot(det_rgb, vec3(0.299, 0.587, 0.114));
    vec3 tone = vec3(det_luma / mean_luma) + (det_rgb - vec3(det_luma)) * 0.8;
    return base_biome * mix(vec3(1.0), clamp(tone, vec3(0.62), vec3(1.45)), strength);
}

// Detay normalleri BC5 (RG) import edilir: mavi kanal gelmez, Z yeniden kurulur
vec3 tangent_normal(vec2 rg) {
    vec2 xy = rg * 2.0 - 1.0;
    return vec3(xy, sqrt(max(1.0 - dot(xy, xy), 0.0)));
}

void sample_detail(
    sampler2D alb_tex,
    sampler2D nrm_tex,
    vec2 wp,
    vec2 dwp_x,
    vec2 dwp_y,
    float base_scale,
    float blend_w,
    float ultra_close,
    out vec4 alb,
    out vec3 nrm
) {
    float s = base_scale * 1.18;
    mat2 rot = mat2(vec2(0.80, -0.60), vec2(0.60, 0.80));
    mat2 inv_rot = mat2(vec2(0.80, 0.60), vec2(-0.60, 0.80));

    vec2 uv1 = wp * s;
    vec2 dx1 = dwp_x * s;
    vec2 dy1 = dwp_y * s;

    float s2 = s * 0.42;
    vec2 uv2 = (rot * wp) * s2 + vec2(0.31, 0.73);
    vec2 dx2 = (rot * dwp_x) * s2;
    vec2 dy2 = (rot * dwp_y) * s2;

    vec4 a1 = textureGrad(alb_tex, uv1, dx1, dy1);
    vec4 a2 = textureGrad(alb_tex, uv2, dx2, dy2);
    alb = mix(a1, a2, blend_w * 0.48);

    vec3 n1 = tangent_normal(textureGrad(nrm_tex, uv1, dx1, dy1).rg);
    vec3 n2 = tangent_normal(textureGrad(nrm_tex, uv2, dx2, dy2).rg);
    n2.xy = inv_rot * n2.xy;
    nrm = normalize(mix(n1, n2, blend_w * 0.48));

    if (ultra_close > 0.01) {
        float s3 = s * 2.8;
        vec2 uv3 = wp * s3 + vec2(0.17, 0.41);
        vec3 n3 = tangent_normal(textureGrad(nrm_tex, uv3, dwp_x * s3, dwp_y * s3).rg);
        nrm = normalize(vec3(nrm.xy + n3.xy * (0.34 * ultra_close), nrm.z));
    }
}

vec3 rnm_blend_yup(vec3 n_macro, vec3 det_xzy, float strength) {
    vec3 t = vec3(n_macro.x, n_macro.z, max(n_macro.y, 0.14)) + vec3(0.0, 0.0, 1.0);
    vec3 u = vec3(-det_xzy.x * strength, -det_xzy.y * strength, max(det_xzy.z, 0.16));
    vec3 r = t * (dot(t, u) / max(t.z, 0.001)) - u;
    return normalize(vec3(r.x, max(r.z, 0.10), r.y));
}

// Fast 8-tap fallback (only used when has_packed_rim < 0.5)
float sample_national_ribbon_fast(vec2 uv, vec2 px_step, int cur_id, vec3 cur_pol) {
    float hits = 0.0;
    vec2 dirs[8] = vec2[8](
        vec2( 1.0,  0.0) * 12.0, vec2(-1.0,  0.0) * 12.0,
        vec2( 0.0,  1.0) * 12.0, vec2( 0.0, -1.0) * 12.0,
        vec2( 0.707,  0.707) * 6.0, vec2(-0.707,  0.707) * 6.0,
        vec2( 0.707, -0.707) * 6.0, vec2(-0.707, -0.707) * 6.0
    );
    for (int i = 0; i < 8; i++) {
        int nid = decode(textureLod(ids_tex, uv + dirs[i] * px_step, 0.0));
        if (nid != cur_id && nid >= 2) {
            vec3 npol = lookup_pol(nid);
            float diff = length(npol - cur_pol);
            if (diff > 0.032) {
                hits += (i < 4) ? 0.16 : 0.28;
            }
        }
    }
    return smoothstep(0.08, 0.62, hits);
}

void vertex() {
    vec3 world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    muv = world_pos.xz / map_size;
    vec2 vuv = vec2(fract(muv.x), clamp(muv.y, 0.0, 1.0));
    float coast_raw = textureLod(coast_tex, vuv, 0.0).r;
    float land_t = smoothstep(0.366, 0.58, coast_raw);
    float elev = textureLod(terrain_tex, vuv, 0.0).r;
    float h = mix(0.0, pow(max(elev, 0.0), 1.08) * height_scale + 0.16, land_t);
    float flat_h = mix(0.0, 0.10, land_t);
    VERTEX.y = mix(h, flat_h, atlas_blend);
    v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
    // --- All derivatives and primary texture reads BEFORE branching (Vulkan safe) ---
    vec3 cam_world = INV_VIEW_MATRIX[3].xyz;
    vec3 view_dir = normalize(cam_world - v_world_pos);
    vec3 s_dir = normalize(sun_dir);
    float frag_dist = length(cam_world - v_world_pos);
    vec2 wp = muv * map_size;

    vec2 dwp_x = dFdx(wp);
    vec2 dwp_y = dFdy(wp);
    vec2 fuv = max(fwidth(muv), vec2(0.00001));
    float max_fuv = max(fuv.x, fuv.y);

    vec2 wuv = vec2(fract(muv.x), clamp(muv.y, 0.0, 1.0));
    float coast_raw = texture(coast_tex, wuv).r;
    float fw_c = max(fwidth(coast_raw), 0.0012);
    float depth = texture(bathy_tex, wuv).r;
    vec4 terr = texture(terrain_tex, wuv);
    vec3 n_baked = texture(normal_tex, wuv).rgb * 2.0 - 1.0;
    vec4 rim_sample = texture(rim_tex, wuv);
    float rim_dist = rim_sample.r;
    float nat_sdf = (has_packed_rim > 0.5) ? rim_sample.g : rim_dist;

    vec2 id_sz = vec2(textureSize(ids_tex, 0));
    vec2 id_step = 1.0 / id_sz;
    int raw_id = decode(textureLod(ids_tex, wuv, 0.0));

    vec4 bdr = texture(borders_tex, wuv);
    vec4 riv = texture(rivers_tex, wuv);
    float fw_riv = max(fwidth(riv.a), 0.020);
    vec4 ocd = texture(ocean_details_tex, wuv);

    vec2 g_uv = muv * vec2(18.0, 12.0);
    vec2 g_fw = max(fwidth(g_uv), vec2(0.0005));

    vec3 parch_a = texture(parchment_tex, muv * vec2(7.0, 4.6)).rgb;
    vec3 parch_b = texture(parchment_tex, muv * vec2(18.0, 11.8) + vec2(0.37, 0.21)).rgb;
    vec3 parch_c = texture(parchment_tex, muv * vec2(46.0, 30.2) + vec2(0.13, 0.61)).rgb;

    float zoom_paper = (map_mode == 0)
        ? smoothstep(paper_zoom_start, paper_zoom_end, cam_dist) * auto_paper_zoom
        : 0.0;
    float paper_mix = clamp(max(atlas_blend, zoom_paper), 0.0, 1.0);

    float close_detail = 1.0 - smoothstep(35.0, 235.0, cam_dist);
    float ultra_close = 1.0 - smoothstep(18.0, 95.0, cam_dist);

    vec3 parch = mix(mix(parch_a, parch_b, 0.36), parch_c, 0.16 * (1.0 - smoothstep(110.0, 320.0, cam_dist)));
    float parch_luma = dot(parch, vec3(0.299, 0.587, 0.114));
    float grain = (parch_luma - 0.80) * 0.075;

    // --- Crisp SDF + fwidth AA shoreline mask (raw_id selection untouched) ---
    int id = raw_id;
    float aa_w = clamp(fw_c * 1.15, 0.0018, 0.018);
    float land_aa = smoothstep(0.366 - aa_w, 0.366 + aa_w, coast_raw);

    if (raw_id == 0 && coast_raw > 0.50) {
        int n1 = decode(textureLod(ids_tex, muv + vec2(id_step.x * 2.0, 0.0), 0.0));
        int n2 = decode(textureLod(ids_tex, muv - vec2(id_step.x * 2.0, 0.0), 0.0));
        int n3 = decode(textureLod(ids_tex, muv + vec2(0.0, id_step.y * 2.0), 0.0));
        int n4 = decode(textureLod(ids_tex, muv - vec2(0.0, id_step.y * 2.0), 0.0));
        int enclosed = ((n1 >= 2) ? 1 : 0) + ((n2 >= 2) ? 1 : 0) + ((n3 >= 2) ? 1 : 0) + ((n4 >= 2) ? 1 : 0);
        if (enclosed >= 3) {
            id = max(max(n1, n2), max(n3, n4));
            land_aa = 1.0;
        }
    } else if (raw_id >= 2 && coast_raw < 0.34) {
        land_aa = max(land_aa, smoothstep(0.28, 0.36, coast_raw));
    } else if (raw_id == 0 && coast_raw > 0.366 - aa_w) {
        int c1 = decode(textureLod(ids_tex, muv + vec2(id_step.x * 1.5, 0.0), 0.0));
        int c2 = decode(textureLod(ids_tex, muv - vec2(id_step.x * 1.5, 0.0), 0.0));
        int c3 = decode(textureLod(ids_tex, muv + vec2(0.0, id_step.y * 1.5), 0.0));
        int c4 = decode(textureLod(ids_tex, muv - vec2(0.0, id_step.y * 1.5), 0.0));
        int best_n = max(max(c1, c2), max(c3, c4));
        if (best_n >= 2) id = best_n;
    }

    vec3 water_col_out = vec3(0.0);
    vec3 water_emit = vec3(0.0);
    vec3 water_n_out = vec3(0.0, 1.0, 0.0);
    float water_spec = 0.08;
    float water_rough = 0.78;

    if (land_aa < 0.998) {
        float shallow = smoothstep(0.08, SHORE, coast_raw);
        float sea_px = max(SHORE - coast_raw, 0.0) / SHORE * SEA_RANGE_PX; // kiyidan uzaklik (px)
        float sea_u = sea_px * UNITS_PER_PX;                                // ayni uzaklik (3D birim)
        float fw_px = fw_c / SHORE * SEA_RANGE_PX;

        vec3 sea_fine_parch = mix(parch_b, parch_c, 0.55);
        float sea_fine_luma = dot(sea_fine_parch, vec3(0.299, 0.587, 0.114));
        float sea_tone = clamp(mix(1.0, sea_fine_luma / PARCH_MEAN, 0.34), 0.93, 1.05);

        vec3 paper_sea = mix(
            srgb(vec3(0.62, 0.71, 0.71)),
            srgb(vec3(0.43, 0.54, 0.58)),
            smoothstep(0.14, 0.92, depth)
        ) * sea_tone;

        float coast_halo = exp(-sea_px / 4.2);
        paper_sea = mix(paper_sea, srgb(vec3(0.82, 0.83, 0.78)) * sea_tone, coast_halo * 0.28);

        float line_aa = max(fw_px, 0.30);
        float line_fade = 1.0 - smoothstep(1.6, 4.2, fw_px);
        float ripple1 = 1.0 - smoothstep(0.18, 0.18 + line_aa * 0.82, abs(sea_px - 2.5));
        float ripple2 = 1.0 - smoothstep(0.16, 0.16 + line_aa * 0.92, abs(sea_px - 5.3));
        float ripple3 = 1.0 - smoothstep(0.15, 0.15 + line_aa * 1.05, abs(sea_px - 8.6));
        paper_sea = mix(paper_sea, srgb(vec3(0.33, 0.41, 0.44)), (ripple1 * 0.14 + ripple2 * 0.08 + ripple3 * 0.045) * line_fade);

        float shore_hair = 1.0 - smoothstep(0.22, 0.22 + line_aa * 0.82, abs(sea_px - 0.85));
        paper_sea = mix(paper_sea, srgb(vec3(0.26, 0.31, 0.32)), shore_hair * 0.26 * line_fade);

        vec3 ocean = paper_sea;
        vec3 wn = vec3(0.0, 1.0, 0.0);

        if (paper_mix < 0.995) {
            float t = TIME * 0.68;

            // Derin mavi -> sahanlik -> dar turkuaz serit
            vec3 phys_ocean = mix(srgb(vec3(0.130, 0.305, 0.385)), srgb(vec3(0.085, 0.215, 0.305)), smoothstep(0.25, 0.95, depth));
            phys_ocean = mix(phys_ocean, srgb(vec3(0.175, 0.400, 0.450)), exp(-sea_u / 2.4) * 0.75);
            phys_ocean = mix(phys_ocean, srgb(vec3(0.320, 0.535, 0.520)), exp(-sea_u / 0.55) * 0.80);
            phys_ocean *= 0.90 + 0.20 * vnoise(wp * 0.055 + vec2(t * 0.02, -t * 0.013));

            float w1 = sin(dot(wp, vec2(0.42, 0.22)) + t * 0.88);
            float w2 = sin(dot(wp, vec2(-0.31, 0.52)) + t * 1.12);
            float w3 = sin(dot(wp, vec2(0.68, -0.38)) + t * 1.30);
            float w4 = sin(dot(wp, vec2(-0.55, -0.44)) + t * 0.70);
            // Dondurulmus, bagimsiz X/Z kanal dalga normali: eksen hizali kare izgarayi onler
            mat2 wrot_a = mat2(vec2(0.84, -0.54), vec2(0.54, 0.84));
            mat2 wrot_b = mat2(vec2(0.47, 0.88), vec2(-0.88, 0.47));
            vec2 wp_a = wrot_a * wp;
            vec2 wp_b = wrot_b * wp;
            float rip_x = (fbm3(wp_a * 0.42 + vec2(t * 0.14, -t * 0.09)) - 0.5) * 0.052;
            float rip_z = (fbm3(wp_b * 0.46 + vec2(-t * 0.11, t * 0.13) + vec2(17.3, 9.1)) - 0.5) * 0.052;
            float fine_x = (sin(dot(wp_a, vec2(2.35, 1.41)) + t * 1.45) * 0.5 + sin(dot(wp_b, vec2(-1.72, 2.88)) - t * 1.18) * 0.5) * 0.016 * ultra_close;
            float fine_z = (sin(dot(wp_b, vec2(2.12, -1.63)) + t * 1.28) * 0.5 + sin(dot(wp_a, vec2(1.54, 2.61)) - t * 1.52) * 0.5) * 0.016 * ultra_close;
            float wave_scale = 0.45 + 0.55 * close_detail;
            vec3 wn_phys = normalize(vec3(
                (w1 * 0.010 + w3 * 0.008 + rip_x + fine_x) * wave_scale,
                1.0,
                (w2 * 0.010 + w4 * 0.007 + rip_z + fine_z) * wave_scale
            ));

            float ndotv = clamp(dot(wn_phys, view_dir), 0.0, 1.0);
            float fresnel = pow(1.0 - ndotv, 4.2);
            phys_ocean = mix(phys_ocean, srgb(vec3(0.55, 0.68, 0.78)), fresnel * 0.35);

            // Faz 52: Sig kiyi sularinda gunesli kostik desenleri (Ege, Bogazlar, Nil Deltasi)
            float caustic_fade = (1.0 - smoothstep(70.0, 175.0, cam_dist)) * exp(-sea_u / 1.45);
            if (caustic_fade > 0.01) {
                float ca1 = abs(vnoise(wp_a * 1.35 + vec2(t * 0.18, -t * 0.12)) - 0.5);
                float ca2 = abs(vnoise(wp_b * 1.65 + vec2(-t * 0.14, t * 0.16) + vec2(9.2, 4.7)) - 0.5);
                float caustics = pow(1.0 - clamp((ca1 + ca2) * 1.35, 0.0, 1.0), 2.4);
                phys_ocean += srgb(vec3(0.24, 0.56, 0.58)) * caustics * caustic_fade * 0.28;
            }

            // Faz 52: Cift katmanli kirik kiyi kopugu (ic kiyi + geri cekilen dis dalga halkasi)
            float surf_fade = 1.0 - smoothstep(65.0, 160.0, cam_dist);
            float foam_n = vnoise(wp * 2.35 + vec2(t * 0.24, -t * 0.18));
            float foam_phase = sea_u * 13.5 - t * 1.65 + vnoise(wp * 0.65) * 4.8;
            float foam_wave = 0.5 + 0.5 * sin(foam_phase);
            float inner_foam = (1.0 - smoothstep(0.03, 0.24, sea_u)) * smoothstep(0.26, 0.72, foam_n) * (0.48 + 0.52 * foam_wave);
            float outer_ring = (1.0 - smoothstep(0.18, 0.62, sea_u)) * smoothstep(0.62, 0.96, foam_wave) * smoothstep(0.42, 0.80, foam_n) * 0.42;
            float foam = clamp(inner_foam + outer_ring, 0.0, 1.0) * surf_fade;
            phys_ocean = mix(phys_ocean, srgb(vec3(0.86, 0.92, 0.90)), foam * 0.68);

            // Cift loblu altin saat gunes yansimasi (genis ipeksi parilti + keskin nokta)
            vec3 half_v = normalize(s_dir + view_dir);
            float ndh = max(dot(wn_phys, half_v), 0.0);
            float spec_broad = pow(ndh, 24.0);
            float spec_sharp = pow(ndh, 136.0);
            vec3 glint_col = srgb(vec3(1.0, 0.93, 0.78));
            phys_ocean += glint_col * (spec_broad * 0.045 + spec_sharp * 0.095);
            water_emit = glint_col * spec_sharp * 0.055 * (1.0 - paper_mix) * smoothstep(0.25, 1.4, sea_u);

            ocean = mix(phys_ocean, paper_sea, paper_mix);
            wn = normalize(mix(wn_phys, vec3(0.0, 1.0, 0.0), paper_mix));
        }

        vec2 g_f = abs(fract(g_uv - 0.5) - 0.5) / g_fw;
        float grid_line = 1.0 - min(min(g_f.x, g_f.y), 1.0);
        float grid_alpha = mix(0.020, 0.17, paper_mix) * (1.0 - smoothstep(0.015, 0.055, max(g_fw.x, g_fw.y)));
        vec3 grid_col = srgb(mix(vec3(0.76, 0.68, 0.50), vec3(0.28, 0.31, 0.32), paper_mix));
        ocean = mix(ocean, grid_col, grid_line * grid_alpha * (1.0 - shallow * 0.88));

        if (coast_raw < 0.42) {
            float ocd_zoom = map_mode == 3 ? 1.0 : smoothstep(95.0, 175.0, cam_dist);
            float ocd_str = map_mode == 3 ? 0.96 : mix(0.24, 0.90, paper_mix);
            vec3 ocd_col = map_mode == 3 ? mix(ocd.rgb, srgb(vec3(0.20, 0.45, 0.62)), 0.65) : ocd.rgb;
            ocean = mix(ocean, ocd_col, ocd.a * ocd_str * ocd_zoom * (1.0 - smoothstep(0.26, 0.42, coast_raw)));
        }

        water_col_out = ocean;
        water_n_out = wn;
        water_spec = mix(0.28, 0.06, paper_mix);
        water_rough = mix(0.40, 0.86, paper_mix);
    }

    vec3 land_col_out = vec3(0.0);
    vec3 land_emit = vec3(0.0);
    vec3 land_n_out = vec3(0.0, 1.0, 0.0);
    float land_spec = 0.08;
    float land_rough = 0.88;

    if (land_aa > 0.002) {
        float elev = terr.r;
        float ny_safe = max(n_baked.y, 0.18);
        vec3 n_rel = normalize(vec3(n_baked.x * 2.05, max(n_baked.y, 0.18), n_baked.z * 2.05));
        float rel_slope = 1.0 - clamp(n_rel.y, 0.0, 1.0);

        float my_cur = mix(miller_bounds.x, miller_bounds.y, clamp((muv.y * 5280.0 - 280.0) / 5000.0, 0.0, 1.0));
        float lat_deg = degrees((atan(exp(my_cur * 0.8)) - 0.78539816) / 0.4);
        float abs_lat = abs(lat_deg);

        float macro_var = fbm3(wp * 0.085);
        float field_var = fbm3(wp * 0.30 + vec2(4.2, 1.9));
        float det_blend_w = smoothstep(0.32, 0.68, fbm3(wp * 0.055));

        float close_boost = mix(2.25, 1.05, smoothstep(32.0, 340.0, cam_dist));
        float n_str = mix(close_boost * 0.88, 0.34, paper_mix);
        vec3 n_macro = normalize(vec3(n_baked.x * n_str, ny_safe, n_baked.z * n_str));

        vec3 det_nrm = vec3(0.0, 0.0, 1.0);
        float det_rough = 0.86;
        float det_ao = 1.0;

        vec3 bio = srgb(vec3(0.36, 0.46, 0.22));
        if (id == 1 || map_mode == 0 || map_mode == 1 || map_mode == 5) {
            vec4 d_grass = vec4(0.48, 0.54, 0.34, 0.5);
            vec3 n_grass = vec3(0.0, 0.0, 1.0);
            vec4 d_forest = vec4(0.32, 0.44, 0.24, 0.5);
            vec3 n_forest = vec3(0.0, 0.0, 1.0);
            vec4 d_sand = vec4(0.76, 0.66, 0.48, 0.5);
            vec3 n_sand = vec3(0.0, 0.0, 1.0);
            vec4 d_rock = vec4(0.46, 0.44, 0.41, 0.5);
            vec3 n_rock = vec3(0.0, 0.0, 1.0);

            float pbr_vis = has_detail_tex * (1.0 - paper_mix) * (0.36 + 0.62 * close_detail);
            if (pbr_vis > 0.06) {
                sample_detail(detail_grass_tex, detail_grass_norm, wp, dwp_x, dwp_y, 0.115, det_blend_w, ultra_close, d_grass, n_grass);
                sample_detail(detail_forest_tex, detail_forest_norm, wp, dwp_x, dwp_y, 0.140, det_blend_w, ultra_close, d_forest, n_forest);
                sample_detail(detail_sand_tex, detail_sand_norm, wp, dwp_x, dwp_y, 0.095, det_blend_w, ultra_close, d_sand, n_sand);
                sample_detail(detail_rock_tex, detail_rock_norm, wp, dwp_x, dwp_y, 0.130, det_blend_w, ultra_close, d_rock, n_rock);
            }

            float patch_t = smoothstep(0.28, 0.72, macro_var * 0.55 + field_var * 0.45);
            vec3 base_temp = srgb(mix(vec3(0.31, 0.41, 0.20), vec3(0.49, 0.52, 0.27), patch_t));
            vec3 base_med  = srgb(mix(vec3(0.44, 0.45, 0.25), vec3(0.63, 0.55, 0.32), patch_t));
            vec3 base_tund = srgb(mix(vec3(0.45, 0.48, 0.36), vec3(0.55, 0.54, 0.43), macro_var));
            vec3 grass_base = mix(base_med, base_temp, smoothstep(30.0, 45.0, abs_lat));
            grass_base = mix(grass_base, base_tund, smoothstep(58.0, 70.0, abs_lat));
            // Sicak bozkir: kuraklik artarken cayir saman sarisina doner
            grass_base = mix(grass_base, srgb(vec3(0.27, 0.40, 0.19)), (1.0 - smoothstep(0.08, 0.26, terr.g)) * (1.0 - smoothstep(0.366, 0.48, coast_raw)) * 0.26);
            grass_base = mix(grass_base, srgb(vec3(0.64, 0.55, 0.33)), smoothstep(0.20, 0.56, terr.g) * 0.78);

            // Faz 2: Tarla parselleri (duz, verimli iliman/Akdeniz ovalarinda yakin zoom)
            float farm_vis = close_detail * (1.0 - paper_mix)
                * (1.0 - smoothstep(0.18, 0.34, elev))
                * (1.0 - smoothstep(0.038, 0.082, rel_slope))
                * (1.0 - smoothstep(0.36, 0.68, terr.g))
                * (1.0 - smoothstep(0.26, 0.46, terr.b))
                * smoothstep(0.385, 0.415, coast_raw)
                * smoothstep(18.0, 26.0, abs_lat) * (1.0 - smoothstep(54.0, 62.0, abs_lat));
            if (farm_vis > 0.02) {
                float hedge = 0.0;
                vec3 farm_col = farm_parcel_layer(wp, hedge);
                float farm_cluster = smoothstep(0.34, 0.72, fbm3(wp * 0.14 + vec2(9.1, 3.4)));
                float f_amt = farm_vis * (0.28 + 0.52 * farm_cluster);
                grass_base = mix(grass_base, farm_col, f_amt * 0.58);
                grass_base = mix(grass_base, grass_base * vec3(0.72, 0.76, 0.62), hedge * f_amt * 0.42);
            }

            vec3 grass_col = detail_modulate(grass_base, d_grass.rgb, clamp(pbr_vis * 0.95, 0.0, 1.0), 0.180);
            float cur_h = mix(0.48, d_grass.a, pbr_vis);
            vec3 cur_n = n_grass;
            bio = grass_col;

            float f_mask = smoothstep(0.16, 0.68, terr.b);
            float fw = height_weight(cur_h, d_forest.a, f_mask, 0.10);
            vec3 forest_base = srgb(mix(vec3(0.19, 0.30, 0.15), vec3(0.27, 0.37, 0.19), field_var));
            forest_base = mix(forest_base, srgb(vec3(0.18, 0.27, 0.20)), smoothstep(48.0, 65.0, abs_lat));
            bio = mix(bio, detail_modulate(forest_base, d_forest.rgb, clamp(pbr_vis * 0.88, 0.0, 1.0), 0.068), fw);
            cur_h = mix(cur_h, d_forest.a, fw);
            cur_n = normalize(mix(cur_n, n_forest, fw));

            float s_mask = smoothstep(0.40, 0.88, terr.g);
            float sw = height_weight(cur_h, d_sand.a, s_mask, 0.10);
            vec3 sand_base = srgb(mix(vec3(0.69, 0.57, 0.37), vec3(0.80, 0.68, 0.46), smoothstep(0.55, 0.95, terr.g)));
            bio = mix(bio, detail_modulate(sand_base, d_sand.rgb, clamp(pbr_vis * 0.95, 0.0, 1.0), 0.320), sw);
            cur_h = mix(cur_h, d_sand.a, sw);
            cur_n = normalize(mix(cur_n, n_sand, sw));

            float shore_band = 1.0 - smoothstep(0.366, 0.435, coast_raw);
            float flat_shore = shore_band * (1.0 - smoothstep(0.03, 0.12, elev)) * (1.0 - smoothstep(0.05, 0.16, rel_slope));
            bio = mix(bio, detail_modulate(srgb(vec3(0.72, 0.65, 0.49)), d_sand.rgb, clamp(pbr_vis * 0.78, 0.0, 1.0), 0.320), flat_shore * 0.55);
            cur_n = normalize(mix(cur_n, n_sand, flat_shore * 0.42));

            // Faz 2: Keskin dag sirtlari — yuksek ve egimli arazide sirt maskesi & yamaç kontrastı
            float mtn_zone = clamp(smoothstep(0.16, 0.42, elev) * 0.80 + smoothstep(0.055, 0.18, rel_slope) * 0.90, 0.0, 1.0);
            float ridge = (mtn_zone > 0.02) ? ridged2(wp * 0.22 + vec2(3.7, 8.1)) : 0.0;
            float ridge_crest = smoothstep(0.54, 0.92, ridge) * mtn_zone;
            float ridge_trough = (1.0 - smoothstep(0.18, 0.56, ridge)) * mtn_zone;

            float cliff_shore = shore_band * smoothstep(0.08, 0.22, rel_slope) * 0.75;
            float r_mask = clamp(smoothstep(0.30, 0.62, elev) * 0.74 + smoothstep(0.085, 0.21, rel_slope) * 0.94 + ridge_crest * 0.38 + cliff_shore, 0.0, 1.0);
            float r_break = mix(0.82, 1.15, fbm3(wp * 0.16 + vec2(5.3, 1.9)));
            float rw = smoothstep(0.18, 0.78, r_mask * r_break) * mix(0.75, 1.0, height_weight(cur_h, d_rock.a, r_mask, 0.22));
            vec3 rock_base = srgb(mix(vec3(0.50, 0.47, 0.41), vec3(0.68, 0.64, 0.57), smoothstep(0.24, 0.68, elev) * 0.72 + ridge_crest * 0.28));
            bio = mix(bio, detail_modulate(rock_base, d_rock.rgb, clamp(pbr_vis * 1.00, 0.0, 1.0), 0.138), rw);
            // Sirt zirvelerinde hafif aydinlanma, vadi/yarik diplerinde golge kontrastı
            bio *= 1.0 + ridge_crest * 0.10 - ridge_trough * 0.14;
            cur_h = mix(cur_h, clamp(d_rock.a + (ridge_crest - ridge_trough) * 0.14, 0.0, 1.0), rw);
            cur_n = normalize(mix(cur_n, n_rock, rw));
            det_rough = mix(0.88, 0.72, rw);

            float hemi_winter = cos(season_phase * 6.2831853) * (lat_deg >= 0.0 ? 1.0 : -1.0);
            float lat_snow = smoothstep(38.0, 68.0, abs_lat) * clamp(hemi_winter * 0.48 + 0.28, 0.0, 1.0);
            float cliff_shed = 1.0 - smoothstep(0.22, 0.46, rel_slope);
            float snow_raw = terr.a + max(elev - (0.34 - hemi_winter * 0.12), 0.0) * 1.12 + lat_snow * 0.36 + ridge_crest * 0.14 - ridge_trough * 0.08;
            float snow_mask = height_weight(cur_h, 1.0 - cur_h * 0.45, clamp(smoothstep(0.36, 0.68, snow_raw) * mix(0.20, 1.0, cliff_shed), 0.0, 1.0), 0.065);
            float snow_sun = clamp(dot(n_macro, s_dir) * 0.5 + 0.5, 0.0, 1.0);
            vec3 snow_col = srgb(mix(vec3(0.80, 0.85, 0.93), vec3(0.97, 0.96, 0.95), snow_sun));
            bio = mix(bio, snow_col, snow_mask);
            cur_n = normalize(mix(cur_n, vec3(0.0, 0.0, 1.0), snow_mask * 0.60));
            det_rough = mix(det_rough, 0.50, snow_mask);

            float wet_line = 1.0 - smoothstep(0.366, 0.388, coast_raw);
            bio *= (1.0 - wet_line * 0.20);
            det_rough = mix(det_rough, 0.32, wet_line * (1.0 - paper_mix));

            det_nrm = cur_n;
            det_ao = mix(1.0, 0.94 + cur_h * 0.08, pbr_vis * 0.35);
        }

        float valley_ao = clamp(1.0 - rel_slope * 0.30 * (1.0 - smoothstep(0.40, 0.85, elev)), 0.76, 1.0) * det_ao;
        float relief_sun = (dot(n_rel, s_dir) - dot(vec3(0.0, 1.0, 0.0), s_dir)) * smoothstep(0.04, 0.16, rel_slope);
        bio *= valley_ao * (1.0 + clamp(relief_sun * 0.22, -0.10, 0.16) * (1.0 - paper_mix));

        float rnm_str = has_detail_tex * mix(0.30, 0.82, close_detail) * (1.0 - paper_mix);
        vec3 n = (rnm_str > 0.01) ? rnm_blend_yup(n_macro, det_nrm, rnm_str) : n_macro;

        if (id <= 1) {
            float stipple = vnoise(muv * vec2(1250.0, 820.0));
            float dune_wave = sin((muv.x * 165.0 + muv.y * 85.0) + stipple * 3.8) * 0.5 + 0.5;
            vec3 desert_paper = srgb(mix(vec3(0.86, 0.80, 0.66), vec3(0.78, 0.70, 0.56), dune_wave * 0.26 + (1.0 - valley_ao) * 0.55));
            float parch_tone = clamp(mix(1.0, parch_luma / PARCH_MEAN, 0.42), 0.93, 1.05);
            vec3 paper_uncol = desert_paper * parch_tone;
            if (map_mode == 1) land_col_out = bio;
            else if (map_mode == 2) land_col_out = paper_uncol;
            else {
                float mid_far = smoothstep(130.0, 290.0, cam_dist);
                land_col_out = mix(mix(bio, desert_paper * valley_ao, mid_far * 0.42), paper_uncol, paper_mix);
            }
            land_n_out = normalize(mix(n, vec3(0.0, 1.0, 0.0), paper_mix * 0.84));
            land_spec = mix(0.09, 0.04, paper_mix);
            land_rough = mix(det_rough, 0.95, paper_mix);
        } else {
            vec3 pol = sample_pol_smooth(wuv, id_sz, id);
            float pol_luma = dot(pol, vec3(0.299, 0.587, 0.114));
            vec3 pol_noble = clamp(mix(vec3(pol_luma), pol, 1.15), vec3(0.0), vec3(1.0));

            float nat_ribbon = 0.0;
            if (has_packed_rim > 0.5) {
                float ribbon_px = mix(3.2, 8.8, smoothstep(45.0, 420.0, cam_dist));
                nat_ribbon = pow(1.0 - clamp(nat_sdf * NATION_RANGE_PX / ribbon_px, 0.0, 1.0), 1.85);
            } else if (rim_dist < 0.48) {
                nat_ribbon = sample_national_ribbon_fast(wuv, id_step, id, pol);
            }

            vec3 fine_parch = mix(mix(parch_a, parch_b, 0.58), parch_c, 0.44);
            float fine_luma = dot(fine_parch, vec3(0.299, 0.587, 0.114));
            float parch_tone = clamp(mix(1.0, fine_luma / PARCH_MEAN, 0.38), 0.90, 1.06);
            float cotton_micro = (vnoise(wp * 2.6) - 0.5) * 0.026;

            // Zengin 18. yuzyil tasbaski pigmenti: okunakli, canli ama kagida islenmis
            vec3 pol_litho = clamp(mix(vec3(pol_luma), pol, 1.08), vec3(0.0), vec3(1.0));
            vec3 pastel = mix(pol_litho, srgb(vec3(0.91, 0.87, 0.78)), 0.11);
            vec3 paper_col = pastel * (parch_tone + cotton_micro);

            // Suluboya kenar derinligi olan ic ulke seridi
            float atlas_ribbon = nat_ribbon * 0.68;
            vec3 ribbon_ink = mix(pol_litho * 0.52, srgb(vec3(0.23, 0.18, 0.14)), 0.26);
            paper_col = mix(paper_col, ribbon_ink * parch_tone, atlas_ribbon);

            // Okunakli ama sakin bakir baski dag kabartmasi ve tarama (hachure)
            float mtn_mask = clamp(smoothstep(0.09, 0.32, elev) * 0.82 + smoothstep(0.026, 0.13, rel_slope) * 0.95, 0.0, 1.0);
            if ((map_mode == 2 || paper_mix > 0.02) && mtn_mask > 0.01) {
                float hill = dot(n_rel, s_dir) - dot(vec3(0.0, 1.0, 0.0), s_dir);
                float shade_neg = clamp(-hill * 1.55, 0.0, 1.0) * mtn_mask;
                float shade_pos = clamp(hill * 0.95, 0.0, 1.0) * mtn_mask;
                float h_aa = 1.0 - smoothstep(0.00075, 0.0019, max_fuv);
                float h_noise = vnoise(muv * vec2(1200.0, 780.0)) * 1.8;
                float h_freq = sin(muv.x * 5800.0 - muv.y * 4100.0 + h_noise);
                float h_cross_freq = sin(muv.x * 4600.0 + muv.y * 5400.0 - h_noise * 0.7);
                float hach = smoothstep(0.34, 0.84, h_freq) * smoothstep(0.032, 0.13, rel_slope) * mtn_mask * h_aa;
                float hach_cross = smoothstep(0.42, 0.90, h_cross_freq) * smoothstep(0.075, 0.19, rel_slope) * shade_neg * h_aa;
                float ridge_grav = (1.0 - smoothstep(0.15, 0.56, abs(dot(n_rel, vec3(0.0, 1.0, 0.0)) - 0.86))) * smoothstep(0.045, 0.19, rel_slope) * mtn_mask;
                paper_col = mix(paper_col, paper_col * vec3(0.54, 0.47, 0.40), shade_neg * 0.68);
                paper_col = mix(paper_col, srgb(vec3(0.96, 0.93, 0.86)), shade_pos * 0.19);
                paper_col = mix(paper_col, paper_col * vec3(0.46, 0.39, 0.32), clamp(hach * 0.22 + hach_cross * 0.16 + ridge_grav * 0.12, 0.0, 0.46));
            }

            if (map_mode == 1) {
                land_col_out = bio;
                land_col_out = mix(land_col_out, pol_noble, nat_ribbon * 0.28);
            } else if (map_mode == 2) {
                if (atlas_debug == 1) {
                    land_col_out = pastel;
                } else if (atlas_debug == 2) {
                    land_col_out = vec3(parch_tone * 0.72);
                } else if (atlas_debug == 3) {
                    float dbg_hill = dot(n_rel, s_dir) - dot(vec3(0.0, 1.0, 0.0), s_dir);
                    land_col_out = vec3(clamp(0.65 + dbg_hill * 1.4, 0.0, 1.0));
                } else {
                    land_col_out = paper_col;
                }
            } else if (map_mode == 3) {
                vec3 calm = mix(srgb(vec3(0.80, 0.76, 0.67)), pol_noble, 0.15) * parch_tone;
                land_col_out = mix(calm, calm * vec3(0.55, 0.48, 0.40), nat_ribbon * 0.50);
            } else if (map_mode == 5) {
                vec4 mt = texelFetch(mode_lut, ivec2(clamp(id, 0, 4095), 0), 0);
                vec3 base_m = mix(bio * 0.95, srgb(vec3(0.86, 0.82, 0.74)), 0.25);
                land_col_out = mix(base_m, mt.rgb, mt.a);
            } else if (map_mode == 4) {
                vec3 hypso = mix(srgb(vec3(0.38, 0.60, 0.37)), srgb(vec3(0.80, 0.74, 0.45)), smoothstep(0.04, 0.22, elev));
                hypso = mix(hypso, srgb(vec3(0.72, 0.46, 0.28)), smoothstep(0.22, 0.44, elev));
                hypso = mix(hypso, srgb(vec3(0.49, 0.31, 0.23)), smoothstep(0.44, 0.62, elev));
                hypso = mix(hypso, srgb(vec3(0.94, 0.94, 0.92)), smoothstep(0.60, 0.78, elev));
                land_col_out = hypso * clamp(dot(n_rel, s_dir), 0.38, 1.18) * mix(1.0, valley_ao, 0.50);
            } else {
                float mid_zoom = smoothstep(60.0, 240.0, cam_dist);
                float bio_luma = dot(bio, vec3(0.299, 0.587, 0.114));
                vec3 pol_lit = pol_noble * clamp(bio_luma * 3.0 + 0.50, 0.65, 1.30);
                vec3 living_col = mix(bio, pol_lit, mix(0.18, 0.60, mid_zoom));
                living_col = mix(living_col, pol_noble * 0.84, nat_ribbon * mix(0.46, 0.84, mid_zoom));
                land_col_out = mix(living_col, paper_col, paper_mix);
            }

            if (raw_id == selected_id && raw_id >= 2) {
                float pulse = 0.5 + 0.5 * sin(TIME * 2.8);
                float edge_glow = 1.0 - smoothstep(0.0, 0.19, rim_dist);
                vec3 gold_rim = srgb(vec3(1.0, 0.84, 0.42));
                land_col_out = mix(land_col_out, gold_rim, 0.10 + pulse * 0.03);
                land_col_out = mix(land_col_out, gold_rim, edge_glow * (0.56 + pulse * 0.16));
                land_emit += gold_rim * edge_glow * (0.20 + pulse * 0.08);
            } else if (raw_id == hovered_id && raw_id >= 2) {
                float edge_hov = 1.0 - smoothstep(0.0, 0.20, rim_dist);
                vec3 ivory_hov = srgb(vec3(0.99, 0.94, 0.80));
                land_col_out = mix(land_col_out, ivory_hov, 0.08 + edge_hov * 0.28);
                land_emit += ivory_hov * edge_hov * 0.07;
            }

            float n_keep = mix(1.0, 0.0, paper_mix);
            land_n_out = normalize(mix(vec3(0.0, 1.0, 0.0), mix(n, n_rel, paper_mix), n_keep));
            land_spec = mix(0.10, 0.03, paper_mix);
            land_rough = mix(det_rough, 0.95, paper_mix);
        }
    }

    // --- Crisp SDF antialiased land-sea composite ---
    vec3 col = mix(water_col_out, land_col_out, land_aa);
    vec3 emit = mix(water_emit, land_emit, land_aa);
    vec3 n_final = normalize(mix(water_n_out, land_n_out, land_aa));
    float out_spec = mix(water_spec, land_spec, land_aa);
    float out_rough = mix(water_rough, land_rough, land_aa);

    NORMAL = normalize((VIEW_MATRIX * vec4(n_final, 0.0)).xyz);

    if (riv.a > 0.04 && land_aa > 0.15) {
        float riv_edge = smoothstep(0.34 - fw_riv, 0.68 + fw_riv, riv.a);
        float riv_sharp = mix(smoothstep(0.28, 0.78, riv.a), riv_edge, close_detail * (1.0 - paper_mix));
        float riv_bank = smoothstep(0.08, 0.36, riv.a) * (1.0 - riv_sharp) * close_detail * (1.0 - paper_mix);
        col = mix(col, col * vec3(0.68, 0.79, 0.60), riv_bank * 0.52);
        vec3 atlas_riv_col = mix(srgb(vec3(0.24, 0.39, 0.45)), riv.rgb * 0.72, 0.15);
        float riv_shimmer = 0.5 + 0.5 * sin(wp.x * 2.1 + wp.y * 1.7 + TIME * 1.35);
        vec3 phys_riv_col = mix(srgb(vec3(0.15, 0.40, 0.52)), srgb(vec3(0.26, 0.54, 0.62)), riv_shimmer * 0.32 * close_detail);
        vec3 riv_col = mix(phys_riv_col, atlas_riv_col, paper_mix);
        float riv_2d_keep = mix(0.82, 0.10, close_detail * (1.0 - paper_mix));
        float riv_atlas_clean = mix(riv_sharp * 0.90 * riv_2d_keep, smoothstep(0.28 - fw_riv * 0.5, 0.62 + fw_riv * 0.5, riv.a) * 0.82, paper_mix);
        col = mix(col, riv_col, riv_atlas_clean);
        out_rough = mix(out_rough, 0.28, riv_sharp * (1.0 - paper_mix));
        out_spec = mix(out_spec, 0.46, riv_sharp * (1.0 - paper_mix));
    }

    float cld_a = vnoise(muv * vec2(9.5, 6.4) + vec2(TIME * 0.0042, TIME * 0.0019));
    float cld_b = vnoise(muv * vec2(22.0, 14.5) + vec2(TIME * 0.0068, -TIME * 0.0016));
    float cloud_sh = smoothstep(0.54, 0.88, cld_a * 0.64 + cld_b * 0.36);
    float cld_vis = cloud_sh * mix(0.125, 0.008, paper_mix);
    col = mix(col, col * vec3(0.84, 0.89, 0.96), cld_vis);

    // Faz 15: Victoria 3 tarzı jilet gibi ince çok katmanlı sınırlar (ülke + kesintisiz eyalet + ince kıyı)
    // Yeni 8K doku zaten anti-aliased & 0 deniz taşmalı olduğu için smoothstep(0.32, 0.72) ile eyalet çizgisi ezilmez.
    float bdr_aa = mix(bdr.a, clamp(bdr.a * 1.08, 0.0, 1.0), paper_mix);
    float is_outer_nat = 1.0 - smoothstep(0.8, 2.4, nat_sdf * NATION_RANGE_PX);
    float is_coast = 1.0 - smoothstep(0.5, 1.9, rim_sample.b * COAST_RANGE_PX);
    float atlas_bdr_w = max(mix(0.58, 0.92, is_outer_nat), is_coast * 0.50);
    float bdr_mode_str = (map_mode == 1) ? 0.32 : (map_mode == 4 ? 0.38 : mix(mix(0.84, 0.72, close_detail), atlas_bdr_w, paper_mix));
    float coast_ink_keep = mix(1.0, smoothstep(0.6, 2.0, rim_sample.b * COAST_RANGE_PX), close_detail * (1.0 - paper_mix));
    vec3 sepia_ink = srgb(vec3(0.21, 0.16, 0.12));
    vec3 bdr_col = mix(bdr.rgb, sepia_ink, paper_mix * 0.85);
    col = mix(col, bdr_col, bdr_aa * bdr_mode_str * coast_ink_keep);

    if (paper_mix < 0.98) {
        float haze = smoothstep(260.0, 690.0, frag_dist) * (1.0 - paper_mix) * 0.09;
        vec3 haze_col = srgb(mix(vec3(0.68, 0.78, 0.88), vec3(0.90, 0.85, 0.76), clamp(dot(view_dir, -s_dir) * 0.5 + 0.5, 0.0, 1.0) * 0.50));
        col = mix(col, haze_col, haze);
    }

    // Faz 21: Pasifik ve Tierra del Fuego (Arjantin güneyi) kesilmesini önlemek için kalın çerçeve kaldırıldı.
    // Yalnızca kuzey/güney kutup kenarlarında çok ince bir bitiş çizgisi bırakılır; yatay eksen kesintisiz birleşiktir.
    float pole_dist = min(wuv.y, 1.0 - wuv.y);
    if (pole_dist < 0.0008) {
        col = mix(col, srgb(vec3(0.22, 0.18, 0.15)), mix(0.35, 0.60, paper_mix));
        emit = vec3(0.0);
    }

    ALBEDO = col;
    EMISSION = emit;
    SPECULAR = out_spec;
    ROUGHNESS = out_rough;
}
