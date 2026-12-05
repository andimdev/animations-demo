using System.Collections.Generic;
using Godot;

namespace Animaciones.Ataques.Hielo;

/// <summary>
/// Rayo Hielo, sobre la plantilla AtaqueEnFases. Referencias: el rayo sostenido de Radiant Lance con
/// la forma de Frozen Lightning (recto y sin electricidad), picos y escarcha de Glacial Spike / Absolute Zero.
///   Carga    : una bolita helada se forma frente a la boca; motas y escarcha caen hacia ella en espiral,
///              crece, tiembla y, cargada del todo, da un destello.
///   Viaje    : el haz (núcleo + vaina + halo) sale disparado de la bolita hasta el objetivo.
///   Sostener : el haz pega; destello de contacto y escarcha que salta; el suelo se escarcha y, medio
///              segundo después del impacto, empiezan a crecer los picos de hielo alrededor del objetivo.
///   Disipar  : el frente de congelación vuelve hacia el lanzador y el haz se vuelve una celosía de
///              cristales con la luz atrapada; destellos quedan flotando; todo estalla en mil pedazos.
/// </summary>
[Ataque("rayo_hielo", TipoElemental.Hielo, Nombre = "Rayo Hielo")]
public partial class RayoHielo : AtaqueEnFases
{
	const string Ruta = "res://ataques/tipos/hielo/rayo_hielo/";
	const float Carga = 0.95f;
	const float VelRayo = 45f;
	const float SostenerT = 1.4f;
	const float RetrasoJaula = 0.5f;
	const float Congelar = 0.45f;
	const float Retener = 0.6f;
	const float Romper = 1.2f;
	const float Crecer = 0.18f;
	const float Gravedad = 11f;

	static readonly Color Hielo = new(0.55f, 0.88f, 1f);
	private static ArrayMesh _mallaPunta, _mallaBipiramide;

	private class Cristal
	{
		public MeshInstance3D Mi;
		public Vector3 Centro;
		public Basis Forma;
		public float U;
		public Vector3 Vel;
		public Vector3 EjeGiro;
		public float Giro;
		public float Retraso;
	}

	private Vector3 _bola;
	private float _largoHaz;
	private Node3D _orbe;
	private ShaderMaterial _matOrbeN, _matOrbeV;
	private ShaderMaterial[] _matsHaz;
	private MeshInstance3D[] _cilindros;
	private GpuParticles3D _motas, _escarchaCae, _corren, _contacto, _chispas, _vaho, _flotan, _esquirlas, _esquirlasJaula, _polvo, _niebla;
	private ParticleProcessMaterial _pmFlotan;
	private List<Cristal> _celosia, _jaula;
	private ShaderMaterial _franja, _mancha;
	private LuzParpadeante _luzBola, _luzHaz, _luzGolpe;
	private float _tImpacto = -1f, _tDisipar = -1f;
	private bool _roto;

