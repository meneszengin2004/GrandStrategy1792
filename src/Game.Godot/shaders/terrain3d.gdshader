shader_type spatial;
render_mode cull_disabled;

// ID dokusu ASLA filtrelenmez ve mipmap almaz.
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

// 4x Seamless PBR Yakin-Zoom Detay Dokulari (Albedo+Height in A, Tangent Normal)
uniform sampler2D detail_grass_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D detail_grass_norm : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D detail_rock_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D detail_rock_norm : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D detail_forest_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D detail_forest_norm : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D detail_sand_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D detail_sand_norm : filter_linear_mipmap_anisotropic, repeat_enable;
uniform float has_detail_tex = 0.0;

uniform vec2 map_size = vec2(800.0, 528.0);
uniform vec2 miller_bounds = vec2(1.754944, -1.095569);
uniform float height_scale = 5.8;
uniform float cam_dist = 180.0;
uniform int hovered_id = -1;
uniform int selected_id = -1;
uniform int map_mode = 0; // 0=Victoria3 Hibrit, 1=Fiziki, 2=Atlas, 3=Ticaret, 4=Rakim, 5=Kiyi/Strateji
uniform float atlas_blend = 0.0;
uniform float season_phase = 0.025;
uniform vec3 sun_dir = vec3(-0.59, 0.54, -0.59);
uniform float auto_paper_zoom = 1.0;
uniform float paper_zoom_start = 245.0;
uniform float paper_zoom_end = 410.0;

varying vec2 muv;
varying vec3 v_world_pos;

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

vec3 lookup_pol(int pid) {
    return texelFetch(lut_tex, ivec2(pid % 256, pid / 256), 0).rgb;
}

// Yukseklik tabanli AAA doku karisimi (bulanik mix yerine keskin kaya/kar/ot gecisi)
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

// Cift olcekli tekrarsiz (anti-tiling) PBR ornekleme
void sample_detail(sampler2D alb_tex, sampler2D nrm_tex, vec2 wp, float scale, out vec4 alb, out vec3 nrm) {
    vec2 uv1 = wp * scale;
    vec2 uv2 = (mat2(vec2(0.80, -0.60), vec2(0.60, 0.80)) * wp) * (scale * 0.37) + vec2(0.31, 0.73);
    alb = mix(texture(alb_tex, uv1), texture(alb_tex, uv2), 0.36);
    vec3 n1 = texture(nrm_tex, uv1).rgb * 2.0 - 1.0;
    vec3 n2 = texture(nrm_tex, uv2).rgb * 2.0 - 1.0;
    nrm = normalize(mix(n1, n2, 0.36));
}

// Y-up dunya normali ile detay normalini Reoriented Normal Mapping (RNM) ile birlestirir
vec3 rnm_blend_yup(vec3 n_macro, vec3 det_xzy, float strength) {
    vec3 t = vec3(n_macro.x, n_macro.z, max(n_macro.y, 0.12)) + vec3(0.0, 0.0, 1.0);
    vec3 u = vec3(-det_xzy.x * strength, -det_xzy.y * strength, max(det_xzy.z, 0.15));
    vec3 r = t * (dot(t, u) / max(t.z, 0.001)) - u;
    return normalize(vec3(r.x, max(r.z, 0.08), r.y));
}

