shader_type canvas_item;

// Tek draw-call GPU vektör sınır & nehir şeridi shader'ı:
// Her zoom seviyesinde jilet gibi kenar anti-aliasing + anlık kalınlık, renk ve opaklık kontrolü.
uniform float width_scale = 1.0;
uniform float opacity_scale = 1.0;
uniform vec3 ink_color = vec3(0.118, 0.084, 0.054);
uniform vec3 highlight_color = vec3(0.972, 0.935, 0.848);

varying float v_side;
varying float v_alpha;
varying float v_tint;

void vertex() {
    VERTEX += UV * width_scale;
    v_side = COLOR.r * 2.0 - 1.0;
    v_alpha = COLOR.g;
    v_tint = COLOR.b;
}

void fragment() {
    float d = abs(v_side);
    float fw = max(fwidth(d), 0.05);
    float aa = 1.0 - smoothstep(max(0.0, 1.0 - fw * 1.4), 1.0, d);
    vec3 col = mix(ink_color, highlight_color, v_tint);
    COLOR = vec4(col, v_alpha * opacity_scale * aa);
}
