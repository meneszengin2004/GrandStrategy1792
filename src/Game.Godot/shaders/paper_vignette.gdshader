shader_type canvas_item;

uniform float intensity : hint_range(0.0, 1.0) = 0.29;
uniform float softness : hint_range(0.1, 1.0) = 0.58;
uniform vec4 tint : source_color = vec4(0.16, 0.11, 0.06, 1.0);

void fragment() {
    vec2 uv = UV - vec2(0.5);
    uv.x *= 1.05;
    float d = length(uv) * 1.44;
    float v = smoothstep(softness, 1.24, d) * intensity;

    float edge_x = max(abs(UV.x - 0.5) * 2.0, 0.0);
    float edge_y = max(abs(UV.y - 0.5) * 2.0, 0.0);
    float edge_m = max(edge_x, edge_y);
    float frame_fade = smoothstep(0.90, 1.0, edge_m) * (intensity * 0.46);
    float inner_line = smoothstep(0.968, 0.974, edge_m) * (1.0 - smoothstep(0.976, 0.982, edge_m)) * 0.10;

    COLOR = vec4(tint.rgb, clamp(v + frame_fade + inner_line, 0.0, 0.56));
}
