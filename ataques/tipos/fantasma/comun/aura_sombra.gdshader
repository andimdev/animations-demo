// Aura de sombra: una cáscara aditiva alrededor de algo oscuro, en una SphereMesh de radio 1.
// Llamas moradas de borde que suben y se rompen con el ruido; el centro queda vacío.
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_back, shadows_disabled;

#include "res://ataques/shaders/comun.gdshaderinc"

uniform float radio = 0.8;
uniform float tiempo = 0.0;
uniform float energia = 1.0;
uniform vec3 color : source_color = vec3(0.55, 0.18, 1.0);
uniform float semilla = 0.0;

varying vec3 v_local;

void vertex() {
	vec3 p = VERTEX;
	float n = vnoise3(p * 2.5 + vec3(0.0, -tiempo * 2.5, 0.0) + semilla);
	p *= 0.9 + 0.3 * n + max(0.0, p.y) * 0.25 * n;
	v_local = p;
	VERTEX = p * radio;
}

void fragment() {
	float fres = clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0);
	float n = fbm3(v_local * 3.0 + vec3(0.0, -tiempo * 3.0, 0.0) + semilla, 4);
	float borde = pow(1.0 - fres, 1.8);
	float llamas = smoothstep(0.35, 0.75, n + borde * 0.3);
	ALBEDO = color * energia * (0.5 + n);
	ALPHA = clamp(borde * llamas * 1.4, 0.0, 1.0);
}
