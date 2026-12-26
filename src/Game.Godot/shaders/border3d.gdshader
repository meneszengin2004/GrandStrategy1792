shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_mix;

uniform vec4 ink : source_color;
uniform float width = 0.3;

void vertex() { VERTEX += vec3(UV2.x, 0.0, UV2.y) * width; }

void fragment() {
	float d = abs(UV.x);
	ALBEDO = ink.rgb;
	ALPHA = ink.a * (1.0 - smoothstep(1.0 - max(fwidth(UV.x), 0.05) * 1.5, 1.0, d));
}
