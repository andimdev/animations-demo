// Gota o pegote de lodo en partículas (mezcla normal): una bola con luz y brillo falsos, borde
// irregular. Con "alinear" = 1 se estira en la dirección de su velocidad (gotas que vuelan o caen).
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;

#include "res://ataques/shaders/comun.gdshaderinc"

uniform vec3 color_claro : source_color = vec3(0.36, 0.38, 0.1);
uniform vec3 color_oscuro : source_color = vec3(0.12, 0.09, 0.03);
uniform vec3 color_toxico : source_color = vec3(0.55, 0.9, 0.12);
uniform float toxico = 0.15;
uniform float alinear = 0.0;
uniform float estirar = 2.0;

varying float v_edad;
varying float v_semilla;

void vertex() {
	if (alinear > 0.5) {
		MODELVIEW_MATRIX = VIEW_MATRIX * alineada_velocidad(MODEL_MATRIX, INV_VIEW_MATRIX, estirar);
	} else {
		MODELVIEW_MATRIX = VIEW_MATRIX * billboard_particula(MODEL_MATRIX, INV_VIEW_MATRIX, INSTANCE_CUSTOM.x);
	}
	v_edad = INSTANCE_CUSTOM.y;
	v_semilla = float(INSTANCE_ID) * 1.913;
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float ang = atan(p.y, p.x);
	float borde = 0.82 + 0.16 * vnoise3(vec3(cos(ang) * 2.0, sin(ang) * 2.0, v_semilla));
	float r = length(p) / borde;
	if (r > 1.0) discard;
	vec3 n = normalize(vec3(p / borde, sqrt(max(1.0 - r * r, 0.0))));
	float luz = 0.35 + 0.65 * max(dot(n, normalize(vec3(-0.4, 0.6, 0.7))), 0.0);
	float brillo = pow(max(dot(n, normalize(vec3(-0.35, 0.45, 0.82))), 0.0), 28.0);
	float mancha = vnoise3(vec3(p * 2.5, v_semilla + 3.0));
	vec3 col = mix(color_oscuro, color_claro, mancha) * luz * COLOR.rgb + vec3(0.9, 0.95, 0.7) * brillo * 0.8;
	col += color_toxico * toxico * smoothstep(0.6, 0.8, mancha);
	ALBEDO = col;
	ALPHA = COLOR.a * (1.0 - smoothstep(0.85, 1.0, r));
}
