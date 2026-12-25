shader_type canvas_item;

uniform float intensity : hint_range(0.0, 1.0) = 0.24;
uniform float softness : hint_range(0.1, 1.0) = 0.62;
uniform vec4 tint : source_color = vec4(0.11, 0.08, 0.05, 1.0);

void fragment() {
    vec2 uv = UV - vec2(0.5);
    uv.x *= 1.06;
    float d = length(uv) * 1.46;
    float v = smoothstep(softness, 1.24, d) * intensity;
    COLOR = vec4(tint.rgb, v);
}
