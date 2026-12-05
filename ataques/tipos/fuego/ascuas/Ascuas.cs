using Godot;

namespace Animaciones.Ataques.Fuego;

/// <summary>
/// Ascuas: una bola de fuego escupida hacia el rival (referencia: Fireball de Ultra Elements).
///   Carga    : la llama se concentra en la boca; lenguas y chispas se juntan y la bola crece.
///   Viaje    : un escupitajo de llamas al soltarla, y la bola vuela en un arco suave con una cola de
///              lenguas, brasas que caen y una estela de humo que queda en el aire.
///   Impacto  : explota en el cuerpo del rival: fogonazo, bola de fuego que se expande y sube,
///              onda de distorsión, chispas que rebotan en el suelo y una quemadura pequeña.
///   Disipar  : las llamas se apagan, quedan brasas flotando y chispas pequeñas.
///   Residuo  : el humo (de la estela y de la explosión) sube y se desvanece por completo.
/// </summary>
[Ataque("ascuas", TipoElemental.Fuego, Nombre = "Ascuas")]
public partial class Ascuas : AtaqueEnFases
{
	const string Comun = "res://ataques/tipos/fuego/comun/";
	const float VelBola = 13f;     // m/s en tiempo de ataque
	const float Concentrar = 0.45f;
	const float Explosion = 1.3f;
	const float VidaHumo = 3.2f;

	private Node3D _bola;
	private MeshInstance3D _malla;
	private ShaderMaterial _matBola, _marca;
	private GpuParticles3D _junta, _escupe, _lenguas, _brasasCola, _humoEstela;
	private GpuParticles3D _fogonazo, _explota, _sube, _humo, _chispas, _flotan, _onda;
	private LuzParpadeante _luzBola, _luzExplosion;
	private Vector3 _ultima;
	private float _arco;

	protected override Fases Configurar()
	{
		float s = C.S, k = C.K;
		float radio = 0.28f * s;
		_arco = 0.06f * C.Alcance;
		var suelo = new Vector3(C.Choque.X, C.Suelo, C.Choque.Z);
		Capas.ColisionSuelo(this, C.Suelo, (C.Origen + C.Destino) * 0.5f);

		// --- la bola ---------------------------------------------------------------------------
		_bola = Ancla("Bola", C.Origen);
		_matBola = Fx.Material(Comun + "bola_fuego");
		_matBola.SetShaderParameter("radio", radio);
		_matBola.SetShaderParameter("crecer", 0f);
		_matBola.SetShaderParameter("energia", 0.55f * k);
		_matBola.SetShaderParameter("semilla", Rng.RandfRange(0f, 50f));
		_malla = new MeshInstance3D
		{
			Mesh = new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 32, Rings = 16 },
			MaterialOverride = _matBola,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			ExtraCullMargin = 2f,
		};
		_bola.AddChild(_malla);

		// carga: lenguas y chispas que se juntan en la boca
		var pmJ = Capas.Esfera(0.55f * s, 0f, 0f, superficie: true);
		pmJ.RadialAccelMin = -14f; pmJ.RadialAccelMax = -9f;
		pmJ.DampingMin = 2f; pmJ.DampingMax = 3f;
		pmJ.ScaleMin = 0.25f * s; pmJ.ScaleMax = 0.45f * s;
		pmJ.ScaleCurve = Fx.Curva((0f, 1f), (1f, 0.3f));
		_junta = Emisor(_bola, "SeJunta", (int)(40 * k), 0.3f, pmJ, Capas.Llama(0.16f * k, 2800f, 1500f, 0.7f), 1f);

		// escupitajo: un golpe de llama hacia delante al soltar la bola
		var pmE = Capas.Cono(0.05f, 18f, 5f, 9f);
		pmE.DampingMin = 6f; pmE.DampingMax = 9f;
		pmE.ScaleMin = 0.35f * s; pmE.ScaleMax = 0.6f * s;
		pmE.ScaleCurve = Fx.Curva((0f, 0.5f), (1f, 1f));
		pmE.Gravity = new Vector3(0, 1.5f, 0);
		_escupe = Capas.Rafaga(Emisor(Ancla("Boca", C.Origen), "Escupe", (int)(26 * k), 0.4f, pmE,
			Capas.Llama(0.16f * k, 2900f, 1100f, 0.45f), 1f), 0.95f);

