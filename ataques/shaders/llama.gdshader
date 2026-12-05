// Lengua de fuego en una partícula. Emisión de cuerpo negro: el fuego nace amarillo
// y se enfría a naranja y rojo con la edad.
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;

#include "res://ataques/shaders/comun.gdshaderinc"

uniform float temp_nacimiento = 3300.0;   // Kelvin al nacer
uniform float temp_muerte = 1000.0;       // Kelvin al morir
uniform float exponente_brillo = 2.0;     // brillo ~ (T / T_nacimiento)^exponente
uniform float energia = 2.0;              // multiplicador HDR (lo escala la intensidad del ataque)
uniform float escala_ruido = 2.2;
uniform float flujo = 1.6;                // velocidad a la que sube el ruido dentro de cada lengua
uniform float desgarro = 0.9;             // cuánto rompe el ruido la silueta
uniform vec3 tinte : source_color = vec3(1.0);
uniform float empieza_a_morir = 0.55;  // fracción de vida en la que empieza a desvanecerse

varying float v_edad;
varying float v_semilla;

void vertex() {
	MODELVIEW_MATRIX = VIEW_MATRIX * billboard_particula(MODEL_MATRIX, INV_VIEW_MATRIX, INSTANCE_CUSTOM.x);
	v_edad = INSTANCE_CUSTOM.y;
	v_semilla = float(INSTANCE_ID) * 1.618;
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float n = fbm3(vec3(UV * escala_ruido + vec2(0.0, TIME * flujo), v_semilla), 4);
	float n2 = fbm3(vec3(UV * escala_ruido * 2.1 - vec2(0.0, TIME * flujo * 1.7), v_semilla + 4.0), 3);
	// la silueta: un disco suave que el ruido desgarra más cuanto más vieja es la llama
	float r = length(p * vec2(1.0, 0.85));
	float rotura = (n - 0.5) * desgarro * (0.6 + v_edad) + (n2 - 0.5) * 0.35;
	float forma = 1.0 - smoothstep(0.15, 0.95, r + rotura);
	float T = mix(temp_nacimiento, temp_muerte, pow(clamp(v_edad, 0.0, 1.0), 0.65));
	T *= 0.85 + 0.3 * n2;
	vec3 col = cuerpo_negro(T) * pow(T / temp_nacimiento, exponente_brillo) * smoothstep(700.0, 1000.0, T);
	float aparece = smoothstep(0.0, 0.06, v_edad);
	float muere = 1.0 - smoothstep(empieza_a_morir, 1.0, v_edad);
	ALBEDO = col * tinte * energia * COLOR.rgb;
	ALPHA = clamp(forma * aparece * muere * COLOR.a, 0.0, 1.0);
}
