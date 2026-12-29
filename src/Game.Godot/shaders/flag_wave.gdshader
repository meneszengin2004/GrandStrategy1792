shader_type canvas_item;

uniform float speed : hint_range(0.0, 5.0) = 2.1;
uniform float wave_amp : hint_range(0.0, 0.12) = 0.048;
uniform float fold_strength : hint_range(0.0, 0.5) = 0.20;
uniform float hover_boost : hint_range(0.0, 0.35) = 0.0;
uniform float pad_y : hint_range(0.0, 0.2) = 0.10;
uniform float pad_x : hint_range(0.0, 0.1) = 0.03;

void fragment() {
    float u = UV.x / (1.0 - pad_x);
    float v_raw = (UV.y - pad_y) / (1.0 - 2.0 * pad_y);

    // Tightly pin the left edge to the brass flagpole
    float pin = smoothstep(0.0, 0.14, u);
    float t = TIME * speed;

    // Multi-octave traveling wind wave
    float wave1 = sin(u * 6.5 - t + v_raw * 1.35);
    float wave2 = sin(u * 13.0 - t * 1.42 - v_raw * 0.90) * 0.34;
    float disp_y = (wave1 + wave2) * wave_amp * pin;
    float disp_x = cos(u * 5.2 - t * 0.92) * (wave_amp * 0.28) * pin;

    float su = u - disp_x;
    float sv = v_raw - disp_y;

    // Soft anti-aliased edge mask so the waving silhouette is crisp at 4K
    float aa = 0.012;
    float mask_x = smoothstep(-aa, aa, su) * (1.0 - smoothstep(1.0 - aa, 1.0 + aa, su));
    float mask_y = smoothstep(-aa, aa, sv) * (1.0 - smoothstep(1.0 - aa, 1.0 + aa, sv));
    float mask = mask_x * mask_y;

    if (mask < 0.004) {
        discard;
    }

    vec4 col = texture(TEXTURE, vec2(clamp(su, 0.0, 1.0), clamp(sv, 0.0, 1.0)));

    // Cloth fold normal shading + warm Victoria 3 specular sheen
    float slope = cos(u * 6.5 - t + v_raw * 1.35) * 0.85
                + cos(u * 13.0 - t * 1.42 - v_raw * 0.90) * 0.26;
    float shade = 1.0 + slope * fold_strength * pin;
    float spec = pow(max(0.0, slope), 3.0) * 0.11 * pin;

    // Subtle linen weave texture
    float weave = (sin(FRAGCOORD.x * 1.8) * sin(FRAGCOORD.y * 1.8)) * 0.022;

    // Soft hoist shadow directly next to the brass flagpole
    float hoist_ao = 0.78 + 0.22 * smoothstep(0.0, 0.09, u);

    vec3 lit = (col.rgb * shade + spec + weave) * hoist_ao;
    lit *= (1.0 + hover_boost);

    COLOR = vec4(clamp(lit, 0.0, 1.0), col.a * mask);
}
