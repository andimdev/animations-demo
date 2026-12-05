using Godot;

namespace Animaciones.Ataques.Volador;

/// <summary>
/// Tornado (referencias: Cyclone y Dust Devils de Ultra Elements).
///   Carga    : el lanzador aletea (pieza Aleteo) y, donde está el rival, el polvo del suelo empieza
///              a girar: ahí tocará tierra el embudo.
///   Viaje    : una ráfaga de rayas de viento cruza hasta el rival; el embudo crece desde el suelo.
///   Sostener : un torbellino enorme envuelve y consume al rival: dos embudos con láminas de polvo
///              en hélice, polvo y escombros que suben girando, rayas de viento y una falda de polvo
///              que rueda por el suelo.
///   Disipar  : el tornado se adelgaza, se balancea y se borra de abajo arriba; suelta lo que llevaba.
///   Residuo  : el polvo se posa.
/// </summary>
[Ataque("tornado", TipoElemental.Volador, Nombre = "Tornado")]
public partial class Tornado : AtaqueEnFases
{
	const string Ruta = "res://ataques/tipos/volador/tornado/";
	const float Aletear = 1.1f;
	const float Rafaga = 0.45f;
	const float Girar = 2.2f;
	const float Deshacer = 1.1f;
	static readonly Color Polvo = new(0.62f, 0.56f, 0.47f);
	static readonly Color PolvoOscuro = new(0.24f, 0.21f, 0.18f);

	private Aleteo _alas;
	private ShaderMaterial _matFuera, _matDentro;
	private Node3D _giroLento, _giroRapido, _giroPolvo;
	private GpuParticles3D _remolino, _viento, _paredPolvo, _escombros, _rayas, _falda, _suelta, _posa;
	private Vector3 _base;
	private float _ultimoT, _alto, _rBase, _rCima;

	protected override Vector3 CalcularChoque(Vector3 origen, Vector3 destino, Vector3 dir, float dist) => destino;

