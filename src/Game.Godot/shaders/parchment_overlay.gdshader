shader_type canvas_item;

uniform sampler2D grain_tex : filter_linear, repeat_enable;
uniform float strength : hint_range(0.0, 0.5) = 0.17;
uniform float relief_strength : hint_range(0.0, 0.4) = 0.15;

void fragment() {
    vec2 uv = UV;

    // Üç ölçekli pamuklu parşömen dokusu (büyük kağıt lekesi + orta lif + ince greyn)
    vec2 uv0 = uv * vec2(3.8, 2.4) + vec2(0.17, 0.52);
    vec2 uv1 = uv * vec2(12.5, 7.8);
    vec2 uv2 = uv * vec2(36.0, 22.5) + vec2(0.41, 0.23);
    float g0 = texture(grain_tex, uv0).r;
    float g1 = texture(grain_tex, uv1).r;
    float g2 = texture(grain_tex, uv2).r;
    float grain = mix(mix(g1, g2, 0.46), g0, 0.24);

    // NW -> SE yönlü kağıt kabartması ve ince topografik mikro gölge
    vec2 eps = vec2(0.0020, 0.0032);
    float h_l = texture(grain_tex, uv * vec2(9.5, 6.0) - vec2(eps.x, 0.0)).r;
    float h_r = texture(grain_tex, uv * vec2(9.5, 6.0) + vec2(eps.x, 0.0)).r;
    float h_u = texture(grain_tex, uv * vec2(9.5, 6.0) - vec2(0.0, eps.y)).r;
    float h_d = texture(grain_tex, uv * vec2(9.5, 6.0) + vec2(0.0, eps.y)).r;

    float slope = ((h_l - h_r) + (h_u - h_d)) * 4.8;
    float paper_shade = (grain - 0.5) * 2.0 * strength + clamp(slope, -1.0, 1.0) * relief_strength;

    vec3 light_col = vec3(0.975, 0.938, 0.848);
    vec3 dark_col  = vec3(0.205, 0.152, 0.095);
    vec3 col = paper_shade >= 0.0 ? light_col : dark_col;
    float alpha = clamp(abs(paper_shade), 0.0, 0.27);

    COLOR = vec4(col, alpha);
}
