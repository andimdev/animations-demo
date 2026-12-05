// Ráfaga de un puñetazo. Con cinta = 0: un quad alargado en la dirección del golpe (eje Y del nodo)
// que mira a la cámara girando sobre ese eje. Con cinta = 1: una cinta curva (jab, gancho, uppercut…)
// que el script reconstruye cada fotograma; UV.y = 0 en la cabeza. Cabeza redonda y brillante, cola de rayas de velocidad que se apaga.
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;

#include "res://ataques/shaders/comun.gdshaderinc"

uniform vec3 color_nucleo : source_color = vec3(1.0, 0.95, 0.85);
uniform vec3 color_borde : source_color = vec3(1.0, 0.45, 0.15);
uniform float energia = 2.0;
instance uniform float estirar = 4.0;
instance uniform float alfa = 1.0;
instance uniform float semilla = 0.0;

uniform float cinta = 0.0;          // 1 = la malla ya es una cinta curva en coordenadas del mundo

void vertex() {
	if (cinta < 0.5) {
		MODELVIEW_MATRIX = VIEW_MATRIX * alineada_velocidad(MODEL_MATRIX, INV_VIEW_MATRIX, estirar);
	}
}

void fragment() {
	float x = UV.x * 2.0 - 1.0;        // a lo ancho
	float t = UV.y;                    // 0 = cabeza (hacia el objetivo), 1 = cola
	// silueta de gota: ancha y redonda en la cabeza, fina en la cola
	float ancho = mix(1.0, mix(0.15, 0.4, cinta), pow(t, 0.7)) * smoothstep(0.0, 0.12, t + 0.02);
	float forma = 1.0 - smoothstep(ancho * 0.55, ancho, abs(x));
	// rayas de velocidad a lo largo
	float rayas = vnoise3(vec3(x * 9.0, t * 1.2, semilla));
	float cuerpo = forma * mix(1.0, 0.35 + 0.9 * rayas, smoothstep(0.1, 0.5, t));
	float apaga = 1.0 - smoothstep(mix(0.35, 0.5, cinta), 1.0, t);
	float nucleo = 1.0 - smoothstep(0.0, ancho * 0.45, abs(x));
	vec3 col = mix(color_borde, color_nucleo, nucleo * (1.0 - t));
	ALBEDO = col * energia;
	ALPHA = clamp(cuerpo * apaga * alfa, 0.0, 1.0);
}
