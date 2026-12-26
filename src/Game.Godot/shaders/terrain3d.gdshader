shader_type spatial;
render_mode cull_disabled;

// ID dokusu ASLA filtrelenmez ve mipmap almaz.
uniform sampler2D ids_tex : filter_nearest, repeat_disable;
uniform sampler2D lut_tex : source_color, filter_nearest, repeat_disable;
uniform sampler2D rim_tex : filter_linear, repeat_disable;
uniform sampler2D terrain_tex : filter_linear, repeat_disable;
uniform sampler2D coast_tex : filter_linear, repeat_disable;
uniform vec2 map_size = vec2(800.0, 528.0);
uniform float height_scale = 14.0;
uniform float cam_dist = 180.0;
uniform int hovered_id = -1;
uniform int selected_id = -1;
uniform int map_mode = 0; // 0 = Siyasi Hibrit (Vic3), 1 = Fiziki Arazi, 2 = Kagit Atlas

varying vec2 muv;

int decode(vec4 c) { return int(c.r * 255.0 + 0.5) + int(c.g * 255.0 + 0.5) * 256; }

float height_at(vec2 uv) {
	float h = textureLod(terrain_tex, uv, 0.0).r * height_scale + 0.6;
	float coast = smoothstep(0.15, 0.60, textureLod(coast_tex, uv, 0.0).r);
	return mix(-0.22, h, coast);
}

// Hafif prosedurel kagit/arazi dokusu (tekrar etmeyen yumusak tanecik)
float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

void vertex() {
	muv = VERTEX.xz / map_size;
	float h = height_at(muv);
	// Kagit atlas modunda araziyi neredeyse duzlestir
	float flat_h = mix(0.0, 0.45, smoothstep(0.15, 0.60, textureLod(coast_tex, muv, 0.0).r));
	VERTEX.y = (map_mode == 2) ? flat_h : h;
}

