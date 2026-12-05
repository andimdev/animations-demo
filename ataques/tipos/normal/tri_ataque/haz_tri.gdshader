// Haz del Tri Ataque sobre un CylinderMesh (eje Y del lanzador, -altura/2, al objetivo, +altura/2).
// Un mismo shader con tres modos, cada uno con su lenguaje propio:
//   0 fuego: columna que hincha y ondula, ruido que corre hacia delante, color de cuerpo negro.
//   1 hielo: haz recto y facetado, anillos que avanzan y destellos de cristal.
//   2 electricidad: un trazo en zigzag que cambia de forma a saltos, núcleo blanco y borde amarillo.
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;

#include "res://ataques/shaders/comun.gdshaderinc"

uniform int modo = 0;
uniform float altura = 8.0;
uniform float progreso = 1.0;       // 0..1 hasta dónde llegó la punta
uniform float cola = 0.0;           // 0..1 la cola se despega del lanzador
uniform float energia = 1.0;
uniform float tiempo = 0.0;
uniform float semilla = 0.0;
uniform float zigzag = 0.18;        // m de amplitud del modo eléctrico
uniform vec3 color : source_color = vec3(1.0);

varying float v_largo;
varying vec3 v_local;

void vertex() {
	v_largo = clamp(VERTEX.y / altura + 0.5, 0.0, 1.0);
	v_local = VERTEX;
	float m = v_largo * altura;
	float extremos = smoothstep(0.0, 0.08, v_largo) * smoothstep(0.0, 0.08, 1.0 - v_largo);
	if (modo == 0) {
		float a = atan(VERTEX.z, VERTEX.x);
		float n = vnoise3(vec3(cos(a), sin(a), m * 0.9 - tiempo * 10.0) + semilla);
		VERTEX.xz *= 0.75 + 0.6 * n;
		VERTEX.xz += (vec2(vnoise3(vec3(m * 0.4 - tiempo * 3.0, 1.0, semilla)), vnoise3(vec3(m * 0.4 - tiempo * 3.0, 5.0, semilla))) - 0.5) * 0.25 * extremos;
	} else if (modo == 2) {
		// zigzag por segmentos: la forma cambia de golpe ~20 veces por segundo
		float salto = floor(tiempo * 20.0);
		float seg = m / 0.45;
		float i = floor(seg);
		float f = fract(seg);
		vec2 a = vec2(hash13(vec3(i, salto, semilla)), hash13(vec3(i, salto, semilla + 3.1))) - 0.5;
		vec2 b = vec2(hash13(vec3(i + 1.0, salto, semilla)), hash13(vec3(i + 1.0, salto, semilla + 3.1))) - 0.5;
		VERTEX.xz += mix(a, b, f) * 2.0 * zigzag * extremos;
	}
}

void fragment() {
	float m = v_largo * altura;
	float fres = clamp(abs(dot(normalize(NORMAL), normalize(VIEW))), 0.0, 1.0);
	float cabeza = progreso;
	if (v_largo > cabeza || v_largo < cola) {
		discard;
	}
	float puntas = smoothstep(cola, cola + 0.03, v_largo) * (1.0 - smoothstep(cabeza - 0.03, cabeza, v_largo));
	vec3 col;
	float a;
	float ang = atan(v_local.z, v_local.x);
	if (modo == 0) {
		vec3 q = vec3(cos(ang) * 1.3, sin(ang) * 1.3, m * 1.1 - tiempo * 12.0) + semilla;
		q += (vec3(fbm3(q * 0.5, 2), fbm3(q * 0.5 + 4.0, 2), fbm3(q * 0.5 + 8.0, 2)) - 0.5) * 1.3;
		float n = fbm3(q, 4);
		float T = mix(1300.0, 3600.0, pow(fres, 1.5)) * (0.75 + 0.5 * n);
		col = cuerpo_negro(T) * pow(T / 3600.0, 2.0) * smoothstep(700.0, 1000.0, T);
		a = smoothstep(0.15, 0.7, fres * 0.85 + (n - 0.5) * 1.1);
	} else if (modo == 1) {
		float facetas = abs(fract(ang / 6.2831853 * 6.0) - 0.5) * 2.0;
		float anillos = pow(0.5 + 0.5 * sin(m * 7.0 - tiempo * 30.0), 6.0);
		float brillo = step(0.985, hash13(vec3(floor(m * 12.0), floor(ang * 5.0), floor(tiempo * 14.0) + semilla)));
		col = mix(color, vec3(0.85, 0.97, 1.0), 0.55 * pow(fres, 6.0)) * (0.8 + 0.4 * facetas) + vec3(0.7, 0.9, 1.0) * anillos * 0.8 + vec3(1.0) * brillo * 3.0;
		a = smoothstep(0.05, 0.6, fres) * (0.7 + 0.3 * anillos);
	} else {
		float parpadeo = 0.7 + 0.6 * hash13(vec3(floor(tiempo * 30.0), semilla, 1.0));
		col = mix(color, vec3(1.0), pow(fres, 2.0)) * parpadeo;
		a = smoothstep(0.1, 0.55, fres);
	}
	ALBEDO = col * energia;
	ALPHA = clamp(a * puntas, 0.0, 1.0);
}
