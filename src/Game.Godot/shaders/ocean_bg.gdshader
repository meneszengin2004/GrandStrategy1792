shader_type canvas_item;

uniform float time_sec = 0.0;
uniform sampler2D grain_tex : filter_linear, repeat_enable;

// Victoria 3 / 19. yüzyıl kağıt gravür atlası — sıcak, mat taşbaskı okyanus paleti
const vec3 OCEAN_DEEP      = vec3(0.205, 0.282, 0.325);
const vec3 OCEAN_MID       = vec3(0.268, 0.354, 0.394);
const vec3 OCEAN_WARM_MID  = vec3(0.322, 0.405, 0.432);
const vec3 PARCHMENT_TINT  = vec3(0.875, 0.822, 0.708);

void fragment() {
    vec2 uv = UV;

    // Yumuşak kutuplardan ekvatora ve Atlantik/Akdeniz merkezine derinlik gradyanı
    float lat_grad = 1.0 - abs(uv.y - 0.44) * 1.42;
    float lon_grad = 1.0 - abs(uv.x - 0.52) * 0.82;
    float depth = clamp(lat_grad * 0.66 + lon_grad * 0.34, 0.0, 1.0);

    vec3 col = mix(OCEAN_DEEP, OCEAN_MID, smoothstep(0.0, 0.72, depth));
    col = mix(col, OCEAN_WARM_MID, smoothstep(0.45, 1.0, depth) * 0.48);

    // İki ölçekli antika pamuklu kağıt dokusu + hafif parşömen yaşlanması
    float g1 = texture(grain_tex, uv * vec2(10.5, 6.5)).r;
    float g2 = texture(grain_tex, uv * vec2(29.0, 18.0) + vec2(0.37, 0.19)).r;
    float g3 = texture(grain_tex, uv * vec2(4.2, 2.8) + vec2(0.11, 0.63)).r;
    float paper = mix(g1, g2, 0.44);

    col *= mix(0.92, 1.08, paper);
    col = mix(col, PARCHMENT_TINT * 0.56, smoothstep(0.40, 0.92, mix(paper, g3, 0.45)) * 0.18);

    // 19. yüzyıl bakır baskı (copperplate) yatay dalga taraması
    float wave_warp = sin(uv.x * 110.0 + g1 * 2.2) * 1.35;
    float hatch = sin((uv.y * 560.0 + wave_warp) + time_sec * 0.10) * 0.5 + 0.5;
    col += (hatch - 0.5) * 0.011;

    // Çok hafif, göz yormayan su parıltısı
    float w1 = sin(uv.x * 150.0 + time_sec * 0.25 + sin(uv.y * 88.0)) * 0.5 + 0.5;
    float w2 = cos(uv.y * 170.0 - time_sec * 0.20 + cos(uv.x * 96.0)) * 0.5 + 0.5;
    col += ((w1 * 0.5 + w2 * 0.5) - 0.5) * 0.008;

    COLOR = vec4(col, 1.0);
}
