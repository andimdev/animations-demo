using System.Collections.Generic;
using Godot;

namespace Animaciones.Ataques.Electrico;

/// <summary>
/// Impactrueno (referencias: los arcos de Ball Lightning y el canal de Thunderstrike).
///   Carga    : el cuerpo del lanzador se carga: arcos que reptan por su superficie, chispas que
///              saltan, motas que se juntan, un aura amarilla y luz que parpadea cada vez más.
///   Viaje    : la descarga sale con violencia: varios rayos se abren paso hasta el rival.
///   Sostener : los rayos crepitan (cambian de forma sin parar) y golpean el cuerpo del rival, que
///              queda envuelto en arcos, chispas y un resplandor.
///   Disipar  : toda la carga busca la tierra: baja del rival al suelo, repta por el terreno, las
///              chispas se dispersan y queda una quemadura de Lichtenberg (pieza TomaDeTierra).
///   Residuo  : un poco de humo y la quemadura que se apaga.
/// </summary>
[Ataque("impactrueno", TipoElemental.Electrico, Nombre = "Impactrueno")]
public partial class Impactrueno : AtaqueEnFases
{
	const float Cargar_ = 1.0f;
	const float Salida = 0.1f;
	const float Golpea = 0.85f;
	const float Tierra = 1.4f;
	static readonly Color ColNucleo = new(1f, 0.97f, 0.82f);
	static readonly Color ColHalo = new(1f, 0.78f, 0.18f);

	private Vector3 _centroL, _centroO;
	private float _radioL, _altoL, _radioO, _altoO;
	private readonly List<RayoElectrico> _rayos = new(), _arcosL = new(), _arcosO = new();
	private readonly List<(Vector3 a, Vector3 b)> _extremos = new();
	private GpuParticles3D _motas, _saltan, _aura, _chispasO, _resplandor, _humo;
	private LuzParpadeante _luzL, _luzO;
	private TomaDeTierra _tierra;

	protected override Vector3 CalcularChoque(Vector3 origen, Vector3 destino, Vector3 dir, float dist) => destino;

