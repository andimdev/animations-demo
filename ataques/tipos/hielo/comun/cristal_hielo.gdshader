// Cristal de hielo (port simplificado del shader de Glacial Spike): crece por un frente que
// recorta los vértices, refracta el fondo con absorción cian (Beer-Lambert), escarcha en el borde
// y un brillo interior que late en el frente de crecimiento.
shader_type spatial;
render_mode blend_mix, depth_draw_always, cull_back, specular_schlick_ggx;

#include "res://ataques/shaders/comun.gdshaderinc"

uniform sampler2D pantalla : hint_screen_texture, filter_linear_mipmap;
uniform vec3 absorcion = vec3(1.6, 0.45, 0.2);         // sigma por metro: el rojo se absorbe antes
uniform vec3 color_escarcha : source_color = vec3(0.85, 0.95, 1.0);
uniform vec3 color_frente : source_color = vec3(0.45, 0.85, 1.0);
uniform float refraccion = 0.06;
uniform float energia = 1.0;
instance uniform float crecimiento = 1.0;   // 0..1, cada cristal tiene el suyo
instance uniform float brillo_interior = 0.0;
instance uniform float semilla = 0.0;

varying vec3 v_reposo;
varying float v_frente;

void vertex() {
	// la malla va de y = 0 (base) a y = 1 (punta)
	v_reposo = VERTEX;
	float g = clamp(crecimiento, 0.0, 1.0);
	float h = VERTEX.y;
	VERTEX.y = min(h, g);
	VERTEX.xz *= mix(0.35, 1.0, sqrt(g));   // fino mientras es joven
	v_frente = g - min(h, g);
}

void fragment() {
	vec3 n = normalize(NORMAL);
	float fres = pow(1.0 - clamp(dot(n, normalize(VIEW)), 0.0, 1.0), 3.0);
	// grosor aproximado: más cuerpo en el centro de la silueta
	float grosor = mix(0.6, 0.1, fres);
	vec3 trans = exp(-absorcion * grosor);
	vec2 desv = n.xy * refraccion;
	vec3 fondo = textureLod(pantalla, SCREEN_UV - desv, 1.5).rgb;
	// interior: velos y burbujas que no nadan al crecer (viven en la posición de reposo)
	float velo = fbm3(v_reposo * vec3(6.0, 2.0, 6.0) + semilla, 4);
	float grietas = 1.0 - smoothstep(0.0, 0.05, abs(fbm3(v_reposo * 9.0 + semilla * 3.1, 3) - 0.5));
	vec3 interior = color_escarcha * (velo * 0.25 + grietas * 0.35);
	float frente = exp(-v_frente * 14.0) * (1.0 - step(0.999, crecimiento));
	ALBEDO = color_escarcha * 0.05;
	ROUGHNESS = 0.08;
	METALLIC = 0.0;
	SPECULAR = 0.9;
	EMISSION = fondo * trans + interior + color_escarcha * fres * 0.9
		+ color_frente * (frente * 3.0 + brillo_interior * velo) * energia;
	ALPHA = 1.0;
}
