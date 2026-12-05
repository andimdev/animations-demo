using Godot;

namespace Animaciones.Ataques.Veneno;

/// <summary>
/// Bomba Fango: una bomba de desechos tóxicos, verde amarronada, viscosa y apestosa.
///   Carga    : el lodo se junta frente al lanzador (pegotes que llegan y se funden), la bomba crece,
///              tiembla como gelatina, gotea y suelta vapores.
///   Viaje    : la lanza directa al rival con un arco corto; gira, se deforma y va goteando.
///   Impacto  : revienta contra el cuerpo: pegotes que salpican y caen al suelo, lodo que resbala
///              por el cuerpo y un charco que se derrama alrededor del rival.
///   Sostener : el charco burbujea y corroe su borde; sube un hedor verde y morado.
///   Disipar  : el charco se evapora y el hedor se queda flotando un rato (Residuo).
/// Piezas de veneno/comun: lodo_toxico (la bomba), gota_lodo (pegotes), charco_toxico (el charco).
/// </summary>
[Ataque("bomba_fango", TipoElemental.Veneno, Nombre = "Bomba Fango")]
public partial class BombaFango : AtaqueEnFases
{
	const string Comun = "res://ataques/tipos/veneno/comun/";
	const float Formar = 1.4f;
	const float VelBomba = 11f;
	const float Charco = 2.0f;
	const float Evaporar = 1.4f;
	static readonly Color Toxico = new(0.55f, 0.9f, 0.12f);
	static readonly Color Pardo = new(0.36f, 0.38f, 0.1f);

	private Node3D _bomba;
	private MeshInstance3D _malla;
	private ShaderMaterial _matBomba, _matCharco;
	private GpuParticles3D _pegotes, _goteo, _vaporBomba, _estela, _salpica, _resbala, _gasVerde, _gasMorado, _burbujas;
	private LuzParpadeante _luz;
	private Vector3 _inicio, _sueloCharco;
	private float _radio, _destello, _tImpacto;

	protected override Fases Configurar()
	{
		float s = C.S, k = C.K;
		_radio = 0.42f * s;
		_inicio = C.Origen + C.Dir * (0.35f * s + _radio) + Vector3.Up * 0.1f * s;
		Capas.ColisionSuelo(this, C.Suelo, (C.Origen + C.Destino) * 0.5f);

		// --- la bomba --------------------------------------------------------------------------
		_bomba = Ancla("Bomba", _inicio, false);
		_matBomba = Fx.Material(Comun + "lodo_toxico");
		_matBomba.SetShaderParameter("semilla", Rng.RandfRange(0f, 50f));
		_matBomba.SetShaderParameter("radio", 0.01f);
		_malla = new MeshInstance3D
		{
			Mesh = new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 48, Rings = 24 },
			MaterialOverride = _matBomba,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
			ExtraCullMargin = 2f,
		};
		_bomba.AddChild(_malla);

		var gota = Gota(0.1f, false);
		var gotaEstirada = Gota(0.1f, true);

		// pegotes que llegan de alrededor y se funden en la bomba
		var pmP = Capas.Esfera(_radio * 3.5f, 0f, 0f, superficie: true);
		pmP.RadialAccelMin = -16f; pmP.RadialAccelMax = -11f;
		pmP.DampingMin = 2f; pmP.DampingMax = 3f;
		pmP.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
		pmP.ScaleMin = 0.6f * s; pmP.ScaleMax = 1.2f * s;
		pmP.ScaleCurve = Fx.Curva((0f, 0.3f), (0.3f, 1f), (1f, 0.4f));
		_pegotes = Emisor(_bomba, "Pegotes", (int)(26 * k), 0.4f, pmP, gotaEstirada, 0.12f);

		// goteo: gotas que se desprenden por abajo y caen al suelo
		var pmG = Capas.Rebotar(Capas.Esfera(_radio * 0.6f, 0f, 0.4f), 0f, 1f);
		pmG.EmissionShapeOffset = new Vector3(0, -_radio * 0.6f, 0);
		pmG.Gravity = new Vector3(0, -9f, 0);
		pmG.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
		pmG.ScaleMin = 0.5f * s; pmG.ScaleMax = 1f * s;
		_goteo = Emisor(_bomba, "Goteo", (int)(14 * k), 0.9f, pmG, gotaEstirada, 0.08f);
		_goteo.CollisionBaseSize = 0.02f;

