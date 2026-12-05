using System.Collections.Generic;
using Godot;

namespace Animaciones.Ataques.Electrico;

/// <summary>
/// Trueno, sobre la plantilla AtaqueEnFases (referencia: Thunderstrike y la nube de Thunderstorm).
///   Carga    : una nube negra se forma sobre el objetivo en tres capas (vientre oscuro, cimas iluminadas
///              y jirones bajos), relampaguea por dentro, empieza a llover y motas ionizadas bajan.
///   Viaje    : el líder escalonado baja tenue y violeta, a tirones.
///   Sostener : el trazo de retorno sube cegador y siguen re-descargas por el mismo canal; el canal
///              residual se enfría a rosa. Luego, con probabilidad, un segundo trueno más pequeño y
///              corto y, solo si cayó el segundo, un tercero crítico enorme que deja arcos eléctricos
///              reptando por el suelo y chispas que se dispersan por la tierra alrededor del objetivo.
///   Disipar  : la nube se deshace, queda humo y la quemadura de Lichtenberg.
/// La forma de cada rayo se calcula en rayo_electrico.gdshader (port de Bolts.js), vía RayoElectrico.
/// </summary>
[Ataque("trueno", TipoElemental.Electrico, Nombre = "Trueno", Apunta = PuntoObjetivo.Cima)]
public partial class Trueno : AtaqueEnFases
{
	const string Ruta = "res://ataques/tipos/electrico/trueno/";
	/// <summary>Un trueno extra golpeó: numero 2 = segundo trueno, 3 = crítico.</summary>
	[Signal] public delegate void ImpactoExtraEventHandler(float potencia, int numero);
	/// <summary>Cayó el tercer trueno (golpe crítico bajo la lluvia).</summary>
	[Signal] public delegate void CriticoEventHandler();

	[ExportGroup("Truenos extra")]
	/// <summary>Probabilidad de un segundo trueno, más pequeño y corto.</summary>
	[Export(PropertyHint.Range, "0,1,0.001")] public float ProbSegundo = 1f / 3f;
	/// <summary>Probabilidad del tercero (crítico), solo si cayó el segundo.</summary>
	[Export(PropertyHint.Range, "0,1,0.001")] public float ProbCritico = 0.02f;
	[Export] public bool ForzarSegundo = false;
	/// <summary>Fuerza el crítico (y por tanto también el segundo).</summary>
	[Export] public bool ForzarCritico = false;

	/// <summary>Resultado de la tirada, disponible al terminar Configurar (al empezar el ataque).</summary>
	public bool CayoSegundo { get; private set; }
	public bool CayoCritico { get; private set; }

	const float Formacion = 0.85f;
	const float Lider = 0.26f;
	const int Pasos = 16;
	const float Subida = 1f / 30f;
	const float Dardo = 1f / 30f;
	static readonly float[] Pico = { 1f, 0.62f, 0.42f, 0.3f, 0.22f };
	static readonly float[] AnchoNucleo = { 0.16f, 0.1f, 0.075f, 0.06f, 0.05f };
	static readonly Color ColNucleo = new(0.84f, 0.9f, 1f);
	static readonly Color ColHalo = new(0.36f, 0.47f, 1f);
	static readonly Color ColLider = new(0.62f, 0.5f, 1f);
	static readonly Color Calido = new(1f, 0.64f, 0.53f);

	private class Descarga
	{
		public RayoElectrico R;
		public int Numero;                 // 1, 2 o 3
		public Vector3 Cielo, Golpe;
		public float Inicio, Lider, Enfriar, Escala, Potencia, Ramas;
		public float[] Tiempos;            // inicio de cada trazo, contado tras el líder
		public float[] Pasos;
		public int Hechos;
		public float Fin => Inicio + Lider + Tiempos[^1] + Enfriar;
	}

	private readonly List<Descarga> _descargas = new();
	private readonly List<RayoElectrico> _arcos = new();
	private ShaderMaterial _matNube, _marca;
	private GpuParticles3D _base, _cimas, _jirones, _motas, _chispas, _metralla, _ion, _humo, _chispasSuelo, _anillo;
	private LuzParpadeante _luzNube, _luzGolpe;
	private OmniLight3D _luzCanal;
	private float _tCritico = -1f, _destelloCarga;
	private int _destellosPantalla;
	private Vector3 _sueloGolpe;
	private TomaDeTierra _tierra;

