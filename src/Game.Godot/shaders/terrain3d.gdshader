shader_type spatial;
render_mode cull_disabled;

// ID dokusu ASLA filtrelenmez ve mipmap almaz.
uniform sampler2D ids_tex : filter_nearest, repeat_disable;
uniform sampler2D lut_tex : source_color, filter_nearest, repeat_disable;
uniform sampler2D mode_lut : source_color, filter_nearest, repeat_disable;
uniform sampler2D rim_tex : filter_linear, repeat_disable;
uniform sampler2D terrain_tex : filter_linear, repeat_disable;
uniform sampler2D normal_tex : filter_linear_mipmap, repeat_disable;
uniform sampler2D coast_tex : filter_linear, repeat_disable;
uniform sampler2D bathy_tex : filter_linear, repeat_disable;
uniform sampler2D parchment_tex : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D borders_tex : source_color, filter_linear_mipmap, repeat_disable;
uniform sampler2D rivers_tex : source_color, filter_linear_mipmap, repeat_disable;
uniform sampler2D ocean_details_tex : source_color, filter_linear_mipmap, repeat_disable;

uniform vec2 map_size = vec2(800.0, 528.0);
uniform vec2 miller_bounds = vec2(1.754944, -1.095569);
uniform float height_scale = 5.8;
uniform float cam_dist = 180.0;
uniform int hovered_id = -1;
uniform int selected_id = -1;
uniform int map_mode = 0; // 0=Victoria3 Hibrit, 1=Fiziki, 2=Atlas, 3=Ticaret, 4=Rakim, 5=Kiyi/Strateji
uniform float atlas_blend = 0.0;
uniform float season_phase = 0.025;
uniform vec3 sun_dir = vec3(-0.59, 0.54, -0.59); // Kuzeybati gunesine dogru normalize vektor
uniform float auto_paper_zoom = 1.0;             // Mod 0'da uzaklasinca 1836 kagit haritasina otomatik gecis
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

float ridge_fbm(vec2 p) {
    float v = 0.0;
    float a = 0.58;
    for (int i = 0; i < 3; i++) {
        float n = 1.0 - abs(vnoise(p) * 2.0 - 1.0);
        v += a * (n * n);
        p = p * 2.13 + vec2(11.4, 23.8);
        a *= 0.45;
    }
    return v;
}

// 18-19. yy Avrupa/Anadolu tarim parselleri (sadece yakin zoom + duz verimli ovalar)
float farmland_pattern(vec2 p) {
    vec2 warp = vec2(vnoise(p * 0.24), vnoise(p * 0.24 + vec2(7.3, 4.1))) * 1.35;
    vec2 q = p + warp;
    vec2 cell = floor(q);
    vec2 f = fract(q);
    float fid = hash21(cell);
    float hedge = smoothstep(0.0, 0.09, min(min(f.x, 1.0 - f.x), min(f.y, 1.0 - f.y)));
    return mix(0.78, 0.86 + fid * 0.28, hedge);
}

