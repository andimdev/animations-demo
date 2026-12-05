using Godot;

namespace Animaciones.Ataques.Bicho;

/// <summary>
/// Tijera X: dos zarpazos que se cruzan en X sobre el cuerpo del rival. Animación sencilla y rápida.
///   Carga    : las garras se cargan de luz verde frente al lanzador (motas que convergen, luz).
///   Viaje    : el golpe es a bocajarro: primer zarpazo en diagonal y el segundo cruzado.
///   Impacto  : la X brilla y suelta un destello verde claro, seguido de una explosión de energía
///              verde muy ligera (el daño llega aquí, no con el primer zarpazo).
///   Sostener : la X sigue brillando un instante.
///   Disipar  : la X se adelgaza y se apaga; quedan motas verdes flotando.
/// Los tajos son quads que miran a la cámara (shader zarpazo), colocados delante del rival.
/// </summary>
[Ataque("tijera_x", TipoElemental.Bicho, Nombre = "Tijera X")]
public partial class TijeraX : AtaqueEnFases
{
	const string Ruta = "res://ataques/tipos/bicho/tijera_x/";
	const float Trazo = 0.09f;        // lo que tarda en dibujarse un zarpazo
	const float Entre = 0.17f;        // separación entre los dos zarpazos
	const float Pausa = 0.05f;       // de la carga al primer zarpazo
	const float Estalla = 0.36f;     // cuándo estalla la X (desde el primer zarpazo)
	static readonly Color Verde = new(0.55f, 1f, 0.35f);
	static readonly Color VerdeClaro = new(0.85f, 1f, 0.7f);

	private readonly MeshInstance3D[] _tajos = new MeshInstance3D[2];
	private readonly float[] _giro = new float[2];
	private GpuParticles3D _carga, _chispasA, _chispasB, _fogonazo, _energia, _motas;
	private Node3D _centroX;
	private LuzParpadeante _luzGarras, _luzX;
	private float _largo, _destelloLuz;
	private bool _a, _b, _estallo;

	protected override Vector3 CalcularChoque(Vector3 origen, Vector3 destino, Vector3 dir, float dist) => destino;

