using System.Collections.Generic;
using Godot;

namespace Animaciones.Ataques.Electrico;

/// <summary>
/// Pieza obligatoria de todo ataque eléctrico: la electricidad siempre busca la tierra.
/// Desde el cuerpo golpeado bajan arcos al suelo, otros reptan por el terreno hacia fuera,
/// las chispas se dispersan por el suelo y queda una quemadura de Lichtenberg con venas que se enfrían.
/// Uso: créala en Configurar(), llama a Disparar(T) cuando la descarga llegue al cuerpo y a
/// Actualizar(T) en cada fotograma. Necesita Capas.ColisionSuelo en el efecto para que las chispas reboten.
/// </summary>
public class TomaDeTierra
{
	public float Duracion = 1.4f;
	public Color ColorNucleo = new(0.84f, 0.9f, 1f);
	public Color ColorHalo = new(0.36f, 0.47f, 1f);

	private readonly EfectoAtaque _fx;
	private readonly RandomNumberGenerator _rng;
	private readonly Vector3 _base, _centro;
	private readonly float _radio, _alto, _s, _k, _alcance;
	private readonly List<RayoElectrico> _bajan = new(), _reptan = new();
	private readonly GpuParticles3D _chispas;
	private readonly ShaderMaterial _marca;
	private float _inicio = -1f;

	/// <param name="centroCuerpo">Centro del cuerpo por el que pasa la descarga.</param>
	/// <param name="suelo">Altura del suelo.</param>
	/// <param name="alcance">Hasta dónde reptan los arcos por el terreno (m, antes del tamaño).</param>
	/// <param name="conMarca">false si el ataque ya deja su propia quemadura.</param>
	public TomaDeTierra(EfectoAtaque fx, RandomNumberGenerator rng, Vector3 centroCuerpo, float radioCuerpo, float suelo,
		float s, float k, Color nucleo, Color halo, int bajan = 4, int reptan = 7, float alcance = 3.2f, bool conMarca = true)
	{
		_fx = fx; _rng = rng; _s = s; _k = k;
		ColorNucleo = nucleo; ColorHalo = halo;
		_centro = centroCuerpo;
		_base = new Vector3(centroCuerpo.X, suelo, centroCuerpo.Z);
		_radio = radioCuerpo;
		_alto = Mathf.Max(0.2f, centroCuerpo.Y - suelo);
		_alcance = alcance * s;
		for (int i = 0; i < bajan; i++)
		{
			var r = new RayoElectrico(fx, "Tierra" + i, _centro, _base, Semilla(), Semilla(), 2, 3, 0.16f);
			r.Ambos("suelo_min", suelo + 0.02f);
			r.Ambos("nivel_ramas", 0.6f);
			_bajan.Add(r);
		}
		for (int i = 0; i < reptan; i++)
		{
			var r = new RayoElectrico(fx, "Repta" + i, _base, _base, Semilla(), Semilla(), 2, 2, 0.2f);
			r.Ambos("suelo_min", suelo + 0.03f);
			r.Ambos("nivel_ramas", 0.8f);
			_reptan.Add(r);
		}
		foreach (var r in _bajan) { r.Ambos("revelado", 1f); r.Ambos("trazo", 1f); }
		foreach (var r in _reptan) { r.Ambos("revelado", 1f); r.Ambos("trazo", 1f); }

		var ancla = new Node3D { Name = "TomaDeTierra" };
		fx.AddChild(ancla);
		ancla.GlobalPosition = _base + Vector3.Up * 0.1f;
		var pm = Capas.Rebotar(Capas.Cono(_radio * 0.9f, 84f, 3f, 8f), 0.5f, 0.2f);
		pm.Gravity = new Vector3(0, -9.8f, 0);
		pm.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
		pm.ColorRamp = Fx.Gradiente((0f, new Color(1f, 1f, 1f)), (0.5f, halo.Lightened(0.3f)), (1f, halo));
		_chispas = fx.Emisor(ancla, "ChispasTierra", (int)(160 * k * s), 1.1f, pm,
			Capas.Brillo(nucleo, 8f * k, alinear: true, estirar: 5f), 0.035f);
		_chispas.CollisionBaseSize = 0.02f;

		if (!conMarca) return;
		float rq = (_radio + 1.4f) * s;
		_marca = Capas.MarcaSuelo(fx, _base + Vector3.Up * 0.013f, new Vector2(rq * 2f, rq * 2f), Vector3.Forward, 1,
			new Color(0.03f, 0.03f, 0.035f), Colors.Black, halo, rng.RandfRange(0f, 100f));
		_marca.SetShaderParameter("frente", 0f);
		_marca.SetShaderParameter("opacidad", 0f);
	}

