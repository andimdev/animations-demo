// Hoja afilada para MultiMesh (un QuadMesh por hoja; +Y local = hacia la punta). Silueta de hoja con
// punta aguda y borde dentado fino, nervio central y nervios laterales. Iluminada, con algo de luz que
// la atraviesa, y un borde que brilla con el poder psíquico que la mueve.
//   INSTANCE_CUSTOM.x = semilla, .y = brillo psíquico (0..1)
shader_type spatial;
render_mode cull_disabled, specular_schlick_ggx;

#include "res://ataques/shaders/comun.gdshaderinc"

uniform vec3 color_base : source_color = vec3(0.13, 0.42, 0.1);
uniform vec3 color_punta : source_color = vec3(0.42, 0.78, 0.22);
uniform vec3 color_nervio : source_color = vec3(0.7, 0.9, 0.45);
uniform vec3 color_psiquico : source_color = vec3(1.0, 0.45, 0.85);
uniform float energia_borde = 2.5;

varying float v_semilla;
varying float v_brillo;

void vertex() {
	v_semilla = INSTANCE_CUSTOM.x;
	v_brillo = INSTANCE_CUSTOM.y;
}

void fragment() {
	float y = 1.0 - UV.y;                 // 0 = tallo, 1 = punta
	float x = UV.x * 2.0 - 1.0;
	float perfil = pow(max(sin(3.14159 * pow(y, 0.75)), 0.0), 0.8);
	float dientes = 1.0 - 0.07 * abs(sin(y * 46.0 + v_semilla));
	float w = 0.92 * perfil * dientes;
	float ax = abs(x);
	if (ax > w || y < 0.02) discard;
	float nervio = 1.0 - smoothstep(0.02, 0.06, ax);
	float laterales = (1.0 - smoothstep(0.0, 0.1, abs(fract((y - ax * 0.55) * 7.0) - 0.5) * 2.0 - 0.9)) * step(0.06, ax) * 0.5;
	float mancha = vnoise3(vec3(UV * 6.0, v_semilla));
	vec3 col = mix(color_base, color_punta, y * 0.7 + mancha * 0.3);
	col = mix(col, color_nervio, max(nervio, laterales) * 0.55);
	if (!FRONT_FACING) col *= 0.75;
	float borde = smoothstep(w - 0.22, w, ax) + smoothstep(0.88, 1.0, y) * 0.5;
	ALBEDO = col;
	ROUGHNESS = 0.45;
	SPECULAR = 0.4;
	BACKLIGHT = col * 0.6;
	EMISSION = color_psiquico * borde * v_brillo * energia_borde + col * 0.12;
}