	protected override Fases Configurar()
	{
		float s = C.S, k = C.K;
		_largo = (RadioObjetivo * 3f + 0.5f) * Mathf.Sqrt(s);
		Capas.ColisionSuelo(this, C.Suelo, C.Destino);

		// --- los dos tajos ------------------------------------------------------------------
		var mat = Fx.Material(Ruta + "zarpazo");
		mat.SetShaderParameter("energia", 0.75f * k);
		mat.SetShaderParameter("color_filo", Verde);
		mat.SetShaderParameter("color_nucleo", VerdeClaro);
		var quad = new QuadMesh { Size = Vector2.One };
		_giro[0] = -0.78f + Rng.RandfRange(-0.1f, 0.1f);           // de arriba a la izquierda hacia abajo a la derecha
		_giro[1] = Mathf.Pi + 0.78f + Rng.RandfRange(-0.1f, 0.1f); // de arriba a la derecha hacia abajo a la izquierda
		_centroX = Ancla("CentroX", C.Destino, false);
		for (int i = 0; i < 2; i++)
		{
			var t = new MeshInstance3D { Name = "Zarpazo" + i, Mesh = quad, MaterialOverride = mat, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 3f };
			_centroX.AddChild(t);
			t.Scale = Vector3.One * _largo;
			t.SetInstanceShaderParameter("giro", _giro[i]);
			t.SetInstanceShaderParameter("semilla", Rng.RandfRange(0f, 50f));
			t.SetInstanceShaderParameter("revelado", 0f);
			t.SetInstanceShaderParameter("desvanecer", 0f);
			_tajos[i] = t;
		}

		// --- carga: motas verdes que convergen frente al lanzador ---------------------------------
		var garras = Ancla("Garras", C.Origen + C.Dir * 0.3f * s, false);
		var pmC = Capas.Esfera(0.7f * s, 0f, 0f, superficie: true);
		pmC.RadialAccelMin = -14f; pmC.RadialAccelMax = -9f;
		pmC.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
		pmC.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.3f, new Color(1, 1, 1, 1)), (1f, new Color(1, 1, 1, 0)));
		_carga = Emisor(garras, "Carga", (int)(40 * k), 0.3f, pmC, Capas.Brillo(Verde, 4f * k, alinear: true, estirar: 4f), 0.035f);

		// --- chispas de cada tajo -----------------------------------------------------------------
		ParticleProcessMaterial Chispas()
		{
			var pm = Capas.Rebotar(Capas.Esfera(0.25f * s, 2.5f, 6f), 0.3f, 0.5f);
			pm.Gravity = new Vector3(0, -7f, 0);
			pm.DampingMin = 2f; pm.DampingMax = 4f;
			pm.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
			pm.ColorRamp = Fx.Gradiente((0f, VerdeClaro), (0.6f, Verde), (1f, new Color(0.2f, 0.6f, 0.1f, 0f)));
			return pm;
		}
		var brillo = Capas.Brillo(Verde, 5f * k, alinear: true, estirar: 4f);
		_chispasA = Capas.Rafaga(Emisor(_centroX, "ChispasA", (int)(25 * k), 0.45f, Chispas(), brillo, 0.03f), 0.9f);
		_chispasB = Capas.Rafaga(Emisor(_centroX, "ChispasB", (int)(25 * k), 0.45f, Chispas(), brillo, 0.03f), 0.9f);
		_chispasA.CollisionBaseSize = _chispasB.CollisionBaseSize = 0.02f;

		// --- destello de la X y explosión ligera de energía verde ---------------------------------
		var pmF = Capas.Esfera(0.02f);
		pmF.ScaleMin = 0.8f * _largo; pmF.ScaleMax = 0.95f * _largo;
		pmF.ScaleCurve = Fx.Curva((0f, 0.25f), (0.3f, 1f), (1f, 0.8f));
		pmF.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 1)), (1f, new Color(1, 1, 1, 0)));
		_fogonazo = Capas.Rafaga(Emisor(_centroX, "Fogonazo", 2, 0.3f, pmF, Capas.Brillo(VerdeClaro, 0.18f * k, nucleo: 0.04f), 1f), 1f);
		var pmE = Capas.Esfera(0.15f * s, 1.5f, 3.5f);
		pmE.DampingMin = 3f; pmE.DampingMax = 5f;
		pmE.Gravity = new Vector3(0, 0.6f, 0);
		pmE.ScaleMin = 0.6f; pmE.ScaleMax = 1.4f;
		pmE.ColorRamp = Fx.Gradiente((0f, VerdeClaro), (0.4f, Verde), (1f, new Color(0.15f, 0.5f, 0.1f, 0f)));
		_energia = Capas.Rafaga(Emisor(_centroX, "Energia", (int)(45 * k), 0.6f, pmE, Capas.Brillo(Verde, 3.5f * k, nucleo: 0.3f), 0.07f), 0.95f);
		var pmM = Capas.Esfera(_largo * 0.35f, 0.2f, 0.7f);
		pmM.Gravity = new Vector3(0, 0.5f, 0);
		pmM.DampingMin = 0.8f; pmM.DampingMax = 1.2f;
		pmM.TurbulenceEnabled = true;
		pmM.TurbulenceNoiseStrength = 2f;
		pmM.TurbulenceInfluenceMin = 0.05f; pmM.TurbulenceInfluenceMax = 0.12f;
		pmM.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.2f, new Color(1, 1, 1, 1)), (1f, new Color(1, 1, 1, 0)));
		_motas = Capas.Rafaga(Emisor(_centroX, "Motas", (int)(25 * k), 1.3f, pmM, Capas.Brillo(Verde, 3f * k, centelleo: 0.7f), 0.04f), 0.7f);

		_luzGarras = LuzViva(C.Origen + C.Dir * 0.3f * s, Verde, 3f * s, 0.3f);
		_luzX = LuzViva(C.Destino - C.Dir * (RadioObjetivo + 0.5f), Verde, 5f * s, 0.2f);

		// los zarpazos van en el Viaje: el Impacto (daño, destello del rival) llega con el estallido de la X
		return new Fases { Carga = 0.4f, Viaje = Pausa + Estalla, Sostener = 0.24f, Disipar = 0.5f, Residuo = 0.9f };
	}

	protected override void AlCambiarFase(Fase f)
	{
		switch (f)
		{
			case Fase.Carga: _carga.Emitting = true; break;
			case Fase.Viaje: _carga.Emitting = false; break;
		}
	}

	protected override void Cargar(float t01) => _luzGarras.Energia = 2.5f * C.K * Fx.Suave(t01);

	protected override void CadaFotograma(float T)
	{
		// el centro de la X va delante del rival, del lado de la cámara
		var cam = GetViewport()?.GetCamera3D();
		var hacia = cam != null ? (cam.GlobalPosition - C.Destino) : -C.Dir;
		hacia.Y *= 0.3f;
		_centroX.GlobalPosition = C.Destino + hacia.Normalized() * (RadioObjetivo + 0.08f);

		if (FaseActual == Fase.Carga) return;
		float t = T - (F.Carga + Pausa);
		if (t > 0f) _luzGarras.Energia *= 0.85f;
		Tajo(0, t, ref _a, _chispasA);
		Tajo(1, t - Entre, ref _b, _chispasB);

		if (!_estallo && t >= Estalla)
		{
			_estallo = true;
			_fogonazo.Emitting = _energia.Emitting = _motas.Emitting = true;
			_destelloLuz = 2.5f * C.K;
			EmitSignal(SignalName.Destello, 0.12f);
			EmitSignal(SignalName.Sacudida, 0.12f * C.K, 0.15f / C.V);
		}
		_destelloLuz *= 0.86f;
		_luzX.Energia = _destelloLuz;
	}

	private void Tajo(int i, float t, ref bool salio, GpuParticles3D chispas)
	{
		var tajo = _tajos[i];
		if (t < 0f) return;
		if (!salio)
		{
			salio = true;
			tajo.Visible = true;
			chispas.Emitting = true;
			_destelloLuz = Mathf.Max(_destelloLuz, 1.2f * C.K);
			EmitSignal(SignalName.Sacudida, 0.08f * C.K, 0.1f / C.V);
		}
		tajo.SetInstanceShaderParameter("revelado", Fx.Clamp01(t / Trazo) * 1.05f);
		// el tajo dura hasta poco después del destello y se apaga en el Disipar
		float apagar = Fx.Clamp01((t - (Estalla - i * Entre) - 0.12f) / 0.45f);
		tajo.SetInstanceShaderParameter("desvanecer", Fx.Suave(apagar));
		tajo.Visible = apagar < 1f;
	}
}
