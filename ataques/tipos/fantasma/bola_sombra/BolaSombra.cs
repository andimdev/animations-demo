using System.Collections.Generic;
using Godot;
using Animaciones.Ataques.Electrico;

namespace Animaciones.Ataques.Fantasma;

/// <summary>
/// Bola Sombra (referencias: el orbe y el colapso de Singularity/Portal de Ultra Elements).
///   Carga    : frente al lanzador se forma una bola enorme de tiniebla que se arremolina; jirones
///              oscuros y motas violetas caen en ella, tiene un aura morada y la rodean rayos violáceos.
///   Viaje    : sale disparada a altísima velocidad dejando una estela de jirones y chispas.
///   Sostener : revienta contra el rival con violencia (fogonazo violeta, onda, jirones despedidos) y lo
///              sumerge en una esfera de tiniebla que hierve, con arcos violetas por su superficie.
///   Disipar  : la esfera se rompe en jirones y estalla en partículas oscuras que se desvanecen.
/// </summary>
[Ataque("bola_sombra", TipoElemental.Fantasma, Nombre = "Bola Sombra")]
public partial class BolaSombra : AtaqueEnFases
{
	const string Comun = "res://ataques/tipos/fantasma/comun/";
	const float Formar = 1.3f;
	const float VelBola = 30f;
	const float Sumergido = 1.1f;
	const float Estallar = 0.9f;
	static readonly Color Violeta = new(0.62f, 0.25f, 1f);
	static readonly Color VioletaClaro = new(0.85f, 0.65f, 1f);

	private MeshInstance3D _bola, _aura, _esfera, _auraEsfera;
	private ShaderMaterial _matBola, _matAura, _matEsfera, _matAuraEsfera;
	private Node3D _anclaBola;
	private readonly List<RayoElectrico> _rayosBola = new(), _rayosEsfera = new();
	private GpuParticles3D _jironesEntran, _motas, _estela, _chispasEstela;
	private GpuParticles3D _fogonazo, _onda, _despedidos, _chispas, _estallido, _trozos, _flotan;
	private LuzParpadeante _luzBola, _luzGolpe;
	private Vector3 _inicio;
	private float _radio, _radioEsfera;

	protected override Vector3 CalcularChoque(Vector3 origen, Vector3 destino, Vector3 dir, float dist)
		=> destino - dir * (RadioObjetivo + 0.1f);