	protected override Fases Configurar()
	{
		float s = C.S, k = C.K;
		_base = new Vector3(C.Destino.X, C.Suelo, C.Destino.Z);
		_alto = 4.6f + 1.4f * s;
		_rBase = RadioObjetivo + 0.35f + 0.15f * s;
		_rCima = 1.7f + 0.8f * s;
		var centroL = C.Origen - C.Dir * (RadioLanzador + 0.15f);
		Capas.ColisionSuelo(this, C.Suelo, _base);

		// --- aleteo del lanzador --------------------------------------------------------------
		_alas = new Aleteo(this, centroL, C.Dir, RadioLanzador, s, k, new Color(0.92f, 0.95f, 1f)) { Frecuencia = 2.4f };

		// --- el polvo empieza a girar donde caerá el embudo ----------------------------------
		_giroPolvo = Ancla("GiroPolvo", _base + Vector3.Up * 0.1f, false);
		var pmR = Capas.Caja(new Vector3(_rBase * 1.6f, 0.05f, _rBase * 1.6f), Vector3.Up, 30f, 0.2f, 0.8f);
		pmR.Gravity = new Vector3(0, 0.5f, 0);
		pmR.RadialAccelMin = -1.2f; pmR.RadialAccelMax = -0.6f;
		pmR.ScaleMin = 0.6f * s; pmR.ScaleMax = 1.1f * s;
		pmR.ScaleCurve = Fx.Curva((0f, 0.4f), (1f, 1.1f));
		pmR.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.25f, new Color(1, 1, 1, 0.8f)), (1f, new Color(1, 1, 1, 0)));
		pmR.AngularVelocityMin = -60f; pmR.AngularVelocityMax = 60f;
		_remolino = Emisor(_giroPolvo, "Remolino", (int)(40 * s * k), 1.3f, pmR, Capas.Humo(Polvo, PolvoOscuro, 0.4f), 1f);
		_remolino.LocalCoords = true;

		// --- ráfaga de viento del lanzador al rival ----------------------------------------------
		float largo = C.Origen.DistanceTo(_base + Vector3.Up * 1f);
		var columna = Ancla("Rafaga", C.Origen + C.Dir * 0.3f);
		var pmV = Capas.Caja(new Vector3(0.7f * s, 0.25f, 0.7f * s), Vector3.Up, 4f, 20f, 26f);
		pmV.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
		pmV.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.1f, new Color(1, 1, 1, 0.8f)), (0.85f, new Color(1, 1, 1, 0.6f)), (1f, new Color(1, 1, 1, 0)));
		_viento = Emisor(columna, "Viento", (int)(120 * k), largo / 23f, pmV,
			Capas.Brillo(new Color(0.9f, 0.94f, 1f), 0.9f * k, alinear: true, estirar: 14f, nucleo: 0.15f), 0.06f);

		// --- embudos --------------------------------------------------------------------------
		var embudo = Ancla("Embudo", _base + Vector3.Up * _alto * 0.5f, false);
		_matFuera = Embudo(embudo, _rBase * 1.15f, _rCima, 0.8f, 1.0f, 7f, Polvo, PolvoOscuro);
		_matDentro = Embudo(embudo, _rBase * 0.95f, _rCima * 0.72f, 0.9f, 1.5f, 9f, Polvo.Darkened(0.15f), PolvoOscuro.Darkened(0.2f));

		// --- partículas que giran con el tornado (coordenadas locales de un nodo que rota) ------
		_giroLento = Ancla("GiroLento", _base, false);
		_giroRapido = Ancla("GiroRapido", _base, false);
		var pmP = Capas.Caja(new Vector3(_rBase * 1.1f, 0.2f, _rBase * 1.1f), Vector3.Up, 15f, 2.2f, 3.4f);
		pmP.EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring;
		pmP.EmissionRingAxis = Vector3.Up;
		pmP.EmissionRingRadius = _rBase * 1.05f;
		pmP.EmissionRingInnerRadius = _rBase * 0.8f;
		pmP.EmissionRingHeight = 0.3f;
		pmP.RadialAccelMin = 0.5f; pmP.RadialAccelMax = 0.9f;   // el embudo se abre al subir
		pmP.Gravity = new Vector3(0, 0.6f, 0);
		pmP.ScaleMin = 0.8f * s; pmP.ScaleMax = 1.4f * s;
		pmP.ScaleCurve = Fx.Curva((0f, 0.6f), (1f, 1.4f));
		pmP.AngularVelocityMin = -40f; pmP.AngularVelocityMax = 40f;
		pmP.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.15f, new Color(1, 1, 1, 0.9f)), (0.8f, new Color(1, 1, 1, 0.5f)), (1f, new Color(1, 1, 1, 0)));
		_paredPolvo = Emisor(_giroLento, "ParedPolvo", (int)(70 * s * k), 1.9f, pmP, Capas.Humo(Polvo, PolvoOscuro, 0.4f), 1f);
		_paredPolvo.LocalCoords = true;

		var pmE = (ParticleProcessMaterial)pmP.Duplicate();
		pmE.InitialVelocityMin = 2.5f; pmE.InitialVelocityMax = 4.5f;
		pmE.RadialAccelMin = 0.8f; pmE.RadialAccelMax = 1.6f;
		pmE.ScaleMin = 0.5f; pmE.ScaleMax = 1f;
		pmE.AngularVelocityMin = -400f; pmE.AngularVelocityMax = 400f;
		pmE.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.1f, new Color(1, 1, 1, 1)), (0.9f, new Color(1, 1, 1, 1)), (1f, new Color(1, 1, 1, 0)));
		var matEsc = Capas.Humo(new Color(0.3f, 0.26f, 0.2f), new Color(0.1f, 0.08f, 0.06f), 1f);
		matEsc.SetShaderParameter("erosion", 0.15f);
		matEsc.SetShaderParameter("escala_ruido", 4f);
		_escombros = Emisor(_giroRapido, "Escombros", (int)(60 * k), 1.5f, pmE, matEsc, 0.12f);
		_escombros.LocalCoords = true;

		var pmRa = (ParticleProcessMaterial)pmP.Duplicate();
		pmRa.EmissionRingRadius = _rBase * 1.3f;
		pmRa.EmissionRingInnerRadius = _rBase * 1.1f;
		pmRa.InitialVelocityMin = 3f; pmRa.InitialVelocityMax = 5f;
		pmRa.Spread = 5f;
		pmRa.ScaleMin = 0.8f; pmRa.ScaleMax = 1.3f;
		pmRa.ScaleCurve = null;
		pmRa.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
		_rayas = Emisor(_giroRapido, "Rayas", (int)(50 * k), 1.1f, pmRa,
			Capas.Brillo(new Color(0.85f, 0.83f, 0.78f), 0.5f * k, alinear: true, estirar: 10f, nucleo: 0.1f), 0.07f);
		_rayas.LocalCoords = true;

		// falda de polvo que rueda hacia fuera al pie del tornado
		var pmF = Capas.Cono(_rBase * 0.9f, 88f, 2f, 4f);
		pmF.DampingMin = 1.5f; pmF.DampingMax = 2.5f;
		pmF.Gravity = new Vector3(0, 0.3f, 0);
		pmF.ScaleMin = 0.9f * s; pmF.ScaleMax = 1.6f * s;
		pmF.ScaleCurve = Fx.Curva((0f, 0.5f), (1f, 1.3f));
		pmF.AngularVelocityMin = -50f; pmF.AngularVelocityMax = 50f;
		pmF.ColorRamp = pmR.ColorRamp;
		var falda = Ancla("Falda", _base + Vector3.Up * 0.2f, false);
		_falda = Emisor(falda, "Falda", (int)(50 * s * k), 1.4f, pmF, Capas.Humo(Polvo, PolvoOscuro, 0.45f), 1.2f);

		// al deshacerse: suelta escombros y el polvo se posa
		var pmS = Capas.Rebotar(Capas.Caja(new Vector3(_rCima * 0.6f, _alto * 0.35f, _rCima * 0.6f), Vector3.Up, 70f, 1f, 4f), 0.3f, 0.6f);
		pmS.EmissionShapeOffset = new Vector3(0, _alto * 0.45f, 0);
		pmS.Gravity = new Vector3(0, -9.8f, 0);
		pmS.RadialAccelMin = 1f; pmS.RadialAccelMax = 3f;
		pmS.AngularVelocityMin = -500f; pmS.AngularVelocityMax = 500f;
		pmS.ScaleMin = 0.5f; pmS.ScaleMax = 1.1f;
		_suelta = Capas.Rafaga(Emisor(Ancla("Suelta", _base, false), "Suelta", (int)(50 * k), 1.4f, pmS, matEsc, 0.12f), 0.6f);
		_suelta.CollisionBaseSize = 0.05f;
		var pmPo = Capas.Caja(new Vector3(_rCima * 0.7f, _alto * 0.3f, _rCima * 0.7f), Vector3.Down, 40f, 0.2f, 0.6f);
		pmPo.EmissionShapeOffset = new Vector3(0, _alto * 0.35f, 0);
		pmPo.Gravity = new Vector3(0, -0.6f, 0);
		pmPo.DampingMin = 0.5f; pmPo.DampingMax = 1f;
		pmPo.ScaleMin = 1.2f * s; pmPo.ScaleMax = 2f * s;
		pmPo.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.2f, new Color(1, 1, 1, 0.55f)), (1f, new Color(1, 1, 1, 0)));
		_posa = Capas.Rafaga(Emisor(Ancla("Posa", _base, false), "Posa", (int)(30 * s), 2f, pmPo, Capas.Humo(Polvo, PolvoOscuro, 0.35f), 1.3f), 0.5f);

		return new Fases { Carga = Aletear, Viaje = Rafaga, Sostener = Girar, Disipar = Deshacer, Residuo = 1.6f };
	}

	private ShaderMaterial Embudo(Node3D padre, float rBase, float rCima, float opacidad, float giro, float torsion, Color claro, Color oscuro)
	{
		var m = Fx.Material(Ruta + "embudo");
		m.SetShaderParameter("altura", _alto);
		m.SetShaderParameter("opacidad", opacidad * Mathf.Min(1.2f, 0.75f + 0.25f * C.K));
		m.SetShaderParameter("giro", giro);
		m.SetShaderParameter("torsion", torsion);
		m.SetShaderParameter("color_claro", claro);
		m.SetShaderParameter("color_oscuro", oscuro);
		m.SetShaderParameter("balanceo", 0.25f * C.S);
		m.SetShaderParameter("semilla", Rng.RandfRange(0f, 40f));
		m.SetShaderParameter("crecer", 0f);
		padre.AddChild(new MeshInstance3D
		{
			Mesh = new CylinderMesh { BottomRadius = rBase, TopRadius = rCima, Height = _alto, RadialSegments = 48, Rings = 24, CapTop = false, CapBottom = false },
			MaterialOverride = m,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			ExtraCullMargin = 3f,
		});
		return m;
	}

	protected override void AlCambiarFase(Fase f)
	{
		switch (f)
		{
			case Fase.Carga:
				_remolino.Emitting = true;
				break;
			case Fase.Viaje:
				_alas.Parar();
				_viento.Emitting = true;
				_paredPolvo.Emitting = _falda.Emitting = true;
				break;
			case Fase.Disipar:
				_paredPolvo.Emitting = _escombros.Emitting = _rayas.Emitting = _falda.Emitting = _remolino.Emitting = false;
				_suelta.Emitting = _posa.Emitting = true;
				break;
		}
	}

	protected override void Cargar(float t01)
	{
		_alas.Actualizar(t01 * F.Carga);
		_remolino.AmountRatio = 0.3f + 0.7f * t01;
	}

	protected override void Viajar(float t01)
	{
		if (t01 > 0.6f) _viento.Emitting = false;
		Crecer(0.6f * Fx.Suave(t01));
	}

	protected override void AlImpactar()
	{
		_escombros.Emitting = _rayas.Emitting = true;
		EmitSignal(SignalName.Sacudida, 0.08f * C.K * C.S, F.Sostener / C.V);
	}

	protected override void Sostener(float t01)
	{
		Crecer(0.6f + 0.4f * Fx.Suave(Fx.Clamp01(t01 * 3f)));
	}

	protected override void Disipar(float t01)
	{
		Crecer(1f);
		_matFuera.SetShaderParameter("deshacer", Fx.Suave(t01));
		_matDentro.SetShaderParameter("deshacer", Fx.Suave(Fx.Clamp01(t01 * 1.2f)));
	}

	private void Crecer(float c)
	{
		_matFuera.SetShaderParameter("crecer", c);
		_matDentro.SetShaderParameter("crecer", Fx.Clamp01(c * 1.1f - 0.05f));
	}

	protected override void CadaFotograma(float T)
	{
		float dt = Mathf.Max(0f, T - _ultimoT);
		_ultimoT = T;
		_matFuera.SetShaderParameter("tiempo", T);
		_matDentro.SetShaderParameter("tiempo", T);
		// los nodos giran: las partículas en coordenadas locales dan vueltas con ellos
		float acelera = Fx.Clamp01((T - F.Carga * 0.4f) / 1f);
		_giroPolvo.RotateY(-dt * Mathf.Tau * 0.6f * acelera);
		_giroLento.RotateY(-dt * Mathf.Tau * 1.0f);
		_giroRapido.RotateY(-dt * Mathf.Tau * 1.5f);
	}
}