void vertex() {
    vec3 world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    muv = world_pos.xz / map_size;
    float coast = smoothstep(0.12, 0.64, textureLod(coast_tex, muv, 0.0).r);
    float h = mix(-0.18, textureLod(terrain_tex, muv, 0.0).r * height_scale + 0.30, coast);
    float flat_h = mix(0.0, 0.42, coast);
    VERTEX.y = mix(h, flat_h, atlas_blend);
    v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
    vec3 cam_world = INV_VIEW_MATRIX[3].xyz;
    vec3 view_dir = normalize(cam_world - v_world_pos);
    vec3 s_dir = normalize(sun_dir);
    float frag_dist = length(cam_world - v_world_pos);
    vec2 wp = muv * map_size;

    float coast_raw = texture(coast_tex, muv).r;
    int raw_id = decode(texture(ids_tex, muv));

    // Victoria 3 otomatik zoom -> 1836 kagit haritasi gecisi
    float zoom_paper = (map_mode == 0)
        ? smoothstep(paper_zoom_start, paper_zoom_end, cam_dist) * auto_paper_zoom
        : 0.0;
    float paper_mix = clamp(max(atlas_blend, zoom_paper), 0.0, 1.0);

    float close_detail = 1.0 - smoothstep(22.0, 145.0, cam_dist);
    float ultra_close = 1.0 - smoothstep(14.0, 75.0, cam_dist);

    // SIFIR PIKSELLI ORGANIK KIYI HATTI:
    // ids_tex'in kare merdivenleri yerine bilinear coast_tex + ince fraktal kiyi kirilmasi kullanilir
    float coast_warp = (fbm3(wp * 0.95) - 0.5) * 0.044 * (0.35 + 0.65 * close_detail) * (1.0 - paper_mix * 0.7);
    float coast_eff = coast_raw + coast_warp;
    bool is_water = (coast_eff < 0.368) && !(raw_id >= 2 && coast_raw > 0.47);

    // Organik kiyi su pikseli ustune tastiginda en yakin vilayet ID'sini yakala (sifir bosluk)
    int id = raw_id;
    vec2 id_step = 1.0 / vec2(textureSize(ids_tex, 0));
    if (!is_water && id == 0) {
        int n1 = decode(texture(ids_tex, muv + vec2(id_step.x * 1.5, 0.0)));
        int n2 = decode(texture(ids_tex, muv - vec2(id_step.x * 1.5, 0.0)));
        int n3 = decode(texture(ids_tex, muv + vec2(0.0, id_step.y * 1.5)));
        int n4 = decode(texture(ids_tex, muv - vec2(0.0, id_step.y * 1.5)));
        id = max(max(n1, n2), max(n3, n4));
        if (id == 0) {
            int d1 = decode(texture(ids_tex, muv + vec2(id_step.x * 2.5, id_step.y * 2.5)));
            int d2 = decode(texture(ids_tex, muv + vec2(-id_step.x * 2.5, id_step.y * 2.5)));
            int d3 = decode(texture(ids_tex, muv + vec2(id_step.x * 2.5, -id_step.y * 2.5)));
            int d4 = decode(texture(ids_tex, muv + vec2(-id_step.x * 2.5, -id_step.y * 2.5)));
            id = max(max(d1, d2), max(d3, d4));
        }
        if (id == 0) id = 1;
    }

    // 3 olcekli parsomen lif dokusu
    vec3 parch_a = texture(parchment_tex, muv * vec2(7.0, 4.6)).rgb;
    vec3 parch_b = texture(parchment_tex, muv * vec2(18.0, 11.8) + vec2(0.37, 0.21)).rgb;
    vec3 parch_c = texture(parchment_tex, muv * vec2(54.0, 35.5) + vec2(0.13, 0.67)).rgb;
    vec3 parch = mix(mix(parch_a, parch_b, 0.38), parch_c, 0.24 + close_detail * 0.24);
    float parch_luma = dot(parch, vec3(0.299, 0.587, 0.114));
    float grain = (parch_luma - 0.80) * 0.13;

    vec3 col;
    vec3 emit = vec3(0.0);
    float out_spec = 0.08;
    float out_rough = 0.90;

    if (is_water) {
        // =========================================================================
        // VICTORIA 3 OKYANUS: Beer-Lambert + Fresnel + su alti kum + kiyi kopugu
        // =========================================================================
        float shallow = smoothstep(0.00, 0.368, coast_eff);
        float depth = texture(bathy_tex, muv).r;

        float atlas_far = smoothstep(140.0, 480.0, cam_dist);
        float h_hatch = sin(muv.y * 2300.0) * 0.011;
        float coast_ring = smoothstep(0.02, 0.33, coast_raw) * (0.55 + 0.45 * sin(coast_raw * 66.0));
        float sea_grain = clamp(mix(parch_luma, 0.85, 0.40) * 1.09, 0.78, 1.04);
        vec3 sea_mid = mix(vec3(0.45, 0.57, 0.60), vec3(0.51, 0.62, 0.65), atlas_far * 0.45);
        vec3 sea_shelf = vec3(0.60, 0.70, 0.72);
        vec3 paper_sea = sea_mid * sea_grain + h_hatch * 0.25;
        paper_sea = mix(paper_sea, sea_shelf * sea_grain, coast_ring * (1.0 - atlas_far * 0.28) * 0.66);

        float fw_c = max(fwidth(coast_raw), 0.0015);
        float r1 = 1.0 - smoothstep(0.0, fw_c * 1.25, abs(coast_raw - 0.315));
        float r2 = 1.0 - smoothstep(0.0, fw_c * 1.20, abs(coast_raw - 0.235));
        float r3 = 1.0 - smoothstep(0.0, fw_c * 1.20, abs(coast_raw - 0.145));
        float ring_ink = clamp(r1 * 0.36 + r2 * 0.25 + r3 * 0.16, 0.0, 0.46);
        paper_sea = mix(paper_sea, vec3(0.20, 0.31, 0.36), ring_ink);
        paper_sea *= (1.0 - smoothstep(0.30, 0.365, coast_eff) * 0.11);
        paper_sea = mix(paper_sea, paper_sea * 0.87, smoothstep(0.34, 0.94, depth) * 0.34);

        vec3 ocean = paper_sea;
        vec3 wn = vec3(0.0, 1.0, 0.0);

        if (paper_mix < 0.995) {
            float water_col = clamp(depth * 1.15 + (1.0 - shallow) * 0.35, 0.0, 1.35);
            vec3 absorb = exp(-vec3(2.85, 1.18, 0.72) * water_col);
            vec3 reef_tint = vec3(0.24, 0.62, 0.56);
            vec3 deep_tint = vec3(0.020, 0.088, 0.168);
            vec3 mid_tint  = vec3(0.055, 0.215, 0.315);
            vec3 phys_ocean = mix(deep_tint, mid_tint, clamp(absorb.b * 1.25, 0.0, 1.0));
            phys_ocean = mix(phys_ocean, reef_tint, smoothstep(0.10, 0.365, coast_eff) * (0.48 + 0.46 * absorb.g));

            // Sig kiyi dibinde su alti kum dokusu (yakin zoomda cam gibi seffaflik hissi)
            if (close_detail > 0.02 && shallow > 0.55) {
                float seabed = fbm3(wp * 1.65);
                vec3 wet_sand = vec3(0.46, 0.48, 0.38) * (0.85 + seabed * 0.30);
                phys_ocean = mix(phys_ocean, wet_sand, smoothstep(0.31, 0.368, coast_eff) * close_detail * 0.55);
            }

            float t = TIME;
            float w1 = sin(dot(wp, vec2(0.58, 0.25)) + t * 0.95);
            float w2 = sin(dot(wp, vec2(-0.40, 0.68)) + t * 1.22);
            float w3 = sin(dot(wp, vec2(0.86, -0.49)) + t * 1.55);
            float w4 = sin(dot(wp, vec2(-0.74, -0.60)) + t * 0.78);
            float rip_fade = 1.0 - smoothstep(35.0, 220.0, cam_dist);
            float n_a = vnoise(wp * 0.65 + vec2(t * 0.10, t * 0.05)) - 0.5;
            float n_b = vnoise(wp * 1.35 + vec2(-t * 0.08, t * 0.12)) - 0.5;
            float n_c = (ultra_close > 0.01) ? (vnoise(wp * 3.10 + vec2(t * 0.14, -t * 0.09)) - 0.5) * ultra_close : 0.0;
            float nx = (w1 * 0.022 + w3 * 0.018 + n_a * 0.085 + n_b * 0.055 + n_c * 0.05) * (0.42 + 0.58 * rip_fade);
            float nz = (w2 * 0.022 + w4 * 0.016 + n_b * 0.085 - n_a * 0.045 + n_c * 0.05) * (0.42 + 0.58 * rip_fade);
            vec3 wn_phys = normalize(vec3(nx, 1.0, nz));

            float ndotv = clamp(dot(wn_phys, view_dir), 0.0, 1.0);
            float fresnel = pow(1.0 - ndotv, 3.8);
            vec3 sky_refl = mix(vec3(0.46, 0.64, 0.76), vec3(0.95, 0.89, 0.76), clamp(dot(view_dir, -s_dir) * 0.5 + 0.5, 0.0, 1.0) * 0.55);
            phys_ocean = mix(phys_ocean, sky_refl, fresnel * 0.56);

            if (close_detail > 0.02 && shallow > 0.25) {
                float caust = sin(wp.x * 2.2 + t * 1.4 + n_a * 4.5) * cos(wp.y * 2.2 - t * 1.1 + n_b * 4.5);
                phys_ocean += vec3(0.06, 0.12, 0.11) * smoothstep(0.35, 0.95, caust) * shallow * close_detail * 0.50;
            }

            // Organik kiyi kirilma kopugu
            float shore_noise = fbm3(wp * 0.55 + vec2(t * 0.04, -t * 0.03));
            float foam_edge = smoothstep(0.30, 0.368, coast_eff);
            float surf_wave = sin(coast_eff * 135.0 - t * 2.0 + shore_noise * 4.8) * 0.5 + 0.5;
            float foam_mask = foam_edge * smoothstep(0.34, 0.86, surf_wave * 0.72 + shore_noise * 0.58);
            float crest_foam = smoothstep(0.352, 0.368, coast_eff) * 0.78;
            phys_ocean = mix(phys_ocean, vec3(0.92, 0.95, 0.96), clamp(foam_mask * 0.52 + crest_foam, 0.0, 0.86));

            vec3 half_v = normalize(s_dir + view_dir);
            float spec_broad = pow(max(dot(wn_phys, half_v), 0.0), 42.0);
            float spec_sharp = pow(max(dot(wn_phys, half_v), 0.0), 220.0);
            vec3 glint_col = vec3(1.0, 0.93, 0.78);
            phys_ocean += glint_col * (spec_broad * 0.18 + spec_sharp * 0.56) * (1.0 - foam_edge * 0.65);
            emit += glint_col * spec_sharp * 0.24 * (1.0 - paper_mix) * (1.0 - foam_edge * 0.72);

            ocean = mix(phys_ocean, paper_sea, paper_mix);
            wn = normalize(mix(wn_phys, vec3(0.0, 1.0, 0.0), paper_mix));
        }

        vec2 g_uv = muv * vec2(18.0, 12.0);
        vec2 g_f = abs(fract(g_uv - 0.5) - 0.5) / max(fwidth(g_uv), vec2(0.0005));
        float grid_line = 1.0 - min(min(g_f.x, g_f.y), 1.0);
        float grid_alpha = mix(0.045, 0.23, paper_mix);
        vec3 grid_col = mix(vec3(0.78, 0.69, 0.48), vec3(0.24, 0.20, 0.15), paper_mix);
        ocean = mix(ocean, grid_col, grid_line * grid_alpha * (1.0 - shallow * 0.72));

        NORMAL = normalize((VIEW_MATRIX * vec4(wn, 0.0)).xyz);
        col = ocean + grain * mix(0.08, 0.34, paper_mix);
        out_spec = mix(0.84, 0.08, paper_mix);
        out_rough = mix(0.12, 0.76, paper_mix);
    } else {
        // =========================================================================
        // KARA PIKSELLERI: Gercek PBR Detay Dokulari + Height-Splatting + RNM
        // =========================================================================
        vec4 terr = texture(terrain_tex, muv);
        float elev = terr.r;
        vec3 n_baked = texture(normal_tex, muv).rgb * 2.0 - 1.0;
        float ny_safe = max(n_baked.y, 0.20);
        vec3 n_rel = normalize(vec3(n_baked.x * 1.65, max(n_baked.y, 0.22), n_baked.z * 1.65));
        float rel_slope = 1.0 - clamp(n_rel.y, 0.0, 1.0);

        float my_cur = mix(miller_bounds.x, miller_bounds.y, clamp((muv.y * 5280.0 - 280.0) / 5000.0, 0.0, 1.0));
        float lat_deg = degrees((atan(exp(my_cur * 0.8)) - 0.78539816) / 0.4);
        float abs_lat = abs(lat_deg);

        float macro_var = fbm3(wp * 0.13);
        float close_boost = mix(1.55, 0.96, smoothstep(50.0, 320.0, cam_dist));
        float n_str = mix(close_boost, 0.24, paper_mix);
        vec3 n_macro = normalize(vec3(n_baked.x * n_str, ny_safe, n_baked.z * n_str));

        // PBR detay dokularini ornekle (yalnizca 3D gorunumlerde aktif)
        vec3 det_nrm = vec3(0.0, 0.0, 1.0);
        float det_rough = 0.88;
        float det_ao = 1.0;

        vec3 bio = vec3(0.24, 0.30, 0.14);
        if (id == 1 || map_mode == 0 || map_mode == 1 || map_mode == 5) {
            vec4 d_grass = vec4(0.45, 0.52, 0.28, 0.5);
            vec3 n_grass = vec3(0.0, 0.0, 1.0);
            vec4 d_forest = vec4(0.20, 0.32, 0.14, 0.5);
            vec3 n_forest = vec3(0.0, 0.0, 1.0);
            vec4 d_sand = vec4(0.72, 0.60, 0.40, 0.5);
            vec3 n_sand = vec3(0.0, 0.0, 1.0);
            vec4 d_rock = vec4(0.42, 0.40, 0.37, 0.5);
            vec3 n_rock = vec3(0.0, 0.0, 1.0);

            float pbr_vis = has_detail_tex * (1.0 - paper_mix) * (0.28 + 0.72 * close_detail);
            if (pbr_vis > 0.01) {
                sample_detail(detail_grass_tex, detail_grass_norm, wp, 0.115, d_grass, n_grass);
                sample_detail(detail_forest_tex, detail_forest_norm, wp, 0.145, d_forest, n_forest);
                sample_detail(detail_sand_tex, detail_sand_norm, wp, 0.095, d_sand, n_sand);
                sample_detail(detail_rock_tex, detail_rock_norm, wp, 0.135, d_rock, n_rock);
            }

            // 1) Taban: Enleme gore Akdeniz / Iliman Avrupa tarim parselleri / Tundra
            vec3 tint_temp = mix(vec3(0.56, 0.66, 0.42), vec3(0.70, 0.72, 0.44), macro_var);
            vec3 tint_med  = mix(vec3(0.76, 0.70, 0.46), vec3(0.86, 0.74, 0.50), macro_var);
            vec3 tint_tund = mix(vec3(0.66, 0.64, 0.52), vec3(0.74, 0.70, 0.58), macro_var);
            vec3 grass_tint = mix(tint_med, tint_temp, smoothstep(28.0, 44.0, abs_lat));
            grass_tint = mix(grass_tint, tint_tund, smoothstep(58.0, 70.0, abs_lat));

            vec3 grass_col = mix(grass_tint * 0.52, d_grass.rgb * grass_tint * 1.18, pbr_vis);
            float cur_h = mix(0.48, d_grass.a, pbr_vis);
            vec3 cur_n = n_grass;
            bio = grass_col;

            // 2) Orman Ortusu (Height-Splatting)
            float f_mask = smoothstep(0.14, 0.66, terr.b);
            float fw = height_weight(cur_h, d_forest.a, f_mask, 0.10);
            vec3 f_tint = mix(vec3(0.62, 0.80, 0.56), vec3(0.54, 0.66, 0.58), smoothstep(48.0, 64.0, abs_lat));
            vec3 forest_col = mix(vec3(0.08, 0.19, 0.08), d_forest.rgb * f_tint * 1.12, pbr_vis);
            bio = mix(bio, forest_col, fw);
            cur_h = mix(cur_h, d_forest.a, fw);
            cur_n = normalize(mix(cur_n, n_forest, fw));

            // 3) Bozkir & Col Kumullari (Height-Splatting)
            float s_mask = smoothstep(0.20, 0.70, terr.g);
            float sw = height_weight(cur_h, d_sand.a, s_mask, 0.10);
            vec3 sand_tint = mix(vec3(0.84, 0.78, 0.66), vec3(1.02, 0.92, 0.78), smoothstep(0.42, 0.85, terr.g));
            vec3 sand_col = mix(vec3(0.62, 0.52, 0.34), d_sand.rgb * sand_tint, pbr_vis);
            bio = mix(bio, sand_col, sw);
            cur_h = mix(cur_h, d_sand.a, sw);
            cur_n = normalize(mix(cur_n, n_sand, sw));

            // 4) Organik Kiyi Kumsali ve Islak Gelgit Seridi (duz kiyida kum, dik kiyida kaya)
            float shore_band = 1.0 - smoothstep(0.368, 0.455, coast_eff);
            float flat_shore = shore_band * (1.0 - smoothstep(0.04, 0.14, elev)) * (1.0 - smoothstep(0.06, 0.18, rel_slope));
            vec3 beach_col = mix(vec3(0.74, 0.67, 0.52), d_sand.rgb * vec3(1.06, 1.02, 0.90), pbr_vis);
            bio = mix(bio, beach_col, flat_shore * 0.78);
            cur_n = normalize(mix(cur_n, n_sand, flat_shore * 0.5));

            // 5) Alp Kayaliklari & Ucurumlar (Keskin Height-Splatting — kayalar cimenin icinden firlar)
            float cliff_shore = shore_band * smoothstep(0.08, 0.22, rel_slope) * 0.85;
            float r_mask = clamp(smoothstep(0.25, 0.62, elev) * 0.66 + smoothstep(0.055, 0.20, rel_slope) * 0.92 + cliff_shore, 0.0, 1.0);
            float rw = height_weight(cur_h, d_rock.a, r_mask, 0.075);
            vec3 rock_col = mix(vec3(0.36, 0.34, 0.31), d_rock.rgb * vec3(0.98, 0.95, 0.90), pbr_vis);
            bio = mix(bio, rock_col, rw);
            cur_h = mix(cur_h, d_rock.a, rw);
            cur_n = normalize(mix(cur_n, n_rock, rw));
            det_rough = mix(0.90, 0.78, rw);

            // 6) Fiziksel Kar: dik kayalikta kar dokulur, kaya yariklarina kar dolar
            float hemi_winter = cos(season_phase * 6.2831853) * (lat_deg >= 0.0 ? 1.0 : -1.0);
            float lat_snow = smoothstep(34.0, 68.0, abs_lat) * clamp(hemi_winter * 0.52 + 0.32, 0.0, 1.0);
            float cliff_shed = 1.0 - smoothstep(0.20, 0.44, rel_slope);
            float snow_raw = terr.a + max(elev - (0.33 - hemi_winter * 0.13), 0.0) * 1.08 + lat_snow * 0.40;
            float snow_mask = height_weight(cur_h, 1.0 - cur_h * 0.45, clamp(smoothstep(0.36, 0.72, snow_raw) * mix(0.22, 1.0, cliff_shed), 0.0, 1.0), 0.08);
            vec3 snow_col = mix(vec3(0.82, 0.87, 0.93), vec3(0.95, 0.96, 0.97), clamp(dot(n_macro, s_dir) * 0.5 + 0.5, 0.0, 1.0));
            bio = mix(bio, snow_col, snow_mask);
            cur_n = normalize(mix(cur_n, vec3(0.0, 0.0, 1.0), snow_mask * 0.65));
            det_rough = mix(det_rough, 0.62, snow_mask);

            // Islak kiyi cizgisi (suya degen ilk 2 metre koyu islak parlaklik)
            float wet_line = 1.0 - smoothstep(0.368, 0.394, coast_eff);
            bio *= (1.0 - wet_line * 0.28);
            det_rough = mix(det_rough, 0.28, wet_line * (1.0 - paper_mix));

            det_nrm = cur_n;
            det_ao = mix(1.0, 0.76 + cur_h * 0.34, pbr_vis * 0.65);
        }

        // Makro vadi AO + PBR mikro yarik AO
        float valley_ao = clamp(1.0 - rel_slope * 0.36 * (1.0 - smoothstep(0.42, 0.86, elev)), 0.76, 1.0) * det_ao;
        bio *= valley_ao;

        // RNM ile makro + PBR mikro normal birlestirme (yakin zoomda jilet gibi kaya/arazi kabartmasi)
        float rnm_str = has_detail_tex * mix(0.55, 1.18, close_detail) * (1.0 - paper_mix);
        vec3 n = (rnm_str > 0.01) ? rnm_blend_yup(n_macro, det_nrm, rnm_str) : n_macro;

        float rim_dist = texture(rim_tex, muv).r;

        if (id == 1) {
            float stipple = vnoise(muv * vec2(1250.0, 820.0));
            float dune_wave = sin((muv.x * 165.0 + muv.y * 85.0) + stipple * 3.8) * 0.5 + 0.5;
            vec3 desert_paper = mix(vec3(0.80, 0.74, 0.60), vec3(0.71, 0.64, 0.50), dune_wave * 0.34 + (1.0 - valley_ao) * 0.66);
            desert_paper -= vec3(0.042, 0.036, 0.028) * smoothstep(0.60, 0.95, stipple);
            vec3 parch_neutral = mix(vec3(parch_luma), parch, 0.38) * 1.08;
            vec3 paper_uncol = desert_paper * clamp(parch_neutral, vec3(0.78), vec3(1.06));
            paper_uncol = mix(paper_uncol, paper_uncol * vec3(0.82, 0.76, 0.68), (1.0 - valley_ao) * 0.52);

            if (map_mode == 1) {
                col = bio + grain * 0.35;
            } else if (map_mode == 2) {
                col = paper_uncol;
            } else {
                float mid_far = smoothstep(95.0, 265.0, cam_dist);
                vec3 living_uncol = mix(bio, desert_paper * valley_ao, mid_far * 0.46) + grain * 0.30;
                col = mix(living_uncol, paper_uncol, paper_mix);
            }
            float rim_w = 1.0 - smoothstep(0.0, 0.38, rim_dist);
            float rim_t = 1.0 - smoothstep(0.0, 0.11, rim_dist);
            col = mix(col, col * vec3(0.74, 0.68, 0.60), rim_w * 0.22 + rim_t * 0.32);
            vec3 n_un = normalize(mix(n, vec3(0.0, 1.0, 0.0), paper_mix * 0.86));
            NORMAL = normalize((VIEW_MATRIX * vec4(n_un, 0.0)).xyz);
            out_spec = mix(0.09, 0.04, paper_mix);
            out_rough = mix(det_rough, 0.95, paper_mix);
        } else {
            vec3 pol = lookup_pol(id);
            float pol_luma = dot(pol, vec3(0.299, 0.587, 0.114));
            vec3 pol_noble = mix(vec3(pol_luma), pol, 0.86);
            vec3 pol_border_ink = pol_noble * vec3(0.45, 0.41, 0.39);

            float rim_ribbon = 1.0 - smoothstep(0.0, 0.68, rim_dist);
            float rim_inner  = 1.0 - smoothstep(0.0, 0.24, rim_dist);
            float rim_crisp  = 1.0 - smoothstep(0.0, 0.08, rim_dist);

            vec3 parch_neutral = mix(vec3(parch_luma), parch, 0.30) * 1.11;
            vec3 pastel = mix(pol_noble, vec3(0.93, 0.90, 0.84), 0.30);
            vec3 paper_col = pastel * clamp(parch_neutral, vec3(0.77), vec3(1.06));
            paper_col = mix(paper_col, pol_noble * clamp(parch_neutral, vec3(0.75), vec3(1.02)), rim_inner * 0.52);
            paper_col = mix(paper_col, pol_border_ink, rim_crisp * 0.46);

            if (map_mode == 2 || paper_mix > 0.02) {
                float mtn_mask = clamp(smoothstep(0.15, 0.38, elev) * 0.85 + smoothstep(0.05, 0.19, rel_slope) * 0.90, 0.0, 1.0);
                if (mtn_mask > 0.01) {
                    float hill = dot(n_rel, s_dir) - dot(vec3(0.0, 1.0, 0.0), s_dir);
                    float shade_neg = clamp(-hill * 1.30, 0.0, 1.0) * mtn_mask;
                    float shade_pos = clamp(hill * 0.90, 0.0, 1.0) * mtn_mask;
                    float h_freq = sin(muv.x * 5200.0 - muv.y * 3600.0 + vnoise(muv * vec2(1200.0, 800.0)) * 2.2);
                    float hach = smoothstep(0.30, 0.88, h_freq) * smoothstep(0.055, 0.18, rel_slope) * mtn_mask;
                    paper_col = mix(paper_col, paper_col * vec3(0.80, 0.74, 0.66), shade_neg * 0.32);
                    paper_col = mix(paper_col, vec3(0.98, 0.95, 0.89), shade_pos * 0.14);
                    paper_col = mix(paper_col, paper_col * vec3(0.58, 0.50, 0.42), hach * 0.30);
                    paper_col *= mix(1.0, valley_ao, 0.25 * mtn_mask);
                }
            }

            if (map_mode == 1) {
                col = bio + grain * 0.22;
                col = mix(col, pol_noble, rim_inner * 0.28);
                col = mix(col, pol_border_ink, rim_crisp * 0.36);
            } else if (map_mode == 2) {
                col = paper_col;
            } else if (map_mode == 3) {
                vec3 calm = mix(vec3(0.77, 0.74, 0.67), pol_noble, 0.15) * (0.94 * clamp(parch_luma * 1.12, 0.82, 1.04));
                float edge_w = 1.0 - smoothstep(0.0, 0.18, rim_dist);
                col = mix(calm, calm * vec3(0.66, 0.61, 0.54), edge_w * 0.40);
            } else if (map_mode == 5) {
                vec4 mt = texelFetch(mode_lut, ivec2(clamp(id, 0, 4095), 0), 0);
                vec3 base_m = mix(bio * 0.92, vec3(0.88, 0.85, 0.78), 0.32);
                float edge_m = 1.0 - smoothstep(0.0, 0.16, rim_dist);
                col = mix(base_m, mt.rgb, mt.a);
                col = mix(col, col * vec3(0.60, 0.56, 0.50), edge_m * 0.40);
            } else if (map_mode == 4) {
                vec3 hypso = mix(vec3(0.30, 0.58, 0.33), vec3(0.80, 0.75, 0.42), smoothstep(0.04, 0.22, elev));
                hypso = mix(hypso, vec3(0.72, 0.41, 0.25), smoothstep(0.22, 0.44, elev));
                hypso = mix(hypso, vec3(0.46, 0.27, 0.21), smoothstep(0.44, 0.62, elev));
                hypso = mix(hypso, vec3(0.94, 0.94, 0.92), smoothstep(0.60, 0.78, elev));
                float shade = clamp(dot(n_rel, s_dir), 0.35, 1.18);
                col = hypso * shade * mix(1.0, valley_ao, 0.55);
            } else {
                // MOD 0 — VICTORIA 3 YAKIN DIORAMA + UZAK ATLAS
                // Yakinda gercek PBR arazi %88 net gorunur, ulke rengi sinir boyunca zarif kadife serit olur
                float mid_zoom = smoothstep(68.0, 235.0, cam_dist);
                float bio_luma = dot(bio, vec3(0.299, 0.587, 0.114));
                vec3 tinted_bio = mix(bio, pol_noble * clamp(bio_luma * 2.15 + 0.26, 0.44, 1.28), mix(0.11, 0.66, mid_zoom));
                vec3 ribbon_col = mix(pol_noble * clamp(bio_luma * 1.50 + 0.40, 0.56, 1.20), pol_noble, 0.42);
                vec3 living_col = mix(tinted_bio, ribbon_col, rim_ribbon * mix(0.56, 0.44, mid_zoom));
                living_col = mix(living_col, pol_border_ink, rim_inner * 0.32 + rim_crisp * 0.42);
                living_col += grain * mix(0.14, 0.34, mid_zoom);

                col = mix(living_col, paper_col, paper_mix);
            }

            // PURUZSUZ ANTI-ALIASED SINIRLAR (merdivenlesme yok; organik kivrimli 4-tap + altin/murekkep cift cizgi)
            if (rim_dist < 0.26 && cam_dist < 220.0) {
                vec2 j_uv = vec2(fbm3(wp * 0.85) - 0.5, fbm3(wp * 0.85 + vec2(9.1, 4.7)) - 0.5) * id_step * 1.15;
                vec2 b_uv = muv + j_uv;
                vec2 sp = max(fwidth(muv) * 0.85, id_step * 0.75);
                int i0 = decode(texture(ids_tex, b_uv + vec2( sp.x,  sp.y * 0.4)));
                int i1 = decode(texture(ids_tex, b_uv + vec2(-sp.x, -sp.y * 0.4)));
                int i2 = decode(texture(ids_tex, b_uv + vec2(-sp.x * 0.4,  sp.y)));
                int i3 = decode(texture(ids_tex, b_uv + vec2( sp.x * 0.4, -sp.y)));
                float nat_hit = 0.0;
                float prov_hit = 0.0;
                if (i0 != id && i0 >= 2) { float d = step(0.025, length(lookup_pol(i0) - pol)); nat_hit += d; prov_hit += 1.0 - d; }
                if (i1 != id && i1 >= 2) { float d = step(0.025, length(lookup_pol(i1) - pol)); nat_hit += d; prov_hit += 1.0 - d; }
                if (i2 != id && i2 >= 2) { float d = step(0.025, length(lookup_pol(i2) - pol)); nat_hit += d; prov_hit += 1.0 - d; }
                if (i3 != id && i3 >= 2) { float d = step(0.025, length(lookup_pol(i3) - pol)); nat_hit += d; prov_hit += 1.0 - d; }
                float nat_a = smoothstep(0.0, 2.2, nat_hit);
                float prov_a = smoothstep(0.0, 2.5, prov_hit);
                vec3 ink_nat = mix(vec3(0.11, 0.09, 0.07), pol_border_ink * 0.42, 0.35);
                col = mix(col, ink_nat, nat_a * 0.74);
                // Eyalet ic sinirlari kesik zarif cizgi gibi
                float dash = smoothstep(0.25, 0.75, sin((wp.x + wp.y) * 5.2) * 0.5 + 0.5);
                col = mix(col, col * 0.74, prov_a * (1.0 - nat_a) * close_detail * 0.44 * (0.45 + 0.55 * dash));
            }

            if (id == selected_id) {
                float pulse = 0.5 + 0.5 * sin(TIME * 2.8);
                float edge_glow = 1.0 - smoothstep(0.0, 0.24, rim_dist);
                vec3 gold_rim = vec3(1.0, 0.86, 0.46);
                col = mix(col, gold_rim, 0.13 + pulse * 0.05);
                col = mix(col, gold_rim, edge_glow * (0.52 + pulse * 0.16));
                emit += gold_rim * edge_glow * (0.20 + pulse * 0.10);
            } else if (id == hovered_id) {
                float edge_hov = 1.0 - smoothstep(0.0, 0.20, rim_dist);
                vec3 ivory_hov = vec3(0.99, 0.94, 0.80);
                col = mix(col, ivory_hov, 0.09 + edge_hov * 0.34);
                emit += ivory_hov * edge_hov * 0.08;
            }

            float n_keep = mix(1.0, smoothstep(0.03, 0.18, rel_slope) * 0.32, paper_mix);
            vec3 n_out = normalize(mix(vec3(0.0, 1.0, 0.0), mix(n, n_rel, paper_mix), n_keep));
            NORMAL = normalize((VIEW_MATRIX * vec4(n_out, 0.0)).xyz);
            out_spec = mix(0.12, 0.03, paper_mix);
            out_rough = mix(det_rough, 0.95, paper_mix);
        }
    }

    if (coast_raw < 0.42) {
        vec4 ocd = texture(ocean_details_tex, muv);
        float ocd_zoom = map_mode == 3 ? 1.0 : smoothstep(42.0, 115.0, cam_dist);
        float ocd_str = map_mode == 3 ? 0.98 : mix(0.32, 0.88, paper_mix);
        vec3 ocd_col = map_mode == 3 ? mix(ocd.rgb, vec3(0.06, 0.24, 0.40), 0.65) : ocd.rgb;
        col = mix(col, ocd_col, ocd.a * ocd_str * ocd_zoom * (1.0 - smoothstep(0.24, 0.42, coast_raw)));
    }

    // KESKINLESTIRILMIS AKARSU & NEHIR YATAGI (yakin zoomda bulanik leke yerine parlak su)
    vec4 riv = texture(rivers_tex, muv);
    if (riv.a > 0.02) {
        float riv_sharp = mix(riv.a, smoothstep(0.18, 0.68, riv.a), close_detail * (1.0 - paper_mix));
        float riv_bank = smoothstep(0.04, 0.32, riv.a) * (1.0 - riv_sharp) * close_detail * (1.0 - paper_mix);
        // Nehir kenari bereketli nemli vadi koyulastirmasi
        col = mix(col, col * vec3(0.76, 0.84, 0.72), riv_bank * 0.55);
        float riv_flow = 0.5 + 0.5 * sin((wp.x + wp.y) * 3.8 - TIME * 2.4);
        vec3 riv_3d = mix(vec3(0.09, 0.31, 0.42), vec3(0.56, 0.78, 0.86), riv_flow * 0.34);
        vec3 riv_col = mix(riv_3d, riv.rgb, paper_mix);
        col = mix(col, riv_col, riv_sharp * mix(0.86, 0.88, paper_mix));
        // 3D modda nehir yuzeyine su parlakligi ver
        out_rough = mix(out_rough, 0.16, riv_sharp * (1.0 - paper_mix));
        out_spec = mix(out_spec, 0.75, riv_sharp * (1.0 - paper_mix));
    }

    // Suzulen yumusak bulut golgeleri
    float cld_a = vnoise(muv * vec2(11.5, 7.6) + vec2(TIME * 0.0042, TIME * 0.0020));
    float cld_b = vnoise(muv * vec2(23.0, 15.2) + vec2(TIME * 0.0068, -TIME * 0.0016));
    float cloud_sh = smoothstep(0.54, 0.88, cld_a * 0.65 + cld_b * 0.35);
    col *= 1.0 - cloud_sh * mix(0.16, 0.025, paper_mix);

    // 4K bakir-baski sinir dokusu: yakin zoomda bulaniklasmamasi icin yavasca prosedurel sinira yer acar
    vec4 bdr = texture(borders_tex, muv);
    float bdr_fade = mix(smoothstep(40.0, 135.0, cam_dist), 1.0, paper_mix);
    col = mix(col, bdr.rgb, bdr.a * mix(0.58, 0.84, paper_mix) * bdr_fade);

    if (paper_mix < 0.98) {
        float haze = smoothstep(140.0, 560.0, frag_dist) * (1.0 - paper_mix) * 0.22;
        vec3 haze_col = mix(vec3(0.68, 0.76, 0.84), vec3(0.88, 0.83, 0.73), clamp(dot(view_dir, -s_dir) * 0.5 + 0.5, 0.0, 1.0) * 0.55);
        col = mix(col, haze_col, haze);
    }

    // 1836 Atlas Cercevesi (neatline)
    vec2 edge_uv = min(muv, vec2(1.0) - muv) * vec2(1.0, 0.66);
    float e_dist = min(edge_uv.x, edge_uv.y);
    if (e_dist < 0.0115) {
        float lon_deg = muv.x * 360.0 - 180.0;
        float y_world = muv.y * 5280.0 - 280.0;
        float my_val = mix(miller_bounds.x, miller_bounds.y, clamp(y_world / 5000.0, 0.0, 1.0));
        float lat_deg = degrees((atan(exp(my_val * 0.8)) - 0.78539816) / 0.4);
        bool is_horiz = edge_uv.y < edge_uv.x;
        float deg_idx = floor((is_horiz ? lon_deg : lat_deg) / 10.0);
        float checker = mod(abs(deg_idx), 2.0);
        vec3 ivory = vec3(0.91, 0.87, 0.78);
        vec3 ink_n = vec3(0.14, 0.11, 0.09);
        vec3 bar_col = mix(ivory, ink_n, checker);
        vec3 frame_col = ivory;
        if (e_dist < 0.0022 || (e_dist > 0.0044 && e_dist < 0.0052) || (e_dist > 0.0094 && e_dist < 0.0106)) {
            frame_col = ink_n;
        } else if (e_dist >= 0.0052 && e_dist <= 0.0094) {
            frame_col = bar_col;
        } else if (e_dist >= 0.0022 && e_dist <= 0.0044) {
            frame_col = vec3(0.82, 0.76, 0.65);
        }
        col = mix(col, frame_col, mix(0.65, 0.98, paper_mix));
        emit = vec3(0.0);
    }

    ALBEDO = col;
    EMISSION = emit;
    SPECULAR = out_spec;
    ROUGHNESS = out_rough;
}