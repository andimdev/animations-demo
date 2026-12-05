// Embudo de un tornado sobre un CylinderMesh abierto (eje Y, de la base a la cima).
// Referencia: la pared del Cyclone de Ultra Elements (MIT): láminas de polvo que suben en hélice
// alrededor del eje, densas y oscuras al pie, más finas arriba. Mezcla normal (el polvo tapa).
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;

#include "res://ataques/shaders/comun.gdshaderinc"

uniform float altura = 5.0;
uniform float giro = 1.2;            // vueltas por segundo
uniform float torsion = 5.0;         // radianes que gira la hélice de la base a la cima
uniform float subida = 1.5;          // velocidad a la que sube el ruido
uniform vec3 color_claro : source_color = vec3(0.62, 0.57, 0.5);
uniform vec3 color_oscuro : source_color = vec3(0.22, 0.2, 0.18);
uniform float opacidad = 0.6;
uniform float crecer = 1.0;          // 0..1 el embudo se forma desde el suelo
uniform float deshacer = 0.0;        // 0..1 al final se adelgaza y se borra de abajo arriba
uniform float balanceo = 0.2;        // m de vaivén en la cima
uniform float semilla = 0.0;
uniform float tiempo = 0.0;          // tiempo del ataque (sigue a la Velocidad)
uniform vec3 sol = vec3(0.5, 0.7, 0.3);

varying float v_alto;
varying float v_ang;
varying vec3 v_normal_mundo;

void vertex() {
	v_alto = clamp(VERTEX.y / altura + 0.5, 0.0, 1.0);
	v_ang = atan(VERTEX.z, VERTEX.x);
	float t = tiempo;
	float n = vnoise3(vec3(cos(v_ang) * 1.5, sin(v_ang) * 1.5, v_alto * 3.0 - t * 1.2) + semilla);
	VERTEX.xz *= (0.85 + 0.3 * n) * (1.0 - 0.6 * deshacer);
	vec2 vaiven = vec2(sin(t * 1.3 + v_alto * 2.0 + semilla), cos(t * 1.1 + v_alto * 1.7 + semilla));
	VERTEX.xz += vaiven * balanceo * (v_alto * v_alto) * (1.0 + 2.0 * deshacer);
	v_normal_mundo = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	float t = tiempo;
	float a = v_ang + v_alto * torsion - t * giro * 6.2831853;
	vec3 q = vec3(cos(a) * 1.6, sin(a) * 1.6, v_alto * 5.0 - t * subida) + semilla;
	q += (vec3(fbm3(q * 0.6, 2), fbm3(q * 0.6 + 5.1, 2), fbm3(q * 0.6 + 9.7, 2)) - 0.5) * 1.2;
	float n = fbm3(q, 5);
	// vetas estiradas a lo largo de la hélice
	float vetas = fbm3(vec3(cos(a) * 5.0, sin(a) * 5.0, v_alto * 1.2 - t * subida * 0.3) + semilla * 2.0, 3);
	// láminas: bandas que suben en hélice, rotas por el ruido
	float laminas = 0.5 + 0.5 * sin(a * 3.0 + v_alto * 2.0 + (n - 0.5) * 5.0);
	float densidad = smoothstep(0.38, 0.7, n * 0.7 + vetas * 0.4) * (0.35 + 0.9 * smoothstep(0.25, 0.85, laminas));
	float fres = abs(dot(normalize(NORMAL), normalize(VIEW)));
	densidad *= 0.45 + 0.55 * (1.0 - fres);          // se ve más denso de canto, como una lámina
	densidad *= smoothstep(0.0, 0.06, v_alto) * (1.0 - smoothstep(0.5, 0.98, v_alto + (n - 0.5) * 0.35));
	densidad *= mix(1.5, 0.75, v_alto);               // pesado al pie, fino arriba
	float frente = crecer * 1.1 - 0.1;
	densidad *= 1.0 - smoothstep(frente - 0.12, frente, v_alto - (n - 0.5) * 0.15);
	densidad *= smoothstep(deshacer * 1.15 - 0.15, deshacer * 1.15, v_alto + (n - 0.5) * 0.1);
	float luz = 0.55 + 0.45 * clamp(dot(v_normal_mundo, normalize(sol)), 0.0, 1.0);
	vec3 col = mix(color_oscuro, color_claro, clamp(n * 0.5 + laminas * 0.3 + v_alto * 0.35 - 0.1, 0.0, 1.0)) * luz;
	ALBEDO = col;
	ALPHA = clamp(densidad * opacidad, 0.0, 1.0);
}
