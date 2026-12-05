// Punto de luz: chispas, brasas, destellos de hielo, partículas de ionización.
// Con "alinear" = 1 la partícula se estira en la dirección de su velocidad (chispas).
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;

#include "res://ataques/shaders/comun.gdshaderinc"

uniform vec3 color : source_color = vec3(1.0, 0.8, 0.5);
uniform float energia = 4.0;
uniform float alinear = 0.0;
uniform float estirar = 3.0;
uniform float nucleo = 0.35;     // tamaño del núcleo duro frente al halo
uniform float centelleo = 0.0;   // 0..1 parpadeo (cristales de hielo)

varying float v_edad;
varying float v_semilla;

void vertex() {
	if (alinear > 0.5) {
		MODELVIEW_MATRIX = VIEW_MATRIX * alineada_velocidad(MODEL_MATRIX, INV_VIEW_MATRIX, estirar);
	} else {
		MODELVIEW_MATRIX = VIEW_MATRIX * billboard_particula(MODEL_MATRIX, INV_VIEW_MATRIX, INSTANCE_CUSTOM.x);
	}
	v_edad = INSTANCE_CUSTOM.y;
	v_semilla = float(INSTANCE_ID) * 0.773;
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float d2 = dot(p, p);
	float duro = 1.0 - smoothstep(0.0, nucleo, sqrt(d2));
	float halo = exp(-d2 * 5.0) * 0.5;
	// destello en cruz para el centelleo del hielo
	float cruz = (exp(-abs(p.x) * 18.0) + exp(-abs(p.y) * 18.0)) * exp(-d2 * 2.0) * centelleo;
	float parpadeo = mix(1.0, 0.4 + 0.6 * step(0.5, fract(sin(v_semilla * 91.7 + TIME * 13.0) * 43758.5)), centelleo);
	float vida = (1.0 - smoothstep(0.6, 1.0, v_edad)) * smoothstep(0.0, 0.05, v_edad);
	ALBEDO = color * energia * COLOR.rgb;
	ALPHA = clamp((duro + halo + cruz) * vida * parpadeo * COLOR.a, 0.0, 1.0);
}