	protected override Fases Configurar()
	{
		float s = C.S, k = C.K;
		_radioL = RadioLanzador;
		_centroL = C.Origen - C.Dir * (RadioLanzador + 0.15f);
		_altoL = Mathf.Max(0.3f, _centroL.Y - C.Suelo);
		_radioO = RadioObjetivo;
		_centroO = C.Destino;
		_altoO = Mathf.Max(0.3f, _centroO.Y - C.Suelo);
		Capas.ColisionSuelo(this, C.Suelo, (C.Origen + C.Destino) * 0.5f);

		// --- carga en el cuerpo del lanzador -----------------------------------------------------
		var cuerpo = Ancla("CuerpoLanzador", _centroL, false);
		for (int i = 0; i < 6; i++)
			_arcosL.Add(Arco("ArcoCuerpo" + i, 1, 2, 0.25f));
		var pmM = Capas.Esfera(_radioL * 2.2f * s, 0f, 0f, superficie: true);
		pmM.RadialAccelMin = -16f; pmM.RadialAccelMax = -10f;
		pmM.DampingMin = 2f; pmM.DampingMax = 3f;
		pmM.ScaleMin = 0.6f; pmM.ScaleMax = 1.2f;
		_motas = Emisor(cuerpo, "Motas", (int)(70 * k), 0.4f, pmM, Capas.Brillo(ColHalo, 6f * k, centelleo: 0.6f), 0.06f);
		var pmS = Capas.Esfera(_radioL * 1.02f, 1.5f, 4f, superficie: true);
		pmS.Gravity = new Vector3(0, -4f, 0);
		pmS.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
		_saltan = Emisor(cuerpo, "Saltan", (int)(50 * k), 0.22f, pmS, Capas.Brillo(ColNucleo, 7f * k, alinear: true, estirar: 4f), 0.03f);
		var pmA = Capas.Esfera(0.05f);
		pmA.ScaleMin = _radioL * 3.2f; pmA.ScaleMax = _radioL * 3.8f;
		pmA.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.3f, new Color(1, 1, 1, 1)), (1f, new Color(1, 1, 1, 0)));
		_aura = Emisor(cuerpo, "Aura", 6, 0.3f, pmA, Capas.Brillo(ColHalo, 0.18f * k, nucleo: 0.03f), 1f);

		// --- rayos hacia el rival -------------------------------------------------------------
		int n = Mathf.Clamp(3 + Mathf.RoundToInt(2f * (k - 1f)), 3, 5);
		for (int i = 0; i < n; i++)
		{
			var r = new RayoElectrico(this, "Rayo" + i, C.Origen, C.Destino, Semilla(), Semilla(), 3, 4, 0.11f);
			_rayos.Add(r);
			_extremos.Add((PuntoCuerpo(_centroL, _radioL, _altoL, C.Dir, 1.05f), PuntoCuerpo(_centroO, _radioO, _altoO, -C.Dir, 1.02f)));
		}

		// --- el rival envuelto ----------------------------------------------------------------
		for (int i = 0; i < 6; i++)
			_arcosO.Add(Arco("ArcoRival" + i, 1, 2, 0.25f));
		var rival = Ancla("CuerpoRival", _centroO, false);
		var pmC = Capas.Rebotar(Capas.Esfera(_radioO * 1.02f, 2f, 6f, superficie: true), 0.4f, 0.3f);
		pmC.Gravity = new Vector3(0, -9.8f, 0);
		pmC.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
		pmC.ColorRamp = Fx.Gradiente((0f, Colors.White), (0.5f, ColHalo), (1f, new Color(1f, 0.5f, 0.1f)));
		_chispasO = Emisor(rival, "Chispas", (int)(110 * k * s), 0.8f, pmC, Capas.Brillo(ColNucleo, 9f * k, alinear: true, estirar: 5f), 0.035f);
		_chispasO.CollisionBaseSize = 0.02f;
		var pmR = Capas.Esfera(0.05f);
		pmR.ScaleMin = _radioO * 3.4f * s; pmR.ScaleMax = _radioO * 4f * s;
		pmR.ColorRamp = pmA.ColorRamp;
		_resplandor = Emisor(rival, "Resplandor", 6, 0.2f, pmR, Capas.Brillo(ColHalo, 0.25f * k, nucleo: 0.03f), 1f);
		var pmH = Capas.Esfera(_radioO * 0.8f, 0.2f, 0.6f);
		pmH.Gravity = new Vector3(0, 1.2f, 0);
		pmH.ScaleMin = 0.7f * s; pmH.ScaleMax = 1.3f * s;
		pmH.ScaleCurve = Fx.Curva((0f, 0.4f), (1f, 1f));
		pmH.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.25f, new Color(1, 1, 1, 1)), (1f, new Color(1, 1, 1, 0)));
		_humo = Emisor(rival, "Humo", (int)(22 * k), 1.6f, pmH,
			Capas.Humo(new Color(0.34f, 0.34f, 0.36f), new Color(0.14f, 0.14f, 0.15f), 0.3f), 1.2f);

		// --- la carga busca la tierra ----------------------------------------------------------
		_tierra = new TomaDeTierra(this, Rng, _centroO, _radioO, C.Suelo, s, k, ColNucleo, ColHalo,
			bajan: 4 + Mathf.RoundToInt(k), reptan: 6 + Mathf.RoundToInt(2f * k), alcance: 2.6f) { Duracion = Tierra };

		_luzL = LuzViva(_centroL + Vector3.Up * 0.3f, ColHalo, 5f * s, 0.6f);
		_luzO = LuzViva(_centroO - C.Dir * (_radioO + 0.5f) + Vector3.Up * 0.3f, ColHalo, 7f * s, 0.6f);

		return new Fases { Carga = Cargar_, Viaje = Salida, Sostener = Golpea, Disipar = Tierra, Residuo = 0.8f };
	}

	private int Semilla() => Rng.RandiRange(1, 1 << 23);

	private RayoElectrico Arco(string nombre, int ramas, int subramas, float irregularidad)
	{
		var r = new RayoElectrico(this, nombre, Vector3.Zero, Vector3.Zero, Semilla(), Semilla(), ramas, subramas, irregularidad);
		r.Ambos("revelado", 1f);
		r.Ambos("trazo", 1f);
		r.Ambos("nivel_ramas", 0.7f);
		return r;
	}

	/// <summary>Un punto sobre el cuerpo (elipsoide), del lado que mira hacia "hacia".</summary>
	private Vector3 PuntoCuerpo(Vector3 centro, float radio, float alto, Vector3 hacia, float fuera)
	{
		var h = new Vector3(hacia.X, 0f, hacia.Z).Normalized();
		float ang = Rng.RandfRange(-1.3f, 1.3f);
		var lado = h.Rotated(Vector3.Up, ang);
		float y = Rng.RandfRange(-0.7f, 0.75f);
		float r = radio * Mathf.Sqrt(Mathf.Max(0.15f, 1f - y * y)) * fuera;
		return centro + lado * r + Vector3.Up * y * alto * 0.9f;
	}

	/// <summary>Reubica un arco corto que repta por la superficie de un cuerpo.</summary>
	private void ArcoEnCuerpo(RayoElectrico r, Vector3 centro, float radio, float alto)
	{
		float ang = Rng.RandfRange(0f, Mathf.Tau);
		float y = Rng.RandfRange(-0.7f, 0.7f);
		float ang2 = ang + Rng.RandfRange(0.5f, 1.1f) * (Rng.Randf() < 0.5f ? -1f : 1f);
		float y2 = Mathf.Clamp(y + Rng.RandfRange(-0.5f, 0.5f), -0.85f, 0.85f);
		Vector3 P(float a, float yy) => centro + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radio * Mathf.Sqrt(Mathf.Max(0.2f, 1f - yy * yy)) * 1.12f + Vector3.Up * yy * alto;
		r.Ambos("punto_a", P(ang, y));
		r.Ambos("punto_b", P(ang2, y2));
		r.Ambos("semilla", Semilla());
		r.Ambos("semilla_ramas", Semilla());
	}

	private void Crepitar(List<RayoElectrico> arcos, Vector3 centro, float radio, float alto, float nivel, float prob)
	{
		foreach (var a in arcos)
		{
			if (nivel <= 0f) { a.Visible = false; continue; }
			if (!a.Visible || Rng.Randf() < 0.3f) ArcoEnCuerpo(a, centro, radio, alto);
			bool on = Rng.Randf() < prob;
			a.Estado(on ? 8f * C.K * nivel : 0f, 0.02f * C.S, 0.2f * C.S, ColNucleo, ColHalo);
		}
	}

	protected override void AlCambiarFase(Fase f)
	{
		switch (f)
		{
			case Fase.Carga:
				_motas.Emitting = _saltan.Emitting = _aura.Emitting = true;
				break;
			case Fase.Viaje:
				_motas.Emitting = false;
				EmitSignal(SignalName.Sacudida, 0.12f * C.K, 0.2f / C.V);
				break;
			case Fase.Disipar:
				_saltan.Emitting = _aura.Emitting = false;
				_chispasO.Emitting = _resplandor.Emitting = false;
				break;
		}
	}

	protected override void Cargar(float t01)
	{
		float nivel = t01 * t01;
		Crepitar(_arcosL, _centroL, _radioL, _altoL * 0.85f, 0.3f + 0.7f * nivel, 0.2f + 0.6f * nivel);
		_luzL.Energia = (0.5f + 3.5f * nivel) * C.K * (Rng.Randf() < 0.3f ? 1.6f : 1f);
		foreach (var r in _rayos) r.Visible = false;
	}

	protected override void Viajar(float t01)
	{
		Crepitar(_arcosL, _centroL, _radioL, _altoL * 0.85f, 1f, 0.8f);
		_luzL.Energia = 5f * C.K;
		Rayos(t01, 1.2f);
	}

	protected override void AlImpactar()
	{
		_chispasO.Emitting = _resplandor.Emitting = _humo.Emitting = true;
		EmitSignal(SignalName.Sacudida, 0.3f * C.K * Mathf.Sqrt(C.S), Golpea / C.V);
		EmitSignal(SignalName.Destello, 0.35f * Mathf.Min(C.K, 1.5f));
	}

	protected override void Sostener(float t01)
	{
		float nivel = 1f - 0.35f * t01;
		Crepitar(_arcosL, _centroL, _radioL, _altoL * 0.85f, nivel, 0.6f);
		Crepitar(_arcosO, _centroO, _radioO, _altoO * 0.85f, 1f, 0.75f);
		_luzL.Energia = 4f * C.K * nivel;
		_luzO.Energia = 4f * C.K * (0.7f + 0.3f * Rng.Randf());
		Rayos(1f, nivel);
		// la descarga empieza a buscar tierra antes de acabar
		if (t01 > 0.7f) _tierra.Disparar(F.Carga + F.Viaje + t01 * F.Sostener);
	}

	protected override void Disipar(float t01)
	{
		float apaga = 1f - Fx.Clamp01(t01 / 0.15f);
		foreach (var r in _rayos)
		{
			if (apaga <= 0f) { r.Visible = false; continue; }
			r.Ambos("residual", 1f - apaga);
			r.Estado(2f * C.K * apaga, 0.018f * C.S, 0.16f * C.S, ColNucleo, ColHalo, 0.18f);
		}
		float queda = 1f - Fx.Clamp01(t01 / 0.5f);
		Crepitar(_arcosL, _centroL, _radioL, _altoL * 0.85f, queda * 0.6f, 0.4f * queda);
		Crepitar(_arcosO, _centroO, _radioO, _altoO * 0.85f, queda, 0.6f * queda);
		_luzL.Energia = 2f * C.K * queda;
		_luzO.Energia = 4f * C.K * (1f - t01) * (0.5f + 0.5f * Rng.Randf());
		if (t01 > 0.6f) _humo.Emitting = false;
	}

	protected override void CadaFotograma(float T)
	{
		_tierra.Actualizar(T, F.Total + F.Residuo);
	}

	/// <summary>Los rayos del lanzador al rival: se abren paso (revelado) y crepitan.</summary>
	private void Rayos(float revelado, float nivel)
	{
		float k = C.K, s = C.S;
		for (int i = 0; i < _rayos.Count; i++)
		{
			var r = _rayos[i];
			if (Rng.Randf() < 0.35f)
			{
				var (a, b) = _extremos[i];
				if (Rng.Randf() < 0.3f)
				{
					a = PuntoCuerpo(_centroL, _radioL, _altoL, C.Dir, 1.05f);
					b = PuntoCuerpo(_centroO, _radioO, _altoO, -C.Dir, 1.02f);
					_extremos[i] = (a, b);
				}
				r.Ambos("punto_a", a);
				r.Ambos("punto_b", b);
				r.Ambos("semilla", Semilla());
				r.Ambos("semilla_ramas", Semilla());
			}
			r.Ambos("revelado", revelado);
			r.Ambos("trazo", 1f);
			r.Ambos("nivel_ramas", 0.25f + 0.25f * Rng.Randf());
			r.Ambos("residual", 0f);
			bool on = revelado < 1f || Rng.Randf() < 0.82f;
			float e = on ? (2f + 1.2f * Rng.Randf()) * k * nivel : 0f;
			r.Estado(e, (0.018f + 0.01f * Rng.Randf()) * s, 0.16f * s, ColNucleo, ColHalo, 0.18f);
		}
	}
}
