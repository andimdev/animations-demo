// Humo, vapor y niebla fría en partículas: una bola de ruido con mezcla normal (no aditiva).
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;

#include "res://ataques/shaders/comun.gdshaderinc"

uniform vec3 color_claro : source_color = vec3(0.32, 0.3, 0.3);
uniform vec3 color_oscuro : source_color = vec3(0.08, 0.075, 0.07);
uniform vec3 color_brasa : source_color = vec3(1.0, 0.35, 0.08);  // brillo cálido por debajo cuando es joven
uniform float brasa = 0.0;          // 0 sin brillo de brasa
uniform float opacidad = 0.45;
uniform float escala_ruido = 2.0;
uniform float erosion = 0.6;

varying float v_edad;
varying float v_semilla;

void vertex() {
	MODELVIEW_MATRIX = VIEW_MATRIX * billboard_particula(MODEL_MATRIX, INV_VIEW_MATRIX, INSTANCE_CUSTOM.x);
	v_edad = INSTANCE_CUSTOM.y;
	v_semilla = float(INSTANCE_ID) * 2.371;
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float n = fbm3(vec3(UV * escala_ruido + vec2(0.0, TIME * 0.25), v_semilla + v_edad * 0.8), 5);
	float r = length(p);
	float forma = 1.0 - smoothstep(0.1, 1.0, r + (n - 0.5) * erosion * (0.5 + v_edad));
	float densidad = forma * smoothstep(0.25, 0.75, n + 0.25 - r * 0.2);
	vec3 col = mix(color_oscuro, color_claro, n);
	col += color_brasa * brasa * (1.0 - smoothstep(0.0, 0.35, v_edad)) * (1.0 - n);
	ALBEDO = col * COLOR.rgb;
	ALPHA = clamp(densidad * opacidad * COLOR.a, 0.0, 1.0);
}
