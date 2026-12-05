// Zarpazo: un tajo en forma de media luna que se dibuja de un extremo al otro, sobre un quad que mira
// a la cámara (girado "giro" radianes). Núcleo casi blanco, filo verde claro y dos garras finas paralelas.
//   revelado   0..1  hasta dónde se ha dibujado el tajo (la punta brilla más)
//   desvanecer 0..1  el tajo se adelgaza y se apaga
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, depth_test_disabled, cull_disabled, shadows_disabled;

#include "res://ataques/shaders/comun.gdshaderinc"

uniform vec3 color_nucleo : source_color = vec3(0.92, 1.0, 0.82);
uniform vec3 color_filo : source_color = vec3(0.5, 1.0, 0.32);
uniform float energia = 2.0;
uniform float curva = 0.22;          // cuánto se arquea la media luna
uniform float grosor = 0.15;         // grosor máximo del tajo (en UV, de 0 a 1)
instance uniform float giro = 0.0;
instance uniform float revelado = 0.0;
instance uniform float desvanecer = 0.0;
instance uniform float semilla = 0.0;

void vertex() {
	MODELVIEW_MATRIX = VIEW_MATRIX * billboard_particula(MODEL_MATRIX, INV_VIEW_MATRIX, giro);
}

float tajo(vec2 p, float desplazar, float ancho) {
	// p.x de -1 a 1 a lo largo del tajo; la línea central es una parábola
	float c = curva * (1.0 - p.x * p.x) + desplazar;
	float perfil = pow(max(1.0 - p.x * p.x, 0.0), 0.9);
	float w = ancho * perfil * (1.0 - 0.75 * desvanecer) + 1e-4;
	float d = abs(p.y - c);
	float duro = 1.0 - smoothstep(w * 0.3, w, d);
	float halo = exp(-d * d / (w * w * 4.0)) * 0.35 * perfil;
	return duro + halo;
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	p.y = -p.y;
	float avance = (p.x + 1.0) * 0.5;                    // 0 donde empieza el tajo
	if (avance > revelado + 0.02) discard;
	float punta = exp(-pow((revelado - avance) * 9.0, 2.0)) * (1.0 - desvanecer);
	float rasgado = 0.8 + 0.4 * vnoise3(vec3(p.x * 14.0, p.y * 3.0, semilla));
	float principal = tajo(p, 0.0, grosor) * rasgado;
	float garras = tajo(p, grosor * 1.9, grosor * 0.32) + tajo(p, -grosor * 1.9, grosor * 0.32);
	float cuerpo = principal + garras * 0.55 + punta * 0.8 * tajo(p, 0.0, grosor * 1.8);
	float blanco = clamp(principal - 0.6, 0.0, 1.0) + punta;
	vec3 col = mix(color_filo, color_nucleo, clamp(blanco, 0.0, 1.0));
	float vida = 1.0 - smoothstep(0.2, 1.0, desvanecer);
	ALBEDO = col * energia;
	ALPHA = clamp(cuerpo * vida * smoothstep(revelado + 0.02, revelado - 0.01, avance), 0.0, 1.0);
}