	private int Semilla() => _rng.RandiRange(1, 1 << 23);

	public bool Activa(float T) => _inicio >= 0f && T >= _inicio && T < _inicio + Duracion;

	/// <summary>La descarga llega al cuerpo: empieza a buscar tierra.</summary>
	public void Disparar(float T)
	{
		if (_inicio >= 0f) return;
		_inicio = T;
		_chispas.Emitting = true;
	}

	/// <param name="finVisible">Momento en que la quemadura debe haber desaparecido (fin del ataque).</param>
	public void Actualizar(float T, float finVisible)
	{
		if (_inicio < 0f || T < _inicio) return;
		float u = (T - _inicio) / Duracion;
		float fade = 1f - Fx.Clamp01(u);
		if (u > 0.55f) _chispas.Emitting = false;

		// arcos que bajan del cuerpo al suelo (sobre todo al principio)
		float fBajan = Fx.Clamp01(1f - u * 1.6f);
		foreach (var r in _bajan)
		{
			if (fBajan <= 0f) { r.Visible = false; continue; }
			if (!r.Visible || _rng.Randf() < 0.3f)
			{
				float ang = _rng.RandfRange(0f, Mathf.Tau);
				var lado = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
				var desde = _centro + lado * _radio * 1.05f + Vector3.Down * _alto * _rng.RandfRange(0.1f, 0.6f);
				var hasta = _base + lado * (_radio + _rng.RandfRange(0.2f, 0.9f) * _s) + Vector3.Up * 0.03f;
				r.Ambos("punto_a", desde);
				r.Ambos("punto_b", hasta);
				r.Ambos("semilla", Semilla());
				r.Ambos("semilla_ramas", Semilla());
			}
			bool on = _rng.Randf() < 0.45f * fBajan + 0.3f;
			r.Estado(on ? 11f * _k * fBajan : 0f, 0.03f * _s, 0.3f * _s, ColorNucleo, ColorHalo);
		}

		// arcos que reptan por el terreno hacia fuera
		foreach (var r in _reptan)
		{
			if (fade <= 0f) { r.Visible = false; continue; }
			if (!r.Visible || _rng.Randf() < 0.25f)
			{
				float ang = _rng.RandfRange(0f, Mathf.Tau);
				float lejos = _rng.RandfRange(0.45f, 1f) * _alcance * (0.6f + 0.4f * Fx.Clamp01(u * 3f));
				var desde = _base + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * _radio * _rng.RandfRange(0.7f, 1.1f) + Vector3.Up * 0.05f;
				float ang2 = ang + _rng.RandfRange(-0.4f, 0.4f);
				var hasta = _base + new Vector3(Mathf.Cos(ang2), 0f, Mathf.Sin(ang2)) * (_radio + lejos) + Vector3.Up * 0.04f;
				r.Ambos("punto_a", desde);
				r.Ambos("punto_b", hasta);
				r.Ambos("semilla", Semilla());
				r.Ambos("semilla_ramas", Semilla());
			}
			bool on = _rng.Randf() < 0.4f * fade + 0.2f;
			r.Estado(on ? 8f * _k * fade : 0f, 0.022f * _s, 0.22f * _s, ColorNucleo, ColorHalo);
		}

		if (_marca == null) return;
		// quemadura: se extiende, sus venas brillan y se enfrían; se borra al final del ataque
		float desdeIni = T - _inicio;
		_marca.SetShaderParameter("frente", Mathf.Lerp(0.25f, 1f, Fx.Suave(Fx.Clamp01(desdeIni / 0.5f))));
		_marca.SetShaderParameter("energia", 1.4f * _k * Mathf.Exp(-desdeIni / 0.7f));
		_marca.SetShaderParameter("opacidad", 1f - Fx.Clamp01((T - (finVisible - 0.6f)) / 0.6f));
	}
}
