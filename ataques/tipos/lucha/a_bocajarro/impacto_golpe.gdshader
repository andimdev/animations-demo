// Impacto de un puñetazo en un quad que siempre mira a la cámara: un destello en estrella al
// contacto, una onda que se abre y se adelgaza. progreso 0..1 recorre toda la vida del impacto.
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;

uniform vec3 color_nucleo : source_color = vec3(1.0, 0.97, 0.9);
uniform vec3 color_onda : source_color = vec3(1.0, 0.5, 0.18);
uniform float energia = 2.0;
uniform int puntas = 8;
instance uniform float progreso = 1.0;
instance uniform float semilla = 0.0;
instance uniform float fuerza = 1.0;

void vertex() {
	float s = length(MODEL_MATRIX[0].xyz);
	mat4 m = mat4(vec4(normalize(INV_VIEW_MATRIX[0].xyz) * s, 0.0), vec4(normalize(INV_VIEW_MATRIX[1].xyz) * s, 0.0),
		vec4(normalize(INV_VIEW_MATRIX[2].xyz) * s, 0.0), MODEL_MATRIX[3]);
	MODELVIEW_MATRIX = VIEW_MATRIX * m;
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float r = length(p);
	float ang = atan(p.y, p.x) + semilla;
	float k = clamp(progreso, 0.0, 1.0);
	// estrella: puntas irregulares que se encogen muy rápido
	float n = float(puntas);
	float pico = pow(abs(cos(ang * n * 0.5)), 10.0) * (0.75 + 0.25 * sin(ang * 3.0 + semilla * 7.0));
	float est = 1.0 - smoothstep(0.0, 0.08, r - (0.12 + 0.75 * pico) * (1.0 - k * 2.2));
	est *= 1.0 - smoothstep(0.0, 0.4, k);
	// onda: anillo que se abre y se afina
	float radio = 0.15 + 0.8 * (1.0 - pow(1.0 - k, 2.5));
	float grosor = 0.12 * (1.0 - k) + 0.01;
	float onda = exp(-pow((r - radio) / grosor, 2.0)) * (1.0 - k);
	float nucleo = exp(-r * r * 22.0) * pow(1.0 - k, 3.0);
	vec3 col = color_nucleo * (est * 1.3 + nucleo * 2.0) + color_onda * onda * 1.4;
	ALBEDO = col * energia * fuerza;
	ALPHA = clamp(est + onda + nucleo, 0.0, 1.0);
}
