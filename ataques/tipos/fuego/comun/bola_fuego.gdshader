// Bola de fuego en una SphereMesh de radio 1 (port libre del Fireball de Ultra Elements, MIT):
// una gota cuyo ruido corre hacia atrás y se estira en lenguas por la cola. El eje +Y local es la
// dirección de vuelo. Emisión de cuerpo negro: núcleo blanco-amarillo, cuerpo naranja, borde rojo.
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_back, shadows_disabled;

#include "res://ataques/shaders/comun.gdshaderinc"

uniform float radio = 0.3;
uniform float crecer = 1.0;          // 0..1 (la bola se forma en la boca)
uniform float cola = 1.4;            // cuánto se estira hacia atrás, en radios
uniform float energia = 1.0;
uniform float flujo = 3.0;           // velocidad del ruido hacia la cola
uniform float temp_nucleo = 3400.0;
uniform float temp_borde = 1250.0;
uniform float semilla = 0.0;

varying vec3 v_local;

void vertex() {
	vec3 p = VERTEX;
	float atras = max(0.0, -p.y);
	float n = vnoise3(p * 2.2 + vec3(0.0, TIME * flujo, 0.0) + semilla);
	p *= 0.86 + 0.3 * n;
	p.y -= atras * atras * cola * (0.7 + 0.6 * n);
	p.xz *= 1.0 - 0.5 * atras * atras;
	v_local = p;
	VERTEX = p * radio * crecer;
}

void fragment() {
	float fres = clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0);
	vec3 q = v_local * 2.6 + vec3(0.0, TIME * flujo * 1.6, 0.0) + semilla;
	q += (vec3(fbm3(q * 0.5, 3), fbm3(q * 0.5 + 7.3, 3), fbm3(q * 0.5 + 13.1, 3)) - 0.5) * 1.4;
	float n = fbm3(q, 5);
	float enCola = clamp(-v_local.y / (1.0 + cola), 0.0, 1.0);
	float T = mix(temp_borde, temp_nucleo, pow(fres, 1.4)) * (0.75 + 0.5 * n) * (1.0 - 0.3 * enCola);
	vec3 col = cuerpo_negro(T) * pow(T / temp_nucleo, 2.0) * smoothstep(700.0, 1000.0, T);
	float a = smoothstep(0.1, 0.6, fres * 0.8 + (n - 0.5) * 1.1 + 0.25) * (1.0 - enCola * 0.55);
	ALBEDO = col * energia;
	ALPHA = clamp(a, 0.0, 1.0);
}
