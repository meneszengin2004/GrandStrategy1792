shader_type spatial;
render_mode cull_disabled;

// ID dokusu ASLA filtrelenmez ve mipmap almaz.
uniform sampler2D ids_tex : filter_nearest, repeat_disable;
uniform sampler2D lut_tex : source_color, filter_nearest, repeat_disable;
uniform sampler2D mode_lut : source_color, filter_nearest, repeat_disable; // 4096x1 = 16 KB (Bolum 4.5)
uniform sampler2D rim_tex : filter_linear, repeat_disable;
uniform sampler2D terrain_tex : filter_linear, repeat_disable;
uniform sampler2D normal_tex : filter_linear_mipmap, repeat_disable;
uniform sampler2D coast_tex : filter_linear, repeat_disable;
uniform sampler2D bathy_tex : filter_linear, repeat_disable;
uniform sampler2D parchment_tex : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D borders_tex : source_color, filter_linear_mipmap, repeat_disable;
uniform sampler2D rivers_tex : source_color, filter_linear_mipmap, repeat_disable;
uniform sampler2D ocean_details_tex : source_color, filter_linear_mipmap, repeat_disable;
uniform vec2 map_size = vec2(800.0, 528.0);
uniform float height_scale = 3.6;
uniform float cam_dist = 180.0;
uniform int hovered_id = -1;
uniform int selected_id = -1;
uniform int map_mode = 0; // 0=Hibrit, 1=Fiziki, 2=Atlas, 3=Ticaret, 4=Rakim, 5=Kiyi/Strateji (mode_lut)
uniform float atlas_blend = 0.0;
uniform float season_phase = 0.025; // 0.0=Ocak(Kis), 0.25=Nisan, 0.50=Temmuz(Yaz), 0.75=Ekim

varying vec2 muv;

int decode(vec4 c) { return int(c.r * 255.0 + 0.5) + int(c.g * 255.0 + 0.5) * 256; }

float height_at(vec2 uv) {
	float h = textureLod(terrain_tex, uv, 0.0).r * height_scale + 0.30;
	float coast = smoothstep(0.12, 0.64, textureLod(coast_tex, uv, 0.0).r);
	return mix(-0.18, h, coast);
}

// Yumusak prosedurel pamuk-parsomen kagidi dokusu (2 oktav deger gurultusu)
float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.53);
	return fract(p.x * p.y);
}

float vnoise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	float a = hash21(i);
	float b = hash21(i + vec2(1.0, 0.0));
	float c = hash21(i + vec2(0.0, 1.0));
	float d = hash21(i + vec2(1.0, 1.0));
	return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

float paper_fbm(vec2 uv) {
	float n = vnoise(uv * 520.0) * 0.55 + vnoise(uv * 1380.0) * 0.30 + vnoise(uv * 2900.0) * 0.15;
	return n - 0.5;
}

void vertex() {
	muv = VERTEX.xz / map_size;
	float h = height_at(muv);
	// Kagit atlas modunda araziyi neredeyse duzlestir
	float flat_h = mix(0.0, 0.42, smoothstep(0.12, 0.64, textureLod(coast_tex, muv, 0.0).r));
	VERTEX.y = mix(h, flat_h, atlas_blend);
}

