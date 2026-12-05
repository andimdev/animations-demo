// Rayo eléctrico, port de Bolts.js de Ultra Elements (MIT, Humpalumps), según Reed & Wyvill 1994:
//   P(t) = mix(A,B,t) + (U n1(t) + V n2(t)) L jag sum_k rough^k noise(t f 2^k + seed_k) sqrt(sin(pi t))
// con ruido de retícula lineal a trozos (cada octava es un nivel de desplazamiento del punto medio)
// y hashes PCG enteros (Jarzynski & Olano 2020). La malla solo trae (t, lado, hebra) en VERTEX:
// hebra 0 = canal principal, 1..8 = ramas, 9..20 = sub-ramas. Todo se calcula aquí.
// La instancia debe estar en el origen con transformación identidad.
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;

uniform vec3 punto_a = vec3(0.0, 8.0, 0.0);   // nube
uniform vec3 punto_b = vec3(0.0, 0.0, 0.0);   // impacto
uniform int semilla = 1;
uniform int semilla_ramas = 2;
uniform int ramas = 8;
uniform int subramas = 12;
uniform float irregularidad = 0.085;
uniform float ganancia = 0.58;          // ganancia por octava (0.5 suave .. 0.65 real)
uniform float revelado = 1.0;           // 0..1 avance del líder escalonado
uniform float trazo = 1.0;              // 0..1 cuánto subió el trazo de retorno desde b hacia a
uniform float nivel_ramas = 1.0;
uniform float residual = 0.0;           // 0..1 el canal se enfría y se rompe en cuentas
uniform float ancho = 0.06;             // metros
uniform float energia = 10.0;
uniform float halo = 0.0;               // 0 núcleo duro, 1 halo suave
uniform vec3 color : source_color = vec3(0.84, 0.9, 1.0);
uniform float suelo_min = -1000.0;     // los arcos que reptan por el suelo no lo atraviesan

varying float v_t;
varying float v_vis;
varying float v_lado;
varying float v_inten;
varying float v_metros;

uint pcg(uint v) {
	uint s = v * 747796405u + 2891336453u;
	uint w = ((s >> ((s >> 28u) + 4u)) ^ s) * 277803737u;
	return (w >> 22u) ^ w;
}
float urand(uint v) {
	return float(pcg(v)) * (1.0 / 4294967296.0);
}
float lnoise(float x, uint sal) {
	float i = floor(x);
	uint k = uint(int(i)) + sal;
	return mix(urand(k), urand(k + 1u), x - i) * 2.0 - 1.0;
}
vec3 perp(vec3 t) {
	return normalize(cross(t, abs(t.y) < 0.99 ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0)));
}
vec3 camino(vec3 A, vec3 B, float t, uint sem, float jag, float freq, int octavas, float libre) {
	vec3 d = B - A;
	float L = length(d);
	vec3 T = d / max(L, 1e-6);
	vec3 Ub = perp(T);
	vec3 Vb = cross(T, Ub);
	float n1 = 0.0;
	float n2 = 0.0;
	float amp = 1.0;
	float f = freq;
	for (int k = 0; k < 8; k++) {
		if (k >= octavas) {
			break;
		}
		uint s = pcg(sem + uint(k) * 2654435769u);
		n1 += amp * lnoise(t * f, s);
		n2 += amp * lnoise(t * f, s ^ 1540483477u);
		amp *= ganancia;
		f *= 2.0;
	}
	float env = sqrt(max(sin(PI * t * (1.0 - 0.5 * libre)), 0.0));
	return mix(A, B, t) + (Ub * n1 + Vb * n2) * (L * jag * env);
}
vec3 desviar(vec3 T, uint h) {
	float th = radians(mix(25.0, 50.0, urand(h + 1u)));
	float ph = 2.0 * PI * urand(h + 2u);
	vec3 Ub = perp(T);
	vec3 Vb = cross(T, Ub);
	return cos(th) * T + sin(th) * (cos(ph) * Ub + sin(ph) * Vb);
}

