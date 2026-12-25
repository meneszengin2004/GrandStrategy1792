shader_type canvas_item;

// Grand Strategy 1792 — Faz 1.6 Sonsuz Çözünürlüklü Vektör Kara & Suluboya Shader'ı (1 Draw Call)
// - Tüm 737 vilayet ve kıtalar gerçek vektör üçgenleridir: 12x zoom'da bile SIFIR pikselleşme!
// - UV.x ham float32 vilayet ID'si taşır -> country_lut_tex ile anlık 0ms fetih/harita modu!
// - sdf_atlas_tex sadece yumuşak Victoria 3 suluboya iç kenar yıkaması ve kıyı gölgesi için kullanılır.

uniform sampler2D sdf_atlas_tex   : filter_linear, repeat_disable;
uniform sampler2D country_lut_tex : filter_nearest, repeat_disable; // 256x16 (4096 vilayet)
uniform sampler2D grain_tex       : filter_linear, repeat_enable;

uniform vec2 world_size = vec2(8000.0, 5000.0);
uniform float top_margin = 280.0;
uniform int hovered_id = -1;
uniform int selected_id = -1;

varying vec2 v_map_uv;
varying float v_prov_id;

const vec3 PARCHMENT_CREAM = vec3(0.892, 0.858, 0.768);
const vec3 DESERT_PAPER    = vec3(0.868, 0.832, 0.738);
const vec3 INK_SEPIA       = vec3(0.145, 0.105, 0.068);
const vec3 SELECT_GOLD     = vec3(0.925, 0.765, 0.395);

vec4 fetch_lut_color(int prov_id) {
    float x = (float(prov_id % 256) + 0.5) / 256.0;
    float y = (float(prov_id / 256) + 0.5) / 16.0;
    return texture(country_lut_tex, vec2(x, y));
}

void vertex() {
    v_map_uv = vec2(
        VERTEX.x / world_size.x,
        (VERTEX.y + top_margin) / (world_size.y + top_margin)
    );
    v_prov_id = UV.x;
}

void fragment() {
    vec2 uv = clamp(v_map_uv, vec2(0.0), vec2(1.0));
    int prov_id = int(round(v_prov_id));

    vec4 sdf_sample = texture(sdf_atlas_tex, uv);
    float coast_sdf = sdf_sample.r; // >0.5 kara içi
    float country_d = sdf_sample.g; // 0.0 = ülke sınırı/kıyı, 1.0 = iç bölge

    // Temiz ince pamuk parşömen kağıt dokusu + çok hafif NW kağıt kabartma ışığı
    float g1 = texture(grain_tex, uv * vec2(14.0, 9.0)).r;
    float g2 = texture(grain_tex, uv * vec2(42.0, 26.0) + vec2(0.41, 0.23)).r;
    float paper = mix(g1, g2, 0.48);

    vec2 eps = vec2(0.0014, 0.0022);
    float h_l = texture(grain_tex, uv * vec2(11.0, 7.0) - vec2(eps.x, 0.0)).r;
    float h_r = texture(grain_tex, uv * vec2(11.0, 7.0) + vec2(eps.x, 0.0)).r;
    float h_u = texture(grain_tex, uv * vec2(11.0, 7.0) - vec2(0.0, eps.y)).r;
    float h_d = texture(grain_tex, uv * vec2(11.0, 7.0) + vec2(0.0, eps.y)).r;
    float paper_slope = clamp(((h_l - h_r) + (h_u - h_d)) * 2.8, -1.0, 1.0);

    vec3 land_col = DESERT_PAPER;
    if (prov_id >= 2) {
        vec3 rich_col     = fetch_lut_color(prov_id).rgb;
        // İç bölge aydınlık ve ferah; sınır boyunca ülkenin kendi doygun rengine suluboya geçişi
        vec3 interior_col = mix(rich_col, PARCHMENT_CREAM, 0.44);
        vec3 edge_pigment = rich_col * 0.88;

        float wc_jitter = (paper - 0.5) * 0.055;
        float wc_d = clamp(country_d + wc_jitter, 0.0, 1.0);
        float wc_soft  = 1.0 - smoothstep(0.0, 0.44, wc_d);
        float wc_crisp = 1.0 - smoothstep(0.0, 0.14, wc_d);
        land_col = mix(interior_col, edge_pigment, wc_soft * 0.50 + wc_crisp * 0.30);
    }

    // Kıyı içi çok hafif derinlik gölgesi (vektör mesh içinde kaldığı için okyanusa sıfır taşma!)
    float inland_shadow = 1.0 - smoothstep(0.5, 0.532, coast_sdf);
    land_col = mix(land_col, INK_SEPIA, inland_shadow * 0.11);

    // Anlık GPU Hover & Seçili Vilayet dolgusu (keskin altın çerçeve vektör üst katmandan gelir)
    if (prov_id >= 2 && prov_id == hovered_id) {
        land_col = mix(land_col, vec3(0.99, 0.96, 0.87), 0.16);
    }
    if (prov_id >= 2 && prov_id == selected_id) {
        land_col = mix(land_col, SELECT_GOLD, 0.22);
    }

    // Temiz pamuk kağıt dokusu + çok hafif kabartma ışığı
    land_col *= mix(0.955, 1.045, paper);
    land_col += paper_slope * 0.012;

    COLOR = vec4(land_col, 1.0);
}
