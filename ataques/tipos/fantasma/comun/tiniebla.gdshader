// Tiniebla: materia oscura que se arremolina, en una SphereMesh de radio 1 (mezcla normal: tapa).
// Casi negra por dentro, con vetas moradas que giran y un borde violeta que brilla. Sirve para la
// Bola Sombra y para la esfera que se traga al rival. "disolver" la rompe en jirones hasta borrarla.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_back, shadows_disabled;

#include "res://ataques/shaders/comun.gdshaderinc"

uniform float radio = 0.5;
uniform float tiempo = 0.0;
uniform float giro = 0.6;
uniform float hervor = 0.25;         // cuánto se deforma la superficie
uniform float disolver = 0.0;        // 0..1
uniform float opacidad = 0.95;
uniform float energia_borde = 1.1;
uniform vec3 color_fondo : source_color = vec3(0.025, 0.01, 0.04);
uniform vec3 color_veta : source_color = vec3(0.22, 0.05, 0.32);
uniform vec3 color_borde : source_color = vec3(0.62, 0.25, 1.0);
uniform float semilla = 0.0;

varying vec3 v_local;

void vertex() {
	vec3 p = VERTEX;
	float n = vnoise3(p * 2.0 + vec3(tiempo * 0.9, -tiempo * 1.3, tiempo * 0.7) + semilla);
	float n2 = vnoise3(p * 5.0 - vec3(0.0, tiempo * 2.0, 0.0) + semilla);
	p *= 1.0 + (n - 0.5) * hervor * 1.6 + (n2 - 0.5) * hervor * 0.5;
	v_local = p;
	VERTEX = p * radio;
}

void fragment() {
	float fres = clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0);
	float a = atan(v_local.z, v_local.x) + tiempo * giro * 6.2831853 + v_local.y * 1.5;
	vec3 q = vec3(cos(a) * 1.4, sin(a) * 1.4, v_local.y * 2.0 - tiempo * 0.8) + semilla;
	q += (vec3(fbm3(q * 0.7, 2), fbm3(q * 0.7 + 5.0, 2), fbm3(q * 0.7 + 9.0, 2)) - 0.5) * 1.5;
	float n = fbm3(q, 5);
	float vetas = smoothstep(0.55, 0.75, n);
	float borde = pow(1.0 - fres, 2.5);
	vec3 col = mix(color_fondo, color_veta, vetas) + color_borde * borde * energia_borde * (0.6 + 0.8 * n);
	float corte = smoothstep(disolver - 0.12, disolver, n * 0.85 + fres * 0.2);
	ALBEDO = col;
	ALPHA = clamp(opacidad * corte, 0.0, 1.0);
}