void vertex() {
	float t = VERTEX.x;
	float lado = VERTEX.y;
	int hebra = int(VERTEX.z + 0.5);
	vec3 A = punto_a;
	vec3 B = punto_b;
	uint sem = pcg(uint(semilla));
	uint bsem = uint(semilla_ramas);
	float L = length(B - A);
	vec3 sA = A;
	vec3 sB = B;
	uint sSem = sem;
	float freq = 2.0;
	float libre = 0.0;
	float vis = revelado;
	float wMul = 1.0;
	float iMul = 1.0;
	float sJag = irregularidad;
	float largo = L;
	int oct = 7;
	bool oculto = false;
	if (hebra > 0) {
		bool sub = hebra > 8;
		int bi = sub ? (hebra - 9) % max(ramas, 1) : hebra - 1;
		if (sub ? (hebra - 9 >= subramas || ramas == 0) : bi >= ramas) {
			oculto = true;
		}
		uint bh = pcg(bsem + uint(bi) * 1663821227u);
		float tb = mix(0.05, 0.75, urand(bh));
		sA = camino(A, B, tb, sem, irregularidad, 2.0, 7, 0.0);
		vec3 Tm = normalize(camino(A, B, tb + 0.05, sem, irregularidad, 2.0, 7, 0.0) - sA);
		largo = mix(0.15, 0.4, urand(bh + 3u)) * L;
		sB = sA + desviar(Tm, bh) * largo;
		sSem = pcg(bh + 4u);
		oct = 5;
		libre = 1.0;
		sJag = irregularidad * 1.3;
		vis = (revelado - tb) * L / largo;
		wMul = 0.55;
		iMul = 0.45;
		if (sub) {
			uint sh = pcg(bsem + uint(hebra) * 739982445u);
			float ts = mix(0.1, 0.7, urand(sh));
			vec3 q0 = camino(sA, sB, ts, sSem, sJag, 2.0, 5, 1.0);
			vec3 Tq = normalize(camino(sA, sB, ts + 0.1, sSem, sJag, 2.0, 5, 1.0) - q0);
			float largo2 = mix(0.3, 0.6, urand(sh + 3u)) * largo;
			vis = (vis - ts) * largo / largo2;
			sA = q0;
			sB = q0 + desviar(Tq, sh) * largo2;
			largo = largo2;
			sSem = pcg(sh + 4u);
			freq = 1.5;
			oct = 3;
			wMul = 0.35;
			iMul = 0.25;
		}
		wMul *= (1.0 - 0.6 * t) * (0.6 + 0.4 * nivel_ramas);
		iMul *= (1.0 - 0.7 * t) * nivel_ramas * (1.0 - residual) * (1.0 - residual);
	} else {
		// el trazo de retorno sube desde el impacto: lo que aún no alcanzó queda tenue
		iMul *= mix(0.2, 1.0, smoothstep(1.0 - trazo - 0.02, 1.0 - trazo, t));
	}
	vec3 P = camino(sA, sB, t, sSem, sJag, freq, oct, libre);
	P.y = max(P.y, suelo_min);
	float dt = t < 0.99 ? 0.01 : -0.01;
	vec3 P2 = camino(sA, sB, t + dt, sSem, sJag, freq, oct, libre);
	P2.y = max(P2.y, suelo_min);
	vec3 T = normalize((P2 - P) * sign(dt));
	vec3 a_camara = normalize(INV_VIEW_MATRIX[3].xyz - P);
	vec3 lat = cross(T, a_camara);
	lat = length(lat) < 1e-4 ? perp(T) : normalize(lat);
	float w = ancho * wMul * mix(1.0, 1.0 + 1.5 * residual, 1.0 - halo);
	VERTEX = P + lat * lado * w;
	if (oculto || vis <= 0.0) {
		VERTEX = vec3(0.0, -1000.0, 0.0);
	}
	NORMAL = a_camara;
	v_t = t;
	v_vis = vis;
	v_lado = lado;
	v_inten = iMul;
	v_metros = t * largo;
}

void fragment() {
	if (v_t > v_vis) {
		discard;
	}
	float x = abs(v_lado);
	float perfil = halo > 0.5 ? exp(-x * x * 3.5) * 0.6 : 1.0 - smoothstep(0.35, 1.0, x);
	// residual: el canal frío se rompe en cuentas
	float cuentas = mix(1.0, smoothstep(0.2, 0.8, 0.5 + 0.5 * sin(v_metros * 7.0 + float(semilla))), residual);
	// la punta del líder pulsa más brillante
	float punta = 1.0 + 3.0 * exp(-max(v_vis - v_t, 0.0) * 40.0) * step(v_vis, 0.999);
	ALBEDO = color * energia * v_inten * punta;
	ALPHA = clamp(perfil * cuentas, 0.0, 1.0);
}
