// Lodo tóxico sobre una SphereMesh de radio 1: materia viscosa verde amarronada que tiembla,
// con remolinos oscuros, vetas verdes que brillan un poco y burbujas que se hinchan y revientan.
// Es un material iluminado (brilla con las luces de la escena como algo húmedo y pegajoso).
shader_type spatial;
render_mode cull_back, specular_schlick_ggx;

#include "res://ataques/shaders/comun.gdshaderinc"

uniform float radio = 0.4;
uniform float tiempo = 0.0;
uniform float temblor = 0.25;       // cuánto se deforma (gelatina)
uniform float semilla = 0.0;
uniform float brillo_toxico = 1.0;  // emisión de vetas y burbujas
uniform vec3 color_claro : source_color = vec3(0.36, 0.38, 0.1);
uniform vec3 color_oscuro : source_color = vec3(0.13, 0.1, 0.035);
uniform vec3 color_toxico : source_color = vec3(0.55, 0.9, 0.12);

varying vec3 v_local;

void vertex() {
	vec3 p = VERTEX;
	float n = fbm3(p * 1.7 + vec3(0.0, -tiempo * 0.9, tiempo * 0.6) + semilla, 3);
	float ola = sin(tiempo * 8.0 + p.y * 4.0 + p.x * 2.0) * 0.5 + sin(tiempo * 5.3 - p.z * 3.0) * 0.5;
	p *= 1.0 + (n - 0.5) * temblor * 1.4 + ola * temblor * 0.12;
	p.y -= 0.08 * temblor * (1.0 - p.y) * (1.0 - p.y);   // cuelga un poco: pesa
	v_local = p;
	VERTEX = p * radio;
}

void fragment() {
	vec3 q = v_local * 2.4 + vec3(tiempo * 0.15, -tiempo * 0.35, 0.0) + semilla;
	q += (vec3(fbm3(q * 0.6, 2), fbm3(q * 0.6 + 7.0, 2), fbm3(q * 0.6 + 13.0, 2)) - 0.5) * 1.6;
	float remolino = fbm3(q, 4);
	vec3 col = mix(color_oscuro, color_claro, smoothstep(0.3, 0.72, remolino));
	float veta = smoothstep(0.64, 0.72, fbm3(q * 1.6 + 3.0, 3));
	// burbujas: celdas con una burbuja que crece y revienta
	vec3 c = v_local * 5.0 + vec3(0.0, tiempo * 0.4, 0.0);
	vec3 id = floor(c);
	vec3 f = fract(c) - 0.5;
	float fase = fract(tiempo * (0.6 + hash13(id + semilla)) + hash13(id * 1.7));
	float r = 0.38 * fase * step(0.45, hash13(id + 4.1));
	float d = length(f.xy);
	float burbuja = (1.0 - smoothstep(r - 0.06, r, d)) * step(0.02, r);
	float aro = burbuja * smoothstep(r - 0.12, r - 0.02, d);
	col = mix(col, color_claro * 1.3, burbuja * 0.5);
	ALBEDO = col;
	ROUGHNESS = mix(0.12, 0.35, remolino) - 0.08 * burbuja;
	SPECULAR = 0.7;
	EMISSION = color_toxico * (veta * 0.35 + aro * 0.6) * brillo_toxico;
}
