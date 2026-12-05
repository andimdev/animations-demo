// Bola de energía del Tri Ataque en una SphereMesh de radio 1: núcleo blanco con tres bandas de
// color (fuego, hielo, electricidad) que giran; con "inestable" la superficie hierve y parpadea.
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_back, shadows_disabled;

#include "res://ataques/shaders/comun.gdshaderinc"

uniform float radio = 0.3;
uniform float energia = 1.0;
uniform float inestable = 0.0;      // 0..1
uniform float tiempo = 0.0;
uniform vec3 color_a : source_color = vec3(1.0, 0.42, 0.12);   // fuego
uniform vec3 color_b : source_color = vec3(0.45, 0.85, 1.0);   // hielo
uniform vec3 color_c : source_color = vec3(1.0, 0.92, 0.3);    // electricidad

varying vec3 v_local;

void vertex() {
	vec3 p = VERTEX;
	float n = vnoise3(p * 2.5 + vec3(0.0, tiempo * (2.0 + 8.0 * inestable), 0.0));
	float hervor = vnoise3(p * 6.0 + tiempo * 11.0) - 0.5;
	p *= 1.0 + (n - 0.5) * (0.15 + 0.35 * inestable) + hervor * 0.25 * inestable * inestable;
	v_local = p;
	VERTEX = p * radio;
}

void fragment() {
	float fres = clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0);
	float ang = atan(v_local.z, v_local.x) + v_local.y * 2.0 + tiempo * (2.5 + 6.0 * inestable);
	float tercio = fract(ang / 6.2831853 * 3.0);
	float sector = floor(fract(ang / 6.2831853) * 3.0);
	vec3 banda = sector < 0.5 ? color_a : (sector < 1.5 ? color_b : color_c);
	float n = fbm3(v_local * 3.0 + vec3(tiempo * 1.7, -tiempo * 2.3, tiempo), 4);
	float borde = smoothstep(0.0, 0.2, tercio) * (1.0 - smoothstep(0.8, 1.0, tercio));
	vec3 col = mix(banda * (0.6 + 0.8 * n) * borde, vec3(1.0), pow(fres, 2.5));
	float parpadeo = 1.0 + inestable * (vnoise3(vec3(tiempo * 30.0, 0.0, 0.0)) - 0.5) * 1.2;
	ALBEDO = col * energia * parpadeo;
	ALPHA = clamp(smoothstep(0.0, 0.5, fres + (n - 0.5) * 0.6), 0.0, 1.0);
}
