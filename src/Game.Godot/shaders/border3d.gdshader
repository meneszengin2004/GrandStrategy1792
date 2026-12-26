shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_mix;

uniform vec4 ink : source_color;
uniform float width = 0.3;
uniform float casing_alpha = 0.0;
uniform vec4 casing_color : source_color = vec4(0.95, 0.90, 0.78, 1.0);

void vertex() { VERTEX += vec3(UV2.x, 0.0, UV2.y) * width; }

void fragment() {
	float d = abs(UV.x);
	float aa = max(fwidth(UV.x), 0.05) * 1.4;
	float core = 1.0 - smoothstep(0.62 - aa, 0.62 + aa * 0.8, d);
	float outer = (1.0 - smoothstep(1.0 - aa * 1.3, 1.0, d)) * casing_alpha;
	vec3 col = mix(casing_color.rgb, ink.rgb, core);
	float a = max(core * ink.a, outer);
	ALBEDO = col;
	ALPHA = a;
}