void fragment() {
	vec2 t = vec2(1.0) / vec2(textureSize(terrain_tex, 0));
	vec2 st = t * map_size;
	float coast_raw = texture(coast_tex, muv).r;

	int id = decode(texture(ids_tex, muv));
	vec4 terr = texture(terrain_tex, muv);

	// Arazi normali (yaklasinca kabartma guclenir)
	float close_boost = mix(1.15, 0.70, smoothstep(55.0, 340.0, cam_dist));
	float n_str = mix(close_boost, 0.22, atlas_blend);
	float hL = height_at(muv - vec2(t.x, 0.0));
	float hR = height_at(muv + vec2(t.x, 0.0));
	float hD = height_at(muv - vec2(0.0, t.y));
	float hU = height_at(muv + vec2(0.0, t.y));
	vec3 n = normalize(vec3(
		(hL - hR) / (2.0 * st.x) * n_str,
		1.0,
		(hD - hU) / (2.0 * st.y) * n_str));
	// On-hesaplanmis ETOPO/GEBCO normal haritasi (4.4 hatti: daha hizli ve keskin dag sirtlari!)
	vec3 n_baked = texture(normal_tex, muv).rgb * 2.0 - 1.0;
	vec3 n_rel = normalize(vec3(n_baked.x * 1.35, max(n_baked.y, 0.25), n_baked.z * 1.35));
	float rel_slope = 1.0 - clamp(n_rel.y, 0.0, 1.0);

	// Vadi icinde yumusak ortam golgelemesi (AO)
	float lap = ((hL + hR + hD + hU) * 0.25) - height_at(muv);
	float valley_ao = clamp(1.0 - max(lap, 0.0) * 0.20, 0.84, 1.0);

	// Biyom / fiziki arazi rengi (sicak bozkir, koyu cam ormani, keskin kar sirtlari)
	vec3 bio = vec3(0.25, 0.28, 0.12);                                                // zengin zeytin-yesil ova
	bio = mix(bio, vec3(0.08, 0.18, 0.06), smoothstep(0.15, 0.68, terr.b));           // koyu cam/yaprakli orman
	bio = mix(bio, vec3(0.49, 0.39, 0.22), smoothstep(0.22, 0.68, terr.g));           // sicak bozkir/col
	float slope = 1.0 - clamp(n.y, 0.0, 1.0);
	float rock_mask = clamp(smoothstep(0.28, 0.68, terr.r) * 0.70 + smoothstep(0.05, 0.22, slope) * 0.82, 0.0, 1.0);
	vec3 rock_col = mix(vec3(0.30, 0.26, 0.21), vec3(0.46, 0.44, 0.41), smoothstep(0.10, 0.28, slope));
	bio = mix(bio, rock_col, rock_mask);                                              // egim + rakim kayaligi
	// 4.6 Mevsimsel dinamik kar (enlem + yukseklik + season_phase)
	float my_top_s = 1.25 * log(tan(0.78539816 + 0.4 * radians(78.0)));
	float my_bot_s = 1.25 * log(tan(0.78539816 + 0.4 * radians(-56.0)));
	float my_cur_s = mix(my_top_s, my_bot_s, clamp((muv.y * 5280.0 - 280.0) / 5000.0, 0.0, 1.0));
	float lat_deg_s = degrees((atan(exp(my_cur_s * 0.8)) - 0.78539816) / 0.4);
	float hemi_winter = cos(season_phase * 6.2831853) * (lat_deg_s >= 0.0 ? 1.0 : -1.0); // +1 kis, -1 yaz
	float lat_snow = smoothstep(32.0, 68.0, abs(lat_deg_s)) * clamp(hemi_winter * 0.5 + 0.35, 0.0, 1.0);
	float snow_line = terr.a + max(terr.r - (0.34 - hemi_winter * 0.14), 0.0) * 0.95 + lat_snow * 0.42;
	float snow_mask = smoothstep(0.36, 0.72, snow_line);
	bio = mix(bio, vec3(0.92, 0.94, 0.96), snow_mask);                                // mevsimsel kar
	bio *= valley_ao;

	// Gercek kesintisiz 2048x2048 parsomen dokusu (lif, cay lekesi, ince kat izi)
	vec3 parch_a = texture(parchment_tex, muv * vec2(7.0, 4.6)).rgb;
	vec3 parch_b = texture(parchment_tex, muv * vec2(18.0, 11.8) + vec2(0.37, 0.21)).rgb;
	vec3 parch_c = texture(parchment_tex, muv * vec2(54.0, 35.5) + vec2(0.13, 0.67)).rgb;
	float close_detail = 1.0 - smoothstep(32.0, 130.0, cam_dist);
	vec3 parch = mix(mix(parch_a, parch_b, 0.38), parch_c, 0.26 + close_detail * 0.24);
	float parch_luma = dot(parch, vec3(0.299, 0.587, 0.114));
	vec3 parch_norm = parch / max(parch_luma, 0.05);
	float grain = (parch_luma - 0.80) * 0.16;
	vec3 col = bio + grain;

	if (id == 0) {
		// Victoria 3 19. yy okyanus: derin Prusya mavisi + sig turkuaz + kiyi tarama halkasi
		float shallow = smoothstep(0.00, 0.36, coast_raw);
		float foam_band = smoothstep(0.22, 0.28, coast_raw) * (1.0 - smoothstep(0.28, 0.34, coast_raw));
		float hatch_band = smoothstep(0.06, 0.12, coast_raw) * (1.0 - smoothstep(0.12, 0.20, coast_raw));

		float depth = texture(bathy_tex, muv).r;
		vec3 abyss_sea = vec3(0.036, 0.105, 0.175);
		vec3 deep_sea  = vec3(0.058, 0.162, 0.248);
		vec3 mid_sea   = vec3(0.112, 0.270, 0.352);
		vec3 shelf_sea = vec3(0.215, 0.448, 0.495);
		// Kagit Atlas: 1836 tasbaski zeytin-parsomen deniz + sig mavi-gri kiyi halkalari
		float atlas_far = smoothstep(140.0, 480.0, cam_dist);
		vec3 khaki_sea   = vec3(0.63, 0.57, 0.44);
		vec3 linen_sea   = vec3(0.75, 0.76, 0.73);
		vec3 slate_shore = vec3(0.45, 0.55, 0.58);
		float h_hatch    = sin(muv.y * 2200.0) * 0.012;
		float coast_ring = smoothstep(0.02, 0.32, coast_raw) * (0.55 + 0.45 * sin(coast_raw * 64.0));
		// Vic3 antika mavi-yesil parsomen deniz (buz beyazindan kurtulup sicak derinlik kazandi!)
		float sea_grain  = clamp(mix(parch_luma, 0.84, 0.42) * 1.08, 0.76, 1.04);
		vec3 sea_mid     = mix(vec3(0.45, 0.57, 0.61), vec3(0.50, 0.62, 0.65), atlas_far * 0.45);
		vec3 sea_shelf   = vec3(0.58, 0.69, 0.71);
		vec3 paper_sea   = sea_mid * sea_grain + h_hatch * 0.28;
		paper_sea        = mix(paper_sea, sea_shelf * sea_grain, coast_ring * (1.0 - atlas_far * 0.30) * 0.64);
		// Tasbaski 3'lu ince kiyi kontur halkalari + zarif kiyi golgesi (kalin keceli kalem etkisi YOK)
		float fw_c = max(fwidth(coast_raw), 0.0016);
		float r1 = 1.0 - smoothstep(0.0, fw_c * 1.25, abs(coast_raw - 0.31));
		float r2 = 1.0 - smoothstep(0.0, fw_c * 1.20, abs(coast_raw - 0.23));
		float r3 = 1.0 - smoothstep(0.0, fw_c * 1.20, abs(coast_raw - 0.14));
		float ring_ink = clamp(r1 * 0.34 + r2 * 0.24 + r3 * 0.15, 0.0, 0.44);
		paper_sea        = mix(paper_sea, vec3(0.22, 0.33, 0.38), ring_ink);
		float shore_ao   = smoothstep(0.30, 0.36, coast_raw) * 0.09;
		paper_sea        *= (1.0 - shore_ao);
		paper_sea        = mix(paper_sea, paper_sea * 0.88, smoothstep(0.35, 0.95, depth) * 0.32);

		// Gercek NOAA ETOPO 2022 kita sahanligi, sirtlar ve cukurlar
		vec3 ocean = mix(shelf_sea, mid_sea, smoothstep(0.06, 0.46, depth));
		ocean = mix(ocean, deep_sea, smoothstep(0.40, 0.82, depth));
		ocean = mix(ocean, abyss_sea, smoothstep(0.78, 1.00, depth) * 0.72);
		vec3 shore_sea = vec3(0.245, 0.492, 0.538);
		ocean = mix(ocean, shore_sea, shallow * 0.72);

		// Cift kiyi cizgisi (eski atlas tarama efekti)
		ocean = mix(ocean, shore_sea * 1.18, foam_band * 0.42);
		ocean = mix(ocean, deep_sea * 0.78, hatch_band * 0.32);

		// Kagit atlas modunda daha sakin murekkep-mavi deniz
		ocean = mix(ocean, paper_sea, 0.94 * atlas_blend);

		// Cok zarif enlem / boylam (graticule) denizci cizgileri
		vec2 g_uv = muv * vec2(18.0, 12.0);
		vec2 g_f = abs(fract(g_uv - 0.5) - 0.5) / fwidth(g_uv);
		float grid_line = 1.0 - min(min(g_f.x, g_f.y), 1.0);
		float grid_alpha = mix(0.095, 0.24, atlas_blend);
		vec3 grid_col = mix(vec3(0.76, 0.66, 0.45), vec3(0.26, 0.22, 0.17), atlas_blend);
		ocean = mix(ocean, grid_col, grid_line * grid_alpha * (1.0 - shallow * 0.65));

		// 4.6: 3 Gerstner dalgasi + iki kayan su normali + SDF kiyi kopugu (yakin planda)
		float g1 = sin(dot(muv, vec2(420.0, 180.0)) + TIME * 0.85);
		float g2 = sin(dot(muv, vec2(-290.0, 510.0)) + TIME * 1.12);
		float g3 = sin(dot(muv, vec2(610.0, -340.0)) + TIME * 1.48);
		float g_sum = g1 * 0.45 + g2 * 0.35 + g3 * 0.20;
		// Cift kayan su normal katmani
		float sn1 = vnoise(muv * vec2(420.0, 275.0) + vec2(TIME * 0.018, TIME * 0.010)) - 0.5;
		float sn2 = vnoise(muv * vec2(690.0, 455.0) + vec2(-TIME * 0.014, TIME * 0.022)) - 0.5;
		float close_sea = 1.0 - smoothstep(45.0, 180.0, cam_dist);
		ocean += (g_sum * 0.014 * close_sea + (sn1 + sn2) * 0.016) * (1.0 - atlas_blend);
		// SDF tabanli hafif kiyi kopugu (yalnizca fiziki/hibrit deniz)
		float foam_wave = smoothstep(0.29, 0.36, coast_raw) * (0.45 + 0.55 * sin(coast_raw * 140.0 - TIME * 1.8));
		ocean = mix(ocean, vec3(0.84, 0.90, 0.92), foam_wave * 0.32 * (1.0 - atlas_blend));
		vec3 wn_phys = normalize(vec3((g_sum * 0.036 + sn1 * 0.055), 1.0, (g2 * 0.032 + sn2 * 0.055)));
		vec3 wn = normalize(mix(wn_phys, vec3(0.0, 1.0, 0.0), atlas_blend));
		NORMAL = normalize((VIEW_MATRIX * vec4(wn, 0.0)).xyz);

		col = ocean + grain * 0.32;
		SPECULAR = mix(0.48, 0.10, atlas_blend);
		ROUGHNESS = mix(0.24, 0.72, atlas_blend);
	} else if (id == 1) {
		// Sahipsiz topraklar (Sahra, Arabistan, Buyuk Ovalar, Avustralya): ETOPO golge + kum noktalama + tarama
		float elev = terr.r;
		float stipple = vnoise(muv * vec2(1250.0, 820.0));
		float dune_wave = sin((muv.x * 165.0 + muv.y * 85.0) + stipple * 3.8) * 0.5 + 0.5;
		float diag_hatch = smoothstep(0.18, 0.42, elev) * (0.5 + 0.5 * sin((muv.x * 1800.0 + muv.y * 1200.0)));
		vec3 desert_base = mix(vec3(0.76, 0.70, 0.56), vec3(0.68, 0.61, 0.47), dune_wave * 0.35 + (1.0 - valley_ao) * 0.65);
		desert_base -= vec3(0.045, 0.040, 0.032) * smoothstep(0.62, 0.95, stipple);
		desert_base = mix(desert_base, vec3(0.46, 0.40, 0.32), diag_hatch * 0.16);
		vec3 uncol = desert_base * valley_ao;
		float far = smoothstep(68.0, 330.0, cam_dist);
		if (map_mode == 1) {
			col = bio + grain;
		} else if (map_mode == 2) {
			vec3 parch_neutral = mix(vec3(parch_luma), parch, 0.42) * 1.08;
			col = desert_base * clamp(parch_neutral, vec3(0.78), vec3(1.06));
			col = mix(col, col * vec3(0.84, 0.78, 0.70), (1.0 - valley_ao) * 0.48);
		} else {
			col = mix(bio * 0.45 + uncol * 0.55, uncol, mix(0.42, 0.76, far)) + grain;
		}
		float rim_d = texture(rim_tex, muv).r;
		float rim_w = 1.0 - smoothstep(0.0, 0.42, rim_d);
		float rim_t = 1.0 - smoothstep(0.0, 0.12, rim_d);
		col = mix(col, col * vec3(0.76, 0.70, 0.62), rim_w * 0.22 + rim_t * 0.32);
		vec3 n_un = normalize(mix(n, vec3(0.0, 1.0, 0.0), atlas_blend * 0.85));
		NORMAL = normalize((VIEW_MATRIX * vec4(n_un, 0.0)).xyz);
		SPECULAR = 0.04;
		ROUGHNESS = 0.96;
	} else {
		vec3 pol = texelFetch(lut_tex, ivec2(id % 256, id / 256), 0).rgb;
		// Victoria 3 tasbaski/suluboya doygunluk ve kagit yumusatmasi
		vec3 paper = vec3(0.79, 0.72, 0.59);
		vec3 pol_soft = mix(pol, paper, mix(0.06, 0.22, atlas_blend));
		vec3 rim_tint = pol * vec3(0.56, 0.52, 0.50); // koyu ve zengin ic cerceve bandi

		float rim_dist = texture(rim_tex, muv).r;
		float rim = 1.0 - smoothstep(0.0, 0.92, rim_dist);
		float rim_sharp = 1.0 - smoothstep(0.0, 0.34, rim_dist);

		if (map_mode == 1) {
			// Fiziki arazi modu: cok hafif sinir ic tonu + tam kabartma
			col = bio + grain;
			col = mix(col, pol_soft, rim * 0.32);
			col = mix(col, rim_tint, rim_sharp * 0.35);
		} else if (map_mode == 2) {
			// 1836 tasbaski: ferah pastel guaj + notr kagit lifi (sari/kahverengi camurlasma yok)
			vec3 parch_neutral = mix(vec3(parch_luma), parch, 0.28) * 1.10;
			vec3 pastel = mix(pol, vec3(0.94, 0.92, 0.88), 0.32);
			// Cift kademeli suluboya ic kenar yikamasi (Victoria 3 kabartmali sinir hissi)
			float rim_wide  = 1.0 - smoothstep(0.0, 0.36, rim_dist);
			float rim_tight = 1.0 - smoothstep(0.0, 0.12, rim_dist);
			col = pastel * clamp(parch_neutral, vec3(0.76), vec3(1.06));
			col = mix(col, col * vec3(0.78, 0.72, 0.68), rim_wide * 0.24);
			col = mix(col, col * vec3(0.60, 0.54, 0.50), rim_tight * 0.42);
			// 1836 oyma dag kabartmasi: KB kartografik gunes + dik yamaclarda ince tarama (ovalar tertemiz kalir)
			float mtn_mask = clamp(smoothstep(0.16, 0.40, terr.r) * 0.85 + smoothstep(0.055, 0.20, rel_slope) * 0.88, 0.0, 1.0);
			vec3 sun_nw = normalize(vec3(-0.65, 0.62, -0.44));
			float hill = dot(n_rel, sun_nw) - dot(vec3(0.0, 1.0, 0.0), sun_nw);
			float shade_neg = clamp(-hill * 1.25, 0.0, 1.0) * mtn_mask;
			float shade_pos = clamp(hill * 0.85, 0.0, 1.0) * mtn_mask;
			float h_freq = sin(muv.x * 5200.0 - muv.y * 3600.0 + vnoise(muv * vec2(1200.0, 800.0)) * 2.2);
			float hach = smoothstep(0.32, 0.88, h_freq) * smoothstep(0.06, 0.18, rel_slope) * mtn_mask;
			col = mix(col, col * vec3(0.84, 0.78, 0.70), shade_neg * 0.26);
			col = mix(col, vec3(0.97, 0.94, 0.88), shade_pos * 0.11);
			col = mix(col, col * vec3(0.64, 0.56, 0.48), hach * 0.26);
			col *= mix(1.0, valley_ao, 0.24 * mtn_mask);
		} else if (map_mode == 3) {
			// Deniz Ticareti modu: karalari sakin kagit-griye cek, okyanus rotalari ve kiyilar parlasin
			vec3 calm = mix(vec3(0.76, 0.73, 0.66), pol, 0.16) * (0.94 * clamp(parch_luma * 1.12, 0.82, 1.04));
			float edge_w = 1.0 - smoothstep(0.0, 0.18, rim_dist);
			col = mix(calm, calm * vec3(0.68, 0.63, 0.56), edge_w * 0.38);
		} else if (map_mode == 5) {
			// 4.5 mode_lut: yalnizca 16 KB 4096x1 tablo okuma (Kiyi / Ic Bolge / Komsu sayisi)
			vec4 mt = texelFetch(mode_lut, ivec2(clamp(id, 0, 4095), 0), 0);
			vec3 base_m = mix(bio * 0.90, vec3(0.88, 0.85, 0.78), 0.35);
			float edge_m = 1.0 - smoothstep(0.0, 0.16, rim_dist);
			col = mix(base_m, mt.rgb, mt.a);
			col = mix(col, col * vec3(0.62, 0.58, 0.52), edge_m * 0.38);
		} else if (map_mode == 4) {
			// Yukseklik / Rakim modu: gercek ETOPO 2022 hipsometrik renk skalasi
			float e = terr.r;
			vec3 hypso = mix(vec3(0.32, 0.58, 0.34), vec3(0.78, 0.74, 0.42), smoothstep(0.04, 0.22, e));
			hypso = mix(hypso, vec3(0.72, 0.42, 0.26), smoothstep(0.22, 0.44, e));
			hypso = mix(hypso, vec3(0.48, 0.28, 0.22), smoothstep(0.44, 0.62, e));
			hypso = mix(hypso, vec3(0.95, 0.94, 0.92), smoothstep(0.60, 0.78, e));
			vec3 sun_nw = normalize(vec3(-0.65, 0.62, -0.44));
			float shade = clamp(dot(n_rel, sun_nw), 0.35, 1.15);
			col = hypso * shade * mix(1.0, valley_ao, 0.55);
		} else {
			// Victoria 3 Hibrit: uzakta net siyasi renk, yakinda kabartma + doku one cikar
			float far = smoothstep(55.0, 300.0, cam_dist);
			col = mix(bio * 1.05, pol_soft, mix(0.46, 0.85, far)) * mix(1.0, valley_ao, 0.45) + grain;
			col = mix(col, rim_tint, rim * 0.62 + rim_sharp * 0.36);
		}

		// Fare uzerinde ve secili vilayet vurgulari (Victoria 3 tarzi ic kenar pirinc parlamasi)
		if (id == selected_id) {
			float pulse = 0.5 + 0.5 * sin(TIME * 2.8);
			float edge_glow = 1.0 - smoothstep(0.0, 0.22, rim_dist);
			col = mix(col, vec3(0.95, 0.80, 0.44), 0.16 + pulse * 0.06);
			col = mix(col, vec3(0.98, 0.86, 0.50), edge_glow * (0.48 + pulse * 0.14));
		} else if (id == hovered_id) {
			float edge_hov = 1.0 - smoothstep(0.0, 0.18, rim_dist);
			col = mix(col, vec3(0.99, 0.94, 0.80), 0.12 + edge_hov * 0.34);
		}

		float n_keep = mix(1.0, smoothstep(0.03, 0.18, rel_slope) * 0.42, atlas_blend);
		vec3 n_out = normalize(mix(vec3(0.0, 1.0, 0.0), mix(n, n_rel, atlas_blend), n_keep));
		NORMAL = normalize((VIEW_MATRIX * vec4(n_out, 0.0)).xyz);
		SPECULAR = 0.04;
		ROUGHNESS = 0.92;
	}

	// Okyanus kartografi (pusula gulu, yon cizgileri, kesikli 1792 deniz ticaret rotalari)
	vec4 ocd = texture(ocean_details_tex, muv);
	float ocd_zoom = map_mode == 3 ? 1.0 : smoothstep(42.0, 115.0, cam_dist);
	float ocd_str = map_mode == 3 ? 0.98 : mix(0.45, 0.85, atlas_blend);
	vec3 ocd_col = map_mode == 3 ? mix(ocd.rgb, vec3(0.06, 0.24, 0.40), 0.65) : ocd.rgb;
	col = mix(col, ocd_col, ocd.a * ocd_str * ocd_zoom * (1.0 - smoothstep(0.24, 0.42, coast_raw)));

	// Gercek Natural Earth 50m ince murekkep nehir katmani (Z-fighting yok)
	vec4 riv = texture(rivers_tex, muv);
	float riv_flow = 0.5 + 0.5 * sin((muv.x + muv.y) * 2400.0 - TIME * 2.2);
	vec3 riv_col = mix(riv.rgb, vec3(0.72, 0.86, 0.92), riv_flow * 0.16 * (1.0 - atlas_blend));
	col = mix(col, riv_col, riv.a * mix(0.70, 0.86, atlas_blend));

	// 4.6: Tek kayan gurultu dokusuyla yumusak bulut golgeleri
	float cld_a = vnoise(muv * vec2(11.5, 7.6) + vec2(TIME * 0.0045, TIME * 0.0022));
	float cld_b = vnoise(muv * vec2(23.0, 15.2) + vec2(TIME * 0.0072, -TIME * 0.0018));
	float cloud_sh = smoothstep(0.54, 0.86, cld_a * 0.65 + cld_b * 0.35);
	col *= 1.0 - cloud_sh * mix(0.16, 0.035, atlas_blend);

	// Onceden cizilmis 4K sabit kalinlikli bakir-baski kiyi ve sinir katmani (Z-fighting yok)
	vec4 bdr = texture(borders_tex, muv);
	col = mix(col, bdr.rgb, bdr.a * mix(0.70, 0.80, atlas_blend));

	// Tipografi artik her yakinlasmada jilet gibi keskin MSDF Label3D ile ciziliyor (bulanik raster PNG yok)

	// Cift cizgili, 10° siyah/krem derece cetvelli 1836 atlas cercevesi (neatline)
	vec2 edge_uv = min(muv, vec2(1.0) - muv) * vec2(1.0, 0.66);
	float e_dist = min(edge_uv.x, edge_uv.y);
	if (e_dist < 0.0115) {
		// Enlem / boylam 10° bloklari
		float lon_deg = muv.x * 360.0 - 180.0;
		float my_top = 1.25 * log(tan(0.78539816 + 0.4 * radians(78.0)));
		float my_bot = 1.25 * log(tan(0.78539816 + 0.4 * radians(-56.0)));
		float y_world = muv.y * 5280.0 - 280.0;
		float my_val = mix(my_top, my_bot, clamp(y_world / 5000.0, 0.0, 1.0));
		float lat_deg = degrees((atan(exp(my_val * 0.8)) - 0.78539816) / 0.4);
		bool is_horiz = edge_uv.y < edge_uv.x;
		float deg_idx = floor((is_horiz ? lon_deg : lat_deg) / 10.0);
		float checker = mod(abs(deg_idx), 2.0);
		vec3 ivory = vec3(0.91, 0.87, 0.78);
		vec3 ink_n = vec3(0.14, 0.11, 0.09);
		vec3 bar_col = mix(ivory, ink_n, checker);
		vec3 frame_col = ivory;
		if (e_dist < 0.0022 || (e_dist > 0.0044 && e_dist < 0.0052) || (e_dist > 0.0094 && e_dist < 0.0106)) {
			frame_col = ink_n;
		} else if (e_dist >= 0.0052 && e_dist <= 0.0094) {
			frame_col = bar_col;
		} else if (e_dist >= 0.0022 && e_dist <= 0.0044) {
			frame_col = vec3(0.82, 0.76, 0.65);
		}
		col = mix(col, frame_col, mix(0.65, 0.98, atlas_blend));
	}

	ALBEDO = col;
}
