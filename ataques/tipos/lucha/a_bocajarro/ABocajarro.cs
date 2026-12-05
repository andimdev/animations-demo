using System.Collections.Generic;
using Godot;

namespace Animaciones.Ataques.Lucha;

/// <summary>
/// A Bocajarro: una lluvia de 25 a 40 puñetazos a corta distancia. No hay puños ni movimiento:
/// cada golpe es una ráfaga que cruza el aire hacia un punto del cuerpo del rival y estalla en un
/// impacto (destello en estrella, onda que se abre, chispas y un poco de polvo). Los golpes no son
/// todos rectos: se sortea el tipo de cada uno (directo, gancho por un lado, uppercut desde abajo,
/// golpe al cuerpo, mazazo desde arriba) y la ráfaga sigue su trayectoria curva. El último es un uppercut.
///   Carga    : el lanzador concentra su espíritu de lucha (aura naranja y rayas de tensión).
///   Viaje    : sale la primera ráfaga.
///   Sostener : la andanada: los golpes caen sin parar, cada uno con su luz y su sacudida.
///   Disipar  : el último golpe, más fuerte, y el polvo que levanta.
/// Las ráfagas e impactos usan un grupo fijo de "huecos" que se reciclan (no se crean nodos por golpe).
/// </summary>
[Ataque("a_bocajarro", TipoElemental.Lucha, Nombre = "A Bocajarro")]
public partial class ABocajarro : AtaqueEnFases
{
	const string Ruta = "res://ataques/tipos/lucha/a_bocajarro/";
	const int Huecos = 10;
	const float Vuelo = 0.1f;        // lo que tarda una ráfaga en llegar
	const float VidaImpacto = 0.28f;
	const float Andanada = 2.3f;
	static readonly Color Naranja = new(1f, 0.5f, 0.18f);

	/// <summary>Tipos de golpe: cambian el punto de salida, la curva y dónde pega.</summary>
	public enum TipoGolpe { Directo, Gancho, Uppercut, AlCuerpo, Mazazo }

	private class Hueco
	{
		public MeshInstance3D Rafaga, Impacto;
		public ImmediateMesh Cinta;
		public Vector3 Control;
		public TipoGolpe Tipo;
		public float Vuelo = ABocajarro.Vuelo;
		public GpuParticles3D Chispas, Polvo;
		public Node3D Ancla;
		public Vector3 Desde, Hasta;
		public float Inicio = -10f, Fuerza = 1f, Largo;
	}

	/// <summary>Número de golpes de este ataque (25..40), elegido al empezar.</summary>
	public int Golpes { get; private set; }

	private readonly List<Hueco> _huecos = new();
	private readonly List<float> _tiempos = new();
	private int _siguiente, _hueco;
	private GpuParticles3D _aura, _tension, _polvoFinal;
	private LuzParpadeante _luzGolpe, _luzAura;
	private Vector3 _centroO, _centroL;
	private float _altoO, _destelloLuz;

	protected override Vector3 CalcularChoque(Vector3 origen, Vector3 destino, Vector3 dir, float dist) => destino;

