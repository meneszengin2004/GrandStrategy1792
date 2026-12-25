shader_type canvas_item;

uniform float time_sec = 0.0;
uniform sampler2D grain_tex : filter_linear, repeat_enable;

const vec3 OCEAN_DEEP = vec3(0.09, 0.19, 0.28);
const vec3 OCEAN_MID  = vec3(0.14, 0.28, 0.38);
const vec3 OCEAN_GLOW = vec3(0.20, 0.36, 0.46);

void fragment() {
    vec2 uv = UV;
    // Yumuşak kutuptan ekvatora / merkeze derinlik gradyanı
    float lat_grad = 1.0 - abs(uv.y - 0.45) * 1.45;
    float lon_grad = 1.0 - abs(uv.x - 0.56) * 0.90;
    float depth = clamp(lat_grad * 0.65 + lon_grad * 0.35, 0.0, 1.0);

    vec3 col = mix(OCEAN_DEEP, OCEAN_MID, smoothstep(0.0, 0.75, depth));
    col = mix(col, OCEAN_GLOW, smoothstep(0.55, 1.0, depth) * 0.45);

    // Hafif parşömen kağıt dokusu
    float g = texture(grain_tex, uv * 8.0).r;
    col *= mix(0.92, 1.08, g);

    // Çok zarif hareketli su parıltısı
    float w1 = sin(uv.x * 190.0 + time_sec * 0.55 + sin(uv.y * 110.0)) * 0.5 + 0.5;
    float w2 = cos(uv.y * 210.0 - time_sec * 0.45 + cos(uv.x * 120.0)) * 0.5 + 0.5;
    col += ((w1 * 0.5 + w2 * 0.5) - 0.5) * 0.022;

    COLOR = vec4(col, 1.0);
}
