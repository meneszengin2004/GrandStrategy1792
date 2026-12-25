shader_type canvas_item;

uniform float intensity : hint_range(0.0, 1.0) = 0.28;
uniform float softness : hint_range(0.1, 1.0) = 0.62;
uniform vec4 tint : source_color = vec4(0.11, 0.08, 0.05, 1.0);

void fragment() {
    vec2 uv = UV - vec2(0.5);
    // Slightly elliptical to match 16:9 viewport
    uv.x *= 1.06;
    float d = length(uv) * 1.48;
    float v = smoothstep(softness, 1.25, d) * intensity;
    COLOR = vec4(tint.rgb, v);
}