	protected override Fases Configurar()
	{
		float s = C.S, k = C.K;
		_radio = 0.68f * s;
		_radioEsfera = RadioObjetivo * 1.5f + 0.35f * s;
		_inicio = C.Origen + C.Dir * (_radio + 0.15f);
		Capas.ColisionSuelo(this, C.Suelo, (C.Origen + C.Destino) * 0.5f);
		var oscuro = Capas.Humo(new Color(0.2f, 0.08f, 0.28f), new Color(0.03f, 0.01f, 0.05f), 0.75f);

		// --- la bola ---------------------------------------------------------------------------
		_anclaBola = Ancla("Bola", _inicio);
		(_bola, _matBola) = Esfera(Comun + "tiniebla", _anclaBola);
		_matBola.SetShaderParameter("hervor", 0.22f);
		(_aura, _matAura) = Esfera(Comun + "aura_sombra", _anclaBola);
		_matAura.SetShaderParameter("energia", 0.55f * k);
		_bola.SortingOffset = 1f;   // la tiniebla tapa la mitad trasera del aura: núcleo negro, borde violeta
		_matAura.SetShaderParameter("color", Violeta);
		for (int i = 0; i < 5; i++) _rayosBola.Add(Arco("RayoBola" + i));

		var pmJ = Capas.Esfera(_radio * 3.2f, 0f, 0f, superficie: true);
		pmJ.RadialAccelMin = -9f; pmJ.RadialAccelMax = -6f;
		pmJ.DampingMin = 1.5f; pmJ.DampingMax = 2.5f;
		pmJ.ScaleMin = 0.5f * s; pmJ.ScaleMax = 0.9f * s;
		pmJ.ScaleCurve = Fx.Curva((0f, 1f), (1f, 0.3f));
		pmJ.AngularVelocityMin = -90f; pmJ.AngularVelocityMax = 90f;
		pmJ.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.3f, new Color(1, 1, 1, 1)), (1f, new Color(1, 1, 1, 0.6f)));
		_jironesEntran = Emisor(_anclaBola, "JironesEntran", (int)(45 * k), 0.7f, pmJ, oscuro, 1f);
		var pmM = Capas.Esfera(_radio * 2.6f, 0f, 0f, superficie: true);
		pmM.RadialAccelMin = -14f; pmM.RadialAccelMax = -9f;
		pmM.DampingMin = 2f; pmM.DampingMax = 3f;
		pmM.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
		_motas = Emisor(_anclaBola, "Motas", (int)(50 * k), 0.45f, pmM, Capas.Brillo(Violeta, 5f * k, alinear: true, estirar: 3f), 0.045f);

		var pmE = Capas.Esfera(_radio * 0.8f, 0.2f, 0.8f);
		pmE.ScaleMin = 0.6f * s; pmE.ScaleMax = 1f * s;
		pmE.ScaleCurve = Fx.Curva((0f, 1f), (1f, 0.4f));
		pmE.AngularVelocityMin = -60f; pmE.AngularVelocityMax = 60f;
		pmE.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0.9f)), (1f, new Color(1, 1, 1, 0)));
		pmE.TurbulenceEnabled = true;
		pmE.TurbulenceInfluenceMin = 0.05f; pmE.TurbulenceInfluenceMax = 0.1f;
		_estela = Emisor(_anclaBola, "Estela", (int)(160 * s), 0.6f, pmE, oscuro, 1f);
		_estela.FixedFps = 0;
		var pmC = Capas.Esfera(_radio, 0.5f, 2f, superficie: true);
		pmC.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
		_chispasEstela = Emisor(_anclaBola, "ChispasEstela", (int)(60 * k), 0.35f, pmC, Capas.Brillo(VioletaClaro, 5f * k, alinear: true, estirar: 4f), 0.035f);
		_chispasEstela.FixedFps = 0;

		// --- el golpe y la esfera de tiniebla --------------------------------------------------
		var golpe = Ancla("Golpe", C.Choque);
		golpe.GlobalTransform = new Transform3D(BaseConY(-C.Dir), C.Choque);
		var pmF = Capas.Esfera(0.05f);
		pmF.ScaleMin = 2f * s; pmF.ScaleMax = 2.5f * s;
		pmF.ScaleCurve = Fx.Curva((0f, 0.3f), (1f, 1f));
		pmF.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 1)), (1f, new Color(1, 1, 1, 0)));
		_fogonazo = Capas.Rafaga(Emisor(golpe, "Fogonazo", 3, 0.22f, pmF, Capas.Brillo(Violeta, 0.35f * k, nucleo: 0.05f), 1f), 1f);
		var pmO = Capas.Esfera(0.05f);
		pmO.ScaleMin = 4f * s; pmO.ScaleMax = 4f * s;
		pmO.ScaleCurve = Fx.Curva((0f, 0.15f), (1f, 1f));
		pmO.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 1)), (1f, new Color(1, 1, 1, 0)));
		_onda = Capas.Rafaga(Emisor(golpe, "Onda", 2, 0.35f, pmO, Capas.Distorsion(0.04f * k), 1f), 1f);
		_onda.SortingOffset = -100f;
		var pmD = Capas.Cono(0.2f, 80f, 6f, 11f);
		pmD.DampingMin = 6f; pmD.DampingMax = 9f;
		pmD.ScaleMin = 0.7f * s; pmD.ScaleMax = 1.2f * s;
		pmD.ScaleCurve = Fx.Curva((0f, 0.4f), (1f, 1.2f));
		pmD.AngularVelocityMin = -120f; pmD.AngularVelocityMax = 120f;
		pmD.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 1)), (1f, new Color(1, 1, 1, 0)));
		_despedidos = Capas.Rafaga(Emisor(golpe, "Despedidos", (int)(40 * k), 0.9f, pmD, oscuro, 1f), 1f);
		var pmCh = Capas.Rebotar(Capas.Cono(0.15f, 85f, 4f, 10f), 0.4f, 0.3f);
		pmCh.Gravity = new Vector3(0, -7f, 0);
		pmCh.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
		pmCh.ColorRamp = Fx.Gradiente((0f, Colors.White), (0.4f, VioletaClaro), (1f, Violeta));
		_chispas = Capas.Rafaga(Emisor(golpe, "Chispas", (int)(90 * k), 0.9f, pmCh, Capas.Brillo(VioletaClaro, 7f * k, alinear: true, estirar: 5f), 0.035f), 0.95f);
		_chispas.CollisionBaseSize = 0.02f;

		var centro = Ancla("Tiniebla", C.Destino, false);
		(_esfera, _matEsfera) = Esfera(Comun + "tiniebla", centro);
		_matEsfera.SetShaderParameter("hervor", 0.3f);
		_matEsfera.SetShaderParameter("opacidad", 0.98f);
		_matEsfera.SetShaderParameter("giro", 0.35f);
		(_auraEsfera, _matAuraEsfera) = Esfera(Comun + "aura_sombra", centro);
		_matAuraEsfera.SetShaderParameter("energia", 0.5f * k);
		_esfera.SortingOffset = 1f;
		_matAuraEsfera.SetShaderParameter("color", Violeta);
		_esfera.Visible = _auraEsfera.Visible = false;
		for (int i = 0; i < 6; i++) _rayosEsfera.Add(Arco("RayoEsfera" + i));

		// estallido final en partículas oscuras
		var pmX = Capas.Esfera(_radioEsfera * 0.8f, 3f, 7f);
		pmX.DampingMin = 3f; pmX.DampingMax = 5f;
		pmX.Gravity = new Vector3(0, 0.8f, 0);
		pmX.ScaleMin = 0.7f * s; pmX.ScaleMax = 1.3f * s;
		pmX.ScaleCurve = Fx.Curva((0f, 0.6f), (1f, 1.4f));
		pmX.AngularVelocityMin = -100f; pmX.AngularVelocityMax = 100f;
		pmX.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 1)), (0.6f, new Color(1, 1, 1, 0.6f)), (1f, new Color(1, 1, 1, 0)));
		pmX.TurbulenceEnabled = true;
		pmX.TurbulenceNoiseStrength = 2f;
		pmX.TurbulenceInfluenceMin = 0.05f; pmX.TurbulenceInfluenceMax = 0.12f;
		_estallido = Capas.Rafaga(Emisor(centro, "Estallido", (int)(70 * s * (0.8f + 0.2f * k)), 1.5f, pmX, oscuro, 1.1f), 0.9f);
		var pmT = Capas.Rebotar(Capas.Esfera(_radioEsfera * 0.7f, 4f, 9f), 0.3f, 0.5f);
		pmT.Gravity = new Vector3(0, -6f, 0);
		pmT.AngularVelocityMin = -500f; pmT.AngularVelocityMax = 500f;
		pmT.ScaleMin = 0.6f; pmT.ScaleMax = 1.2f;
		var matTrozo = Capas.Humo(new Color(0.12f, 0.05f, 0.16f), new Color(0.02f, 0.01f, 0.03f), 1f);
		matTrozo.SetShaderParameter("erosion", 0.2f);
		matTrozo.SetShaderParameter("escala_ruido", 4f);
		_trozos = Capas.Rafaga(Emisor(centro, "Trozos", (int)(60 * k), 1.3f, pmT, matTrozo, 0.14f), 0.95f);
		_trozos.CollisionBaseSize = 0.04f;
		var pmFl = Capas.Esfera(_radioEsfera, 0.3f, 1.2f);
		pmFl.Gravity = new Vector3(0, 0.7f, 0);
		pmFl.DampingMin = 1f; pmFl.DampingMax = 1.5f;
		pmFl.TurbulenceEnabled = true;
		pmFl.TurbulenceNoiseStrength = 3f;
		pmFl.TurbulenceInfluenceMin = 0.1f; pmFl.TurbulenceInfluenceMax = 0.2f;
		pmFl.ColorRamp = Fx.Gradiente((0f, VioletaClaro), (0.7f, Violeta), (1f, new Color(0.3f, 0.05f, 0.5f, 0f)));
		_flotan = Capas.Rafaga(Emisor(centro, "Flotan", (int)(50 * k), 1.8f, pmFl, Capas.Brillo(Violeta, 4f * k, centelleo: 0.6f), 0.05f), 0.8f);

		_luzBola = LuzViva(_inicio, Violeta, 5f * s, 0.4f);
		_luzGolpe = LuzViva(C.Choque + Vector3.Up * 0.3f, Violeta, 7f * s, 0.4f);

		return new Fases
		{
			Carga = Formar,
			Viaje = Mathf.Max(0.1f, _inicio.DistanceTo(C.Choque) / VelBola),
			Sostener = Sumergido,
			Disipar = Estallar,
			Residuo = 1.6f,
		};
	}

	private (MeshInstance3D, ShaderMaterial) Esfera(string shader, Node3D padre)
	{
		var m = Fx.Material(shader);
		m.SetShaderParameter("radio", 0.01f);
		m.SetShaderParameter("semilla", Rng.RandfRange(0f, 50f));
		var mi = new MeshInstance3D
		{
			Mesh = new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 40, Rings = 20 },
			MaterialOverride = m,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			ExtraCullMargin = 3f,
		};
		padre.AddChild(mi);
		return (mi, m);
	}

	private RayoElectrico Arco(string nombre)
	{
		var r = new RayoElectrico(this, nombre, Vector3.Zero, Vector3.Zero, Rng.RandiRange(1, 1 << 23), Rng.RandiRange(1, 1 << 23), 2, 3, 0.22f);
		r.Ambos("revelado", 1f);
		r.Ambos("trazo", 1f);
		r.Ambos("nivel_ramas", 0.7f);
		return r;
	}

	/// <summary>Arcos violetas que saltan desde la superficie de una esfera hacia fuera o por encima.</summary>
	private void Crepitar(List<RayoElectrico> rayos, Vector3 centro, float radio, float nivel, float alcance)
	{
		foreach (var r in rayos)
		{
			if (nivel <= 0f) { r.Visible = false; continue; }
			if (!r.Visible || Rng.Randf() < 0.35f)
			{
				var d1 = new Vector3(Rng.RandfRange(-1f, 1f), Rng.RandfRange(-1f, 1f), Rng.RandfRange(-1f, 1f)).Normalized();
				var d2 = (d1 + new Vector3(Rng.RandfRange(-1f, 1f), Rng.RandfRange(-1f, 1f), Rng.RandfRange(-1f, 1f)) * 0.7f).Normalized();
				r.Ambos("punto_a", centro + d1 * radio * 0.95f);
				r.Ambos("punto_b", centro + d2 * radio * (1f + alcance * Rng.RandfRange(0.4f, 1f)));
				r.Ambos("semilla", Rng.RandiRange(1, 1 << 23));
				r.Ambos("semilla_ramas", Rng.RandiRange(1, 1 << 23));
			}
			bool on = Rng.Randf() < 0.55f;
			r.Estado(on ? 2.2f * C.K * nivel : 0f, 0.016f * C.S, 0.09f * C.S, VioletaClaro, Violeta, 0.22f);
		}
	}

	protected override void AlCambiarFase(Fase f)
	{
		switch (f)
		{
			case Fase.Carga:
				_jironesEntran.Emitting = _motas.Emitting = true;
				break;
			case Fase.Viaje:
				_jironesEntran.Emitting = _motas.Emitting = false;
				_estela.Emitting = _chispasEstela.Emitting = true;
				EmitSignal(SignalName.Sacudida, 0.1f * C.K, 0.15f / C.V);
				break;
			case Fase.Disipar:
				_estallido.Emitting = _trozos.Emitting = _flotan.Emitting = true;
				EmitSignal(SignalName.Sacudida, 0.2f * C.K * Mathf.Sqrt(C.S), 0.3f / C.V);
				break;
		}
	}

	protected override void Cargar(float t01)
	{
		float r = _radio * Fx.Suave(Fx.Clamp01(t01 / 0.85f));
		_matBola.SetShaderParameter("radio", r);
		_matAura.SetShaderParameter("radio", r * 1.35f);
		Crepitar(_rayosBola, _anclaBola.GlobalPosition, r * 1.1f, Fx.Clamp01((t01 - 0.25f) / 0.5f), 0.9f);
		_luzBola.Energia = 3f * C.K * t01;
	}

	protected override void Viajar(float t01)
	{
		var pos = _inicio.Lerp(C.Choque, t01);
		_anclaBola.GlobalPosition = pos;
		_matBola.SetShaderParameter("radio", _radio);
		_matAura.SetShaderParameter("radio", _radio * 1.35f);
		Crepitar(_rayosBola, pos, _radio * 1.1f, 1f, 0.6f);
		_luzBola.Colocar(pos);
		_luzBola.Energia = 3f * C.K;
	}

	protected override void AlImpactar()
	{
		float k = C.K, s = C.S;
		_bola.Visible = _aura.Visible = false;
		_estela.Emitting = _chispasEstela.Emitting = false;
		Crepitar(_rayosBola, Vector3.Zero, 0f, 0f, 0f);
		_luzBola.Energia = 0f;
		_fogonazo.Emitting = _onda.Emitting = _despedidos.Emitting = _chispas.Emitting = true;
		_esfera.Visible = _auraEsfera.Visible = true;
		EmitSignal(SignalName.Sacudida, 0.4f * k * Mathf.Sqrt(s), 0.4f / C.V);
		EmitSignal(SignalName.Destello, 0.15f * Mathf.Min(k, 1.5f));
	}

	protected override void Sostener(float t01)
	{
		float t = t01 * F.Sostener;
		float crece = 1f - Mathf.Pow(1f - Fx.Clamp01(t / 0.25f), 3f);
		float r = _radioEsfera * (0.3f + 0.7f * crece) * (1f + 0.03f * Mathf.Sin(t * 20f));
		_matEsfera.SetShaderParameter("radio", r);
		_matAuraEsfera.SetShaderParameter("radio", r * 1.25f);
		Crepitar(_rayosEsfera, C.Destino, r, 1f, 0.5f);
		_luzGolpe.Energia = C.K * (8f * Mathf.Exp(-t / 0.12f) + 2.5f);
	}

	protected override void Disipar(float t01)
	{
		float r = _radioEsfera * (1f + 0.25f * t01);
		_matEsfera.SetShaderParameter("radio", r);
		_matAuraEsfera.SetShaderParameter("radio", r * 1.25f);
		_matEsfera.SetShaderParameter("disolver", Fx.Clamp01(t01 / 0.55f) * 1.1f);
		_matAuraEsfera.SetShaderParameter("energia", 0.5f * C.K * (1f - Fx.Clamp01(t01 / 0.4f)));
		Crepitar(_rayosEsfera, C.Destino, r, 1f - Fx.Clamp01(t01 / 0.3f), 0.6f);
		_luzGolpe.Energia = C.K * 2.5f * (1f - t01);
		if (t01 >= 0.6f) _esfera.Visible = _auraEsfera.Visible = false;
	}

	protected override void CadaFotograma(float T)
	{
		foreach (var m in new[] { _matBola, _matAura, _matEsfera, _matAuraEsfera })
			m.SetShaderParameter("tiempo", T);
	}
}
