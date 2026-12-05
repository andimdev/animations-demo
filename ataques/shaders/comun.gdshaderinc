// Funciones compartidas por los shaders de ataques.
// Ruido "Hash without Sine" de Dave Hoskins (MIT) y cuerpo negro tabulado a partir del ajuste
// CIE de Wyman, Sloan y Shirley 2013, igual que blackbodyRGB() de Ultra Elements (MIT, Humpalumps).

float hash13(vec3 p3) {
	p3 = fract(p3 * 0.1031);
	p3 += dot(p3, p3.zyx + 31.32);
	return fract((p3.x + p3.y) * p3.z);
}

// ruido de valor 3D suave, 0..1
float vnoise3(vec3 p) {
	vec3 i = floor(p);
	vec3 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	float a = hash13(i);
	float b = hash13(i + vec3(1.0, 0.0, 0.0));
	float c = hash13(i + vec3(0.0, 1.0, 0.0));
	float d = hash13(i + vec3(1.0, 1.0, 0.0));
	float e = hash13(i + vec3(0.0, 0.0, 1.0));
	float g = hash13(i + vec3(1.0, 0.0, 1.0));
	float h = hash13(i + vec3(0.0, 1.0, 1.0));
	float k = hash13(i + vec3(1.0, 1.0, 1.0));
	return mix(mix(mix(a, b, f.x), mix(c, d, f.x), f.y), mix(mix(e, g, f.x), mix(h, k, f.x), f.y), f.z);
}

// fbm de 1 a 6 octavas, 0..1 aprox.
float fbm3(vec3 p, int octavas) {
	float s = 0.0;
	float a = 0.5;
	float norm = 0.0;
	for (int i = 0; i < 6; i++) {
		if (i >= octavas) {
			break;
		}
		s += a * vnoise3(p);
		norm += a;
		p = p * 2.03 + vec3(1.7, 9.2, 3.1);
		a *= 0.5;
	}
	return s / norm;
}

// color de cuerpo negro (sRGB lineal, luminancia ~1) para una temperatura en Kelvin
vec3 cuerpo_negro(float kelvin) {
	const float T[12] = float[12](800.0, 1000.0, 1200.0, 1500.0, 1800.0, 2200.0, 2700.0, 3300.0, 4000.0, 5000.0, 6500.0, 9000.0);
	const vec3 C[12] = vec3[12](
		vec3(4.866, 0.0, 0.0), vec3(4.321, 0.124, 0.0), vec3(3.801, 0.278, 0.0), vec3(3.176, 0.461, 0.0),
		vec3(2.717, 0.593, 0.0), vec3(2.281, 0.714, 0.064), vec3(1.915, 0.81, 0.19), vec3(1.626, 0.879, 0.351),
		vec3(1.406, 0.926, 0.532), vec3(1.21, 0.962, 0.761), vec3(1.042, 0.984, 1.034), vec3(0.905, 0.994, 1.342));
	float k = clamp(kelvin, 800.0, 9000.0);
	vec3 col = C[11];
	for (int i = 0; i < 11; i++) {
		if (k <= T[i + 1]) {
			float u = (log(k) - log(T[i])) / (log(T[i + 1]) - log(T[i]));
			col = mix(C[i], C[i + 1], u);
			break;
		}
	}
	return col;
}

// matriz de un billboard de partícula (mira a la cámara, gira con el ángulo de la partícula)
mat4 billboard_particula(mat4 modelo, mat4 inv_vista, float angulo) {
	float s = length(modelo[0].xyz);
	vec3 x = normalize(inv_vista[0].xyz);
	vec3 y = normalize(inv_vista[1].xyz);
	vec3 z = normalize(inv_vista[2].xyz);
	float c = cos(angulo);
	float n = sin(angulo);
	vec3 xr = (x * c + y * n) * s;
	vec3 yr = (y * c - x * n) * s;
	return mat4(vec4(xr, 0.0), vec4(yr, 0.0), vec4(z * s, 0.0), vec4(modelo[3].xyz, 1.0));
}

// partícula alargada en la dirección de su velocidad (requiere el flag "Align Y" en el ParticleProcessMaterial)
mat4 alineada_velocidad(mat4 modelo, mat4 inv_vista, float estirar) {
	vec3 pos = modelo[3].xyz;
	float s = length(modelo[0].xyz);
	vec3 y = normalize(modelo[1].xyz);
	vec3 a_camara = normalize(inv_vista[3].xyz - pos);
	vec3 x = cross(y, a_camara);
	if (length(x) < 1e-4) {
		x = normalize(inv_vista[0].xyz);
	} else {
		x = normalize(x);
	}
	vec3 z = cross(x, y);
	return mat4(vec4(x * s, 0.0), vec4(y * s * estirar, 0.0), vec4(z * s, 0.0), vec4(pos, 1.0));
}
