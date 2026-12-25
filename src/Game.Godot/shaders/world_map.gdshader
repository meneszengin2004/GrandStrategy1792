shader_type canvas_item;

uniform sampler2D province_id_map : filter_nearest, repeat_disable;
uniform sampler2D country_lookup  : filter_nearest, repeat_disable;
uniform sampler2D map_fx_aa       : filter_linear,  repeat_disable; // R=AA Border, G=Soft Shadow, B=AA Land, A=Bathymetry
uniform sampler2D relief_map      : filter_linear,  repeat_enable;

uniform int hovered_prov_id = -1;
uniform int selected_prov_id = -1;
uniform float time_sec = 0.0;

const vec3 OCEAN_DEEP     = vec3(0.11, 0.21, 0.30);
const vec3 OCEAN_MID      = vec3(0.17, 0.31, 0.41);
const vec3 OCEAN_SHAL     = vec3(0.28, 0.47, 0.53);
const vec3 FOAM_COLOR     = vec3(0.84, 0.88, 0.86);
const vec3 BORDER_INK     = vec3(0.10, 0.08, 0.06);
const vec3 HIGHLIGHT_GOLD = vec3(0.85, 0.67, 0.35);

void fragment() {
    vec2 uv = UV;
    vec4 id_tex = texture(province_id_map, clamp(uv, vec2(0.0002), vec2(0.9998)));
    int c_id = int(round(id_tex.a * 255.0));
    int p_id = int(round(id_tex.r * 255.0)) + int(round(id_tex.g * 255.0)) * 256;

    vec4 fx = texture(map_fx_aa, uv);
    float border_line = fx.r;   // Anti-aliased smooth vector border
    float inner_shad  = fx.g;   // Soft drop shadow
    float land_alpha  = smoothstep(0.32, 0.68, fx.b); // Silky-smooth coastline
    float prox        = fx.a;   // Bathymetry proximity

    // --- LAND COLOR ---
    float lut_u = (float(c_id) + 0.5) / 256.0;
    vec3 land_col = texture(country_lookup, vec2(lut_u, 0.5)).rgb;

    float rel_c = texture(relief_map, uv * 2.0).r;
    float rel_f = texture(relief_map, uv * 12.0).r;
    land_col *= mix(0.86, 1.11, mix(rel_c, rel_f, 0.45));
    land_col = mix(land_col, vec3(0.76, 0.70, 0.58), 0.11);

    if (p_id == selected_prov_id) {
        land_col = mix(land_col, HIGHLIGHT_GOLD, 0.25);
    } else if (p_id == hovered_prov_id) {
        land_col = mix(land_col, vec3(0.96, 0.91, 0.80), 0.16);
    }

    // Smooth Victoria 3 inner border shadow (no jagged blocks!)
    land_col *= (1.0 - inner_shad * 0.42);

    // Crisp anti-aliased ink border (smooth at 1x AND 6x zoom!)
    vec3 bcol = (p_id == selected_prov_id) ? HIGHLIGHT_GOLD : BORDER_INK;
    float crisp_edge = smoothstep(0.18, 0.62, border_line);
    land_col = mix(land_col, bcol, crisp_edge * 0.86);

    // --- OCEAN COLOR ---
    vec3 ocean = mix(OCEAN_DEEP, OCEAN_MID, smoothstep(0.08, 0.55, prox));
    ocean = mix(ocean, OCEAN_SHAL, smoothstep(0.55, 0.96, prox));
    ocean *= mix(0.93, 1.06, texture(relief_map, uv * 6.0).r);

    float w1 = sin(uv.x * 240.0 + time_sec * 0.7 + sin(uv.y * 130.0)) * 0.5 + 0.5;
    float w2 = cos(uv.y * 260.0 - time_sec * 0.55 + cos(uv.x * 150.0)) * 0.5 + 0.5;
    ocean += ((w1 * 0.5 + w2 * 0.5) - 0.5) * 0.018;

    float foam_wave = sin(prox * 54.0 - time_sec * 1.1) * 0.5 + 0.5;
    float foam = smoothstep(0.75, 0.94, prox) * (0.28 + 0.30 * foam_wave);
    ocean = mix(ocean, FOAM_COLOR, foam * 0.50);

    float gx = abs(fract(uv.x * 24.0) - 0.5);
    float gy = abs(fract(uv.y * 14.0) - 0.5);
    float grid = (1.0 - smoothstep(0.0, 0.0020, gx)) + (1.0 - smoothstep(0.0, 0.0028, gy));
    ocean = mix(ocean, vec3(0.78, 0.74, 0.64), clamp(grid, 0.0, 1.0) * 0.10);

    // Silky-smooth coastline blend
    vec3 final_col = mix(ocean, land_col, land_alpha);
    COLOR = vec4(final_col, 1.0);
}
