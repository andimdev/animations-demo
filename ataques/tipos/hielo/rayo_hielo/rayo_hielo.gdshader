// Rayo de hielo sostenido (idea de Radiant Lance, recoloreado a frío). Se dibuja sobre un
// CylinderMesh cuyo eje Y va del lanzador (y = -altura/2) al objetivo (y = +altura/2).
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;

#include "res://ataques/shaders/comun.gdshaderinc"

uniform float altura = 10.0;          // largo del cilindro en metros
uniform float progreso = 1.0;         // 0..1 hasta dónde llegó la punta del rayo
uniform float cola = 0.0;             // 0..1 la cola se recoge al terminar
uniform float energia = 4.0;
uniform float flujo = 6.0;            // m/s del ruido que corre por el rayo
uniform float borde = 0.0;            // 0 núcleo (brilla en el centro), 1 envoltura (brilla en el borde)
uniform float espiral = 0.5;          // franjas helicoidales
uniform vec3 color_centro : source_color = vec3(0.85, 0.97, 1.0);
uniform vec3 color_borde : source_color = vec3(0.25, 0.65, 1.0);

varying float v_largo;   // 0 en el lanzador, 1 en el objetivo
varying vec3 v_local;

void vertex() {
	v_largo = VERTEX.y / altura + 0.5;
	v_local = VERTEX;
}

void fragment() {
	if (v_largo > progreso || v_largo < cola) {
		discard;
	}
	float metros = v_largo * altura;
	float ang = atan(v_local.z, v_local.x);
	float fres = abs(dot(normalize(NORMAL), normalize(VIEW)));   // 1 en el centro de la silueta, 0 en el borde
	float perfil = mix(pow(fres, 1.5), pow(1.0 - fres, 1.5) * 1.6, borde);
	float n = fbm3(vec3(cos(ang) * 1.5, sin(ang) * 1.5, metros * 1.3 - TIME * flujo), 4);
	float bandas = 0.55 + 0.45 * sin(ang * 3.0 + metros * 3.0 - TIME * flujo * 2.0);
	float textura = mix(1.0, n * 1.6, 0.6) * mix(1.0, bandas, espiral);
	// cabeza brillante en la punta y nacimiento suave en el lanzador
	float cabeza = exp(-max(progreso - v_largo, 0.0) * altura * 1.5) * 2.0;
	float inicio = smoothstep(0.0, 0.03, v_largo - cola);
	vec3 col = mix(color_borde, color_centro, clamp(fres * (1.0 - borde) + n * 0.4, 0.0, 1.0));
	ALBEDO = col * energia * (1.0 + cabeza);
	ALPHA = clamp(perfil * textura * inicio, 0.0, 1.0);
}
