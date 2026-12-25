shader_type canvas_item;

uniform float time_sec = 0.0;
uniform sampler2D grain_tex : filter_linear, repeat_enable;

// 19. yüzyıl deniz atlası — yumuşak, düşük doygunluklu taşbaskı (lithography) okyanus tonları
const vec3 OCEAN_DEEP      = vec3(0.105, 0.205, 0.278);
const vec3 OCEAN_MID       = vec3(0.155, 0.275, 0.358);
const vec3 OCEAN_WARM_MID  = vec3(0.192, 0.318, 0.398);
const vec3 PARCHMENT_TINT  = vec3(0.84, 0.78, 0.65);

void fragment() {
    vec2 uv = UV;

    // Yumuşak kutuplardan ekvatora ve Atlantik/Akdeniz merkezine derinlik gradyanı
    float lat_grad = 1.0 - abs(uv.y - 0.44) * 1.48;
    float lon_grad = 1.0 - abs(uv.x - 0.52) * 0.85;
    float depth = clamp(lat_grad * 0.68 + lon_grad * 0.32, 0.0, 1.0);

    vec3 col = mix(OCEAN_DEEP, OCEAN_MID, smoothstep(0.0, 0.72, depth));
    col = mix(col, OCEAN_WARM_MID, smoothstep(0.50, 1.0, depth) * 0.42);

    // Çok hafif iki ölçekli parşömen kağıt dokusu (tekrar izi bırakmaz)
    float g1 = texture(grain_tex, uv * vec2(11.0, 7.0)).r;
    float g2 = texture(grain_tex, uv * vec2(31.0, 19.0) + vec2(0.37, 0.19)).r;
    float paper = mix(g1, g2, 0.42);
    col *= mix(0.93, 1.07, paper);
    col = mix(col, PARCHMENT_TINT * 0.42, smoothstep(0.58, 0.92, paper) * 0.09);

    // Çok zarif, neredeyse fark edilmeyen gravür dalga taraması
    float hatch = sin((uv.y * 520.0 + sin(uv.x * 130.0) * 1.6) + time_sec * 0.18) * 0.5 + 0.5;
    col += (hatch - 0.5) * 0.008;

    // Çok hafif hareketli su parıltısı
    float w1 = sin(uv.x * 165.0 + time_sec * 0.38 + sin(uv.y * 95.0)) * 0.5 + 0.5;
    float w2 = cos(uv.y * 185.0 - time_sec * 0.30 + cos(uv.x * 105.0)) * 0.5 + 0.5;
    col += ((w1 * 0.5 + w2 * 0.5) - 0.5) * 0.014;

    COLOR = vec4(col, 1.0);
}
