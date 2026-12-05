// Charco tóxico sobre un PlaneMesh en el suelo: se derrama desde el centro con bordes irregulares y
// salpicaduras sueltas, burbujea, corroe el borde (chisporrotea en verde amarillento) y al final se
// evapora dejando una mancha que se borra. Material iluminado: brilla húmedo con las luces.
//   frente   0..1+ hasta dónde llegó el líquido      secado 0..1 se evapora y se encoge
shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, shadows_disabled, specular_schlick_ggx;

#include "res://ataques/shaders/comun.gdshaderinc"

uniform float frente = 0.0;
uniform float secado = 0.0;
uniform float tiempo = 0.0;
uniform float semilla = 0.0;
uniform float opacidad = 0.95;
uniform vec3 color_claro : source_color = vec3(0.34, 0.36, 0.09);
uniform vec3 color_oscuro : source_color = vec3(0.1, 0.075, 0.025);
uniform vec3 color_toxico : source_color = vec3(0.62, 1.0, 0.15);

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float r = length(p);
	float ang = atan(p.y, p.x);
	float lobulos = fbm3(vec3(cos(ang) * 1.6, sin(ang) * 1.6, semilla), 3);
	float alcance = frente * (0.6 + 0.45 * lobulos) * (1.0 - 0.35 * secado);
	float cuerpo = 1.0 - smoothstep(alcance - 0.04, alcance, r);
	// salpicaduras sueltas más allá del borde
	float gotas = smoothstep(0.74, 0.8, fbm3(vec3(p * 7.0, semilla + 9.0), 3)) * step(r, frente * 1.15) * (1.0 - smoothstep(0.85, 1.0, r));
	float forma = max(cuerpo, gotas * (1.0 - secado));
	if (forma < 0.01) discard;
	vec3 q = vec3(p * 3.0, tiempo * 0.12 + semilla);
	float remolino = fbm3(q + (fbm3(q * 0.7 + 5.0, 2) - 0.5) * 1.2, 4);
	vec3 col = mix(color_oscuro, color_claro, smoothstep(0.3, 0.75, remolino));
	// burbujas que se hinchan y revientan
	vec2 c = p * 9.0;
	vec2 id = floor(c);
	vec2 f = fract(c) - 0.5;
	float fase = fract(tiempo * (0.5 + hash13(vec3(id, semilla))) + hash13(vec3(id * 1.3, 2.0)));
	float rb = 0.4 * fase * step(0.6, hash13(vec3(id, semilla + 7.0)));
	float db = length(f);
	float burbuja = (1.0 - smoothstep(rb - 0.05, rb, db)) * step(0.02, rb) * cuerpo;
	float aro = burbuja * smoothstep(rb - 0.1, rb - 0.02, db);
	// borde corrosivo: franja que chisporrotea
	float franja = (1.0 - smoothstep(0.0, 0.08, abs(r - alcance + 0.03))) * cuerpo;
	float chispa = step(0.55, hash13(vec3(floor(p * 40.0), floor(tiempo * 12.0) + semilla)));
	ALBEDO = mix(col, color_claro * 1.2, burbuja * 0.5);
	ROUGHNESS = mix(0.05, 0.3, remolino) * (1.0 + 2.0 * secado);
	SPECULAR = 0.8;
	EMISSION = color_toxico * (aro * 0.45 + franja * (0.1 + 0.3 * chispa) * (1.0 - secado) + 0.03 * smoothstep(0.6, 0.8, remolino));
	ALPHA = clamp(forma * opacidad * (1.0 - smoothstep(0.55, 1.0, secado)), 0.0, 1.0);
}
