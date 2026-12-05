// Bocanadas de nube de tormenta (idea de Thunderstorm). Cada bocanada es una bola de ruido con
// dominio deformado, iluminada como un volumen: la parte de arriba recibe el cielo, la de abajo es
// casi negra, los bordes finos dejan pasar luz (silver lining) y los relámpagos la encienden por
// dentro, más donde es fina ("destello" y "centro_destello" los anima el efecto).
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;

#include "res://ataques/shaders/comun.gdshaderinc"

uniform vec3 color_base : source_color = vec3(0.035, 0.038, 0.05);     // vientre de la nube
uniform vec3 color_cima : source_color = vec3(0.15, 0.15, 0.19);        // parte alta, luz del cielo
uniform vec3 color_borde : source_color = vec3(0.3, 0.3, 0.38);      // borde fino a contraluz
uniform vec3 color_destello : source_color = vec3(0.6, 0.68, 1.0);
uniform float destello = 0.0;
uniform vec3 centro_destello = vec3(0.0, 8.0, 0.0);   // de dónde sale la luz del relámpago (mundo)
uniform float alcance_destello = 6.0;
uniform float opacidad = 0.9;
uniform float desvanecer = 1.0;
uniform float rodar = 0.08;           // velocidad a la que hierve el ruido

varying float v_edad;
varying float v_semilla;
varying vec3 v_mundo;

void vertex() {
	MODELVIEW_MATRIX = VIEW_MATRIX * billboard_particula(MODEL_MATRIX, INV_VIEW_MATRIX, INSTANCE_CUSTOM.x);
	v_edad = INSTANCE_CUSTOM.y;
	v_semilla = float(INSTANCE_ID) * 1.913;
	v_mundo = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	vec3 q = vec3(UV * 2.2, v_semilla + TIME * rodar);
	q.xy += (vec2(fbm3(q * 0.7, 3), fbm3(q * 0.7 + 9.1, 3)) - 0.5) * 0.9;
	float n = fbm3(q, 5);
	float r = length(p * vec2(1.0, 1.15));
	float forma = 1.0 - smoothstep(0.25, 1.0, r + (n - 0.5) * 0.9);
	float espesor = forma * smoothstep(0.15, 0.6, n + 0.2);
	// iluminación: la "altura" dentro de la bocanada (UV.y = 0 arriba) más el ruido
	float altura = clamp(1.0 - UV.y + (n - 0.5) * 0.6, 0.0, 1.0);
	vec3 col = mix(color_base, color_cima, smoothstep(0.35, 1.0, altura) * 0.9);
	col += color_borde * pow(1.0 - espesor, 3.0) * smoothstep(0.4, 1.0, altura) * 0.5;
	// luz del relámpago desde dentro
	float d = length(v_mundo - centro_destello);
	float cerca = exp(-d * d / (alcance_destello * alcance_destello));
	col += color_destello * destello * cerca * (0.25 + 0.9 * (1.0 - espesor)) * (0.5 + n);
	ALBEDO = col * COLOR.rgb;
	ALPHA = clamp(espesor * opacidad * desvanecer * COLOR.a * 1.5, 0.0, 1.0);
}