void fragment() {
	vec2 t = vec2(1.0) / vec2(textureSize(terrain_tex, 0));
	vec2 st = t * map_size;
	float coast_raw = texture(coast_tex, muv).r;

	int id = decode(texture(ids_tex, muv));
	vec4 terr = texture(terrain_tex, muv);

	// Arazi normali yukseklik haritasindan
	float n_str = (map_mode == 2) ? 0.15 : 1.0;
	vec3 n = normalize(vec3(
		(height_at(muv - vec2(t.x, 0.0)) - height_at(muv + vec2(t.x, 0.0))) / (2.0 * st.x) * n_str,
		1.0,
		(height_at(muv - vec2(0.0, t.y)) - height_at(muv + vec2(0.0, t.y))) / (2.0 * st.y) * n_str));

	// Biyom / fiziki arazi rengi
	vec3 bio = vec3(0.21, 0.25, 0.13);                                                // ova
	bio = mix(bio, vec3(0.08, 0.16, 0.07), smoothstep(0.20, 0.80, terr.b));           // orman
	bio = mix(bio, vec3(0.55, 0.43, 0.24), smoothstep(0.28, 0.76, terr.g));           // col/bozkir
	bio = mix(bio, vec3(0.28, 0.22, 0.16), smoothstep(0.42, 0.78, terr.r));           // dag/kayalik
	bio = mix(bio, vec3(0.80, 0.80, 0.78), smoothstep(0.52, 0.86, terr.a));           // zirve/kar

	// Cok ince parsomen kagidi dokusu
	float grain = (hash21(floor(muv * 2400.0)) - 0.5) * 0.025;
	vec3 col = bio + grain;

	if (id == 0) {
		// 19. yuzyil derin okyanus + sig kiyi turkuaz halkasi + hareketli su dalgaciklari
		float shallow = smoothstep(0.00, 0.34, coast_raw);
		vec3 deep_sea = vec3(0.042, 0.095, 0.138);
		vec3 mid_sea  = vec3(0.078, 0.155, 0.212);
		vec3 shore_sea = vec3(0.165, 0.275, 0.320);

		float lat_grad = 1.0 - abs(muv.y - 0.46) * 1.15;
		vec3 ocean = mix(deep_sea, mid_sea, clamp(lat_grad, 0.0, 1.0) * 0.75);
		ocean = mix(ocean, shore_sea, shallow * 0.82);

		// Cok zarif hareketli dalga pariltisi
		float w1 = sin(muv.x * 260.0 + TIME * 0.55 + sin(muv.y * 140.0)) * 0.5 + 0.5;
		float w2 = cos(muv.y * 280.0 - TIME * 0.42 + cos(muv.x * 165.0)) * 0.5 + 0.5;
		float ripple = (w1 * 0.5 + w2 * 0.5) - 0.5;
		ocean += ripple * 0.016;

		// Su normali: hafif isik kirilmasi
		vec3 wn = normalize(vec3(ripple * 0.045, 1.0, (w2 - w1) * 0.045));
		NORMAL = normalize((VIEW_MATRIX * vec4(wn, 0.0)).xyz);

		col = ocean + grain * 0.35;
		SPECULAR = 0.38;
		ROUGHNESS = 0.28;
	} else if (id == 1) {
		// Temizlenmis Avustralya / Buyuk Ovalar / Patagonya / Sahra: sakin parsomen toprak
		vec3 uncol = vec3(0.64, 0.57, 0.43);
		float far = smoothstep(70.0, 340.0, cam_dist);
		if (map_mode == 1) {
			col = bio + grain;
		} else if (map_mode == 2) {
			col = uncol * 1.04 + grain * 1.1;
		} else {
			col = mix(bio * 0.55 + uncol * 0.45, uncol, mix(0.38, 0.72, far)) + grain;
		}
		float rim = 1.0 - smoothstep(0.0, 0.90, texture(rim_tex, muv).r);
		col = mix(col, uncol * 0.74, rim * 0.50);
		NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
		SPECULAR = 0.05;
		ROUGHNESS = 0.96;
	} else {
		vec3 pol = texelFetch(lut_tex, ivec2(id % 256, id / 256), 0).rgb;
		// Victoria 3 tasbaski/suluboya yumusatmasi
		vec3 paper = vec3(0.76, 0.70, 0.58);
		vec3 pol_soft = mix(pol, paper, 0.14);

		if (map_mode == 1) {
			// Fiziki arazi modu: cok hafif sinir ic tonu + tam kabartma
			col = bio + grain;
			float rim = 1.0 - smoothstep(0.0, 0.85, texture(rim_tex, muv).r);
			col = mix(col, pol_soft, rim * 0.28);
		} else if (map_mode == 2) {
			// Kagit atlas modu: sicak duz litografi renk + guclu ic kenar golgesi
			col = mix(pol_soft, paper, 0.10) + grain * 1.2;
			float rim = 1.0 - smoothstep(0.0, 0.95, texture(rim_tex, muv).r);
			col = mix(col, pol_soft * 0.68, rim * 0.82);
		} else {
			// Victoria 3 Hibrit: uzakta siyasi renk, yakinda kabartma + doku one cikar
			float far = smoothstep(55.0, 310.0, cam_dist);
			col = mix(bio, pol_soft, mix(0.40, 0.82, far)) + grain;
			float rim = 1.0 - smoothstep(0.0, 0.92, texture(rim_tex, muv).r);
			col = mix(col, pol_soft * 0.66, rim * 0.88);
		}

		// Fare uzerinde ve secili vilayet vurgusu
		if (id == selected_id) {
			col = mix(col, vec3(0.92, 0.76, 0.42), 0.36);
		} else if (id == hovered_id) {
			col = mix(col, vec3(0.98, 0.91, 0.72), 0.24);
		}

		NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
		SPECULAR = 0.06;
		ROUGHNESS = 0.93;
	}

	ALBEDO = col;
}