		// cola de lenguas (en coordenadas del mundo: quedan atrás al avanzar)
		var pmL = Capas.Esfera(radio * 0.6f, 0.3f, 1f);
		pmL.Direction = Vector3.Down;   // hacia atrás de la bola
		pmL.Spread = 25f;
		pmL.Gravity = new Vector3(0, 1.2f, 0);
		pmL.AngularVelocityMin = -150f; pmL.AngularVelocityMax = 150f;
		pmL.ScaleMin = 0.45f * s; pmL.ScaleMax = 0.7f * s;
		pmL.ScaleCurve = Fx.Curva((0f, 1f), (1f, 0.35f));
		_lenguas = Emisor(_bola, "Lenguas", (int)(70 * k), 0.24f, pmL, Capas.Llama(0.13f * k, 2600f, 1050f, 0.5f, 1f), 1f);
		_lenguas.FixedFps = 0;

		var pmB = Capas.Rebotar(Capas.Esfera(radio * 0.5f, 0.5f, 1.8f), 0.35f, 0.5f);
		pmB.Gravity = new Vector3(0, -6f, 0);
		pmB.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
		pmB.ColorRamp = Fx.Gradiente((0f, new Color(1f, 0.85f, 0.5f)), (0.6f, new Color(1f, 0.35f, 0.08f)), (1f, new Color(0.5f, 0.08f, 0.02f)));
		_brasasCola = Emisor(_bola, "BrasasCola", (int)(30 * k), 0.9f, pmB,
			Capas.Brillo(new Color(1f, 0.5f, 0.18f), 4f * k, alinear: true, estirar: 3f), 0.04f);
		_brasasCola.FixedFps = 0;
		_brasasCola.CollisionBaseSize = 0.02f;

