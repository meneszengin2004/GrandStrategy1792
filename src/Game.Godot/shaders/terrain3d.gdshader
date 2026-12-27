shader_type spatial;
render_mode cull_disabled;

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

uniform vec2 map_size = vec2(800.0, 528.0);
uniform vec2 miller_bounds = vec2(1.754944, -1.095569);
uniform float height_scale = 5.8;
uniform float cam_dist = 180.0;
uniform int hovered_id = -1;
uniform int selected_id = -1;
uniform int map_mode = 0;
uniform float atlas_blend = 0.0;
uniform float season_phase = 0.025;
uniform vec3 sun_dir = vec3(-0.59, 0.54, -0.59);
uniform float auto_paper_zoom = 1.0;
uniform float paper_zoom_start = 260.0;
uniform float paper_zoom_end = 420.0;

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

// 4-tap bilinear sub-pixel anti-aliased political color sampling (eliminates pixelated stairs at close zoom)
vec3 sample_pol_smooth(vec2 uv, vec2 id_sz, int fallback_id) {
    vec2 px = uv * id_sz - 0.5;
    vec2 p0 = floor(px);
    vec2 f = fract(px);
    vec2 uv00 = (p0 + 0.5) / id_sz;
    vec2 uv10 = (p0 + vec2(1.5, 0.5)) / id_sz;
    vec2 uv01 = (p0 + vec2(0.5, 1.5)) / id_sz;
    vec2 uv11 = (p0 + vec2(1.5, 1.5)) / id_sz;
    int i00 = decode(texture(ids_tex, uv00));
    int i10 = decode(texture(ids_tex, uv10));
    int i01 = decode(texture(ids_tex, uv01));
    int i11 = decode(texture(ids_tex, uv11));
    if (i00 == i10 && i00 == i01 && i00 == i11) {
        return lookup_pol(i00);
    }
    vec3 fb = lookup_pol(fallback_id);
    vec3 c00 = (i00 > 1) ? lookup_pol(i00) : fb;
    vec3 c10 = (i10 > 1) ? lookup_pol(i10) : fb;
    vec3 c01 = (i01 > 1) ? lookup_pol(i01) : fb;
    vec3 c11 = (i11 > 1) ? lookup_pol(i11) : fb;
    return mix(mix(c00, c10, f.x), mix(c01, c11, f.x), f.y);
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

// PBR detay dokusu rengi karartmadan (camurlastirmadan) canli biyom uzerine isler
vec3 detail_modulate(vec3 base_biome, vec3 det_rgb, float strength) {
    float det_luma = dot(det_rgb, vec3(0.299, 0.587, 0.114));
    vec3 contrast = clamp(vec3(1.0) + (det_rgb - vec3(det_luma)) * 0.55 + (det_luma - 0.46) * 0.85, vec3(0.58), vec3(1.42));
    return mix(base_biome, base_biome * contrast, strength);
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
    // Orta-yakin zoomda (cam_dist 50..180) net gorunen makro olcek + ultra yakinda mikro kabartma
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

    vec3 n1 = textureGrad(nrm_tex, uv1, dx1, dy1).rgb * 2.0 - 1.0;
    vec3 n2 = textureGrad(nrm_tex, uv2, dx2, dy2).rgb * 2.0 - 1.0;
    n2.xy = inv_rot * n2.xy;
    nrm = normalize(mix(n1, n2, blend_w * 0.48));

    if (ultra_close > 0.01) {
        float s3 = s * 3.1;
        vec2 uv3 = wp * s3 + vec2(0.17, 0.41);
        vec3 n3 = textureGrad(nrm_tex, uv3, dwp_x * s3, dwp_y * s3).rgb * 2.0 - 1.0;
        nrm = normalize(vec3(nrm.xy + n3.xy * (0.45 * ultra_close), nrm.z));
    }
}

vec3 rnm_blend_yup(vec3 n_macro, vec3 det_xzy, float strength) {
    vec3 t = vec3(n_macro.x, n_macro.z, max(n_macro.y, 0.14)) + vec3(0.0, 0.0, 1.0);
    vec3 u = vec3(-det_xzy.x * strength, -det_xzy.y * strength, max(det_xzy.z, 0.16));
    vec3 r = t * (dot(t, u) / max(t.z, 0.001)) - u;
    return normalize(vec3(r.x, max(r.z, 0.10), r.y));
}

// 8-yonlu ornekleme ile yalnizca gercek ULUSLARARASI sinir seridini bulur (ic vilayetlerde camur yapmaz)
float sample_national_border_factor(vec2 uv, vec2 px_step, int cur_id, vec3 cur_pol, float radius_px) {
    vec2 r = px_step * radius_px;
    float hits = 0.0;
    vec2 dirs[8] = vec2[8](
        vec2( 1.0,  0.0), vec2(-1.0,  0.0),
        vec2( 0.0,  1.0), vec2( 0.0, -1.0),
        vec2( 0.707,  0.707), vec2(-0.707,  0.707),
        vec2( 0.707, -0.707), vec2(-0.707, -0.707)
    );
    for (int i = 0; i < 8; i++) {
        int nid = decode(textureLod(ids_tex, uv + dirs[i] * r, 0.0));
        if (nid != cur_id && nid >= 2) {
            if (length(lookup_pol(nid) - cur_pol) > 0.03) {
                hits += 1.0;
            }
        }
    }
    return hits * 0.125;
}

void vertex() {
    vec3 world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    muv = world_pos.xz / map_size;
    float coast_raw = textureLod(coast_tex, muv, 0.0).r;
    float land_t = smoothstep(0.366, 0.58, coast_raw);
    float elev = textureLod(terrain_tex, muv, 0.0).r;
    float h = mix(0.0, pow(elev, 1.08) * height_scale + 0.16, land_t);
    float flat_h = mix(0.0, 0.10, land_t);
    VERTEX.y = mix(h, flat_h, atlas_blend);
    v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
    vec3 cam_world = INV_VIEW_MATRIX[3].xyz;
    vec3 view_dir = normalize(cam_world - v_world_pos);
    vec3 s_dir = normalize(sun_dir);
    float frag_dist = length(cam_world - v_world_pos);
    vec2 wp = muv * map_size;

    vec2 dwp_x = dFdx(wp);
    vec2 dwp_y = dFdy(wp);
    float coast_raw = texture(coast_tex, muv).r;
    float fw_c = max(fwidth(coast_raw), 0.0014);
    float depth = texture(bathy_tex, muv).r;
    vec4 terr = texture(terrain_tex, muv);
    vec3 n_baked = texture(normal_tex, muv).rgb * 2.0 - 1.0;
    float rim_dist = texture(rim_tex, muv).r;
    float fw_r = max(fwidth(rim_dist), 0.0018);
    int raw_id = decode(texture(ids_tex, muv));

    float zoom_paper = (map_mode == 0)
        ? smoothstep(paper_zoom_start, paper_zoom_end, cam_dist) * auto_paper_zoom
        : 0.0;
    float paper_mix = clamp(max(atlas_blend, zoom_paper), 0.0, 1.0);

    // Orta-yakin zoom (cam_dist 30..235) boyunca PBR detayini guclu tut
    float close_detail = 1.0 - smoothstep(35.0, 235.0, cam_dist);
    float ultra_close = 1.0 - smoothstep(18.0, 95.0, cam_dist);

    // 8K ids_tex (8192x5407) kiyida esas alinir -> Suveys/Akabe ve Ege'deki beyaz serit tamamen kalkar!
    vec2 id_step = 1.0 / vec2(textureSize(ids_tex, 0));
    int id = raw_id;
    float coast_warp = (fbm3(wp * 0.72) - 0.5) * 0.010 * ultra_close * (1.0 - paper_mix);
    float coast_eff = coast_raw + coast_warp;

    // 8K ids_tex deniz (0) ise denizdir; yalnizca kara icindeki 1-2 px ic delikler komsuya doldurulur
    bool is_water = (raw_id == 0);
    if (raw_id == 0 && coast_raw > 0.50) {
        int n1 = decode(texture(ids_tex, muv + vec2(id_step.x * 2.0, 0.0)));
        int n2 = decode(texture(ids_tex, muv - vec2(id_step.x * 2.0, 0.0)));
        int n3 = decode(texture(ids_tex, muv + vec2(0.0, id_step.y * 2.0)));
        int n4 = decode(texture(ids_tex, muv - vec2(0.0, id_step.y * 2.0)));
        int enclosed = ((n1 >= 2) ? 1 : 0) + ((n2 >= 2) ? 1 : 0) + ((n3 >= 2) ? 1 : 0) + ((n4 >= 2) ? 1 : 0);
        if (enclosed >= 3) {
            id = max(max(n1, n2), max(n3, n4));
            is_water = false;
        }
    }
    // Tum 8K ids_tex kara/ada pikselleri (Rodos, Midilli, Sakiz vb.) tam gorunur.

    vec3 parch_a = texture(parchment_tex, muv * vec2(7.0, 4.6)).rgb;
    vec3 parch_b = texture(parchment_tex, muv * vec2(18.0, 11.8) + vec2(0.37, 0.21)).rgb;
    vec3 parch_c = texture(parchment_tex, muv * vec2(46.0, 30.2) + vec2(0.13, 0.61)).rgb;
    vec3 parch = mix(mix(parch_a, parch_b, 0.38), parch_c, 0.22 * (1.0 - smoothstep(120.0, 340.0, cam_dist)));
    float parch_luma = dot(parch, vec3(0.299, 0.587, 0.114));
    float grain = (parch_luma - 0.80) * 0.09;

    vec3 col;
    vec3 emit = vec3(0.0);
    float out_spec = 0.08;
    float out_rough = 0.88;

    if (is_water) {
        // =========================================================================
        // IPEKSI VICTORIA 3 OKYANUSU: Derin lacivert -> zarif kiyi sığlığı -> ince kopuk
        // =========================================================================
        float shallow = smoothstep(0.08, 0.52, coast_eff);

        float atlas_far = smoothstep(140.0, 480.0, cam_dist);
        float hatch_aa = 1.0 - smoothstep(0.00055, 0.0016, fwidth(muv.y));
        float h_hatch = sin(muv.y * 2600.0) * 0.010 * hatch_aa;
        float coast_ring = smoothstep(0.02, 0.35, coast_raw) * (0.58 + 0.42 * sin(coast_raw * 72.0));
        float sea_grain = clamp(mix(parch_luma, 0.85, 0.38) * 1.05, 0.78, 1.03);
        vec3 sea_mid = mix(vec3(0.32, 0.45, 0.51), vec3(0.38, 0.50, 0.56), atlas_far * 0.38);
        vec3 sea_shelf = vec3(0.51, 0.64, 0.68);
        vec3 paper_sea = sea_mid * sea_grain + h_hatch * 0.45;
        paper_sea = mix(paper_sea, sea_shelf * sea_grain, coast_ring * (1.0 - atlas_far * 0.22) * 0.76);
        float r1 = 1.0 - smoothstep(0.0, fw_c * 1.15, abs(coast_raw - 0.335));
        float r2 = 1.0 - smoothstep(0.0, fw_c * 1.15, abs(coast_raw - 0.255));
        float r3 = 1.0 - smoothstep(0.0, fw_c * 1.12, abs(coast_raw - 0.175));
        float r4 = 1.0 - smoothstep(0.0, fw_c * 1.12, abs(coast_raw - 0.100));
        paper_sea = mix(paper_sea, vec3(0.12, 0.23, 0.29), clamp(r1 * 0.46 + r2 * 0.31 + r3 * 0.20 + r4 * 0.12, 0.0, 0.58));
        paper_sea = mix(paper_sea, paper_sea * 0.78, smoothstep(0.28, 0.92, depth) * 0.46);
        // Kiyi temas golgesi (adalar ve yarimadalar sudan cam gibi ayrilir)
        int cl1 = decode(texture(ids_tex, muv + vec2(id_step.x * 1.2, 0.0)));
        int cl2 = decode(texture(ids_tex, muv - vec2(id_step.x * 1.2, 0.0)));
        int cl3 = decode(texture(ids_tex, muv + vec2(0.0, id_step.y * 1.2)));
        int cl4 = decode(texture(ids_tex, muv - vec2(0.0, id_step.y * 1.2)));
        float shore_touch = ((cl1 > 0) ? 0.25 : 0.0) + ((cl2 > 0) ? 0.25 : 0.0) + ((cl3 > 0) ? 0.25 : 0.0) + ((cl4 > 0) ? 0.25 : 0.0);
        paper_sea = mix(paper_sea, vec3(0.12, 0.20, 0.25), shore_touch * 0.42);

        vec3 ocean = paper_sea;
        vec3 wn = vec3(0.0, 1.0, 0.0);

        if (paper_mix < 0.995) {
            float water_col = clamp(depth * 1.10 + (1.0 - shallow) * 0.42, 0.0, 1.35);
            vec3 absorb = exp(-vec3(2.90, 1.25, 0.78) * water_col);
            vec3 deep_tint = vec3(0.022, 0.082, 0.158);
            vec3 mid_tint  = vec3(0.048, 0.168, 0.268);
            vec3 shelf_tint = vec3(0.115, 0.320, 0.385);
            vec3 phys_ocean = mix(deep_tint, mid_tint, clamp(absorb.b * 1.15, 0.0, 1.0));
            // Yalnizca kiyiya cok yakin siglikta zarif turkuaz gecisi (adalar etrafinda parlama yok)
            float tight_shelf = smoothstep(0.25, 0.366, coast_eff);
            phys_ocean = mix(phys_ocean, shelf_tint, tight_shelf * (0.38 + 0.32 * absorb.g));

            // Yumusak yonlu okyanus dalgalari (piksel gurultusu yerine puruzsuz dalga kabartmasi)
            float t = TIME * 0.72;
            float w1 = sin(dot(wp, vec2(0.42, 0.22)) + t * 0.90);
            float w2 = sin(dot(wp, vec2(-0.31, 0.52)) + t * 1.15);
            float w3 = sin(dot(wp, vec2(0.68, -0.38)) + t * 1.35);
            float w4 = sin(dot(wp, vec2(-0.55, -0.44)) + t * 0.72);
            float rip_n = (vnoise(wp * 0.42 + vec2(t * 0.08, -t * 0.06)) - 0.5) * 0.036;
            float fine_n = (vnoise(wp * 1.15 + vec2(-t * 0.09, t * 0.07)) - 0.5) * 0.022 * ultra_close;
            float wave_scale = 0.52 + 0.48 * close_detail;
            float nx = (w1 * 0.018 + w3 * 0.013 + rip_n + fine_n) * wave_scale;
            float nz = (w2 * 0.018 + w4 * 0.012 - rip_n * 0.8 + fine_n) * wave_scale;
            vec3 wn_phys = normalize(vec3(nx, 1.0, nz));

            // Gercekci Fresnel gokyuzu yansimasi
            float ndotv = clamp(dot(wn_phys, view_dir), 0.0, 1.0);
            float fresnel = pow(1.0 - ndotv, 4.2);
            vec3 sky_refl = mix(vec3(0.32, 0.50, 0.66), vec3(0.88, 0.84, 0.74), clamp(dot(view_dir, -s_dir) * 0.5 + 0.5, 0.0, 1.0) * 0.45);
            phys_ocean = mix(phys_ocean, sky_refl, fresnel * 0.46);

            // Ince, zarif ve yumusak kiyi kopuk cizgisi
            float surf_wave = sin(coast_eff * 115.0 - t * 2.2 + vnoise(wp * 0.35) * 3.0) * 0.5 + 0.5;
            float shore_foam = smoothstep(0.344, 0.368, coast_eff) * (0.28 + 0.35 * surf_wave);
            float crest = smoothstep(0.360, 0.368, coast_eff) * 0.36;
            phys_ocean = mix(phys_ocean, vec3(0.84, 0.90, 0.92), clamp(shore_foam * 0.45 + crest, 0.0, 0.52));

            // Kontrollu altin gunes pariltisi
            vec3 half_v = normalize(s_dir + view_dir);
            float spec_broad = pow(max(dot(wn_phys, half_v), 0.0), 48.0);
            float spec_sharp = pow(max(dot(wn_phys, half_v), 0.0), 210.0);
            vec3 glint_col = vec3(1.0, 0.94, 0.80);
            phys_ocean += glint_col * (spec_broad * 0.14 + spec_sharp * 0.34) * (1.0 - tight_shelf * 0.45);
            emit += glint_col * spec_sharp * 0.09 * (1.0 - paper_mix) * (1.0 - tight_shelf * 0.60);

            ocean = mix(phys_ocean, paper_sea, paper_mix);
            wn = normalize(mix(wn_phys, vec3(0.0, 1.0, 0.0), paper_mix));
        }

        vec2 g_uv = muv * vec2(18.0, 12.0);
        vec2 g_f = abs(fract(g_uv - 0.5) - 0.5) / max(fwidth(g_uv), vec2(0.0005));
        float grid_line = 1.0 - min(min(g_f.x, g_f.y), 1.0);
        float grid_alpha = mix(0.03, 0.22, paper_mix);
        vec3 grid_col = mix(vec3(0.76, 0.68, 0.50), vec3(0.24, 0.20, 0.15), paper_mix);
        ocean = mix(ocean, grid_col, grid_line * grid_alpha * (1.0 - shallow * 0.85));

        NORMAL = normalize((VIEW_MATRIX * vec4(wn, 0.0)).xyz);
        col = ocean + grain * mix(0.04, 0.32, paper_mix);
        out_spec = mix(0.78, 0.08, paper_mix);
        out_rough = mix(0.16, 0.78, paper_mix);
    } else {
        // =========================================================================
        // CANLI VICTORIA 3 KARA BIYOMLARI + GERCEKCI DAG KABARTMASI
        // =========================================================================
        float elev = terr.r;
        float ny_safe = max(n_baked.y, 0.18);
        vec3 n_rel = normalize(vec3(n_baked.x * 1.95, max(n_baked.y, 0.20), n_baked.z * 1.95));
        float rel_slope = 1.0 - clamp(n_rel.y, 0.0, 1.0);

        float my_cur = mix(miller_bounds.x, miller_bounds.y, clamp((muv.y * 5280.0 - 280.0) / 5000.0, 0.0, 1.0));
        float lat_deg = degrees((atan(exp(my_cur * 0.8)) - 0.78539816) / 0.4);
        float abs_lat = abs(lat_deg);

        float macro_var = fbm3(wp * 0.085);
        float field_var = fbm3(wp * 0.32 + vec2(4.2, 1.9));
        float det_blend_w = smoothstep(0.32, 0.68, fbm3(wp * 0.055));

        // Guclu 3D dag kabartmasi (yakindan bakinca duz harita gibi gorunmez)
        float close_boost = mix(1.85, 1.05, smoothstep(60.0, 340.0, cam_dist));
        float n_str = mix(close_boost, 0.24, paper_mix);
        vec3 n_macro = normalize(vec3(n_baked.x * n_str, ny_safe, n_baked.z * n_str));

        vec3 det_nrm = vec3(0.0, 0.0, 1.0);
        float det_rough = 0.86;
        float det_ao = 1.0;

        vec3 bio = vec3(0.36, 0.46, 0.22);
        if (id == 1 || map_mode == 0 || map_mode == 1 || map_mode == 5) {
            vec4 d_grass = vec4(0.48, 0.54, 0.34, 0.5);
            vec3 n_grass = vec3(0.0, 0.0, 1.0);
            vec4 d_forest = vec4(0.32, 0.44, 0.24, 0.5);
            vec3 n_forest = vec3(0.0, 0.0, 1.0);
            vec4 d_sand = vec4(0.76, 0.66, 0.48, 0.5);
            vec3 n_sand = vec3(0.0, 0.0, 1.0);
            vec4 d_rock = vec4(0.46, 0.44, 0.41, 0.5);
            vec3 n_rock = vec3(0.0, 0.0, 1.0);

            float pbr_vis = has_detail_tex * (1.0 - paper_mix) * (0.42 + 0.58 * close_detail);
            if (pbr_vis > 0.01) {
                sample_detail(detail_grass_tex, detail_grass_norm, wp, dwp_x, dwp_y, 0.115, det_blend_w, ultra_close, d_grass, n_grass);
                sample_detail(detail_forest_tex, detail_forest_norm, wp, dwp_x, dwp_y, 0.140, det_blend_w, ultra_close, d_forest, n_forest);
                sample_detail(detail_sand_tex, detail_sand_norm, wp, dwp_x, dwp_y, 0.095, det_blend_w, ultra_close, d_sand, n_sand);
                sample_detail(detail_rock_tex, detail_rock_norm, wp, dwp_x, dwp_y, 0.130, det_blend_w, ultra_close, d_rock, n_rock);
            }

            // 1) Canli, aydinlik cayir/tarim/Akdeniz/tundra tabani
            vec3 base_temp = mix(vec3(0.31, 0.47, 0.21), vec3(0.44, 0.54, 0.25), macro_var * 0.65 + field_var * 0.35);
            vec3 base_med  = mix(vec3(0.46, 0.49, 0.26), vec3(0.58, 0.53, 0.31), macro_var * 0.65 + field_var * 0.35);
            vec3 base_tund = mix(vec3(0.45, 0.48, 0.34), vec3(0.54, 0.53, 0.40), macro_var);
            vec3 grass_base = mix(base_med, base_temp, smoothstep(30.0, 45.0, abs_lat));
            grass_base = mix(grass_base, base_tund, smoothstep(58.0, 70.0, abs_lat));

            vec3 grass_col = detail_modulate(grass_base, d_grass.rgb, pbr_vis * 0.85);
            float cur_h = mix(0.48, d_grass.a, pbr_vis);
            vec3 cur_n = n_grass;
            bio = grass_col;

            // 2) Zengin zumrut/cam orman zemini (karanlik camur degil)
            float f_mask = smoothstep(0.16, 0.68, terr.b);
            float fw = height_weight(cur_h, d_forest.a, f_mask, 0.10);
            vec3 forest_base = mix(vec3(0.15, 0.31, 0.13), vec3(0.19, 0.36, 0.16), field_var);
            forest_base = mix(forest_base, vec3(0.14, 0.27, 0.18), smoothstep(48.0, 65.0, abs_lat));
            vec3 forest_col = detail_modulate(forest_base, d_forest.rgb, pbr_vis * 0.80);
            bio = mix(bio, forest_col, fw);
            cur_h = mix(cur_h, d_forest.a, fw);
            cur_n = normalize(mix(cur_n, n_forest, fw));

            // 3) Sicak gunesli bozkir ve col kumullari
            float s_mask = smoothstep(0.22, 0.72, terr.g);
            float sw = height_weight(cur_h, d_sand.a, s_mask, 0.10);
            vec3 sand_base = mix(vec3(0.64, 0.55, 0.36), vec3(0.76, 0.65, 0.44), smoothstep(0.40, 0.86, terr.g));
            vec3 sand_col = detail_modulate(sand_base, d_sand.rgb, pbr_vis * 0.85);
            bio = mix(bio, sand_col, sw);
            cur_h = mix(cur_h, d_sand.a, sw);
            cur_n = normalize(mix(cur_n, n_sand, sw));

            // 4) Ince kiyi kumsali
            float shore_band = 1.0 - smoothstep(0.368, 0.435, coast_eff);
            float flat_shore = shore_band * (1.0 - smoothstep(0.03, 0.12, elev)) * (1.0 - smoothstep(0.05, 0.16, rel_slope));
            vec3 beach_col = detail_modulate(vec3(0.72, 0.66, 0.51), d_sand.rgb, pbr_vis * 0.65);
            bio = mix(bio, beach_col, flat_shore * 0.72);
            cur_n = normalize(mix(cur_n, n_sand, flat_shore * 0.45));

            // 5) Yontulmus Alp kayaliklari ve dik dag sirtlari
            float cliff_shore = shore_band * smoothstep(0.08, 0.22, rel_slope) * 0.75;
            float r_mask = clamp(smoothstep(0.24, 0.58, elev) * 0.65 + smoothstep(0.05, 0.18, rel_slope) * 0.95 + cliff_shore, 0.0, 1.0);
            float rw = height_weight(cur_h, d_rock.a, r_mask, 0.07);
            vec3 rock_base = mix(vec3(0.41, 0.39, 0.36), vec3(0.54, 0.51, 0.47), smoothstep(0.28, 0.72, elev));
            vec3 rock_col = detail_modulate(rock_base, d_rock.rgb, pbr_vis * 0.92);
            bio = mix(bio, rock_col, rw);
            cur_h = mix(cur_h, d_rock.a, rw);
            cur_n = normalize(mix(cur_n, n_rock, rw));
            det_rough = mix(0.88, 0.74, rw);

            // 6) Keskin karli zirveler
            float hemi_winter = cos(season_phase * 6.2831853) * (lat_deg >= 0.0 ? 1.0 : -1.0);
            float lat_snow = smoothstep(38.0, 68.0, abs_lat) * clamp(hemi_winter * 0.48 + 0.28, 0.0, 1.0);
            float cliff_shed = 1.0 - smoothstep(0.22, 0.46, rel_slope);
            float snow_raw = terr.a + max(elev - (0.34 - hemi_winter * 0.12), 0.0) * 1.12 + lat_snow * 0.36;
            float snow_mask = height_weight(cur_h, 1.0 - cur_h * 0.45, clamp(smoothstep(0.38, 0.72, snow_raw) * mix(0.20, 1.0, cliff_shed), 0.0, 1.0), 0.075);
            vec3 snow_col = mix(vec3(0.82, 0.88, 0.95), vec3(0.96, 0.97, 0.98), clamp(dot(n_macro, s_dir) * 0.5 + 0.5, 0.0, 1.0));
            bio = mix(bio, snow_col, snow_mask);
            cur_n = normalize(mix(cur_n, vec3(0.0, 0.0, 1.0), snow_mask * 0.65));
            det_rough = mix(det_rough, 0.58, snow_mask);

            // Zarif islak kiyi kenari (adalar cam gibi ayrilir)
            float wet_line = 1.0 - smoothstep(0.368, 0.386, coast_eff);
            bio *= (1.0 - wet_line * 0.22);
            det_rough = mix(det_rough, 0.32, wet_line * (1.0 - paper_mix));

            det_nrm = cur_n;
            det_ao = mix(1.0, 0.84 + cur_h * 0.24, pbr_vis * 0.55);
        }

        float valley_ao = clamp(1.0 - rel_slope * 0.26 * (1.0 - smoothstep(0.40, 0.85, elev)), 0.80, 1.0) * det_ao;
        bio *= valley_ao;

        float rnm_str = has_detail_tex * mix(0.55, 1.15, close_detail) * (1.0 - paper_mix);
        vec3 n = (rnm_str > 0.01) ? rnm_blend_yup(n_macro, det_nrm, rnm_str) : n_macro;

        if (id == 1) {
            float stipple = vnoise(muv * vec2(1250.0, 820.0));
            float dune_wave = sin((muv.x * 165.0 + muv.y * 85.0) + stipple * 3.8) * 0.5 + 0.5;
            vec3 desert_paper = mix(vec3(0.80, 0.74, 0.60), vec3(0.71, 0.64, 0.50), dune_wave * 0.34 + (1.0 - valley_ao) * 0.66);
            vec3 parch_neutral = mix(vec3(parch_luma), parch, 0.38) * 1.08;
            vec3 paper_uncol = desert_paper * clamp(parch_neutral, vec3(0.78), vec3(1.06));
            if (map_mode == 1) col = bio;
            else if (map_mode == 2) col = paper_uncol;
            else {
                float mid_far = smoothstep(130.0, 290.0, cam_dist);
                col = mix(mix(bio, desert_paper * valley_ao, mid_far * 0.42), paper_uncol, paper_mix);
            }
            vec3 n_un = normalize(mix(n, vec3(0.0, 1.0, 0.0), paper_mix * 0.86));
            NORMAL = normalize((VIEW_MATRIX * vec4(n_un, 0.0)).xyz);
            out_spec = mix(0.09, 0.04, paper_mix);
            out_rough = mix(det_rough, 0.95, paper_mix);
        } else {
            vec3 pol = (id > 1) ? sample_pol_smooth(muv, vec2(textureSize(ids_tex, 0)), id) : lookup_pol(id);
            float pol_luma = dot(pol, vec3(0.299, 0.587, 0.114));
            vec3 pol_noble = mix(vec3(pol_luma), pol, 0.96);
            vec3 pol_border_ink = pol_noble * vec3(0.46, 0.40, 0.36);

            float rim_inner = 1.0 - smoothstep(0.0, 0.26, rim_dist);
            float rim_soft_edge = 1.0 - smoothstep(0.0, 0.09, rim_dist);

            vec3 parch_neutral = mix(vec3(parch_luma), parch, 0.34) * 1.04;
            vec3 pastel = mix(pol_noble, vec3(0.92, 0.87, 0.78), 0.08);
            vec3 paper_col = pastel * clamp(parch_neutral, vec3(0.78), vec3(1.03));
            // Kadifemsi Victoria 3 litografi suluboya ic kenar tonu; keskin cizgiyi 8K borders_tex cizer
            paper_col = mix(paper_col, pol_noble * clamp(parch_neutral, vec3(0.70), vec3(0.98)), rim_inner * 0.68);
            paper_col = mix(paper_col, pol_border_ink, rim_soft_edge * 0.28);

            if (map_mode == 2 || paper_mix > 0.02) {
                float mtn_mask = clamp(smoothstep(0.09, 0.30, elev) * 0.92 + smoothstep(0.030, 0.14, rel_slope) * 0.98, 0.0, 1.0);
                if (mtn_mask > 0.01) {
                    float hill = dot(n_rel, s_dir) - dot(vec3(0.0, 1.0, 0.0), s_dir);
                    float shade_neg = clamp(-hill * 1.75, 0.0, 1.0) * mtn_mask;
                    float shade_pos = clamp(hill * 1.25, 0.0, 1.0) * mtn_mask;
                    float h_aa = 1.0 - smoothstep(0.0005, 0.0014, max(fwidth(muv.x), fwidth(muv.y)));
                    float h_freq = sin(muv.x * 5600.0 - muv.y * 3800.0 + vnoise(muv * vec2(1300.0, 860.0)) * 2.3);
                    float hach = smoothstep(0.26, 0.84, h_freq) * smoothstep(0.038, 0.15, rel_slope) * mtn_mask * h_aa;
                    paper_col = mix(paper_col, paper_col * vec3(0.68, 0.61, 0.52), shade_neg * 0.56);
                    paper_col = mix(paper_col, vec3(0.99, 0.96, 0.89), shade_pos * 0.30);
                    paper_col = mix(paper_col, paper_col * vec3(0.46, 0.38, 0.30), hach * 0.50);
                }
            }

            // YALNIZCA GERCEK ULUSLARARASI SINIR SERIDI (ic vilayetleri camurlastirmaz!)
            float nat_ribbon = 0.0;
            float nat_edge = 0.0;
            if (rim_dist < 0.55) {
                float near_far = sample_national_border_factor(muv, id_step, id, pol, 15.0);
                float near_mid = sample_national_border_factor(muv, id_step, id, pol, 6.0);
                float near_tight = sample_national_border_factor(muv, id_step, id, pol, 2.2);
                nat_ribbon = smoothstep(0.06, 0.52, near_far * 0.55 + near_mid * 0.75);
                nat_edge = smoothstep(0.05, 0.38, near_tight) * (1.0 - smoothstep(0.0, fw_r * 1.8 + 0.045, rim_dist));
            }

            if (map_mode == 1) {
                col = bio;
                col = mix(col, pol_noble, nat_ribbon * 0.32);
                col = mix(col, pol_border_ink * 0.65, nat_edge * 0.65);
            } else if (map_mode == 2) {
                col = mix(paper_col, pol_noble * clamp(parch_neutral, vec3(0.68), vec3(0.96)), nat_ribbon * 0.44);
            } else if (map_mode == 3) {
                vec3 calm = mix(vec3(0.77, 0.74, 0.67), pol_noble, 0.15) * (0.94 * clamp(parch_luma * 1.12, 0.82, 1.04));
                col = mix(calm, calm * vec3(0.66, 0.61, 0.54), (1.0 - smoothstep(0.0, 0.16, rim_dist)) * 0.35);
            } else if (map_mode == 5) {
                vec4 mt = texelFetch(mode_lut, ivec2(clamp(id, 0, 4095), 0), 0);
                vec3 base_m = mix(bio * 0.95, vec3(0.88, 0.85, 0.78), 0.25);
                col = mix(base_m, mt.rgb, mt.a);
                col = mix(col, col * vec3(0.60, 0.56, 0.50), nat_edge * 0.45);
            } else if (map_mode == 4) {
                vec3 hypso = mix(vec3(0.30, 0.58, 0.33), vec3(0.80, 0.75, 0.42), smoothstep(0.04, 0.22, elev));
                hypso = mix(hypso, vec3(0.72, 0.41, 0.25), smoothstep(0.22, 0.44, elev));
                hypso = mix(hypso, vec3(0.46, 0.27, 0.21), smoothstep(0.44, 0.62, elev));
                hypso = mix(hypso, vec3(0.94, 0.94, 0.92), smoothstep(0.60, 0.78, elev));
                col = hypso * clamp(dot(n_rel, s_dir), 0.38, 1.18) * mix(1.0, valley_ao, 0.50);
            } else {
                // MOD 0 — TEMIZ VICTORIA 3 YAKIN DIORAMA + UZAK ATLAS
                float mid_zoom = smoothstep(115.0, 275.0, cam_dist);
                float bio_luma = dot(bio, vec3(0.299, 0.587, 0.114));

                // Yakin zoomda tertemiz dogal arazi (%8-12 cok hafif ulke tonu); uzaklastikca politik renk artar
                vec3 pol_lit = pol_noble * clamp(bio_luma * 1.85 + 0.36, 0.52, 1.32);
                vec3 living_col = mix(bio, pol_lit, mix(0.09, 0.58, mid_zoom));

                // Yalnizca uluslararasi sinirlarda temiz, canli Victoria 3 sinir kurdelesi
                vec3 ribbon_col = mix(pol_lit, pol_noble, 0.48);
                living_col = mix(living_col, ribbon_col, nat_ribbon * mix(0.58, 0.42, mid_zoom));

                // Tek kaynak keskin sinir (8K borders_tex aktifken cift cizgi cakismasi tamamen kapali)
                float proc_fallback = 1.0 - smoothstep(35.0, 125.0, cam_dist);
                vec3 nat_ink = mix(vec3(0.14, 0.11, 0.08), pol_border_ink * 0.55, 0.45);
                living_col = mix(living_col, nat_ink, nat_edge * 0.36 * proc_fallback);
                float prov_hairline = (1.0 - smoothstep(0.0, fw_r * 1.25 + 0.012, rim_dist)) * (1.0 - nat_edge);
                living_col = mix(living_col, living_col * 0.84, prov_hairline * 0.22 * proc_fallback);

                col = mix(living_col, paper_col, paper_mix);
            }

            if (id == selected_id) {
                float pulse = 0.5 + 0.5 * sin(TIME * 2.8);
                float edge_glow = 1.0 - smoothstep(0.0, 0.24, rim_dist);
                vec3 gold_rim = vec3(1.0, 0.86, 0.46);
                col = mix(col, gold_rim, 0.12 + pulse * 0.04);
                col = mix(col, gold_rim, edge_glow * (0.50 + pulse * 0.16));
                emit += gold_rim * edge_glow * (0.18 + pulse * 0.08);
            } else if (id == hovered_id) {
                float edge_hov = 1.0 - smoothstep(0.0, 0.20, rim_dist);
                vec3 ivory_hov = vec3(0.99, 0.94, 0.80);
                col = mix(col, ivory_hov, 0.08 + edge_hov * 0.30);
                emit += ivory_hov * edge_hov * 0.07;
            }

            float n_keep = mix(1.0, smoothstep(0.028, 0.16, rel_slope) * 0.46, paper_mix);
            vec3 n_out = normalize(mix(vec3(0.0, 1.0, 0.0), mix(n, n_rel, paper_mix), n_keep));
            NORMAL = normalize((VIEW_MATRIX * vec4(n_out, 0.0)).xyz);
            out_spec = mix(0.10, 0.03, paper_mix);
            out_rough = mix(det_rough, 0.95, paper_mix);
        }
    }

    if (coast_raw < 0.42) {
        vec4 ocd = texture(ocean_details_tex, muv);
        float ocd_zoom = map_mode == 3 ? 1.0 : smoothstep(130.0, 230.0, cam_dist);
        float ocd_str = map_mode == 3 ? 0.96 : mix(0.18, 0.86, paper_mix);
        vec3 ocd_col = map_mode == 3 ? mix(ocd.rgb, vec3(0.06, 0.24, 0.40), 0.65) : ocd.rgb;
        col = mix(col, ocd_col, ocd.a * ocd_str * ocd_zoom * (1.0 - smoothstep(0.24, 0.42, coast_raw)));
    }

    // Temiz, ince nehirler
    vec4 riv = texture(rivers_tex, muv);
    float fw_riv = max(fwidth(riv.a), 0.025);
    if (riv.a > 0.04) {
        float riv_edge = smoothstep(0.40 - fw_riv * 1.15, 0.50 + fw_riv * 1.15, riv.a);
        float riv_sharp = mix(riv.a, riv_edge, close_detail * (1.0 - paper_mix));
        float riv_bank = smoothstep(0.10, 0.38, riv.a) * (1.0 - riv_sharp) * close_detail * (1.0 - paper_mix);
        col = mix(col, col * vec3(0.82, 0.88, 0.78), riv_bank * 0.40);
        vec3 riv_3d = vec3(0.08, 0.28, 0.40);
        vec3 riv_col = mix(riv_3d, riv.rgb, paper_mix);
        col = mix(col, riv_col, riv_sharp * mix(0.90, 0.88, paper_mix));
        out_rough = mix(out_rough, 0.18, riv_sharp * (1.0 - paper_mix));
        out_spec = mix(out_spec, 0.68, riv_sharp * (1.0 - paper_mix));
    }

    // Cok hafif suzulen bulut golgeleri (haritayi karartmaz)
    float cld_a = vnoise(muv * vec2(10.5, 7.0) + vec2(TIME * 0.0038, TIME * 0.0018));
    float cld_b = vnoise(muv * vec2(21.0, 14.0) + vec2(TIME * 0.0060, -TIME * 0.0014));
    float cloud_sh = smoothstep(0.58, 0.90, cld_a * 0.65 + cld_b * 0.35);
    col *= 1.0 - cloud_sh * mix(0.09, 0.02, paper_mix);

    // 8K cok katmanli oyma sinir dokusu (tum zoomlarda keskin, 0 deniz tasmasi, cift cizgi yok)
    vec4 bdr = texture(borders_tex, muv);
    float bdr_mode_str = (map_mode == 1) ? 0.26 : (map_mode == 4 ? 0.34 : mix(0.78, 0.98, paper_mix));
    float bdr_zoom_fade = (map_mode == 2 || paper_mix > 0.5) ? 1.0 : mix(0.68, 1.0, smoothstep(45.0, 150.0, cam_dist));
    col = mix(col, bdr.rgb, bdr.a * bdr_mode_str * bdr_zoom_fade);

    if (paper_mix < 0.98) {
        float haze = smoothstep(240.0, 680.0, frag_dist) * (1.0 - paper_mix) * 0.11;
        vec3 haze_col = mix(vec3(0.68, 0.78, 0.88), vec3(0.90, 0.85, 0.76), clamp(dot(view_dir, -s_dir) * 0.5 + 0.5, 0.0, 1.0) * 0.50);
        col = mix(col, haze_col, haze);
    }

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