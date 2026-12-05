// Distorsión por calor (Inferno de Ultra Elements): cada partícula desplaza lo que hay detrás.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;

#include "res://ataques/shaders/comun.gdshaderinc"

uniform sampler2D pantalla : hint_screen_texture, filter_linear_mipmap;
uniform float fuerza = 0.015;

varying float v_edad;
varying float v_semilla;

void vertex() {
	MODELVIEW_MATRIX = VIEW_MATRIX * billboard_particula(MODEL_MATRIX, INV_VIEW_MATRIX, INSTANCE_CUSTOM.x);
	v_edad = INSTANCE_CUSTOM.y;
	v_semilla = float(INSTANCE_ID) * 3.17;
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float m = 1.0 - smoothstep(0.2, 1.0, length(p));
	m *= smoothstep(0.0, 0.2, v_edad) * (1.0 - smoothstep(0.6, 1.0, v_edad));
	vec3 q = vec3(UV * 3.0 + vec2(0.0, -TIME * 2.5), v_semilla);
	vec2 desv = vec2(vnoise3(q), vnoise3(q + vec3(5.2, 1.3, 2.7))) - 0.5;
	ALBEDO = textureLod(pantalla, SCREEN_UV + desv * fuerza * m * COLOR.a, 0.0).rgb;
	ALPHA = m;
}
