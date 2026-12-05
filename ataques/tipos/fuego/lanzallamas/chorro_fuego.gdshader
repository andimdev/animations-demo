// Columna de fuego del Lanzallamas sobre un CylinderMesh con forma de cono: su eje Y va de la boquilla
// (y = -altura/2) al objetivo (y = +altura/2). En el vertex la silueta se hincha con ruido que viaja
// con el flujo (oleaje), serpentea un poco y el final sube por flotación. En el fragment, lenguas de
// ruido con dominio deformado corren hacia delante, los bordes se deshilachan y el color sigue la
// temperatura (cuerpo negro): amarillo en la boquilla, naranja y rojo al llegar.
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;

#include "res://ataques/shaders/comun.gdshaderinc"

uniform float altura = 9.0;
uniform float progreso = 1.0;        // 0..1 hasta dónde llegó la cabeza del chorro
uniform float cola = 0.0;            // 0..1 al cortar el gas la cola se despega de la boquilla
uniform float energia = 1.0;
uniform float flujo = 9.0;           // m/s del ruido hacia delante
uniform float temp_boquilla = 3000.0;
uniform float temp_final = 1250.0;
uniform float densidad = 1.0;
uniform float semilla = 0.0;
uniform float oleaje = 0.0;          // 0..1 cuánto se hincha y encoge la silueta
uniform float serpenteo = 0.0;       // m de ondulación lateral al final
uniform float elevacion = 0.0;       // m que sube el final por flotación
uniform vec3 arriba_local = vec3(0.0, 0.0, 1.0);   // "arriba" del mundo en ejes locales del cono

varying float v_largo;
varying vec3 v_local;

void vertex() {
	v_largo = VERTEX.y / altura + 0.5;
	v_local = VERTEX;
	float u = clamp(v_largo, 0.0, 1.0);
	float metros = u * altura;
	float ang = atan(VERTEX.z, VERTEX.x);
	float viaje = metros - TIME * flujo * 0.75;
	float hincha = vnoise3(vec3(cos(ang) * 1.3, sin(ang) * 1.3, viaje * 0.8 + semilla)) - 0.5;
	VERTEX.xz *= 1.0 + oleaje * hincha * 1.6 * smoothstep(0.0, 0.25, u);
	vec2 onda = vec2(vnoise3(vec3(viaje * 0.35, 1.3, semilla)), vnoise3(vec3(viaje * 0.35, 7.1, semilla))) - 0.5;
	VERTEX.xz += onda * 2.0 * serpenteo * u;
	VERTEX += arriba_local * elevacion * u * u;
}

void fragment() {
	float metros = v_largo * altura;
	float ang = atan(v_local.z, v_local.x);
	vec3 q = vec3(cos(ang) * 1.2, sin(ang) * 1.2, metros * 0.9 - TIME * flujo * 0.9) + semilla;
	// dominio deformado: las lenguas se enroscan en vez de ser franjas
	q += (vec3(fbm3(q * 0.45, 3), fbm3(q * 0.45 + 11.3, 3), fbm3(q * 0.45 + 23.7, 3)) - 0.5) * 1.6;
	float n = fbm3(q, 5);
	float n2 = fbm3(vec3(cos(ang) * 3.0, sin(ang) * 3.0, metros * 2.2 - TIME * flujo * 2.0) + semilla * 1.7, 3);
	float cabeza = progreso - (n - 0.5) * 0.08 - 0.02;
	float corte = cola + (n2 - 0.5) * 0.05;
	if (v_largo > cabeza || v_largo < corte) {
		discard;
	}
	float fres = abs(dot(normalize(NORMAL), normalize(VIEW)));
	float cuerpo = smoothstep(0.18, 0.78, fres * 0.95 + (n - 0.5) * 1.2 + (n2 - 0.5) * 0.35);
	float nace = smoothstep(0.0, 0.35, metros - corte * altura);
	float llega = 1.0 - smoothstep(cabeza - 0.04, cabeza, v_largo);
	float T = mix(temp_boquilla, temp_final, pow(clamp(v_largo, 0.0, 1.0), 0.8)) * (0.8 + 0.4 * n2);
	vec3 col = cuerpo_negro(T) * pow(T / temp_boquilla, 1.5) * smoothstep(700.0, 1000.0, T);
	ALBEDO = col * energia;
	ALPHA = clamp(cuerpo * nace * llega * densidad, 0.0, 1.0);
}
