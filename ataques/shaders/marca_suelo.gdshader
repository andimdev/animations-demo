// Marca en el suelo sobre un PlaneMesh: escarcha con dedos de helecho (modo 0, Absolute Zero /
// Frost Nova) o quemadura de Lichtenberg con venas incandescentes (modo 1, Thunderstrike).
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;

#include "res://ataques/shaders/comun.gdshaderinc"

uniform int modo = 0;
uniform float frente = 1.0;          // 0..1 radio alcanzado
uniform float opacidad = 1.0;
uniform float energia = 1.0;         // brillo del borde (escarcha) o de las venas (quemadura)
uniform float semilla = 0.0;
uniform vec3 color_base : source_color = vec3(0.7, 0.88, 1.0);
uniform vec3 color_vena : source_color = vec3(0.95, 0.99, 1.0);
uniform vec3 color_brillo : source_color = vec3(0.4, 0.8, 1.0);

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float r = length(p);
	float ang = atan(p.y, p.x);
	vec3 a = vec3(cos(ang), sin(ang), semilla);
	float dedos = fbm3(a * 2.5, 4);
	float limite = frente * mix(0.55, 1.0, dedos);
	float dentro = 1.0 - smoothstep(limite - 0.06, limite, r);
	// venas: ruido "ridged" deformado, alargado radialmente
	vec2 w = p + (vec2(fbm3(vec3(p * 2.0, semilla), 3), fbm3(vec3(p * 2.0 + 7.3, semilla), 3)) - 0.5) * 0.5;
	float rid = abs(fbm3(vec3(w * 5.0, semilla * 1.7), 5) - 0.5) * 2.0;
	float venas = 1.0 - smoothstep(0.0, 0.12, rid);
	float borde = exp(-abs(r - limite) * 25.0) * dentro;
	if (modo == 0) {
		float cristal = fbm3(vec3(p * 14.0, semilla), 3);
		vec3 col = mix(color_base, color_vena, max(venas, cristal * 0.5));
		ALBEDO = col + color_brillo * borde * energia * 2.0;
		ALPHA = clamp(dentro * (0.45 + 0.45 * venas + 0.2 * cristal) * opacidad * (1.0 - smoothstep(0.8, 1.0, r)), 0.0, 1.0);
	} else {
		float hollin = (1.0 - smoothstep(0.0, 0.9, r)) * 0.85;
		float tenue = 1.0 - smoothstep(0.85, 1.0, r);
		vec3 col = color_base;
		col += color_brillo * venas * energia * 4.0 * (1.0 - r);
		ALBEDO = col;
		ALPHA = clamp(dentro * max(hollin, venas * 0.9) * tenue * opacidad, 0.0, 1.0);
	}
}
