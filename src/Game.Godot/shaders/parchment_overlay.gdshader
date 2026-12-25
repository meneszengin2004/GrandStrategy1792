shader_type canvas_item;

uniform sampler2D grain_tex : filter_linear, repeat_enable;
uniform float strength : hint_range(0.0, 0.5) = 0.16;
uniform float relief_strength : hint_range(0.0, 0.4) = 0.14;

void fragment() {
    vec2 uv = UV;

    // İki ölçekli ince pamuklu parşömen dokusu (tekrar deseni yok)
    vec2 uv1 = uv * vec2(12.0, 7.5);
    vec2 uv2 = uv * vec2(34.0, 21.0) + vec2(0.41, 0.23);
    float g1 = texture(grain_tex, uv1).r;
    float g2 = texture(grain_tex, uv2).r;
    float grain = mix(g1, g2, 0.45);

    // Hafif topografik kabartma (NW -> SE yönlü yumuşak mikro eğim gölgesi)
    vec2 eps = vec2(0.0022, 0.0035);
    float h_l = texture(grain_tex, uv * vec2(9.0, 5.6) - vec2(eps.x, 0.0)).r;
    float h_r = texture(grain_tex, uv * vec2(9.0, 5.6) + vec2(eps.x, 0.0)).r;
    float h_u = texture(grain_tex, uv * vec2(9.0, 5.6) - vec2(0.0, eps.y)).r;
    float h_d = texture(grain_tex, uv * vec2(9.0, 5.6) + vec2(0.0, eps.y)).r;

    // Işık sol-üstten (NW) gelsin
    float slope = ((h_l - h_r) + (h_u - h_d)) * 4.5;
    float paper_shade = (grain - 0.5) * 2.0 * strength + clamp(slope, -1.0, 1.0) * relief_strength;

    vec3 light_col = vec3(0.96, 0.92, 0.82);
    vec3 dark_col  = vec3(0.18, 0.14, 0.09);
    vec3 col = paper_shade >= 0.0 ? light_col : dark_col;
    float alpha = clamp(abs(paper_shade), 0.0, 0.30);

    COLOR = vec4(col, alpha);
}
