using Godot;

namespace Animaciones.Ataques.Fuego;

/// <summary>
/// Lanzallamas (versión de calidad), montado sobre la plantilla AtaqueEnFases.
/// Diseño "Flamethrower" de SPELLBOOK.md: un cono sostenido de llamas con distorsión por calor,
/// brasas que rebotan en el suelo y un camino chamuscado. Capas, de dentro hacia fuera:
///   1. Ignición: chispazo azul en la boquilla y un golpe de llama al abrir el gas (Carga).
///   2. Núcleo: chorro fino y caliente de combustible ardiendo (cono con shader, serpentea).
///   3. Cuerpo: cono ancho cuya silueta se hincha con el flujo y cuyo final sube por flotación.
///   4. Lenguas: partículas que viven exactamente lo que tardan en llegar (nunca se cortan).
///   5. Llamas rodantes: se desprenden de la segunda mitad del chorro y suben enroscándose.
///   6. Humo negro denso que sube del tramo final y del choque, con brillo de brasa por debajo.
///   7. Brasas que caen y rebotan en el suelo; chispas en el choque.
///   8. Distorsión por calor alrededor del chorro.
///   9. Choque: el fuego se aplasta y se abre en abanico contra el objetivo, con un resplandor.
///  10. Suelo: llamas que quedan ardiendo bajo el objetivo y una quemadura con venas incandescentes.
///  11. Luces con parpadeo por ruido: boquilla, a lo largo del chorro (se mueve) y choque.
/// Fases: Carga = ignición · Viaje = la cabeza avanza · Sostener = chorro pegando ·
/// Disipar = la cola recorre el chorro y el suelo sigue ardiendo · Residuo = el humo se va.
/// </summary>
[Ataque("lanzallamas", TipoElemental.Fuego, Nombre = "Lanzallamas")]
public partial class Lanzallamas : AtaqueEnFases
{
	const string Ruta = "res://ataques/tipos/fuego/lanzallamas/";
	const float VelLlama = 14f;     // m/s en tiempo de ataque
	const float Ignicion = 0.18f;
	const float Chorro = 1.6f;      // segundos de gas abierto, en tiempo de ataque
	const float ArdeSuelo = 0.8f;   // lo que sigue ardiendo el suelo tras pasar la cola

	private ShaderMaterial _matNucleo, _matCuerpo, _marca;
	private GpuParticles3D _chispazo, _golpeLlama, _lenguas, _rodantes, _humo, _brasas, _calor;
	private GpuParticles3D _abanico, _chispas, _resplandor, _humoChoque, _sueloArde;
	private LuzParpadeante _luzBoca, _luzChorro, _luzChoque;
	private float _llegada;