	protected override Vector3 CalcularChoque(Vector3 origen, Vector3 destino, Vector3 dir, float dist) => destino;

	protected override Fases Configurar()
	{
		float s = C.S, k = C.K;
		CayoSegundo = ForzarSegundo || ForzarCritico || Rng.Randf() < ProbSegundo;
		CayoCritico = CayoSegundo && (ForzarCritico || Rng.Randf() < ProbCritico);
		var cielo = new Vector3(C.Destino.X + Rng.RandfRange(-1f, 1f), C.Suelo + 5.4f + 0.6f * s, C.Destino.Z + Rng.RandfRange(-1f, 1f));
		_sueloGolpe = new Vector3(C.Destino.X, C.Suelo, C.Destino.Z);
		float T0 = Formacion + Lider;

		// --- descargas: tiempos y forma -----------------------------------------------------------
		int trazos = Mathf.Clamp(1 + Mathf.RoundToInt(1f + 2f * (k - 1f)), 1, Pico.Length);
		var d1 = NuevaDescarga(1, cielo, C.Destino, Formacion, Lider, trazos, 1.1f, 1f, 1f,
			Mathf.Clamp(Mathf.RoundToInt(4f + 4f * (k - 0.5f)), 2, 8));
		float t = d1.Fin - 0.55f;
		if (CayoSegundo)
		{
			var cielo2 = cielo + new Vector3(Rng.RandfRange(-1.6f, 1.6f), -0.3f, Rng.RandfRange(-1f, 1f));
			var d2 = NuevaDescarga(2, cielo2, C.Destino, t, 0.12f, 1, 0.45f, 0.6f, 0.55f, 3);
			t = d2.Fin - 0.1f;
			if (CayoCritico)
			{
				var cielo3 = new Vector3(C.Destino.X, cielo.Y + 1.2f, C.Destino.Z) + new Vector3(Rng.RandfRange(-0.6f, 0.6f), 0, Rng.RandfRange(-0.6f, 0.6f));
				var d3 = NuevaDescarga(3, cielo3, C.Destino, t + 0.45f, 0.2f, 4, 1.3f, 1.9f, 2f, 8);
				_tCritico = d3.Inicio;
			}
		}
		float finRayos = 0f;
		foreach (var d in _descargas) finRayos = Mathf.Max(finRayos, d.Fin);

		// --- nube en tres capas -------------------------------------------------------------------
		float vidaNube = finRayos + 1.4f;
		var nube = Ancla("Nube", cielo + Vector3.Up * 0.5f, false);
		_matNube = Fx.Material(Ruta + "nube");
		_matNube.SetShaderParameter("alcance_destello", 5f * s);
		var fundido = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.12f, new Color(1, 1, 1, 1)), (0.85f, new Color(1, 1, 1, 1)), (1f, new Color(1, 1, 1, 0)));
		var tam = CalcularTamanoNube(s, k);
		var pmB = Capas.Caja(new Vector3(tam.X, 0.25f, tam.Y), Vector3.Right, 180f, 0.05f, 0.2f);
		pmB.ScaleMin = 2.4f * s; pmB.ScaleMax = 3.8f * s;
		pmB.AngularVelocityMin = -6f; pmB.AngularVelocityMax = 6f;
		pmB.ScaleCurve = Fx.Curva((0f, 0.55f), (0.25f, 1f), (1f, 1.05f));
		pmB.ColorRamp = fundido;
		_base = Capas.Rafaga(Emisor(nube, "Vientre", (int)(30 * s + 12), vidaNube, pmB, _matNube, 1f), 0.8f);
		var pmC = (ParticleProcessMaterial)pmB.Duplicate();
		pmC.EmissionShapeOffset = new Vector3(0, 0.9f * s, 0);
		pmC.EmissionBoxExtents = new Vector3(tam.X * 0.8f, 0.4f, tam.Y * 0.8f);
		pmC.ScaleMin = 2.8f * s; pmC.ScaleMax = 4.4f * s;
		pmC.Color = new Color(1.25f, 1.25f, 1.3f);
		_cimas = Capas.Rafaga(Emisor(nube, "Cimas", (int)(18 * s + 8), vidaNube, pmC, _matNube, 1f), 0.75f);
		_cimas.SortingOffset = -1f;
		var pmJ = (ParticleProcessMaterial)pmB.Duplicate();
		pmJ.EmissionShapeOffset = new Vector3(0, -0.55f, 0);
		pmJ.EmissionBoxExtents = new Vector3(tam.X * 1.1f, 0.2f, tam.Y);
		pmJ.InitialVelocityMin = 0.3f; pmJ.InitialVelocityMax = 0.7f;
		pmJ.ScaleMin = 1.6f * s; pmJ.ScaleMax = 2.6f * s;
		pmJ.AngularVelocityMin = -20f; pmJ.AngularVelocityMax = 20f;
		pmJ.Color = new Color(0.8f, 0.8f, 0.85f, 0.45f);
		_jirones = Capas.Rafaga(Emisor(nube, "Jirones", (int)(16 * s + 6), vidaNube, pmJ, _matNube, 1f), 0.7f);
		_jirones.SortingOffset = 1f;

		// Sin lluvia: el clima lo manejan los módulos de clima/ambiente del juego.

		var carga = Ancla("Carga", C.Destino, false);
		var pmM = Capas.Esfera(2.2f * s, 0f, 0f, superficie: true);
		pmM.RadialAccelMin = -9f; pmM.RadialAccelMax = -6f;
		pmM.DampingMin = 1f; pmM.DampingMax = 1.5f;
		pmM.ScaleMin = 0.6f; pmM.ScaleMax = 1.2f;
		_motas = Emisor(carga, "Motas", (int)(70 * k), 0.6f, pmM, Capas.Brillo(new Color(0.8f, 0.88f, 1f), 5f * k), 0.06f);

		// --- impacto -------------------------------------------------------------------------------
		var golpe = Ancla("Impacto", C.Destino, false);
		var pmCh = Capas.Rebotar(Capas.Cono(0.08f, 100f, 3f, 9f), 0.4f, 0.4f);
		pmCh.DampingMin = 0.5f; pmCh.DampingMax = 1f;
		pmCh.Gravity = new Vector3(0, -9.8f, 0);
		pmCh.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
		pmCh.ColorRamp = Fx.Gradiente((0f, new Color(0.9f, 0.95f, 1f)), (1f, new Color(0.4f, 0.5f, 1f)));
		_chispas = Capas.Rafaga(Emisor(golpe, "Chispas", (int)(140 * k * s), 0.7f, pmCh,
			Capas.Brillo(new Color(0.85f, 0.9f, 1f), 9f * k, alinear: true, estirar: 5f), 0.035f), 0.9f);
		_chispas.CollisionBaseSize = 0.02f;
		var pmMe = Capas.Rebotar(Capas.Cono(0.08f, 100f, 2f, 5f), 0.45f, 0.45f);
		pmMe.Gravity = new Vector3(0, -9.8f, 0);
		pmMe.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
		pmMe.ColorRamp = Fx.Gradiente((0f, new Color(1f, 0.94f, 0.82f)), (1f, new Color(1f, 0.35f, 0.08f)));
		_metralla = Capas.Rafaga(Emisor(golpe, "Metralla", (int)(60 * k * s), 1.4f, pmMe,
			Capas.Brillo(new Color(1f, 0.7f, 0.4f), 7f * k, alinear: true, estirar: 3f), 0.045f), 0.9f);
		_metralla.CollisionBaseSize = 0.02f;
		var pmI = Capas.Esfera(0.45f * s);
		pmI.ScaleMin = 1.2f * s; pmI.ScaleMax = 2.4f * s;
		pmI.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0.9f)), (1f, new Color(1, 1, 1, 0)));
		_ion = Capas.Rafaga(Emisor(golpe, "Ion", 10, 0.3f, pmI, Capas.Brillo(new Color(0.45f, 0.4f, 1f), 1.5f * k, nucleo: 0.05f), 1f), 1f);
		var pmH = Capas.Esfera(0.5f * s, 0.2f, 0.6f);
		pmH.Gravity = new Vector3(0, 1.2f, 0);
		pmH.ScaleMin = 0.8f * s; pmH.ScaleMax = 1.6f * s;
		pmH.ScaleCurve = Fx.Curva((0f, 0.4f), (1f, 1f));
		pmH.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.2f, new Color(1, 1, 1, 1)), (1f, new Color(1, 1, 1, 0)));
		_humo = Emisor(golpe, "Humo", (int)(30 * k), 2f, pmH,
			Capas.Humo(new Color(0.32f, 0.33f, 0.38f), new Color(0.12f, 0.12f, 0.14f), 0.35f), 1.2f);
		Capas.ColisionSuelo(this, C.Suelo, C.Destino);

		// crítico: chispas que se dispersan por el suelo y un anillo de polvo
		if (CayoCritico)
		{
			var suelo = Ancla("SueloCritico", _sueloGolpe + Vector3.Up * 0.15f, false);
			var pmS = Capas.Rebotar(Capas.Cono(0.3f, 82f, 4f, 11f), 0.55f, 0.15f);
			pmS.Gravity = new Vector3(0, -9.8f, 0);
			pmS.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
			pmS.ColorRamp = Fx.Gradiente((0f, new Color(0.95f, 0.97f, 1f)), (0.6f, new Color(0.55f, 0.65f, 1f)), (1f, new Color(0.35f, 0.3f, 1f)));
			_chispasSuelo = Emisor(suelo, "ChispasSuelo", (int)(420 * k * s), 1.6f, pmS,
				Capas.Brillo(new Color(0.8f, 0.88f, 1f), 9f * k, alinear: true, estirar: 5f), 0.04f);
			_chispasSuelo.CollisionBaseSize = 0.02f;
			var pmA = Capas.Cono(0.6f * s, 88f, 6f, 9f);
			pmA.DampingMin = 4f; pmA.DampingMax = 6f;
			pmA.ScaleMin = 1.2f * s; pmA.ScaleMax = 2f * s;
			pmA.ScaleCurve = Fx.Curva((0f, 0.4f), (1f, 1f));
			pmA.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0.9f)), (1f, new Color(1, 1, 1, 0)));
			_anillo = Capas.Rafaga(Emisor(suelo, "Anillo", (int)(40 * s), 1.2f, pmA,
				Capas.Humo(new Color(0.4f, 0.4f, 0.45f), new Color(0.15f, 0.15f, 0.18f), 0.4f), 1.4f), 1f);
			for (int i = 0; i < 8; i++)
			{
				var arco = new RayoElectrico(this, "Arco" + i, _sueloGolpe, _sueloGolpe, Rng.RandiRange(1, 1 << 23), Rng.RandiRange(1, 1 << 23), 2, 2, 0.2f);
				arco.Ambos("suelo_min", C.Suelo + 0.03f);
				arco.Ambos("revelado", 1f);
				arco.Ambos("trazo", 1f);
				arco.Ambos("nivel_ramas", 0.8f);
				_arcos.Add(arco);
			}
		}

		// toda descarga busca la tierra: baja por el cuerpo del objetivo y repta por el suelo
		var centroCuerpo = new Vector3(C.Destino.X, (C.Destino.Y + C.Suelo) * 0.5f, C.Destino.Z);
		_tierra = new TomaDeTierra(this, Rng, centroCuerpo, RadioObjetivo, C.Suelo, s, k, ColNucleo, ColHalo,
			bajan: 3, reptan: 5, alcance: 2.2f, conMarca: false) { Duracion = 1.1f };

		float radioQ = (CayoCritico ? 3.6f : 1.8f) * s;
		_marca = Capas.MarcaSuelo(this, _sueloGolpe + Vector3.Up * 0.012f, new Vector2(radioQ * 2f, radioQ * 2f), Vector3.Forward, 1,
			new Color(0.03f, 0.03f, 0.035f), Colors.Black, new Color(0.55f, 0.6f, 1f), Rng.RandfRange(0f, 100f));
		_marca.SetShaderParameter("frente", 1f);
		_marca.SetShaderParameter("opacidad", 0f);

		_luzCanal = Luz((cielo + C.Destino) * 0.5f, ColNucleo, 18f + 4f * s);
		_luzNube = LuzViva(cielo, ColNucleo, 9f * s, 0.5f);
		_luzGolpe = LuzViva(C.Destino + Vector3.Up * 0.6f + new Vector3(0.5f, 0, 0.5f), ColNucleo, 8f * s, 0.3f);

		return new Fases
		{
			Carga = Formacion,
			Viaje = Lider,
			Sostener = Mathf.Max(0.2f, finRayos - T0),
			Disipar = 1f,
			Residuo = 1f,
		};
	}

	private Vector2 CalcularTamanoNube(float s, float k) => new(2.8f * s, 1.8f * s);

	private Descarga NuevaDescarga(int numero, Vector3 cielo, Vector3 golpe, float inicio, float lider, int trazos,
		float enfriar, float escala, float potencia, int ramas)
	{
		var d = new Descarga
		{
			Numero = numero, Cielo = cielo, Golpe = golpe, Inicio = inicio, Lider = lider,
			Enfriar = enfriar, Escala = escala, Potencia = potencia, Ramas = ramas,
			Tiempos = new float[trazos], Pasos = new float[Pasos],
		};
		float tt = 0f;
		for (int i = 0; i < trazos; i++) { d.Tiempos[i] = tt; tt += (i == 0 ? 0.12f : 0.09f) + 0.05f * Rng.Randf(); }
		float acum = 0f;
		for (int i = 0; i < Pasos; i++) { acum += 0.35f + 1.3f * Rng.Randf(); d.Pasos[i] = acum; }
		for (int i = 0; i < Pasos; i++) d.Pasos[i] *= 0.9f / acum;
		d.R = new RayoElectrico(this, "Rayo" + numero, cielo, golpe, Rng.RandiRange(1, 1 << 23), Rng.RandiRange(1, 1 << 23),
			ramas, Mathf.RoundToInt(ramas * 1.5f), numero == 3 ? 0.1f : 0.085f);
		_descargas.Add(d);
		return d;
	}

	protected override void AlCambiarFase(Fase f)
	{
		if (f == Fase.Carga)
		{
			_base.Emitting = _cimas.Emitting = _jirones.Emitting = true;
			_motas.Emitting = true;
		}
		else if (f == Fase.Viaje)
		{
			_motas.Emitting = false;
		}
		else if (f == Fase.Disipar)
		{
			_humo.Emitting = false;
		}
	}

	protected override void Cargar(float t01)
	{
		// relámpagos dentro de la nube mientras se forma
		_destelloCarga = Rng.Randf() < 0.1f ? Rng.RandfRange(0.4f, 1.2f) * C.K * t01 : _destelloCarga * 0.8f;
	}

	protected override void AlImpactar()
	{
		_humo.Emitting = true;
	}

	protected override void CadaFotograma(float T)
	{
		float k = C.K, s = C.S;
		_tierra.Actualizar(T, F.Total);
		float maxE = 0f;
		Descarga activa = null;
		foreach (var d in _descargas)
		{
			float e = Actualizar(d, T);
			if (e > maxE) { maxE = e; activa = d; }
		}

		// la nube: se enciende con los rayos (desde donde nace el activo) y se deshace al final
		float destello = Mathf.Min(1.6f, Mathf.Max(_destelloCarga, maxE * 0.07f));
		if (_tCritico > 0f && T > _tCritico - 0.45f && T < _tCritico)
			destello = Mathf.Max(destello, 1.5f * (1f - (_tCritico - T) / 0.45f) * (0.6f + 0.4f * Rng.Randf()));   // la nube se carga antes del crítico
		_matNube.SetShaderParameter("destello", destello);
		if (activa != null) _matNube.SetShaderParameter("centro_destello", activa.Cielo);
		float fin = F.Total;
		_matNube.SetShaderParameter("desvanecer", 1f - Fx.Clamp01((T - (fin - 1f)) / 1f));
		_luzNube.Energia = destello * 2f;

		if (activa != null)
		{
			_luzCanal.Position = (activa.Cielo + activa.Golpe) * 0.5f;
			_luzCanal.LightEnergy = maxE * 0.08f;
			_luzGolpe.Energia = maxE * 0.6f;
		}
		else
		{
			_luzCanal.LightEnergy = 0f;
			_luzGolpe.Energia *= 0.85f;
		}

		// quemadura: aparece con el primer trazo, sus venas se enfrían
		if (T >= F.Carga + F.Viaje)
		{
			float desde = T - (F.Carga + F.Viaje);
			_marca.SetShaderParameter("opacidad", 1f - Fx.Clamp01((T - (fin - 0.6f)) / 0.6f));
			float brasa = Mathf.Exp(-desde / 0.8f);
			if (_tCritico > 0f && T > _tCritico) brasa = Mathf.Max(brasa, 1.5f * Mathf.Exp(-(T - _tCritico) / 1f));
			_marca.SetShaderParameter("energia", brasa * k);
			_marca.SetShaderParameter("frente", _tCritico > 0f && T > _tCritico ? Mathf.Lerp(0.5f, 1f, Fx.Clamp01((T - _tCritico) / 0.4f)) : 0.5f);
		}

		// crítico: arcos que reptan por el suelo durante ~1.6 s
		if (_tCritico > 0f && T >= _tCritico + 0.2f)
		{
			float u = (T - _tCritico - 0.2f) / 1.6f;
			float fade = 1f - Fx.Clamp01(u);
			foreach (var a in _arcos)
			{
				if (fade <= 0f) { a.Visible = false; continue; }
				if (Rng.Randf() < 0.25f || !a.Visible)
				{
					float ang = Rng.RandfRange(0f, Mathf.Tau);
					float r = Rng.RandfRange(1.4f, 4.5f) * s;
					var desde = _sueloGolpe + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * Rng.RandfRange(0.3f, 0.8f) + Vector3.Up * 0.05f;
					a.Ambos("punto_a", desde);
					a.Ambos("punto_b", _sueloGolpe + new Vector3(Mathf.Cos(ang + Rng.RandfRange(-0.4f, 0.4f)), 0, Mathf.Sin(ang + Rng.RandfRange(-0.4f, 0.4f))) * r + Vector3.Up * 0.04f);
					a.Ambos("semilla", Rng.RandiRange(1, 1 << 23));
					a.Ambos("semilla_ramas", Rng.RandiRange(1, 1 << 23));
				}
				bool on = Rng.Randf() < 0.35f * fade + 0.25f;
				a.Estado(on ? 9f * k * fade : 0f, 0.025f * s, 0.25f * s, ColNucleo, ColHalo);
			}
		}
	}

	/// <summary>Anima una descarga; devuelve su energía actual (0 si no está activa).</summary>
	private float Actualizar(Descarga d, float T)
	{
		float k = C.K, s = C.S;
		float t = T - d.Inicio;
		if (t < 0f || T > d.Fin) { d.R.Visible = false; return 0f; }
		if (t < d.Lider)
		{
			// líder escalonado: tenue y violeta, cada paso un pulso en la punta
			float x = t / d.Lider * Pasos;
			int paso = Mathf.Min((int)x, Pasos - 1);
			float largoPaso = d.Pasos[paso] - (paso > 0 ? d.Pasos[paso - 1] : 0f);
			float pulso = Mathf.Exp(-(x - paso) * 2.2f);
			float e = (0.6f + 30f * largoPaso * pulso) * k * Mathf.Sqrt(d.Potencia);
			d.R.Ambos("revelado", d.Pasos[paso]);
			d.R.Ambos("trazo", 0f);
			d.R.Ambos("nivel_ramas", 0.8f);
			d.R.Ambos("residual", 0f);
			d.R.Estado(e, 0.03f * s * d.Escala, 0.3f * s * d.Escala, ColLider, ColLider, 0.3f);
			return e * 0.5f;
		}
		float ts = t - d.Lider;
		while (d.Hechos < d.Tiempos.Length && ts >= d.Tiempos[d.Hechos])
		{
			d.Hechos++;
			Trazo(d, d.Hechos);
		}
		int i = Mathf.Max(0, d.Hechos - 1);
		float desde = ts - d.Tiempos[i];
		float siguiente = d.Hechos < d.Tiempos.Length ? d.Tiempos[d.Hechos] - ts : 1e9f;
		bool ultima = d.Hechos == d.Tiempos.Length;
		float env = 0.75f * Mathf.Exp(-desde / 0.028f) + 0.25f * Mathf.Exp(-desde / 0.1f);
		float tauRes = (ultima ? 0.5f : 0.3f) * d.Enfriar / 1.1f;
		float residuo = 8f * Mathf.Exp(-desde / tauRes) / 38f;
		float enfriar = ultima ? Fx.Clamp01((desde - 0.08f) / (0.55f * d.Enfriar / 1.1f)) : 0f;
		var col = ColNucleo.Lerp(Calido, enfriar);
		var colH = ColHalo.Lerp(new Color(1f, 0.45f, 0.4f), enfriar);
		float energia, ancho, anchoHalo, nivelRamas, trazo;
		if (siguiente < Dardo)
		{
			trazo = 1f; nivelRamas = 0f;
			energia = (residuo + 0.1f) * k * 6f * d.Potencia;
			ancho = 0.04f; anchoHalo = 0.36f;
		}
		else
		{
			int j = Mathf.Min(i, Pico.Length - 1);
			trazo = Fx.Clamp01(desde / Subida);
			nivelRamas = i == 0 ? 0.05f + 0.5f * Mathf.Exp(-desde / 0.07f) : 0.1f * Mathf.Exp(-desde / 0.03f);
			if (d.Numero == 3) nivelRamas = Mathf.Max(nivelRamas, 0.35f * Mathf.Exp(-desde / 0.2f));
			energia = (Pico[j] * env + residuo) * k * 16f * d.Potencia;
			ancho = 0.04f + (AnchoNucleo[j] - 0.04f) * env + 0.035f * enfriar;
			anchoHalo = 0.3f + (i == 0 ? 0.6f : 0.4f) * env;
		}
		d.R.Ambos("revelado", 1f);
		d.R.Ambos("trazo", trazo);
		d.R.Ambos("nivel_ramas", nivelRamas);
		d.R.Ambos("residual", ultima ? Fx.Clamp01((desde - 0.12f) / (1.25f * d.Enfriar / 1.1f)) : 0f);
		d.R.Estado(energia, ancho * s * d.Escala, anchoHalo * s * 1.4f * Mathf.Sqrt(d.Escala), col, colH);
		return energia;
	}

	private void Trazo(Descarga d, int n)
	{
		float k = C.K, s = C.S;
		bool primero = n == 1;
		if (!primero)
			d.R.Ambos("semilla_ramas", Rng.RandiRange(1, 1 << 23));   // re-descarga: mismo canal, ramas nuevas
		if (primero && d.Numero == 1)
			_tierra.Disparar(d.Inicio + d.Lider);
		if (primero && _destellosPantalla < 3)
		{
			_destellosPantalla++;
			EmitSignal(SignalName.Destello, (d.Numero == 3 ? 1.4f : d.Numero == 2 ? 0.5f : 0.9f) * Mathf.Min(k, 1.5f));
		}
		float sac = d.Numero == 3 ? 0.9f : d.Numero == 2 ? 0.2f : 0.35f;
		EmitSignal(SignalName.Sacudida, (primero ? sac : sac * 0.4f) * k * Mathf.Sqrt(s), (primero ? (d.Numero == 3 ? 0.8f : 0.45f) : 0.2f) / C.V);
		_chispas.Restart();
		_chispas.Emitting = true;
		if (primero)
		{
			_ion.Restart();
			_ion.Emitting = true;
			if (d.Numero != 2) { _metralla.Restart(); _metralla.Emitting = true; }
			if (d.Numero > 1) EmitSignal(SignalName.ImpactoExtra, s * k * (d.Numero == 3 ? 1.5f : 0.4f), d.Numero);
			if (d.Numero == 3)
			{
				EmitSignal(SignalName.Critico);
				_chispasSuelo.Emitting = true;
				_anillo.Emitting = true;
			}
		}
	}

	protected override void Disipar(float t01)
	{
		if (_chispasSuelo != null && t01 > 0.2f) _chispasSuelo.Emitting = false;
	}
}
