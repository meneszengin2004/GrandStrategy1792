shader_type canvas_item;

uniform float intensity : hint_range(0.0, 1.0) = 0.25;
uniform float softness : hint_range(0.1, 1.0) = 0.61;
uniform vec4 tint : source_color = vec4(0.13, 0.095, 0.055, 1.0);

void fragment() {
    vec2 uv = UV - vec2(0.5);
    uv.x *= 1.05;
    float d = length(uv) * 1.44;
    float v = smoothstep(softness, 1.24, d) * intensity;

    float edge_x = max(abs(UV.x - 0.5) * 2.0, 0.0);
    float edge_y = max(abs(UV.y - 0.5) * 2.0, 0.0);
    float frame_fade = smoothstep(0.92, 1.0, max(edge_x, edge_y)) * (intensity * 0.40);

    COLOR = vec4(tint.rgb, clamp(v + frame_fade, 0.0, 0.52));
}