	protected override Fases Configurar()
	{
		float s = C.S, k = C.K;
		_centroO = C.Destino;
		_altoO = Mathf.Max(0.3f, _centroO.Y - C.Suelo);
		_centroL = C.Origen - C.Dir * (RadioLanzador + 0.15f);
		Golpes = Rng.RandiRange(25, 40);
		float paso = Andanada / Golpes;
		float t = 0f;
		for (int i = 0; i < Golpes; i++) { _tiempos.Add(t); t += paso * Rng.RandfRange(0.7f, 1.3f); }
		float escala = Andanada / t;
		for (int i = 0; i < Golpes; i++) _tiempos[i] *= escala;
		Capas.ColisionSuelo(this, C.Suelo, _centroO);

		var matRafaga = Fx.Material(Ruta + "rafaga_golpe");
		matRafaga.SetShaderParameter("energia", 1.6f * k);
		matRafaga.SetShaderParameter("cinta", 1f);
		var matImpacto = Fx.Material(Ruta + "impacto_golpe");
		matImpacto.SetShaderParameter("energia", 1.4f * k);
		var quad = new QuadMesh { Size = Vector2.One };

		for (int i = 0; i < Huecos; i++)
		{
			var h = new Hueco { Ancla = Ancla("Hueco" + i, _centroO, false) };
			h.Cinta = new ImmediateMesh();
			h.Rafaga = new MeshInstance3D { Mesh = h.Cinta, MaterialOverride = matRafaga, Visible = false, TopLevel = true, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 3f };
			h.Impacto = new MeshInstance3D { Mesh = quad, MaterialOverride = matImpacto, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 3f };
			AddChild(h.Rafaga);
			AddChild(h.Impacto);
			h.Rafaga.GlobalTransform = Transform3D.Identity;
			h.Rafaga.SetInstanceShaderParameter("semilla", Rng.RandfRange(0f, 50f));

			var pmC = Capas.Rebotar(Capas.Cono(0.05f, 70f, 3f, 7f), 0.35f, 0.4f);
			pmC.Gravity = new Vector3(0, -9.8f, 0);
			pmC.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
			pmC.ColorRamp = Fx.Gradiente((0f, new Color(1f, 0.97f, 0.85f)), (0.5f, Naranja), (1f, new Color(0.7f, 0.15f, 0.05f)));
			h.Chispas = Capas.Rafaga(Emisor(h.Ancla, "Chispas", (int)(12 * k), 0.35f, pmC,
				Capas.Brillo(new Color(1f, 0.7f, 0.4f), 6f * k, alinear: true, estirar: 4f), 0.03f), 1f);
			h.Chispas.CollisionBaseSize = 0.02f;
			var pmP = Capas.Cono(0.1f, 60f, 0.8f, 2f);
			pmP.DampingMin = 3f; pmP.DampingMax = 5f;
			pmP.ScaleMin = 0.35f * s; pmP.ScaleMax = 0.6f * s;
			pmP.ScaleCurve = Fx.Curva((0f, 0.5f), (1f, 1.2f));
			pmP.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0.8f)), (1f, new Color(1, 1, 1, 0)));
			h.Polvo = Capas.Rafaga(Emisor(h.Ancla, "Polvo", 3, 0.45f, pmP,
				Capas.Humo(new Color(0.85f, 0.82f, 0.78f), new Color(0.5f, 0.47f, 0.44f), 0.35f), 1f), 1f);
			_huecos.Add(h);
		}

		// carga: aura de lucha y rayas de tensión hacia el rival
		var cuerpo = Ancla("Lanzador", _centroL, false);
		var pmA = Capas.Esfera(RadioLanzador * 1.05f, 0.5f, 1.5f, superficie: true);
		pmA.Gravity = new Vector3(0, 3f, 0);
		pmA.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
		pmA.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.2f, new Color(1, 1, 1, 1)), (1f, new Color(1, 1, 1, 0)));
		_aura = Emisor(cuerpo, "Aura", (int)(60 * k), 0.5f, pmA, Capas.Brillo(Naranja, 2.5f * k, alinear: true, estirar: 6f, nucleo: 0.25f), 0.06f);
		var frente = Ancla("Tension", C.Origen + C.Dir * 0.4f);
		var pmT = Capas.Caja(new Vector3(0.5f * s, 0.2f, 0.5f * s), Vector3.Up, 3f, 14f, 20f);
		pmT.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
		pmT.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.2f, new Color(1, 1, 1, 0.8f)), (1f, new Color(1, 1, 1, 0)));
		_tension = Emisor(frente, "Tension", (int)(30 * k), 0.25f, pmT, Capas.Brillo(new Color(1f, 0.85f, 0.7f), 1.2f * k, alinear: true, estirar: 12f, nucleo: 0.15f), 0.05f);

		// golpe final: polvo que se levanta alrededor del rival
		var pie = Ancla("PolvoFinal", new Vector3(_centroO.X, C.Suelo + 0.15f, _centroO.Z), false);
		var pmF = Capas.Cono(RadioObjetivo, 85f, 3f, 5f);
		pmF.DampingMin = 3f; pmF.DampingMax = 5f;
		pmF.Gravity = new Vector3(0, 0.4f, 0);
		pmF.ScaleMin = 0.8f * s; pmF.ScaleMax = 1.4f * s;
		pmF.ScaleCurve = Fx.Curva((0f, 0.4f), (1f, 1.2f));
		pmF.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0.8f)), (1f, new Color(1, 1, 1, 0)));
		_polvoFinal = Capas.Rafaga(Emisor(pie, "PolvoFinal", (int)(30 * s), 1.2f, pmF,
			Capas.Humo(new Color(0.6f, 0.56f, 0.5f), new Color(0.3f, 0.27f, 0.24f), 0.45f), 1.2f), 1f);

		_luzGolpe = LuzViva(_centroO - C.Dir * (RadioObjetivo + 0.6f) + Vector3.Up * 0.2f, Naranja, 5f * s, 0.2f);
		_luzAura = LuzViva(_centroL + Vector3.Up * 0.3f, Naranja, 4f * s, 0.4f);

		return new Fases { Carga = 0.45f, Viaje = Vuelo, Sostener = Andanada, Disipar = 0.7f, Residuo = 0.6f };
	}

	protected override void AlCambiarFase(Fase f)
	{
		switch (f)
		{
			case Fase.Carga: _aura.Emitting = _tension.Emitting = true; break;
			case Fase.Viaje: _tension.Emitting = false; break;
			case Fase.Disipar: _aura.Emitting = false; break;
		}
	}

	protected override void Cargar(float t01) => _luzAura.Energia = 2f * C.K * t01;

	protected override void CadaFotograma(float T)
	{
		float inicio = F.Carga;   // la primera ráfaga sale al empezar el Viaje
		while (_siguiente < _tiempos.Count && T >= inicio + _tiempos[_siguiente])
		{
			bool ultimo = _siguiente == _tiempos.Count - 1;
			Lanzar(inicio + _tiempos[_siguiente], ultimo);
			_siguiente++;
		}
		foreach (var h in _huecos) Animar(h, T);
		_destelloLuz *= 0.82f;
		_luzGolpe.Energia = _destelloLuz;
		if (FaseActual == Fase.Disipar) _luzAura.Energia *= 0.9f;
	}

	private void Lanzar(float t, bool ultimo)
	{
		var h = _huecos[_hueco];
		_hueco = (_hueco + 1) % Huecos;
		float s = C.S;
		var frente = new Vector3(-C.Dir.X, 0f, -C.Dir.Z).Normalized();   // del rival hacia el lanzador
		var lateral = frente.Cross(Vector3.Up).Normalized();
		float r = Rng.Randf();
		h.Tipo = ultimo ? TipoGolpe.Uppercut
			: r < 0.35f ? TipoGolpe.Directo
			: r < 0.65f ? TipoGolpe.Gancho
			: r < 0.8f ? TipoGolpe.Uppercut
			: r < 0.9f ? TipoGolpe.AlCuerpo
			: TipoGolpe.Mazazo;
		float lado = Rng.Randf() < 0.5f ? -1f : 1f;   // izquierda o derecha
		float L = Rng.RandfRange(1.3f, 1.8f) * s;     // distancia desde la que llega
		// punto del cuerpo: ángulo alrededor del frente (0 = de cara) y altura relativa (-1 abajo, 1 arriba)
		float ang, y;
		switch (h.Tipo)
		{
			case TipoGolpe.Gancho: ang = lado * Rng.RandfRange(0.7f, 1.1f); y = Rng.RandfRange(0.05f, 0.55f); break;
			case TipoGolpe.Uppercut: ang = Rng.RandfRange(-0.3f, 0.3f); y = Rng.RandfRange(0.1f, 0.45f); break;
			case TipoGolpe.AlCuerpo: ang = lado * Rng.RandfRange(0.5f, 0.9f); y = Rng.RandfRange(-0.55f, -0.2f); break;
			case TipoGolpe.Mazazo: ang = lado * Rng.RandfRange(0.1f, 0.5f); y = Rng.RandfRange(0.35f, 0.65f); break;
			default: ang = Rng.RandfRange(-0.45f, 0.45f); y = Rng.RandfRange(-0.3f, 0.5f); break;
		}
		if (ultimo) { ang = 0f; y = 0.3f; }
		var normal = frente.Rotated(Vector3.Up, ang);
		h.Hasta = _centroO + normal * RadioObjetivo * Mathf.Sqrt(1f - y * y * 0.5f) + Vector3.Up * y * _altoO * 0.8f;
		var arriba = Vector3.Up;
		var jitter = new Vector3(Rng.RandfRange(-1f, 1f), Rng.RandfRange(-1f, 1f), Rng.RandfRange(-1f, 1f)) * 0.12f * s;
		switch (h.Tipo)
		{
			case TipoGolpe.Gancho:
				// sale abierto por un lado y entra en arco horizontal al costado
				h.Desde = h.Hasta + frente * L * 0.8f + lateral * lado * L * 0.9f + jitter;
				h.Control = h.Hasta + frente * L * 0.15f + lateral * lado * L * 1.1f;
				break;
			case TipoGolpe.AlCuerpo:
				h.Desde = h.Hasta + frente * L * 0.85f + lateral * lado * L * 0.6f - arriba * 0.15f * s + jitter;
				h.Control = h.Hasta + frente * L * 0.2f + lateral * lado * L * 0.8f - arriba * 0.25f * s;
				break;
			case TipoGolpe.Uppercut:
			{
				// nace abajo, casi a ras de suelo, y sube vertical hacia la barbilla
				float bajo = Mathf.Max(C.Suelo + 0.1f, h.Hasta.Y - L * 0.9f);
				h.Desde = new Vector3(h.Hasta.X, bajo, h.Hasta.Z) + frente * L * 0.7f + lateral * Rng.RandfRange(-0.2f, 0.2f) * s;
				h.Control = new Vector3(h.Hasta.X, bajo, h.Hasta.Z) + frente * L * 0.1f;
				break;
			}
			case TipoGolpe.Mazazo:
				// cae desde arriba en arco
				h.Desde = h.Hasta + frente * L * 0.7f + arriba * L * 0.9f + lateral * lado * L * 0.3f + jitter;
				h.Control = h.Hasta + frente * L * 0.75f + arriba * L * 0.35f;
				break;
			default:
				// directo (jab / cruzado): recto desde el lado del lanzador
				h.Desde = h.Hasta + frente * L + lateral * lado * Rng.RandfRange(0f, 0.25f) * s + arriba * Rng.RandfRange(-0.1f, 0.15f) * s + jitter;
				h.Control = (h.Desde + h.Hasta) * 0.5f;
				break;
		}
		h.Largo = L;
		h.Vuelo = h.Tipo == TipoGolpe.Directo ? Vuelo : Vuelo * 1.35f;   // los golpes en arco recorren más camino
		h.Inicio = t;
		h.Fuerza = ultimo ? 2f : h.Tipo == TipoGolpe.Directo ? Rng.RandfRange(0.75f, 1f) : Rng.RandfRange(0.95f, 1.2f);
		h.Rafaga.Visible = true;
		h.Impacto.Visible = false;
	}

	private static Vector3 Curva(Hueco h, float u)
	{
		float a = 1f - u;
		return h.Desde * (a * a) + h.Control * (2f * a * u) + h.Hasta * (u * u);
	}

	private static Vector3 Tangente(Hueco h, float u)
	{
		var d = (h.Control - h.Desde) * (2f * (1f - u)) + (h.Hasta - h.Control) * (2f * u);
		return d.LengthSquared() > 1e-6f ? d.Normalized() : (h.Hasta - h.Desde).Normalized();
	}

	/// <summary>Reconstruye la cinta de la ráfaga entre las posiciones u0 (cola) y u1 (cabeza) de su curva.</summary>
	private void Cinta(Hueco h, float u0, float u1, float ancho)
	{
		h.Cinta.ClearSurfaces();
		var cam = GetViewport()?.GetCamera3D();
		const int N = 14;
		h.Cinta.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip);
		for (int i = 0; i < N; i++)
		{
			float v = i / (float)(N - 1);           // 0 = cabeza
			float u = Mathf.Lerp(u1, u0, v);
			var p = Curva(h, u);
			var tg = Tangente(h, u);
			var aCam = cam != null ? (cam.GlobalPosition - p).Normalized() : -C.Dir;
			var lado = tg.Cross(aCam);
			lado = lado.LengthSquared() > 1e-6f ? lado.Normalized() : Vector3.Up;
			lado *= ancho * 0.5f;
			h.Cinta.SurfaceSetUV(new Vector2(0f, v));
			h.Cinta.SurfaceAddVertex(p - lado);
			h.Cinta.SurfaceSetUV(new Vector2(1f, v));
			h.Cinta.SurfaceAddVertex(p + lado);
		}
		h.Cinta.SurfaceEnd();
	}

	private void Animar(Hueco h, float T)
	{
		float t = T - h.Inicio;
		float s = C.S;
		if (t < 0f || t > h.Vuelo + VidaImpacto) { h.Rafaga.Visible = h.Impacto.Visible = false; return; }
		var dir = Tangente(h, 1f);   // dirección con la que entra el golpe
		if (t < h.Vuelo + 0.06f)
		{
			// la ráfaga: la cabeza recorre la curva hasta el cuerpo y la cola la alcanza
			float u = Fx.Clamp01(t / h.Vuelo);
			float tramo = 0.85f * (t > h.Vuelo ? 1f - (t - h.Vuelo) / 0.06f : 1f);
			float u0 = Mathf.Max(0f, u - tramo);
			float ancho = 0.32f * s * h.Fuerza;
			if (u - u0 > 0.01f) Cinta(h, u0, u, ancho);
			h.Rafaga.SetInstanceShaderParameter("alfa", 1f);
			h.Rafaga.Visible = u - u0 > 0.01f;
		}
		else h.Rafaga.Visible = false;

		if (t >= h.Vuelo)
		{
			if (!h.Impacto.Visible)
			{
				// contacto
				h.Impacto.Visible = true;
				h.Impacto.GlobalTransform = new Transform3D(Basis.Identity.Scaled(Vector3.One * (1.1f * s * h.Fuerza)), h.Hasta - dir * 0.15f);
				h.Impacto.SetInstanceShaderParameter("semilla", Rng.RandfRange(0f, 6.28f));
				h.Impacto.SetInstanceShaderParameter("fuerza", h.Fuerza);
				h.Ancla.GlobalTransform = new Transform3D(BaseConY(-dir), h.Hasta - dir * 0.1f);
				h.Chispas.Restart();
				h.Chispas.Emitting = true;
				h.Polvo.Restart();
				h.Polvo.Emitting = true;
				_destelloLuz = Mathf.Max(_destelloLuz, 3.5f * C.K * h.Fuerza);
				EmitSignal(SignalName.Sacudida, 0.05f * C.K * h.Fuerza * h.Fuerza, 0.08f / C.V);
				if (h.Fuerza > 1.5f)
				{
					_polvoFinal.Emitting = true;
					EmitSignal(SignalName.Sacudida, 0.3f * C.K * Mathf.Sqrt(s), 0.35f / C.V);
					EmitSignal(SignalName.Destello, 0.2f);
				}
			}
			h.Impacto.SetInstanceShaderParameter("progreso", (t - h.Vuelo) / VidaImpacto);
		}
	}
}