		// estela de humo: queda colgando en el aire, sube un poco y se desvanece
		var pmH = Capas.Esfera(radio * 0.4f, 0.05f, 0.25f);
		pmH.Gravity = new Vector3(0, 0.45f, 0);
		pmH.ScaleMin = 0.85f * s; pmH.ScaleMax = 1.25f * s;
		pmH.ScaleCurve = Fx.Curva((0f, 0.55f), (1f, 1.6f));
		pmH.AngularVelocityMin = -25f; pmH.AngularVelocityMax = 25f;
		pmH.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.12f, new Color(1, 1, 1, 0.9f)), (0.55f, new Color(1, 1, 1, 0.45f)), (1f, new Color(1, 1, 1, 0)));
		pmH.TurbulenceEnabled = true;
		pmH.TurbulenceNoiseStrength = 1.2f;
		pmH.TurbulenceInfluenceMin = 0.02f; pmH.TurbulenceInfluenceMax = 0.05f;
		_humoEstela = Emisor(_bola, "HumoEstela", (int)(320 * s), VidaHumo, pmH,
			Capas.Humo(new Color(0.5f, 0.48f, 0.46f), new Color(0.16f, 0.15f, 0.14f), 0.85f, 0.35f), 1f);
		_humoEstela.FixedFps = 0;

		// --- explosión -------------------------------------------------------------------------
		var golpe = Ancla("Explosion", C.Choque, false);
		var pmF = Capas.Esfera(0.05f);
		pmF.ScaleMin = 1.5f * s; pmF.ScaleMax = 1.8f * s;
		pmF.ScaleCurve = Fx.Curva((0f, 0.5f), (1f, 1f));
		pmF.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 1)), (1f, new Color(1, 1, 1, 0)));
		_fogonazo = Capas.Rafaga(Emisor(golpe, "Fogonazo", 3, 0.18f, pmF,
			Capas.Brillo(new Color(1f, 0.6f, 0.25f), 0.5f * k, nucleo: 0.05f), 1f), 1f);

		var pmX = Capas.Esfera(0.25f * s, 3f, 7f * s);
		pmX.DampingMin = 7f; pmX.DampingMax = 10f;
		pmX.Gravity = new Vector3(0, 2.5f, 0);
		pmX.AngularVelocityMin = -120f; pmX.AngularVelocityMax = 120f;
		pmX.ScaleMin = 0.8f * s; pmX.ScaleMax = 1.4f * s;
		pmX.ScaleCurve = Fx.Curva((0f, 0.4f), (0.3f, 1f), (1f, 1.2f));
		_explota = Capas.Rafaga(Emisor(golpe, "BolaExplosion", (int)(80 * k * (0.7f + 0.3f * s)), 0.8f, pmX,
			Capas.Llama(0.2f * k, 3600f, 1000f, 0.45f, 1f), 1f), 0.97f);

		// segunda ola: llamas que suben enroscándose (el hongo)
		var pmS = Capas.Esfera(0.5f * s, 0.5f, 1.5f);
		pmS.Gravity = new Vector3(0, 4f, 0);
		pmS.DampingMin = 1f; pmS.DampingMax = 2f;
		pmS.AngularVelocityMin = -90f; pmS.AngularVelocityMax = 90f;
		pmS.ScaleMin = 0.8f * s; pmS.ScaleMax = 1.3f * s;
		pmS.ScaleCurve = Fx.Curva((0f, 0.5f), (0.4f, 1f), (1f, 0.8f));
		pmS.TurbulenceEnabled = true;
		pmS.TurbulenceNoiseStrength = 2.5f;
		pmS.TurbulenceInfluenceMin = 0.06f; pmS.TurbulenceInfluenceMax = 0.12f;
		_sube = Capas.Rafaga(Emisor(golpe, "Sube", (int)(36 * k * s), 1f, pmS,
			Capas.Llama(0.11f * k, 2300f, 950f, 0.4f, 1.1f), 1.1f), 0.6f);

		// humo de la explosión: con brasa por debajo al nacer, sube y se desvanece del todo
		var pmHu = Capas.Esfera(0.6f * s, 0.4f, 1.4f);
		pmHu.Gravity = new Vector3(0, 1.4f, 0);
		pmHu.DampingMin = 1f; pmHu.DampingMax = 1.6f;
		pmHu.ScaleMin = 1.3f * s; pmHu.ScaleMax = 2.1f * s;
		pmHu.ScaleCurve = Fx.Curva((0f, 0.4f), (1f, 1.5f));
		pmHu.AngularVelocityMin = -30f; pmHu.AngularVelocityMax = 30f;
		pmHu.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.15f, new Color(1, 1, 1, 1)), (0.6f, new Color(1, 1, 1, 0.5f)), (1f, new Color(1, 1, 1, 0)));
		pmHu.TurbulenceEnabled = true;
		pmHu.TurbulenceNoiseStrength = 1.5f;
		pmHu.TurbulenceInfluenceMin = 0.03f; pmHu.TurbulenceInfluenceMax = 0.06f;
		_humo = Capas.Rafaga(Emisor(golpe, "Humo", (int)(55 * s * (0.8f + 0.2f * k)), VidaHumo, pmHu,
			Capas.Humo(new Color(0.42f, 0.4f, 0.38f), new Color(0.1f, 0.09f, 0.085f), 0.95f, 0.8f), 1.3f), 0.4f);

		// chispas pequeñas que saltan y rebotan, brasas que quedan flotando
		var pmC = Capas.Rebotar(Capas.Esfera(0.15f * s, 3f, 8f), 0.4f, 0.35f);
		pmC.Direction = new Vector3(0, 0.6f, 0) - C.Dir;   // salen hacia atrás y arriba
		pmC.Spread = 75f;
		pmC.Gravity = new Vector3(0, -9.8f, 0);
		pmC.DampingMin = 0.5f; pmC.DampingMax = 1.2f;
		pmC.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
		pmC.ColorRamp = Fx.Gradiente((0f, new Color(1f, 0.95f, 0.7f)), (0.5f, new Color(1f, 0.55f, 0.15f)), (1f, new Color(0.7f, 0.12f, 0.02f)));
		_chispas = Capas.Rafaga(Emisor(golpe, "Chispas", (int)(120 * k), 1.3f, pmC,
			Capas.Brillo(new Color(1f, 0.6f, 0.25f), 7f * k, alinear: true, estirar: 4f), 0.035f), 0.95f);
		_chispas.CollisionBaseSize = 0.02f;
		var pmFl = Capas.Esfera(0.7f * s, 0.2f, 0.8f);
		pmFl.Gravity = new Vector3(0, 0.6f, 0);
		pmFl.DampingMin = 0.8f; pmFl.DampingMax = 1.4f;
		pmFl.TurbulenceEnabled = true;
		pmFl.TurbulenceNoiseStrength = 3f;
		pmFl.TurbulenceInfluenceMin = 0.1f; pmFl.TurbulenceInfluenceMax = 0.2f;
		pmFl.ColorRamp = Fx.Gradiente((0f, new Color(1f, 0.8f, 0.4f)), (0.7f, new Color(1f, 0.3f, 0.05f)), (1f, new Color(0.4f, 0.05f, 0f, 0f)));
		_flotan = Capas.Rafaga(Emisor(golpe, "BrasasFlotan", (int)(45 * k), 2.2f, pmFl,
			Capas.Brillo(new Color(1f, 0.5f, 0.15f), 5f * k, centelleo: 0.5f), 0.05f), 0.7f);

		// onda de choque (distorsión): se dibuja antes que el fuego
		var pmO = Capas.Esfera(0.05f);
		pmO.ScaleMin = 3.2f * s; pmO.ScaleMax = 3.2f * s;
		pmO.ScaleCurve = Fx.Curva((0f, 0.15f), (1f, 1f));
		pmO.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 1)), (1f, new Color(1, 1, 1, 0)));
		_onda = Capas.Rafaga(Emisor(golpe, "Onda", 2, 0.35f, pmO, Capas.Distorsion(0.035f * k), 1f), 1f);
		_onda.SortingOffset = -100f;

		_marca = Capas.MarcaSuelo(this, suelo + Vector3.Up * 0.012f, new Vector2(1.6f * s, 1.6f * s), Vector3.Forward, 1,
			new Color(0.04f, 0.03f, 0.025f), Colors.Black, new Color(1f, 0.4f, 0.08f), Rng.RandfRange(0f, 100f));
		_marca.SetShaderParameter("opacidad", 0f);

		_luzBola = LuzViva(C.Origen, new Color(1f, 0.55f, 0.2f), 4f * s, 0.3f);
		_luzExplosion = LuzViva(C.Choque - C.Dir * 0.4f + Vector3.Up * 0.3f, new Color(1f, 0.5f, 0.15f), 7f * s, 0.4f, 0.1f);

		return new Fases
		{
			Carga = Concentrar,
			Viaje = C.Alcance / VelBola,
			Sostener = 0.05f,
			Disipar = Explosion,
			Residuo = VidaHumo + 0.4f,
		};
	}

	protected override void AlCambiarFase(Fase f)
	{
		switch (f)
		{
			case Fase.Carga:
				_junta.Emitting = true;
				break;
			case Fase.Viaje:
				_junta.Emitting = false;
				_escupe.Emitting = true;
				_lenguas.Emitting = _brasasCola.Emitting = _humoEstela.Emitting = true;
				EmitSignal(SignalName.Sacudida, 0.05f * C.K, 0.15f / C.V);
				break;
		}
	}

	protected override void Cargar(float t01)
	{
		float crece = Fx.Suave(t01);
		_matBola.SetShaderParameter("crecer", 0.15f + 0.85f * crece);
		_matBola.SetShaderParameter("cola", 0.3f);
		_bola.GlobalPosition = C.Origen + C.Dir * 0.15f * crece;
		_ultima = _bola.GlobalPosition;
		_luzBola.Colocar(_bola.GlobalPosition);
		_luzBola.Energia = 1.6f * C.K * crece;
	}

	protected override void Viajar(float t01)
	{
		var pos = C.Origen.Lerp(C.Choque, t01) + Vector3.Up * (_arco * 4f * t01 * (1f - t01));
		var vel = pos - _ultima;
		if (vel.LengthSquared() > 1e-6f)
			_bola.GlobalTransform = new Transform3D(BaseConY(vel), pos);
		else
			_bola.GlobalPosition = pos;
		_ultima = pos;
		_matBola.SetShaderParameter("crecer", 1f);
		_matBola.SetShaderParameter("cola", Mathf.Lerp(0.3f, 1.5f, Fx.Clamp01(t01 * 4f)));
		_luzBola.Colocar(pos);
		_luzBola.Energia = 2.2f * C.K;
	}

	protected override void AlImpactar()
	{
		float k = C.K, s = C.S;
		_malla.Visible = false;
		_lenguas.Emitting = _brasasCola.Emitting = _humoEstela.Emitting = false;
		_fogonazo.Emitting = _explota.Emitting = _sube.Emitting = _humo.Emitting = true;
		_chispas.Emitting = _flotan.Emitting = _onda.Emitting = true;
		_luzBola.Energia = 0f;
		EmitSignal(SignalName.Sacudida, 0.22f * k * Mathf.Sqrt(s), 0.35f / C.V);
		EmitSignal(SignalName.Destello, 0.22f * Mathf.Min(k, 1.5f));
	}

	protected override void CadaFotograma(float T)
	{
		float desde = T - F.Carga - F.Viaje;
		if (desde < 0f) return;
		// luz: pico al explotar y se apaga con parpadeo
		_luzExplosion.Energia = C.K * (7f * Mathf.Exp(-desde / 0.12f) + 2f * Mathf.Exp(-desde / 0.6f));
		// quemadura pequeña bajo el rival: aparece y sus venas se enfrían
		_marca.SetShaderParameter("frente", Fx.Suave(Fx.Clamp01(desde / 0.3f)));
		_marca.SetShaderParameter("opacidad", 0.85f * (1f - Fx.Clamp01((desde - (F.Sostener + Explosion - 0.5f)) / 0.5f)));
		_marca.SetShaderParameter("energia", C.K * Mathf.Exp(-desde / 0.9f));
	}
}