	protected override Fases Configurar()
	{
		float s = C.S, k = C.K;
		_bola = C.Origen + C.Dir * 0.3f * s;
		_largoHaz = Mathf.Max(0.5f, _bola.DistanceTo(C.Choque));
		var medio = (_bola + C.Choque) * 0.5f;

		// --- bolita de carga ----------------------------------------------------------------------
		_orbe = Ancla("Bolita", _bola);
		_matOrbeN = Fx.Material(Ruta + "rayo_hielo");
		_matOrbeN.SetShaderParameter("altura", 0.5f * s);
		_matOrbeN.SetShaderParameter("espiral", 0f);
		_matOrbeN.SetShaderParameter("energia", 3f * k);
		_matOrbeV = Fx.Material(Ruta + "rayo_hielo");
		_matOrbeV.SetShaderParameter("altura", 0.9f * s);
		_matOrbeV.SetShaderParameter("borde", 1f);
		_matOrbeV.SetShaderParameter("espiral", 0.9f);
		_matOrbeV.SetShaderParameter("flujo", 3f);
		_matOrbeV.SetShaderParameter("energia", 1.2f * k);
		_orbe.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.25f * s, Height = 0.5f * s, RadialSegments = 24, Rings = 12 }, MaterialOverride = _matOrbeN, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
		_orbe.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.45f * s, Height = 0.9f * s, RadialSegments = 24, Rings = 12 }, MaterialOverride = _matOrbeV, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
		_orbe.Scale = Vector3.One * 0.01f;

		var carga = Ancla("Carga", _bola, false);
		var pmM = Capas.Esfera(1.3f * s, 0f, 0f, superficie: true);
		pmM.RadialAccelMin = -16f; pmM.RadialAccelMax = -12f;
		pmM.TangentialAccelMin = 6f; pmM.TangentialAccelMax = 10f;   // entran en espiral
		pmM.ScaleMin = 0.6f; pmM.ScaleMax = 1.3f;
		_motas = Emisor(carga, "Motas", (int)(120 * k), 0.45f, pmM, Capas.Brillo(Hielo, 6f * k, centelleo: 1f), 0.08f);
		var pmE = Capas.Esfera(0.9f * s, 0f, 0f, superficie: true);
		pmE.RadialAccelMin = -6f; pmE.RadialAccelMax = -4f;
		pmE.ScaleMin = 0.5f * s; pmE.ScaleMax = 0.9f * s;
		pmE.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.4f, new Color(1, 1, 1, 1)), (1f, new Color(1, 1, 1, 0)));
		_escarchaCae = Emisor(carga, "Vaho", (int)(30 * k), 0.6f,
			pmE, Capas.Humo(new Color(0.85f, 0.95f, 1f), new Color(0.5f, 0.7f, 0.85f), 0.25f), 1f);

		_luzBola = LuzViva(_bola, Hielo, 5f * s, 0.15f);

		// --- haz -----------------------------------------------------------------------------------
		var haz = Ancla("Haz", medio);
		var matN = Fx.Material(Ruta + "rayo_hielo");
		matN.SetShaderParameter("energia", 3.5f * k);
		matN.SetShaderParameter("espiral", 0.15f);
		var matV = Fx.Material(Ruta + "rayo_hielo");
		matV.SetShaderParameter("energia", 1f * k);
		matV.SetShaderParameter("borde", 1f);
		matV.SetShaderParameter("espiral", 0.6f);
		var matH = Fx.Material(Ruta + "rayo_hielo");
		matH.SetShaderParameter("energia", 0.22f * k);
		matH.SetShaderParameter("espiral", 0f);
		matH.SetShaderParameter("color_centro", new Color(0.4f, 0.75f, 1f));
		_matsHaz = new[] { matN, matV, matH };
		var radios = new[] { 0.07f, 0.2f, 0.45f };
		_cilindros = new MeshInstance3D[3];
		for (int i = 0; i < 3; i++)
		{
			_matsHaz[i].SetShaderParameter("altura", _largoHaz);
			_matsHaz[i].SetShaderParameter("progreso", 0f);
			_cilindros[i] = new MeshInstance3D
			{
				Mesh = new CylinderMesh { TopRadius = radios[i] * s, BottomRadius = radios[i] * s, Height = _largoHaz, RadialSegments = 20, Rings = 1 },
				MaterialOverride = _matsHaz[i],
				CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
				Visible = false,
			};
			haz.AddChild(_cilindros[i]);
		}
		var boca = Ancla("Boca", _bola);
		var pmC = Capas.Cono(0.12f * s, 2f, 16f, 20f);
		pmC.ScaleMin = 0.5f; pmC.ScaleMax = 1.1f;
		pmC.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
		_corren = Emisor(boca, "Corren", (int)(160 * k), _largoHaz / 18f, pmC,
			Capas.Brillo(new Color(0.8f, 0.95f, 1f), 6f * k, alinear: true, estirar: 6f), 0.07f);

		var golpe = Ancla("Golpe", C.Choque - C.Dir * 0.1f);
		var pmF = Capas.Esfera(0.1f);
		pmF.ScaleMin = 1.6f * s; pmF.ScaleMax = 2.2f * s;
		_contacto = Emisor(golpe, "Contacto", 6, 0.25f, pmF, Capas.Brillo(new Color(0.6f, 0.9f, 1f), 1.4f * k, nucleo: 0.12f), 1f);
		var pmCh = Capas.Cono(0.15f, 65f, 2f, 5f);
		pmCh.Direction = Vector3.Down;
		pmCh.Gravity = new Vector3(0, -6f, 0);
		pmCh.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
		_chispas = Emisor(golpe, "Escarcha", (int)(90 * k), 0.5f, pmCh, Capas.Brillo(Hielo, 7f * k, alinear: true, estirar: 4f), 0.04f);

		// --- celosía, jaula y partículas del final -------------------------------------------------
		_mallaPunta ??= Prisma(0f, 0.72f, 1f, true);
		_mallaBipiramide ??= Prisma(-0.55f, 0.55f, 1f, false, -1f);
		var matCristal = Fx.Material("res://ataques/tipos/hielo/comun/cristal_hielo");
		matCristal.SetShaderParameter("energia", k);
		_celosia = CrearCelosia(_bola, C.Dir, _largoHaz, s, matCristal);
		_jaula = CrearJaula(C.Destino, C.Dir, C.Suelo, s, k, matCristal);

		var pmV = Capas.Caja(new Vector3(0.2f * s, _largoHaz * 0.45f, 0.2f * s), Vector3.Up, 180f, 0.1f, 0.4f);
		pmV.Gravity = new Vector3(0, -0.7f, 0);
		pmV.ScaleMin = 0.7f * s; pmV.ScaleMax = 1.3f * s;
		pmV.ScaleCurve = Fx.Curva((0f, 0.4f), (1f, 1f));
		pmV.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.3f, new Color(1, 1, 1, 1)), (1f, new Color(1, 1, 1, 0)));
		_vaho = Emisor(haz, "VahoFrio", (int)(50 * k * s), 1.8f, pmV,
			Capas.Humo(new Color(0.88f, 0.96f, 1f), new Color(0.55f, 0.72f, 0.86f), 0.22f), 1.2f);

		// destellos que quedan flotando alrededor de la celosía y luego salen despedidos
		_pmFlotan = Capas.Caja(new Vector3(0.45f * s, _largoHaz * 0.5f, 0.45f * s), Vector3.Up, 180f, 0.05f, 0.25f);
		_pmFlotan.ScaleMin = 0.6f; _pmFlotan.ScaleMax = 1.5f;
		_pmFlotan.DampingMin = 0.5f; _pmFlotan.DampingMax = 1f;
		_flotan = Emisor(haz, "Flotan", (int)(220 * k * s), Retener + Romper + 0.4f, _pmFlotan,
			Capas.Brillo(new Color(0.8f, 0.95f, 1f), 7f * k, centelleo: 1f), 0.1f);
		_flotan.Explosiveness = 0.6f;
		_flotan.OneShot = true;

		// el estallido: esquirlas a lo largo de la celosía y en la jaula, polvo de escarcha
		var pmX = Capas.Caja(new Vector3(0.25f * s, _largoHaz * 0.5f, 0.25f * s), new Vector3(0, 0, 1), 180f, 3f, 9f);
		pmX.Gravity = new Vector3(0, -Gravedad, 0);
		pmX.AngularVelocityMin = -600f; pmX.AngularVelocityMax = 600f;
		pmX.ScaleMin = 0.6f; pmX.ScaleMax = 1.8f;
		Capas.Rebotar(pmX, 0.3f, 0.5f);
		_esquirlas = Capas.Rafaga(Emisor(haz, "Esquirlas", (int)(420 * k * s), 1.4f, pmX,
			Capas.Brillo(Hielo, 6f * k, centelleo: 1f, nucleo: 0.6f), 0.13f), 0.85f);
		_esquirlas.CollisionBaseSize = 0.03f;
		var pmXJ = Capas.Esfera(0.9f * s, 4f, 10f);
		pmXJ.Gravity = new Vector3(0, -Gravedad, 0);
		pmXJ.AngularVelocityMin = -600f; pmXJ.AngularVelocityMax = 600f;
		pmXJ.ScaleMin = 0.8f; pmXJ.ScaleMax = 2f;
		Capas.Rebotar(pmXJ, 0.3f, 0.5f);
		_esquirlasJaula = Capas.Rafaga(Emisor(golpe, "EsquirlasJaula", (int)(220 * k * s), 1.4f, pmXJ,
			Capas.Brillo(Hielo, 6f * k, centelleo: 1f, nucleo: 0.6f), 0.15f), 0.95f);
		_esquirlasJaula.CollisionBaseSize = 0.03f;
		var pmP = Capas.Caja(new Vector3(0.3f * s, _largoHaz * 0.5f, 0.3f * s), Vector3.Up, 180f, 1f, 3f);
		pmP.DampingMin = 2f; pmP.DampingMax = 3f;
		pmP.ScaleMin = 1f * s; pmP.ScaleMax = 1.8f * s;
		pmP.ScaleCurve = Fx.Curva((0f, 0.4f), (1f, 1f));
		pmP.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0.9f)), (1f, new Color(1, 1, 1, 0)));
		_polvo = Capas.Rafaga(Emisor(haz, "PolvoEscarcha", (int)(45 * k * s), 1.6f, pmP,
			Capas.Humo(new Color(0.92f, 0.98f, 1f), new Color(0.6f, 0.78f, 0.9f), 0.35f), 1.2f), 0.9f);
		Capas.ColisionSuelo(this, C.Suelo, medio);

		var pmN = Capas.Esfera(0.9f * s, 0.2f, 0.8f);
		pmN.Direction = Vector3.Down;
		pmN.Gravity = new Vector3(0, -0.5f, 0);
		pmN.ScaleMin = 1f * s; pmN.ScaleMax = 1.8f * s;
		pmN.ScaleCurve = Fx.Curva((0f, 0.5f), (1f, 1f));
		pmN.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.25f, new Color(1, 1, 1, 1)), (1f, new Color(1, 1, 1, 0)));
		_niebla = Emisor(Ancla("Niebla", C.Destino, false), "Niebla", (int)(36 * k), 2.2f, pmN,
			Capas.Humo(new Color(0.9f, 0.97f, 1f), new Color(0.55f, 0.72f, 0.85f), 0.3f), 1.4f);

		// --- suelo y luces ---------------------------------------------------------------------------
		var dirSuelo = new Vector3(C.Dir.X, 0, C.Dir.Z);
		float largoSuelo = new Vector2(C.Choque.X - _bola.X, C.Choque.Z - _bola.Z).Length();
		var colorBase = new Color(0.7f, 0.88f, 1f);
		var colorVena = new Color(0.95f, 0.99f, 1f);
		var colorBrillo = new Color(0.4f, 0.8f, 1f);
		_franja = Capas.MarcaSuelo(this, new Vector3(medio.X, C.Suelo + 0.012f, medio.Z), new Vector2(1.6f * s, largoSuelo + 1f),
			dirSuelo, 0, colorBase, colorVena, colorBrillo, Rng.RandfRange(0f, 100f));
		_mancha = Capas.MarcaSuelo(this, new Vector3(C.Destino.X, C.Suelo + 0.016f, C.Destino.Z), new Vector2(4.6f * s, 4.6f * s),
			dirSuelo, 0, colorBase, colorVena, colorBrillo, Rng.RandfRange(0f, 100f));
		_luzHaz = LuzViva(medio, Hielo, _largoHaz * 0.6f + 3f, 0.12f);
		_luzGolpe = LuzViva(C.Choque - C.Dir * 0.8f + Vector3.Up * 0.5f, Hielo, 6f * s, 0.2f);

		return new Fases
		{
			Carga = Carga,
			Viaje = _largoHaz / VelRayo,
			Sostener = SostenerT,
			Disipar = Congelar + Retener + Romper,
			Residuo = 1.4f,
		};
	}

	protected override void AlCambiarFase(Fase f)
	{
		switch (f)
		{
			case Fase.Carga:
				_motas.Emitting = _escarchaCae.Emitting = true;
				break;
			case Fase.Viaje:
				_motas.Emitting = _escarchaCae.Emitting = false;
				foreach (var c in _cilindros) c.Visible = true;
				EmitSignal(SignalName.Sacudida, 0.06f * C.K, 0.2f / C.V);
				break;
			case Fase.Disipar:
				_corren.Emitting = _contacto.Emitting = _chispas.Emitting = false;
				_vaho.Emitting = _flotan.Emitting = true;
				EmitSignal(SignalName.Sacudida, 0.04f * C.K, Congelar / C.V);
				break;
		}
	}

	protected override void Cargar(float t01)
	{
		// crece, tiembla al final y se ve cada vez más cargada
		float r = Mathf.Lerp(0.15f, 1f, Fx.Suave(t01));
		float temblor = t01 > 0.7f ? 0.06f * Mathf.Sin(t01 * 160f) * (t01 - 0.7f) / 0.3f : 0f;
		_orbe.Scale = Vector3.One * (r + temblor);
		_matOrbeN.SetShaderParameter("energia", (1.5f + 4f * t01 * t01) * C.K);
		_matOrbeV.SetShaderParameter("energia", (0.5f + 1.2f * t01) * C.K);
		_luzBola.Energia = 3f * C.K * t01 * t01;
	}

	protected override void Viajar(float t01)
	{
		// destello de la bolita al disparar, la punta del haz avanza
		_orbe.Scale = Vector3.One * Mathf.Lerp(1.35f, 0.85f, t01);
		_luzBola.Energia = 5f * C.K;
		Haz(t01, 0f, 1f + Mathf.Exp(-t01 * 3f));
		_luzHaz.Energia = 3f * C.K * t01;
		_luzHaz.Colocar(_bola + C.Dir * _largoHaz * t01 * 0.5f);
	}

	protected override void AlImpactar()
	{
		_corren.Emitting = _contacto.Emitting = _chispas.Emitting = _niebla.Emitting = true;
		EmitSignal(SignalName.Sacudida, 0.06f * C.K, 0.25f / C.V);
	}

	protected override void Sostener(float t01)
	{
		float pulso = 1f + 0.06f * Mathf.Sin(t01 * 70f) * Mathf.Sin(t01 * 19f);
		_orbe.Scale = Vector3.One * 0.85f * pulso;
		foreach (var c in _cilindros) c.Scale = new Vector3(pulso, 1f, pulso);
		Haz(1f, 0f, 1f);
		_luzBola.Energia = 2.5f * C.K;
		_luzHaz.Energia = 3f * C.K;
		_luzGolpe.Energia = 3f * C.K;
	}

	protected override void Disipar(float t01)
	{
		float T = t01 * F.Disipar;
		float frente = 1f - Fx.Clamp01(T / Congelar);   // el haz se recoge hacia la bolita mientras se congela
		Haz(frente, 0f, 1f);
		foreach (var c in _cilindros) c.Visible = frente > 0.01f;
		_orbe.Scale = Vector3.One * Mathf.Max(0.01f, 0.85f * frente);
		_luzBola.Energia = 2.5f * C.K * frente;
		_luzHaz.Energia = 3f * C.K * (0.4f + 0.6f * frente) * (1f - Fx.Clamp01((T - Congelar - Retener) / 0.5f));
		_luzGolpe.Energia = 3f * C.K * (1f - Fx.Clamp01((T - Congelar - Retener) / 0.5f));
		if (!_roto && T >= Congelar + Retener)
		{
			_roto = true;
			_vaho.Emitting = _niebla.Emitting = false;
			_esquirlas.Emitting = _esquirlasJaula.Emitting = _polvo.Emitting = true;
			// los destellos que flotaban salen despedidos
			_pmFlotan.RadialAccelMin = 18f;
			_pmFlotan.RadialAccelMax = 30f;
			_pmFlotan.Gravity = new Vector3(0, -6f, 0);
			EmitSignal(SignalName.Sacudida, 0.22f * C.K * C.S, 0.4f / C.V);
			EmitSignal(SignalName.Destello, 0.25f * C.K);
			_luzGolpe.Energia = 8f * C.K;
		}
	}

	protected override void CadaFotograma(float T)
	{
		if (FaseActual < Fase.Sostener) return;
		if (_tImpacto < 0f) _tImpacto = T;
		float desdeImpacto = T - _tImpacto;
		if (FaseActual == Fase.Disipar && _tDisipar < 0f) _tDisipar = T;
		float enDisipar = _tDisipar < 0f ? -1f : T - _tDisipar;
		float tRompe = Congelar + Retener;

		// escarcha del suelo: mancha desde el impacto, franja con la congelación
		float desv = enDisipar < 0f ? 1f : 1f - Fx.Clamp01((enDisipar - tRompe - 0.5f) / (Romper - 0.5f));
		_mancha.SetShaderParameter("frente", Fx.Suave(Fx.Clamp01(desdeImpacto / 0.8f)));
		_mancha.SetShaderParameter("energia", C.K * (1f - Fx.Clamp01(desdeImpacto / 1.2f)) + 0.2f);
		_mancha.SetShaderParameter("opacidad", desv);
		float fr = enDisipar < 0f ? 0f : Fx.Suave(Fx.Clamp01(enDisipar / (Congelar + 0.3f)));
		_franja.SetShaderParameter("frente", fr);
		_franja.SetShaderParameter("energia", C.K * (1f - fr) + 0.2f);
		_franja.SetShaderParameter("opacidad", desv);

		// jaula: empieza medio segundo después del impacto (en tiempo de ataque)
		float romperJaula = enDisipar < 0f ? 1e9f : T - enDisipar + tRompe;   // instante absoluto de la rotura
		foreach (var cr in _jaula)
		{
			float g = Fx.Clamp01((desdeImpacto - RetrasoJaula - cr.Retraso) / 0.45f);
			Actualizar(cr, T, g, romperJaula);
			cr.Mi.SetInstanceShaderParameter("brillo_interior", 0.3f + 2f * (1f - g));
		}

		// celosía: crece detrás del frente que vuelve, guarda la luz y estalla del objetivo al lanzador
		if (enDisipar < 0f) return;
		float pulsoU = Mathf.PosMod((enDisipar - Congelar) * 1.4f, 1.6f) - 0.3f;
		foreach (var cr in _celosia)
		{
			float tCr = (1f - cr.U) * Congelar;
			float g = Fx.Clamp01((enDisipar - tCr) / Crecer);
			Actualizar(cr, T, g, T - enDisipar + tRompe + (1f - cr.U) * 0.3f);
			float luz = 0.35f + 2.5f * Mathf.Exp(-Mathf.Max(enDisipar - tCr, 0f) * 5f)
				+ 1.8f * Mathf.Exp(-Mathf.Abs(cr.U - (1f - pulsoU)) * 14f) * Fx.Clamp01((enDisipar - Congelar) * 4f);
			cr.Mi.SetInstanceShaderParameter("brillo_interior", luz);
		}
	}

	private void Haz(float progreso, float cola, float ataque)
	{
		foreach (var m in _matsHaz)
		{
			m.SetShaderParameter("progreso", progreso);
			m.SetShaderParameter("cola", cola);
		}
		_matsHaz[0].SetShaderParameter("energia", 3.5f * C.K * ataque);
	}

	private void Actualizar(Cristal cr, float T, float g, float romperDesde)
	{
		if (g <= 0f) { cr.Mi.Visible = false; return; }
		cr.Mi.Visible = true;
		float u = g - 1f;
		float escala = Mathf.Max(1f + 2.70158f * u * u * u + 1.70158f * u * u, 0.001f);   // ease-out-back
		var pos = cr.Centro;
		var rot = Basis.Identity;
		float sR = T - romperDesde;
		if (sR > 0f)
		{
			rot = new Basis(cr.EjeGiro, cr.Giro * sR);
			escala *= 1f - Fx.Suave(Fx.Clamp01((sR - 0.4f) / 0.7f));
			pos += cr.Vel * sR + Vector3.Down * 0.5f * Gravedad * sR * sR;
			pos.Y = Mathf.Max(pos.Y, C.Suelo + 0.05f);
			if (escala <= 0.002f) { cr.Mi.Visible = false; return; }
		}
		cr.Mi.GlobalTransform = new Transform3D(rot * cr.Forma.Scaled(Vector3.One * escala), pos);
	}

	private List<Cristal> CrearCelosia(Vector3 origen, Vector3 dir, float largo, float s, Material mat)
	{
		var lista = new List<Cristal>();
		var raiz = new Node3D { Name = "Celosia" };
		AddChild(raiz);
		var b = BaseConY(dir);
		float paso = 0.42f * Mathf.Sqrt(s);
		int n = Mathf.Max(6, Mathf.RoundToInt(largo / paso));
		float f1 = Rng.RandfRange(0f, 6f), f2 = Rng.RandfRange(0f, 6f);
		Vector3 Punto(float t) => origen + dir * (t * largo)
			+ (b.X * Mathf.Sin(t * 7f + f1) + b.Z * Mathf.Sin(t * 5f + f2)) * 0.05f * s * Mathf.Sin(Mathf.Pi * t);
		for (int i = 0; i < n; i++)
		{
			float t0 = i / (float)n, t1 = (i + 1f) / n;
			var a = Punto(t0);
			var c = Punto(t1);
			var seg = c - a;
			float r = Rng.RandfRange(0.1f, 0.15f) * s;
			var forma = BaseConY(seg).Rotated(seg.Normalized(), Rng.RandfRange(0f, Mathf.Tau)).Scaled(new Vector3(r, seg.Length() * 0.68f, r));
			lista.Add(Nuevo(raiz, _mallaBipiramide, mat, (a + c) * 0.5f, forma, (t0 + t1) * 0.5f, 0f, dir, 1.6f));
			if (Rng.Randf() < 0.55f)
			{
				float ang = Rng.RandfRange(0f, Mathf.Tau);
				var lateral = (b.X * Mathf.Cos(ang) + b.Z * Mathf.Sin(ang)).Normalized();
				var ejeE = (lateral * 0.82f + dir * 0.57f * (Rng.Randf() < 0.5f ? 1f : -1f)).Normalized();
				float le = Rng.RandfRange(0.25f, 0.55f) * s;
				lista.Add(Nuevo(raiz, _mallaPunta, mat, (a + c) * 0.5f, BaseConY(ejeE).Scaled(new Vector3(r * 0.55f, le, r * 0.55f)), (t0 + t1) * 0.5f, 0f, dir, 1.6f));
			}
		}
		return lista;
	}

	private List<Cristal> CrearJaula(Vector3 destino, Vector3 dir, float suelo, float s, float k, Material mat)
	{
		var lista = new List<Cristal>();
		var raiz = new Node3D { Name = "Jaula" };
		AddChild(raiz);
		int n = 5 + Mathf.RoundToInt(4f * s * k);
		for (int i = 0; i < n; i++)
		{
			float ang = Mathf.Tau * i / n + Rng.RandfRange(-0.25f, 0.25f);
			float r = Rng.RandfRange(0.75f, 1.25f) * s;
			var hacia = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
			var basePos = new Vector3(destino.X, suelo, destino.Z) + hacia * r;
			float incl = Mathf.DegToRad(Rng.RandfRange(15f, 35f));
			var arriba = (Vector3.Up * Mathf.Cos(incl) - hacia * Mathf.Sin(incl)).Normalized();
			float alto = Rng.RandfRange(1.1f, 2f) * s;
			float ancho = Rng.RandfRange(0.14f, 0.24f) * s;
			var forma = BaseConY(arriba).Rotated(arriba, Rng.RandfRange(0f, Mathf.Tau)).Scaled(new Vector3(ancho, alto, ancho));
			var cr = Nuevo(raiz, _mallaPunta, mat, basePos - arriba * 0.1f, forma, 1f, i / (float)n * 0.5f + Rng.RandfRange(0f, 0.1f), dir, 1f);
			cr.Vel = hacia * Rng.RandfRange(2.5f, 5f) + Vector3.Up * Rng.RandfRange(3f, 6f);
			lista.Add(cr);
		}
		return lista;
	}

	private Cristal Nuevo(Node3D raiz, Mesh malla, Material mat, Vector3 centro, Basis forma, float u, float retraso, Vector3 dir, float fuerza)
	{
		var mi = new MeshInstance3D { Mesh = malla, MaterialOverride = mat, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.On };
		raiz.AddChild(mi);
		mi.SetInstanceShaderParameter("semilla", Rng.RandfRange(0f, 50f));
		mi.SetInstanceShaderParameter("crecimiento", 1f);
		var lado = new Vector3(Rng.RandfRange(-1f, 1f), 0, Rng.RandfRange(-1f, 1f));
		return new Cristal
		{
			Mi = mi, Centro = centro, Forma = forma, U = u, Retraso = retraso,
			Vel = (lado * 2.5f + Vector3.Up * Rng.RandfRange(1.5f, 4.5f) - dir * Rng.RandfRange(0f, 1.5f)) * fuerza,
			EjeGiro = new Vector3(Rng.RandfRange(-1f, 1f), Rng.RandfRange(-1f, 1f), Rng.RandfRange(-1f, 1f)).Normalized(),
			Giro = Rng.RandfRange(5f, 13f),
		};
	}

	/// <summary>Prisma hexagonal: con base (punta arriba) o bipirámide centrada.</summary>
	private static ArrayMesh Prisma(float y0, float y1, float yPunta, bool conBase, float yPuntaAbajo = 0f)
	{
		var st = new SurfaceTool();
		st.Begin(Mesh.PrimitiveType.Triangles);
		var arriba = new Vector3(0, yPunta, 0);
		var abajo = new Vector3(0, conBase ? y0 : yPuntaAbajo, 0);
		for (int i = 0; i < 6; i++)
		{
			float a0 = Mathf.Tau * i / 6f, a1 = Mathf.Tau * (i + 1) / 6f;
			var r0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
			var r1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
			var b0 = r0 + Vector3.Up * y0; var b1 = r1 + Vector3.Up * y0;
			var h0 = r0 + Vector3.Up * y1; var h1 = r1 + Vector3.Up * y1;
			st.AddVertex(b0); st.AddVertex(h1); st.AddVertex(b1);
			st.AddVertex(b0); st.AddVertex(h0); st.AddVertex(h1);
			st.AddVertex(h0); st.AddVertex(arriba); st.AddVertex(h1);
			st.AddVertex(abajo); st.AddVertex(b0); st.AddVertex(b1);
		}
		st.GenerateNormals();
		return st.Commit();
	}
}
