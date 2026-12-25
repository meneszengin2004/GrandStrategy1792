shader_type canvas_item;

uniform sampler2D grain_tex : filter_linear, repeat_enable;
uniform float strength = 0.24;

void fragment() {
    float g = texture(grain_tex, UV * 10.0).r;
    // Parşömen tonuna doğru yumuşak doku vuruşu (altındaki keskin vektörü hiç bozmaz)
    float shade = (g - 0.5) * 2.0; // [-1..1]
    vec3 col = shade > 0.0 ? vec3(0.96, 0.91, 0.80) : vec3(0.18, 0.14, 0.10);
    float alpha = abs(shade) * strength;
    COLOR = vec4(col, alpha);
}