		// vapores de la bomba
		var humoVerde = Capas.Humo(new Color(0.45f, 0.55f, 0.2f), new Color(0.18f, 0.22f, 0.07f), 0.5f);
		var humoMorado = Capas.Humo(new Color(0.5f, 0.32f, 0.55f), new Color(0.2f, 0.1f, 0.24f), 0.45f);
		var pmV = Capas.Esfera(_radio * 0.8f, 0.1f, 0.4f, superficie: true);
		pmV.Gravity = new Vector3(0, 0.8f, 0);
		pmV.ScaleMin = 0.35f * s; pmV.ScaleMax = 0.6f * s;
		pmV.ScaleCurve = Fx.Curva((0f, 0.4f), (1f, 1.3f));
		pmV.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.25f, new Color(1, 1, 1, 0.8f)), (1f, new Color(1, 1, 1, 0)));
		_vaporBomba = Emisor(_bomba, "Vapor", (int)(18 * k), 1.2f, pmV, humoVerde, 1f);

		// estela de goterones durante el vuelo
		var pmE = Capas.Rebotar(Capas.Esfera(_radio * 0.7f, 0f, 0.6f), 0f, 1f);
		pmE.Gravity = new Vector3(0, -8f, 0);
		pmE.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
		pmE.ScaleMin = 0.5f * s; pmE.ScaleMax = 1.1f * s;
		_estela = Emisor(_bomba, "Estela", (int)(40 * k), 0.8f, pmE, gotaEstirada, 0.1f);
		_estela.CollisionBaseSize = 0.02f;

		// --- el reventón ---------------------------------------------------------------------------
		var golpe = Ancla("Reventon", C.Choque);   // +Y hacia el rival
		golpe.GlobalTransform = new Transform3D(BaseConY(-C.Dir + Vector3.Up * 0.4f), C.Choque);
		var pmS = Capas.Rebotar(Capas.Cono(0.15f * s, 80f, 3f, 7f), 0f, 1f);
		pmS.Gravity = new Vector3(0, -11f, 0);
		pmS.DampingMin = 0.5f; pmS.DampingMax = 1f;
		pmS.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
		pmS.ScaleMin = 0.7f * s; pmS.ScaleMax = 1.8f * s;
		pmS.ScaleCurve = Fx.Curva((0f, 1f), (0.8f, 0.8f), (1f, 0f));
		_salpica = Capas.Rafaga(Emisor(golpe, "Salpica", (int)(70 * k), 1.4f, pmS, gotaEstirada, 0.13f), 0.97f);
		_salpica.CollisionBaseSize = 0.03f;
		// lodo que se queda pegado al cuerpo y resbala despacio
		var cuerpo = Ancla("Cuerpo", C.Destino, false);
		var pmR = Capas.Esfera(RadioObjetivo * 1.02f, 0f, 0.05f, superficie: true);
		pmR.Gravity = new Vector3(0, -1.2f, 0);
		pmR.DampingMin = 2f; pmR.DampingMax = 3f;
		pmR.ScaleMin = 0.8f * s; pmR.ScaleMax = 1.6f * s;
		pmR.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 1)), (0.75f, new Color(1, 1, 1, 1)), (1f, new Color(1, 1, 1, 0)));
		_resbala = Capas.Rafaga(Emisor(cuerpo, "Resbala", (int)(45 * k), 1.8f, pmR, gota, 0.14f), 1f);

		// --- el charco y el hedor --------------------------------------------------------------------
		_sueloCharco = new Vector3(C.Destino.X, C.Suelo + 0.012f, C.Destino.Z);
		float tamCharco = (RadioObjetivo * 2.6f + 0.9f * s) * 2f;
		_matCharco = Fx.Material(Comun + "charco_toxico");
		_matCharco.SetShaderParameter("semilla", Rng.RandfRange(0f, 50f));
		var charco = new MeshInstance3D
		{
			Name = "Charco",
			Mesh = new PlaneMesh { Size = new Vector2(tamCharco, tamCharco) },
			MaterialOverride = _matCharco,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			Visible = false,
		};
		AddChild(charco);
		charco.GlobalTransform = new Transform3D(Basis.Identity.Rotated(Vector3.Up, Rng.RandfRange(0f, Mathf.Tau)), _sueloCharco);
		_charco = charco;

		var pie = Ancla("Hedor", _sueloCharco, false);
		ParticleProcessMaterial Gas(float alto)
		{
			var pm = Capas.Caja(new Vector3(tamCharco * 0.3f, 0.05f, tamCharco * 0.3f), Vector3.Up, 25f, 0.2f, 0.6f);
			pm.Gravity = new Vector3(0, alto, 0);
			pm.DampingMin = 0.3f; pm.DampingMax = 0.6f;
			pm.ScaleMin = 0.9f * s; pm.ScaleMax = 1.6f * s;
			pm.ScaleCurve = Fx.Curva((0f, 0.4f), (1f, 1.4f));
			pm.AngularVelocityMin = -30f; pm.AngularVelocityMax = 30f;
			pm.TurbulenceEnabled = true;
			pm.TurbulenceNoiseStrength = 1.5f;
			pm.TurbulenceInfluenceMin = 0.04f; pm.TurbulenceInfluenceMax = 0.1f;
			pm.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.25f, new Color(1, 1, 1, 0.7f)), (1f, new Color(1, 1, 1, 0)));
			return pm;
		}
		_gasVerde = Emisor(pie, "HedorVerde", (int)(34 * k), 2.6f, Gas(0.35f), humoVerde, 1f);
		_gasMorado = Emisor(pie, "HedorMorado", (int)(24 * k), 2.8f, Gas(0.25f), humoMorado, 1f);
		// burbujas que saltan del charco
		var pmB = Capas.Caja(new Vector3(tamCharco * 0.25f, 0.02f, tamCharco * 0.25f), Vector3.Up, 15f, 0.6f, 1.4f);
		pmB.Gravity = new Vector3(0, -4f, 0);
		pmB.ScaleMin = 0.4f * s; pmB.ScaleMax = 0.8f * s;
		_burbujas = Emisor(pie, "Burbujas", (int)(20 * k), 0.5f, pmB, gota, 0.07f);

		_luz = LuzViva(_inicio, Toxico, 3.5f * s, 0.3f);

		return new Fases
		{
			Carga = Formar,
			Viaje = Mathf.Max(0.12f, _inicio.DistanceTo(C.Choque) / VelBomba),
			Sostener = Charco,
			Disipar = Evaporar,
			Residuo = 2.4f,
		};
	}

	private MeshInstance3D _charco;

	private static ShaderMaterial Gota(float toxico, bool alinear)
	{
		var m = Fx.Material("res://ataques/tipos/veneno/comun/gota_lodo");
		m.SetShaderParameter("toxico", toxico);
		m.SetShaderParameter("alinear", alinear ? 1f : 0f);
		m.SetShaderParameter("estirar", 1.8f);
		return m;
	}

	protected override void AlCambiarFase(Fase f)
	{
		switch (f)
		{
			case Fase.Carga:
				_pegotes.Emitting = _goteo.Emitting = _vaporBomba.Emitting = true;
				break;
			case Fase.Viaje:
				_pegotes.Emitting = _goteo.Emitting = false;
				_estela.Emitting = true;
				break;
			case Fase.Disipar:
				_gasVerde.Emitting = _gasMorado.Emitting = _burbujas.Emitting = false;
				break;
		}
	}

	protected override void Cargar(float t01)
	{
		// crece a borbotones: cada pegote que llega la hincha un poco
		float crece = Fx.Suave(Fx.Clamp01(t01 / 0.85f));
		float pulso = 1f + 0.06f * Mathf.Sin(t01 * 38f) * (1f - t01 * 0.5f);
		_matBomba.SetShaderParameter("radio", Mathf.Max(0.02f, _radio * crece * pulso));
		_matBomba.SetShaderParameter("temblor", 0.35f - 0.12f * crece);
		_luz.Energia = 1.2f * C.K * crece;
	}

	protected override void Viajar(float t01)
	{
		float u = t01;
		var recta = _inicio.Lerp(C.Choque, u);
		float arco = 0.12f * _inicio.DistanceTo(C.Choque) * 4f * u * (1f - u);
		_bomba.GlobalPosition = recta + Vector3.Up * arco;
		_bomba.Rotation = new Vector3(u * 7f, u * 3f, 0f);
		_matBomba.SetShaderParameter("radio", _radio);
		_matBomba.SetShaderParameter("temblor", 0.32f);
		_luz.Colocar(_bomba.GlobalPosition);
		_luz.Energia = 1.2f * C.K;
	}

	protected override void AlImpactar()
	{
		_malla.Visible = false;
		_estela.Emitting = _vaporBomba.Emitting = false;
		_salpica.Emitting = _resbala.Emitting = true;
		_charco.Visible = true;
		_gasVerde.Emitting = _gasMorado.Emitting = _burbujas.Emitting = true;
		_luz.Colocar(C.Choque - C.Dir * 0.4f);
		_destello = 2.5f * C.K;
		_tImpacto = F.Carga + F.Viaje;
		EmitSignal(SignalName.Sacudida, 0.2f * C.K * Mathf.Sqrt(C.S), 0.3f / C.V);
	}

	protected override void Sostener(float t01) => Derramar(t01 * F.Sostener);
	protected override void Disipar(float t01)
	{
		Derramar(F.Sostener + t01 * F.Disipar);
		_matCharco.SetShaderParameter("secado", Fx.Suave(t01));
	}

	private void Derramar(float t)
	{
		// el líquido se derrama rápido y luego sigue avanzando despacio
		float rapido = 1f - Mathf.Exp(-t / 0.12f);
		_matCharco.SetShaderParameter("frente", 0.85f * rapido + 0.2f * Fx.Clamp01(t / 2f));
	}

	protected override void CadaFotograma(float T)
	{
		_matBomba.SetShaderParameter("tiempo", T);
		_matCharco.SetShaderParameter("tiempo", T);
		if (_tImpacto > 0f)
		{
			_destello *= 0.9f;
			_luz.Energia = _destello + (FaseActual == Fase.Sostener ? 0.6f * C.K : 0f);
		}
	}
}