	protected override Fases Configurar()
	{
		float s = C.S, k = C.K, largo = C.Alcance;
		float rBoca = 0.08f * s, rFinal = 0.6f * s;
		_llegada = largo / VelLlama;
		var arribaLocal = C.Eje.Inverse() * Vector3.Up;
		float semilla = Rng.RandfRange(0f, 60f);
		var suelo = new Vector3(C.Choque.X, C.Suelo, C.Choque.Z);
		var dirSuelo = new Vector3(C.Dir.X, 0f, C.Dir.Z);

		var boca = Ancla("Boquilla", C.Origen);
		var columna = Ancla("Columna", C.Origen + C.Dir * largo * 0.5f);
		var choque = Ancla("Choque", C.Choque);
		Capas.ColisionSuelo(this, C.Suelo, (C.Origen + C.Destino) * 0.5f);

		// 1. ignición
		_chispazo = Capas.Rafaga(Emisor(boca, "Chispazo", 24, 0.25f,
			Capas.Esfera(0.05f, 0.5f, 2f), Capas.Brillo(new Color(0.35f, 0.55f, 1f), 6f * k, nucleo: 0.2f), 0.18f * s), 1f);
		var pmGolpe = Capas.Cono(rBoca, 35f, 3f, 6f);
		pmGolpe.ScaleMin = 0.6f * s; pmGolpe.ScaleMax = 1f * s;
		pmGolpe.ScaleCurve = Fx.Curva((0f, 0.3f), (1f, 1f));
		_golpeLlama = Capas.Rafaga(Emisor(boca, "GolpeLlama", (int)(30 * k), 0.35f, pmGolpe,
			Capas.Llama(0.2f * k, 2600f, 1100f, 0.4f), 1f), 0.9f);

		// 2-3. núcleo y cuerpo (conos con shader)
		_matCuerpo = Fx.Material(Ruta + "chorro_fuego");
		_matNucleo = Fx.Material(Ruta + "chorro_fuego");
		foreach (var (m, en, t0, t1, flujo, ole, serp, elev, dens) in new[]
		{
			(_matCuerpo, 0.3f * k, 2600f, 1100f, 9f, 0.45f, 0.12f * s, 0.55f * s, 0.75f),
			(_matNucleo, 0.42f * k, 3300f, 1600f, 13f, 0.15f, 0.06f * s, 0.25f * s, 0.9f),
		})
		{
			m.SetShaderParameter("altura", largo);
			m.SetShaderParameter("energia", en);
			m.SetShaderParameter("temp_boquilla", t0);
			m.SetShaderParameter("temp_final", t1);
			m.SetShaderParameter("flujo", flujo);
			m.SetShaderParameter("oleaje", ole);
			m.SetShaderParameter("serpenteo", serp);
			m.SetShaderParameter("elevacion", elev);
			m.SetShaderParameter("densidad", dens);
			m.SetShaderParameter("arriba_local", arribaLocal);
			m.SetShaderParameter("semilla", semilla += 17f);
			m.SetShaderParameter("progreso", 0f);
		}
		foreach (var (m, r0, r1) in new[] { (_matCuerpo, rBoca, rFinal), (_matNucleo, rBoca * 0.5f, rFinal * 0.42f) })
		{
			columna.AddChild(new MeshInstance3D
			{
				Mesh = new CylinderMesh { BottomRadius = r0, TopRadius = r1, Height = largo, RadialSegments = 28, Rings = 32 },
				MaterialOverride = m,
				CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
				ExtraCullMargin = 2f,
			});
		}

		// 4. lenguas: viven justo hasta el objetivo
		float apertura = Mathf.RadToDeg(Mathf.Atan(rFinal * 0.75f / largo));
		var pmL = Capas.Cono(rBoca, apertura, VelLlama, VelLlama);
		pmL.AngularVelocityMin = -90f; pmL.AngularVelocityMax = 90f;
		pmL.ScaleMin = 0.8f * s; pmL.ScaleMax = 1.2f * s;
		pmL.ScaleCurve = Fx.Curva((0f, 0.15f), (1f, 1f));
		pmL.Gravity = Vector3.Up * (2f * 0.55f * s * VelLlama * VelLlama / (largo * largo));   // sube con el cuerpo
		_lenguas = Emisor(boca, "Lenguas", (int)(150 * k * (0.7f + 0.3f * s)), _llegada, pmL,
			Capas.Llama(0.12f * k, 2700f, 1150f, 0.9f, 0.7f), 1.1f);

		// 5. llamas rodantes que se desprenden de la segunda mitad
		var pmR = Capas.Caja(new Vector3(rFinal * 0.5f, largo * 0.28f, rFinal * 0.5f), Vector3.Up, 30f, 1f, 3f);
		pmR.EmissionShapeOffset = new Vector3(0, largo * 0.2f, 0);
		pmR.Gravity = new Vector3(0, 3.5f, 0);
		pmR.DampingMin = 1f; pmR.DampingMax = 2f;
		pmR.AngularVelocityMin = -120f; pmR.AngularVelocityMax = 120f;
		pmR.ScaleMin = 0.7f * s; pmR.ScaleMax = 1.3f * s;
		pmR.ScaleCurve = Fx.Curva((0f, 0.5f), (0.4f, 1f), (1f, 0.7f));
		pmR.TurbulenceEnabled = true;
		pmR.TurbulenceNoiseStrength = 3f;
		pmR.TurbulenceNoiseScale = 2f;
		pmR.TurbulenceInfluenceMin = 0.08f; pmR.TurbulenceInfluenceMax = 0.15f;
		_rodantes = Emisor(columna, "Rodantes", (int)(80 * k * s), 0.7f, pmR,
			Capas.Llama(0.09f * k, 2000f, 950f, 0.45f, 1.1f), 1.2f);

		// 6. humo negro que sube del tramo final
		var pmH = Capas.Caja(new Vector3(rFinal * 0.5f, largo * 0.22f, rFinal * 0.5f), Vector3.Up, 40f, 0.3f, 1f);
		pmH.EmissionShapeOffset = new Vector3(0, largo * 0.25f, 0);
		pmH.Gravity = new Vector3(0, 2.4f, 0);
		pmH.ScaleMin = 1.1f * s; pmH.ScaleMax = 2f * s;
		pmH.ScaleCurve = Fx.Curva((0f, 0.35f), (1f, 1f));
		pmH.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.25f, new Color(1, 1, 1, 1)), (1f, new Color(1, 1, 1, 0)));
		pmH.TurbulenceEnabled = true;
		pmH.TurbulenceNoiseStrength = 1.5f;
		pmH.TurbulenceInfluenceMin = 0.03f; pmH.TurbulenceInfluenceMax = 0.07f;
		var matHumo = Capas.Humo(new Color(0.2f, 0.19f, 0.18f), new Color(0.04f, 0.035f, 0.03f), 0.42f + 0.08f * k, 0.5f);
		_humo = Emisor(columna, "HumoNegro", (int)(45 * k * s), 2.6f, pmH, matHumo, 1.4f);
		var pmHC = Capas.Esfera(rFinal * 0.6f, 0.3f, 1f);
		pmHC.Gravity = new Vector3(0, 2.2f, 0);
		pmHC.ScaleMin = 1.2f * s; pmHC.ScaleMax = 2.2f * s;
		pmHC.ScaleCurve = pmH.ScaleCurve;
		pmHC.ColorRamp = pmH.ColorRamp;
		pmHC.TurbulenceEnabled = true;
		pmHC.TurbulenceInfluenceMin = 0.03f; pmHC.TurbulenceInfluenceMax = 0.06f;
		_humoChoque = Emisor(choque, "HumoChoque", (int)(35 * k * s), 2.6f, pmHC, matHumo, 1.4f);

		// 7. brasas que rebotan en el suelo, chispas en el choque
		var pmB = Capas.Rebotar(Capas.Cono(rBoca, apertura * 2.2f, VelLlama * 0.55f, VelLlama * 0.9f), 0.4f, 0.5f);
		pmB.Gravity = new Vector3(0, -7f, 0);
		pmB.ScaleMin = 0.6f; pmB.ScaleMax = 1.1f;
		pmB.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
		pmB.ColorRamp = Fx.Gradiente((0f, new Color(1f, 0.85f, 0.5f)), (0.6f, new Color(1f, 0.35f, 0.08f)), (1f, new Color(0.6f, 0.1f, 0.02f)));
		_brasas = Emisor(boca, "Brasas", (int)(60 * k), 1.6f, pmB,
			Capas.Brillo(new Color(1f, 0.5f, 0.18f), 4f * k, alinear: true, estirar: 4f), 0.045f);
		_brasas.CollisionBaseSize = 0.02f;
		var pmCh = Capas.Rebotar(Capas.Cono(0.25f, 80f, 3f, 6.5f), 0.45f, 0.3f);
		pmCh.Direction = Vector3.Down;   // de vuelta hacia el lanzador
		pmCh.Gravity = new Vector3(0, -9.8f, 0);
		pmCh.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
		_chispas = Emisor(choque, "Chispas", (int)(50 * k), 0.9f, pmCh,
			Capas.Brillo(new Color(1f, 0.7f, 0.3f), 5f * k, alinear: true, estirar: 5f), 0.035f);
		_chispas.CollisionBaseSize = 0.02f;

		// 8. distorsión por calor
		var pmC = Capas.Caja(new Vector3(rFinal * 0.6f, largo * 0.45f, rFinal * 0.6f), Vector3.Up, 180f);
		pmC.Gravity = new Vector3(0, 1.2f, 0);
		pmC.ScaleMin = 1.2f * s; pmC.ScaleMax = 1.8f * s;
		_calor = Emisor(columna, "Calor", 28, 0.7f, pmC, Capas.Distorsion(0.02f * k), 1f);
		_calor.SortingOffset = -100f;   // se dibuja antes que el fuego: si no, la copia de pantalla lo borraría

		// 9. choque: abanico y resplandor
		var pmA = Capas.Cono(rFinal * 0.4f, 85f, 2.5f, 4.5f);
		pmA.Direction = Vector3.Down;
		pmA.DampingMin = 3f; pmA.DampingMax = 5f;
		pmA.Gravity = new Vector3(0, 2.5f, 0);
		pmA.AngularVelocityMin = -90f; pmA.AngularVelocityMax = 90f;
		pmA.ScaleMin = 0.6f * s; pmA.ScaleMax = 1f * s;
		pmA.ScaleCurve = Fx.Curva((0f, 0.6f), (1f, 1f));
		var matA = Capas.Llama(0.13f * k, 1900f, 1000f, 0.4f);
		matA.SetShaderParameter("exponente_brillo", 1f);
		_abanico = Emisor(choque, "Abanico", (int)(70 * k), 0.45f, pmA, matA, 1f);
		var pmRes = Capas.Esfera(0.1f);
		pmRes.ScaleMin = 1.6f * s; pmRes.ScaleMax = 2.2f * s;
		_resplandor = Emisor(choque, "Resplandor", 5, 0.3f, pmRes,
			Capas.Brillo(new Color(1f, 0.5f, 0.15f), 0.5f * k, nucleo: 0.05f), 1f);

		// 10. suelo: llamas que siguen ardiendo y quemadura
		var ardeAncla = Ancla("SueloArde", suelo + Vector3.Up * 0.05f, false);
		var pmS = Capas.Caja(new Vector3(0.9f * s, 0.02f, 0.9f * s), Vector3.Up, 12f, 0.6f, 1.4f);
		pmS.Gravity = new Vector3(0, 1.5f, 0);
		pmS.ScaleMin = 0.35f * s; pmS.ScaleMax = 0.7f * s;
		pmS.ScaleCurve = Fx.Curva((0f, 0.5f), (0.3f, 1f), (1f, 0.3f));
		_sueloArde = Emisor(ardeAncla, "Arde", (int)(50 * k * s), 0.55f, pmS,
			Capas.Llama(0.14f * k, 2100f, 1000f, 0.4f, 1.1f), 1f);
		_marca = Capas.MarcaSuelo(this, suelo + Vector3.Up * 0.012f, new Vector2(2.4f * s, 2.4f * s + largo * 0.4f),
			dirSuelo, 1, new Color(0.04f, 0.03f, 0.025f), Colors.Black, new Color(1f, 0.4f, 0.08f), Rng.RandfRange(0f, 100f));

		// 11. luces
		_luzBoca = LuzViva(C.Origen + C.Dir * 0.5f, new Color(1f, 0.6f, 0.25f), 4f * s, 0.25f);
		_luzChorro = LuzViva(C.Origen + C.Dir * largo * 0.5f + Vector3.Up * 0.4f, new Color(1f, 0.5f, 0.18f), largo * 0.6f + 2f, 0.3f, 0.25f);
		_luzChoque = LuzViva(C.Choque - C.Dir * 0.5f + Vector3.Up * 0.4f, new Color(1f, 0.45f, 0.12f), 5f * s, 0.45f, 0.15f);

		EmitSignal(SignalName.Sacudida, 0.03f * k * s, (Ignicion + _llegada + Chorro) / C.V);
		return new Fases
		{
			Carga = Ignicion,
			Viaje = _llegada,
			Sostener = Mathf.Max(0.1f, Chorro - _llegada),
			Disipar = _llegada + ArdeSuelo,
			Residuo = 1.8f,
		};
	}

	protected override void AlCambiarFase(Fase f)
	{
		switch (f)
		{
			case Fase.Carga:
				_chispazo.Emitting = true;
				break;
			case Fase.Viaje:
				_golpeLlama.Emitting = true;
				_lenguas.Emitting = _brasas.Emitting = _calor.Emitting = true;
				break;
			case Fase.Disipar:
				_lenguas.Emitting = _brasas.Emitting = _calor.Emitting = false;
				break;
		}
	}

	protected override void AlImpactar()
	{
		_abanico.Emitting = _chispas.Emitting = _resplandor.Emitting = true;
		_rodantes.Emitting = _humo.Emitting = _humoChoque.Emitting = _sueloArde.Emitting = true;
	}

	protected override void Cargar(float t01)
	{
		_luzBoca.Energia = 1.5f * C.K * t01;
		ChorroHasta(0f, 0f);
	}

	protected override void Viajar(float t01)
	{
		ChorroHasta(t01, 0f);
		_luzBoca.Energia = 2f * C.K;
		_luzChorro.Energia = 2.5f * C.K * t01;
		_luzChorro.Colocar(C.Origen + C.Dir * C.Alcance * t01 * 0.5f + Vector3.Up * 0.4f);
	}

	protected override void Sostener(float t01)
	{
		ChorroHasta(1f, 0f);
		_luzBoca.Energia = 2f * C.K;
		_luzChorro.Energia = 2.5f * C.K;
		_luzChoque.Energia = 3f * C.K;
	}

	protected override void Disipar(float t01)
	{
		float T = t01 * F.Disipar;
		float cola = Fx.Clamp01(T / _llegada);
		ChorroHasta(1f, cola);
		_luzBoca.Energia = 0f;
		_luzChorro.Energia = 2.5f * C.K * (1f - cola);
		_luzChorro.Colocar(C.Origen + C.Dir * C.Alcance * (0.5f + 0.5f * cola) + Vector3.Up * 0.4f);
		float ardiendo = 1f - Fx.Clamp01((T - _llegada) / ArdeSuelo);
		_luzChoque.Energia = (cola < 1f ? 3f : 1.5f * ardiendo) * C.K;
		if (cola >= 1f)
		{
			_abanico.Emitting = _chispas.Emitting = _resplandor.Emitting = _rodantes.Emitting = false;
			_humo.Emitting = false;
		}
		if (ardiendo <= 0.3f) _sueloArde.Emitting = _humoChoque.Emitting = false;
	}

	protected override void CadaFotograma(float T)
	{
		// la quemadura se extiende tras el impacto y sus venas se enfrían despacio
		float desdeChoque = T - F.Carga - F.Viaje;
		if (desdeChoque < 0f) return;
		_marca.SetShaderParameter("frente", Fx.Suave(Fx.Clamp01(desdeChoque / 0.6f)));
		_marca.SetShaderParameter("energia", C.K * (0.35f + 0.65f * Mathf.Exp(-Mathf.Max(0f, T - (F.Total - F.Disipar)) / 0.8f)));
		_marca.SetShaderParameter("opacidad", 0.9f);
	}

	private void ChorroHasta(float progreso, float cola)
	{
		_matCuerpo.SetShaderParameter("progreso", progreso);
		_matNucleo.SetShaderParameter("progreso", progreso);
		_matCuerpo.SetShaderParameter("cola", cola);
		_matNucleo.SetShaderParameter("cola", cola);
	}
}