vec3 lookup_pol(int pid) {
    return texelFetch(lut_tex, ivec2(pid % 256, pid / 256), 0).rgb;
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

    float coast_raw = texture(coast_tex, muv).r;
    int id = decode(texture(ids_tex, muv));

    // Victoria 3 otomatik zoom -> 1836 kagit haritasi gecisi (Mod 0 + manuel Atlas modlari)
    float zoom_paper = (map_mode == 0)
        ? smoothstep(paper_zoom_start, paper_zoom_end, cam_dist) * auto_paper_zoom
        : 0.0;
    float paper_mix = clamp(max(atlas_blend, zoom_paper), 0.0, 1.0);

    // 3 olcekli gercek parsomen lif dokusu
    vec3 parch_a = texture(parchment_tex, muv * vec2(7.0, 4.6)).rgb;
    vec3 parch_b = texture(parchment_tex, muv * vec2(18.0, 11.8) + vec2(0.37, 0.21)).rgb;
    vec3 parch_c = texture(parchment_tex, muv * vec2(54.0, 35.5) + vec2(0.13, 0.67)).rgb;
    float close_detail = 1.0 - smoothstep(28.0, 135.0, cam_dist);
    vec3 parch = mix(mix(parch_a, parch_b, 0.38), parch_c, 0.24 + close_detail * 0.26);
    float parch_luma = dot(parch, vec3(0.299, 0.587, 0.114));
    float grain = (parch_luma - 0.80) * 0.14;

    vec3 col;
    vec3 emit = vec3(0.0);

    if (id == 0) {
        // VICTORIA 3 OKYANUS: Beer-Lambert + Fresnel + gunes pariltisi + kiyi kopugu
        float shallow = smoothstep(0.00, 0.37, coast_raw);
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
        paper_sea *= (1.0 - smoothstep(0.30, 0.36, coast_raw) * 0.11);
        paper_sea = mix(paper_sea, paper_sea * 0.87, smoothstep(0.34, 0.94, depth) * 0.34);

        vec3 ocean = paper_sea;
        vec3 wn = vec3(0.0, 1.0, 0.0);

        if (paper_mix < 0.995) {
            float water_col = clamp(depth * 1.15 + (1.0 - shallow) * 0.35, 0.0, 1.35);
            vec3 absorb = exp(-vec3(2.85, 1.18, 0.72) * water_col);
            vec3 reef_tint = vec3(0.24, 0.60, 0.56);
            vec3 deep_tint = vec3(0.020, 0.088, 0.168);
            vec3 mid_tint  = vec3(0.055, 0.215, 0.315);
            vec3 phys_ocean = mix(deep_tint, mid_tint, clamp(absorb.b * 1.25, 0.0, 1.0));
            phys_ocean = mix(phys_ocean, reef_tint, smoothstep(0.10, 0.36, coast_raw) * (0.45 + 0.45 * absorb.g));

            vec2 wp = muv * vec2(800.0, 528.0);
            float t = TIME;
            float w1 = sin(dot(wp, vec2(0.55, 0.24)) + t * 0.95);
            float w2 = sin(dot(wp, vec2(-0.38, 0.66)) + t * 1.22);
            float w3 = sin(dot(wp, vec2(0.84, -0.47)) + t * 1.55);
            float w4 = sin(dot(wp, vec2(-0.72, -0.58)) + t * 0.78);
            float rip_fade = 1.0 - smoothstep(45.0, 230.0, cam_dist);
            float n_a = vnoise(wp * 0.52 + vec2(t * 0.09, t * 0.05)) - 0.5;
            float n_b = vnoise(wp * 0.95 + vec2(-t * 0.07, t * 0.11)) - 0.5;
            float nx = (w1 * 0.022 + w3 * 0.018 + n_a * 0.085) * (0.45 + 0.55 * rip_fade);
            float nz = (w2 * 0.022 + w4 * 0.016 + n_b * 0.085) * (0.45 + 0.55 * rip_fade);
            vec3 wn_phys = normalize(vec3(nx, 1.0, nz));

            float ndotv = clamp(dot(wn_phys, view_dir), 0.0, 1.0);
            float fresnel = pow(1.0 - ndotv, 3.8);
            vec3 sky_refl = mix(vec3(0.46, 0.64, 0.76), vec3(0.95, 0.89, 0.76), clamp(dot(view_dir, -s_dir) * 0.5 + 0.5, 0.0, 1.0) * 0.55);
            phys_ocean = mix(phys_ocean, sky_refl, fresnel * 0.58);

            if (close_detail > 0.02 && shallow > 0.15) {
                float caust = sin(wp.x * 1.8 + t * 1.4 + n_a * 4.0) * cos(wp.y * 1.8 - t * 1.1 + n_b * 4.0);
                phys_ocean += vec3(0.06, 0.11, 0.10) * smoothstep(0.35, 0.95, caust) * shallow * close_detail * 0.45;
            }

            float shore_noise = fbm3(wp * 0.35 + vec2(t * 0.03, -t * 0.02));
            float foam_edge = smoothstep(0.28, 0.365, coast_raw);
            float surf_wave = sin(coast_raw * 115.0 - t * 1.9 + shore_noise * 4.2) * 0.5 + 0.5;
            float foam_mask = foam_edge * smoothstep(0.32, 0.85, surf_wave * 0.75 + shore_noise * 0.55);
            float crest_foam = smoothstep(0.335, 0.368, coast_raw) * 0.72;
            phys_ocean = mix(phys_ocean, vec3(0.90, 0.94, 0.95), clamp(foam_mask * 0.52 + crest_foam, 0.0, 0.82));

            vec3 half_v = normalize(s_dir + view_dir);
            float spec_broad = pow(max(dot(wn_phys, half_v), 0.0), 42.0);
            float spec_sharp = pow(max(dot(wn_phys, half_v), 0.0), 210.0);
            vec3 glint_col = vec3(1.0, 0.93, 0.78);
            phys_ocean += glint_col * (spec_broad * 0.18 + spec_sharp * 0.55) * (1.0 - foam_edge * 0.65);
            emit += glint_col * spec_sharp * 0.24 * (1.0 - paper_mix) * (1.0 - foam_edge * 0.7);

            ocean = mix(phys_ocean, paper_sea, paper_mix);
            wn = normalize(mix(wn_phys, vec3(0.0, 1.0, 0.0), paper_mix));
        }

        vec2 g_uv = muv * vec2(18.0, 12.0);
        vec2 g_f = abs(fract(g_uv - 0.5) - 0.5) / max(fwidth(g_uv), vec2(0.0005));
        float grid_line = 1.0 - min(min(g_f.x, g_f.y), 1.0);
        float grid_alpha = mix(0.055, 0.23, paper_mix);
        vec3 grid_col = mix(vec3(0.78, 0.69, 0.48), vec3(0.24, 0.20, 0.15), paper_mix);
        ocean = mix(ocean, grid_col, grid_line * grid_alpha * (1.0 - shallow * 0.70));

        NORMAL = normalize((VIEW_MATRIX * vec4(wn, 0.0)).xyz);
        col = ocean + grain * mix(0.10, 0.34, paper_mix);
        SPECULAR = mix(0.82, 0.08, paper_mix);
        ROUGHNESS = mix(0.13, 0.76, paper_mix);
    } else {
        // KARA PIKSELLERI: Prosedurel mikro-biyom + dik kaya kar fizigi + Victoria 3 sinir seridi
        vec4 terr = texture(terrain_tex, muv);
        float elev = terr.r;
        vec3 n_baked = texture(normal_tex, muv).rgb * 2.0 - 1.0;
        float ny_safe = max(n_baked.y, 0.20);
        vec3 n_rel = normalize(vec3(n_baked.x * 1.65, max(n_baked.y, 0.22), n_baked.z * 1.65));
        float rel_slope = 1.0 - clamp(n_rel.y, 0.0, 1.0);

        float my_cur = mix(miller_bounds.x, miller_bounds.y, clamp((muv.y * 5280.0 - 280.0) / 5000.0, 0.0, 1.0));
        float lat_deg = degrees((atan(exp(my_cur * 0.8)) - 0.78539816) / 0.4);
        float abs_lat = abs(lat_deg);

        vec2 wp = muv * vec2(800.0, 528.0);
        float macro_var = fbm3(wp * 0.14);
        float micro_var = (close_detail > 0.01) ? fbm3(wp * 1.45) : 0.5;
        float rock_ridge = (rel_slope > 0.03 || elev > 0.24) ? ridge_fbm(wp * 0.68) : 0.5;

        vec2 micro_grad = vec2(0.0);
        if (close_detail > 0.02 && paper_mix < 0.85) {
            float eps = 0.22;
            float h0 = vnoise(wp * 2.4);
            float hx = vnoise(wp * 2.4 + vec2(eps, 0.0)) - h0;
            float hz = vnoise(wp * 2.4 + vec2(0.0, eps)) - h0;
            float bump_amt = (terr.b * 0.22 + smoothstep(0.04, 0.22, rel_slope) * 0.26 + terr.g * 0.10 + 0.04) * close_detail * (1.0 - paper_mix);
            micro_grad = vec2(hx, hz) * bump_amt * 2.2;
        }

        float close_boost = mix(1.62, 0.96, smoothstep(50.0, 320.0, cam_dist));
        float n_str = mix(close_boost, 0.24, paper_mix);
        vec3 n = normalize(vec3(n_baked.x * n_str + micro_grad.x, ny_safe, n_baked.z * n_str + micro_grad.y));

        float valley_ao = clamp(1.0 - rel_slope * 0.38 * (1.0 - smoothstep(0.42, 0.86, elev)) - (1.0 - rock_ridge) * rel_slope * 0.22, 0.74, 1.0);

        vec3 bio = vec3(0.24, 0.30, 0.14);
        if (id == 1 || map_mode == 0 || map_mode == 1 || map_mode == 5) {
            vec3 meadow_temp = mix(vec3(0.22, 0.32, 0.14), vec3(0.32, 0.37, 0.16), macro_var);
            vec3 meadow_med  = mix(vec3(0.35, 0.36, 0.19), vec3(0.45, 0.41, 0.23), macro_var);
            vec3 meadow_tund = mix(vec3(0.34, 0.35, 0.24), vec3(0.42, 0.40, 0.30), macro_var);
            bio = mix(meadow_med, meadow_temp, smoothstep(28.0, 44.0, abs_lat));
            bio = mix(bio, meadow_tund, smoothstep(58.0, 70.0, abs_lat));

            if (close_detail > 0.02) {
                float farm_mask = smoothstep(24.0, 36.0, abs_lat) * (1.0 - smoothstep(55.0, 64.0, abs_lat))
                    * (1.0 - smoothstep(0.03, 0.11, rel_slope))
                    * (1.0 - smoothstep(0.22, 0.55, terr.g))
                    * (1.0 - smoothstep(0.28, 0.60, terr.b))
                    * (1.0 - smoothstep(0.18, 0.36, elev));
                float fp = farmland_pattern(wp * 0.42);
                vec3 farm_col = mix(bio * 0.86, vec3(0.48, 0.46, 0.24), smoothstep(0.95, 1.12, fp) * 0.45) * fp;
                bio = mix(bio, farm_col, farm_mask * close_detail * 0.58);
            }

            vec3 forest_trop = vec3(0.06, 0.20, 0.07);
            vec3 forest_temp = vec3(0.09, 0.21, 0.08);
            vec3 forest_bore = vec3(0.07, 0.15, 0.09);
            vec3 forest_col = mix(forest_trop, forest_temp, smoothstep(18.0, 34.0, abs_lat));
            forest_col = mix(forest_col, forest_bore, smoothstep(50.0, 63.0, abs_lat));
            forest_col *= (0.84 + micro_var * 0.34);
            bio = mix(bio, forest_col, smoothstep(0.14, 0.66, terr.b));

            float dune_rip = sin(wp.x * 1.45 + wp.y * 0.65 + macro_var * 4.5) * 0.5 + 0.5;
            vec3 steppe_col = mix(vec3(0.50, 0.43, 0.26), vec3(0.64, 0.52, 0.32), macro_var);
            vec3 sand_col   = mix(vec3(0.68, 0.56, 0.37), vec3(0.78, 0.65, 0.44), dune_rip * 0.45 + macro_var * 0.55);
            vec3 arid_col   = mix(steppe_col, sand_col, smoothstep(0.45, 0.85, terr.g));
            bio = mix(bio, arid_col, smoothstep(0.20, 0.70, terr.g));

            float beach_mask = (1.0 - smoothstep(0.38, 0.58, coast_raw)) * (1.0 - smoothstep(0.03, 0.11, elev)) * (1.0 - smoothstep(0.05, 0.14, rel_slope));
            bio = mix(bio, vec3(0.68, 0.63, 0.49), beach_mask * 0.42);

            float rock_mask = clamp(smoothstep(0.26, 0.64, elev) * 0.68 + smoothstep(0.055, 0.21, rel_slope) * 0.88, 0.0, 1.0);
            vec3 rock_dark  = vec3(0.25, 0.23, 0.21);
            vec3 rock_light = vec3(0.48, 0.45, 0.41);
            vec3 rock_col   = mix(rock_dark, rock_light, clamp(rock_ridge * 0.82 + micro_var * 0.22, 0.0, 1.0));
            bio = mix(bio, rock_col, rock_mask);

            float hemi_winter = cos(season_phase * 6.2831853) * (lat_deg >= 0.0 ? 1.0 : -1.0);
            float lat_snow = smoothstep(34.0, 68.0, abs_lat) * clamp(hemi_winter * 0.52 + 0.32, 0.0, 1.0);
            float cliff_shed = 1.0 - smoothstep(0.24, 0.48, rel_slope);
            float snow_raw = terr.a + max(elev - (0.33 - hemi_winter * 0.13), 0.0) * 1.05 + lat_snow * 0.40 + (rock_ridge - 0.5) * 0.14;
            float snow_mask = smoothstep(0.38, 0.70, snow_raw) * mix(0.28, 1.0, cliff_shed);
            vec3 snow_col = mix(vec3(0.82, 0.86, 0.91), vec3(0.93, 0.94, 0.95), clamp(dot(n, s_dir) * 0.5 + 0.5, 0.0, 1.0));
            bio = mix(bio, snow_col, snow_mask);

            bio *= valley_ao;
        }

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
                col = bio + grain * 0.5;
            } else if (map_mode == 2) {
                col = paper_uncol;
            } else {
                float mid_far = smoothstep(85.0, 260.0, cam_dist);
                vec3 living_uncol = mix(bio, desert_paper * valley_ao, mid_far * 0.48) + grain * 0.45;
                col = mix(living_uncol, paper_uncol, paper_mix);
            }
            float rim_w = 1.0 - smoothstep(0.0, 0.38, rim_dist);
            float rim_t = 1.0 - smoothstep(0.0, 0.11, rim_dist);
            col = mix(col, col * vec3(0.74, 0.68, 0.60), rim_w * 0.22 + rim_t * 0.32);
            vec3 n_un = normalize(mix(n, vec3(0.0, 1.0, 0.0), paper_mix * 0.86));
            NORMAL = normalize((VIEW_MATRIX * vec4(n_un, 0.0)).xyz);
            SPECULAR = 0.05;
            ROUGHNESS = 0.95;
        } else {
            vec3 pol = lookup_pol(id);
            float pol_luma = dot(pol, vec3(0.299, 0.587, 0.114));
            vec3 pol_noble = mix(vec3(pol_luma), pol, 0.86);
            vec3 pol_border_ink = pol_noble * vec3(0.46, 0.42, 0.40);

            float rim_ribbon = 1.0 - smoothstep(0.0, 0.72, rim_dist);
            float rim_inner  = 1.0 - smoothstep(0.0, 0.26, rim_dist);
            float rim_crisp  = 1.0 - smoothstep(0.0, 0.09, rim_dist);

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
                    paper_col *= mix(1.0, valley_ao, 0.28 * mtn_mask);
                }
            }

            if (map_mode == 1) {
                col = bio + grain * 0.35;
                col = mix(col, pol_noble, rim_inner * 0.30);
                col = mix(col, pol_border_ink, rim_crisp * 0.38);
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
                // MOD 0 — VICTORIA 3 SIGNATURE BLEND
                float mid_zoom = smoothstep(58.0, 235.0, cam_dist);
                float bio_luma = dot(bio, vec3(0.299, 0.587, 0.114));
                vec3 tinted_bio = mix(bio, pol_noble * clamp(bio_luma * 2.15 + 0.26, 0.42, 1.28), mix(0.18, 0.68, mid_zoom));
                vec3 ribbon_col = mix(pol_noble * clamp(bio_luma * 1.45 + 0.42, 0.55, 1.18), pol_noble, 0.45);
                vec3 living_col = mix(tinted_bio, ribbon_col, rim_ribbon * mix(0.62, 0.44, mid_zoom));
                living_col = mix(living_col, pol_border_ink, rim_inner * 0.36 + rim_crisp * 0.48);
                living_col = living_col * mix(1.0, valley_ao, 0.25) + grain * 0.35;

                col = mix(living_col, paper_col, paper_mix);
            }

            // Sonsuz cozunurluklu 4-tap keskin sinir (yakin zoom)
            if (rim_dist < 0.24 && cam_dist < 225.0) {
                vec2 id_step = 1.0 / vec2(textureSize(ids_tex, 0));
                int id_r = decode(texture(ids_tex, muv + vec2(id_step.x, 0.0)));
                int id_l = decode(texture(ids_tex, muv - vec2(id_step.x, 0.0)));
                int id_u = decode(texture(ids_tex, muv + vec2(0.0, id_step.y)));
                int id_d = decode(texture(ids_tex, muv - vec2(0.0, id_step.y)));
                float nat_edge = 0.0;
                float prov_edge = 0.0;
                if (id_r != id && id_r >= 2) { float d = length(lookup_pol(id_r) - pol); nat_edge = max(nat_edge, step(0.025, d)); prov_edge = 1.0; }
                if (id_l != id && id_l >= 2) { float d = length(lookup_pol(id_l) - pol); nat_edge = max(nat_edge, step(0.025, d)); prov_edge = 1.0; }
                if (id_u != id && id_u >= 2) { float d = length(lookup_pol(id_u) - pol); nat_edge = max(nat_edge, step(0.025, d)); prov_edge = 1.0; }
                if (id_d != id && id_d >= 2) { float d = length(lookup_pol(id_d) - pol); nat_edge = max(nat_edge, step(0.025, d)); prov_edge = 1.0; }
                vec3 ink_nat = mix(vec3(0.11, 0.09, 0.07), pol_border_ink * 0.45, 0.35);
                col = mix(col, ink_nat, nat_edge * 0.72);
                col = mix(col, col * 0.76, prov_edge * (1.0 - nat_edge) * close_detail * 0.42);
            }

            if (id == selected_id) {
                float pulse = 0.5 + 0.5 * sin(TIME * 2.8);
                float edge_glow = 1.0 - smoothstep(0.0, 0.24, rim_dist);
                vec3 gold_rim = vec3(1.0, 0.86, 0.46);
                col = mix(col, gold_rim, 0.14 + pulse * 0.06);
                col = mix(col, gold_rim, edge_glow * (0.54 + pulse * 0.16));
                emit += gold_rim * edge_glow * (0.20 + pulse * 0.10);
            } else if (id == hovered_id) {
                float edge_hov = 1.0 - smoothstep(0.0, 0.20, rim_dist);
                vec3 ivory_hov = vec3(0.99, 0.94, 0.80);
                col = mix(col, ivory_hov, 0.10 + edge_hov * 0.36);
                emit += ivory_hov * edge_hov * 0.08;
            }

            // Kiyi diorama pah/kabartma cizgisi
            float coast_bevel = smoothstep(0.32, 0.40, coast_raw) * (1.0 - smoothstep(0.40, 0.52, coast_raw));
            col = mix(col, col * vec3(0.68, 0.64, 0.58), coast_bevel * mix(0.45, 0.25, paper_mix));

            float n_keep = mix(1.0, smoothstep(0.03, 0.18, rel_slope) * 0.34, paper_mix);
            vec3 n_out = normalize(mix(vec3(0.0, 1.0, 0.0), mix(n, n_rel, paper_mix), n_keep));
            NORMAL = normalize((VIEW_MATRIX * vec4(n_out, 0.0)).xyz);
            SPECULAR = mix(0.10, 0.03, paper_mix);
            ROUGHNESS = mix(0.88, 0.95, paper_mix);
        }
    }

    if (coast_raw < 0.42) {
        vec4 ocd = texture(ocean_details_tex, muv);
        float ocd_zoom = map_mode == 3 ? 1.0 : smoothstep(42.0, 115.0, cam_dist);
        float ocd_str = map_mode == 3 ? 0.98 : mix(0.32, 0.88, paper_mix);
        vec3 ocd_col = map_mode == 3 ? mix(ocd.rgb, vec3(0.06, 0.24, 0.40), 0.65) : ocd.rgb;
        col = mix(col, ocd_col, ocd.a * ocd_str * ocd_zoom * (1.0 - smoothstep(0.24, 0.42, coast_raw)));
    }

    vec4 riv = texture(rivers_tex, muv);
    if (riv.a > 0.005) {
        float riv_flow = 0.5 + 0.5 * sin((muv.x + muv.y) * 2400.0 - TIME * 2.2);
        vec3 riv_3d = mix(vec3(0.12, 0.34, 0.44), vec3(0.62, 0.82, 0.88), riv_flow * 0.28);
        vec3 riv_col = mix(riv_3d, riv.rgb, paper_mix);
        col = mix(col, riv_col, riv.a * mix(0.76, 0.88, paper_mix));
    }

    float cld_a = vnoise(muv * vec2(11.5, 7.6) + vec2(TIME * 0.0042, TIME * 0.0020));
    float cld_b = vnoise(muv * vec2(23.0, 15.2) + vec2(TIME * 0.0068, -TIME * 0.0016));
    float cloud_sh = smoothstep(0.54, 0.88, cld_a * 0.65 + cld_b * 0.35);
    col *= 1.0 - cloud_sh * mix(0.18, 0.025, paper_mix);

    vec4 bdr = texture(borders_tex, muv);
    col = mix(col, bdr.rgb, bdr.a * mix(0.62, 0.84, paper_mix));

    if (paper_mix < 0.98) {
        float haze = smoothstep(135.0, 560.0, frag_dist) * (1.0 - paper_mix) * 0.24;
        vec3 haze_col = mix(vec3(0.68, 0.76, 0.84), vec3(0.88, 0.83, 0.73), clamp(dot(view_dir, -s_dir) * 0.5 + 0.5, 0.0, 1.0) * 0.55);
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
}