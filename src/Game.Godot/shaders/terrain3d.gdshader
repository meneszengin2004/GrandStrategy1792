shader_type spatial;
render_mode cull_disabled, specular_disabled;

// ID dokusu ASLA filtrelenmez ve mipmap almaz.
uniform sampler2D ids_tex : filter_nearest, repeat_disable;
uniform sampler2D lut_tex : source_color, filter_nearest, repeat_disable;
uniform sampler2D rim_tex : filter_linear, repeat_disable;
uniform sampler2D terrain_tex : filter_linear, repeat_disable;
uniform vec2 map_size = vec2(800.0, 528.0);
uniform sampler2D coast_tex : filter_linear, repeat_disable;
uniform float height_scale = 14.0;
uniform float cam_dist = 300.0;
uniform int hovered_id = -1;

varying vec2 muv;

int decode(vec4 c) { return int(c.r * 255.0 + 0.5) + int(c.g * 255.0 + 0.5) * 256; }

float height_at(vec2 uv) {
	float h = textureLod(terrain_tex, uv, 0.0).r * height_scale + 0.6;
	return mix(-0.2, h, smoothstep(0.15, 0.6, textureLod(coast_tex, uv, 0.0).r));
}

void vertex() {
	muv = VERTEX.xz / map_size;
	VERTEX.y = height_at(muv);
}

void fragment() {
	// Arazi normali yukseklik haritasindan (isik gercek 3D kabartmayi gosterir)
	vec2 t = vec2(1.0) / vec2(textureSize(terrain_tex, 0));
	vec2 st = t * map_size;
	vec3 n = normalize(vec3(
		(height_at(muv - vec2(t.x, 0)) - height_at(muv + vec2(t.x, 0))) / (2.0 * st.x),
		1.0,
		(height_at(muv - vec2(0, t.y)) - height_at(muv + vec2(0, t.y))) / (2.0 * st.y)));
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);

	int id = decode(texture(ids_tex, muv));
	vec4 terr = texture(terrain_tex, muv);
	vec3 bio = vec3(0.19, 0.24, 0.11);
	bio = mix(bio, vec3(0.07, 0.14, 0.06), smoothstep(0.2, 0.8, terr.b));
	bio = mix(bio, vec3(0.50, 0.38, 0.19), smoothstep(0.3, 0.75, terr.g));
	bio = mix(bio, vec3(0.22, 0.16, 0.11), smoothstep(0.42, 0.75, terr.r));
	bio = mix(bio, vec3(0.75, 0.76, 0.76), smoothstep(0.5, 0.85, terr.a));
	vec3 col = bio;

	if (id == 0) {
		col = vec3(0.028, 0.072, 0.105);
		ROUGHNESS = 0.35;
	} else if (id >= 2) {
		vec3 pol = texelFetch(lut_tex, ivec2(id % 256, id / 256), 0).rgb;
		// Victoria 3 mantigi: uzakta duz siyasi renk, yakinda arazi one cikar
		float far = smoothstep(60.0, 320.0, cam_dist);
		col = mix(bio, pol, mix(0.32, 0.78, far));
		float rim = 1.0 - smoothstep(0.0, 0.9, texture(rim_tex, muv).r);
		col = mix(col, pol * 0.72, rim * 0.85);
		if (id == hovered_id) col = mix(col, vec3(1.0, 0.9, 0.6), 0.3);
		ROUGHNESS = 0.95;
	}
	ALBEDO = col;
}
