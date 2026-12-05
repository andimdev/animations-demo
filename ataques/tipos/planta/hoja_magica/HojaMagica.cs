using System.Collections.Generic;
using Godot;

namespace Animaciones.Ataques.Planta;

/// <summary>
/// Hoja Mágica: el lanzador levanta con su poder psíquico entre 30 y 50 hojas afiladas y las lanza de
/// forma vertiginosa; cada hoja persigue al rival por su propia trayectoria (unas casi rectas, otras muy
/// curvas) y revienta al llegar dejando una micro estela de polvo mágico verde oscuro.
///   Carga    : aura psíquica rosa; las hojas brotan alrededor del lanzador y levitan girando.
///   Viaje    : salen una tras otra, aceleran y giran sobre sí mismas.
///   Sostener : van llegando y estallando contra el cuerpo del rival.
///   Disipar  : el polvo mágico se asienta y se apaga.
/// Todas las hojas son un único MultiMesh (shader planta/comun/hoja); las estelas y los estallidos
/// son emisores que se reciclan.
/// </summary>
[Ataque("hoja_magica", TipoElemental.Planta, Nombre = "Hoja Mágica")]
public partial class HojaMagica : AtaqueEnFases
{
	const string Comun = "res://ataques/tipos/planta/comun/";
	const float Levitar = 1.5f;
	const float Salva = 0.6f;          // en cuánto tiempo salen todas
	const int Estallidos = 14;
	static readonly Color Psiquico = new(1f, 0.45f, 0.85f);
	static readonly Color VerdeOscuro = new(0.1f, 0.38f, 0.14f);
	static readonly Color VerdeMagico = new(0.35f, 0.95f, 0.45f);

	private class Hoja
	{
		public float Aparece, Angulo, Radio, Altura, Giro, Fase, Sale, Vuelo, Rueda, Curva;
		public Vector3 P0, P1, P2, P3, Pos, Dir = Vector3.Up;
		public bool Salio, Llego;
		public GpuParticles3D Estela;
		public Node3D AnclaEstela;
	}

	/// <summary>Número de hojas (30..50), elegido al empezar.</summary>
	public int Hojas { get; private set; }

	private readonly List<Hoja> _hojas = new();
	private readonly List<(Node3D ancla, GpuParticles3D polvo, GpuParticles3D brillos)> _estallidos = new();
	private int _estallido;
	private MultiMesh _mm;
	private GpuParticles3D _aura, _anillo;
	private LuzParpadeante _luzAura, _luzGolpe;
	private Vector3 _centroL, _centroO;
	private float _altoO, _destello, _escala, _ultimaSacudida = -1f;

	protected override Vector3 CalcularChoque(Vector3 origen, Vector3 destino, Vector3 dir, float dist) => destino;

	protected override Fases Configurar()
	{
		float s = C.S, k = C.K;
		_escala = s;
		_centroL = C.Origen - C.Dir * (RadioLanzador + 0.15f);
		_centroO = C.Destino;
		_altoO = Mathf.Max(0.3f, _centroO.Y - C.Suelo);
		Hojas = Rng.RandiRange(30, 50);
		Capas.ColisionSuelo(this, C.Suelo, (C.Origen + C.Destino) * 0.5f);

		// --- las hojas (un MultiMesh) -------------------------------------------------------------
		var mat = Fx.Material(Comun + "hoja");
		_mm = new MultiMesh
		{
			TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
			UseCustomData = true,
			Mesh = new QuadMesh { Size = new Vector2(0.16f, 0.36f), Material = mat },
		};
		_mm.InstanceCount = Hojas;
		var mmi = new MultiMeshInstance3D { Name = "Hojas", Multimesh = _mm, TopLevel = true, ExtraCullMargin = 20f, CastShadow = GeometryInstance3D.ShadowCastingSetting.On };
		AddChild(mmi);
		mmi.GlobalTransform = Transform3D.Identity;

		// estela de cada hoja: polvo mágico muy fino
		var pmE = Capas.Esfera(0.03f * s, 0f, 0.15f);
		pmE.Gravity = new Vector3(0, -0.3f, 0);
		pmE.DampingMin = 1f; pmE.DampingMax = 2f;
		pmE.ScaleMin = 0.6f; pmE.ScaleMax = 1.2f;
		pmE.ColorRamp = Fx.Gradiente((0f, VerdeMagico), (0.4f, VerdeOscuro), (1f, new Color(0.05f, 0.2f, 0.08f, 0f)));
		var brilloEstela = Capas.Brillo(new Color(0.4f, 1f, 0.5f), 2.2f * k, centelleo: 0.5f, nucleo: 0.3f);

		var limite = new Vector3(_centroL.X, C.Suelo, _centroL.Z);
		float radioBase = RadioLanzador + 0.45f * s;
		for (int i = 0; i < Hojas; i++)
		{
			var h = new Hoja
			{
				Aparece = Rng.RandfRange(0f, 0.75f),
				Angulo = Rng.RandfRange(0f, Mathf.Tau),
				Radio = radioBase * Rng.RandfRange(0.9f, 1.6f),
				Altura = Rng.RandfRange(0.15f, 1.5f) * s,
				Giro = Rng.RandfRange(0.6f, 1.3f) * (Rng.Randf() < 0.8f ? 1f : -1f),
				Fase = Rng.RandfRange(0f, Mathf.Tau),
				Rueda = Rng.RandfRange(14f, 26f) * (Rng.Randf() < 0.5f ? -1f : 1f),
				Curva = Mathf.Pow(Rng.Randf(), 1.4f) * 1.1f + 0.05f,
				Vuelo = Rng.RandfRange(0.38f, 0.62f),
			};
			h.AnclaEstela = Ancla("Estela" + i, limite, false);
			h.Estela = Emisor(h.AnclaEstela, "Polvo", 10, 0.4f, pmE, brilloEstela, 0.035f);
			_hojas.Add(h);
			_mm.SetInstanceCustomData(i, new Color(Rng.RandfRange(0f, 50f), 0f, 0f, 0f));
			_mm.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(Vector3.One * 0.001f), _centroL));
		}
		// orden de salida al azar, repartido en la salva
		var orden = new List<int>();
		for (int i = 0; i < Hojas; i++) orden.Add(i);
		for (int i = orden.Count - 1; i > 0; i--) { int j = Rng.RandiRange(0, i); (orden[i], orden[j]) = (orden[j], orden[i]); }
		float primero = float.MaxValue, ultimo = 0f;
		for (int n = 0; n < Hojas; n++)
		{
			var h = _hojas[orden[n]];
			h.Sale = Levitar + Salva * n / Hojas + Rng.RandfRange(0f, 0.03f);
			primero = Mathf.Min(primero, h.Sale + h.Vuelo);
			ultimo = Mathf.Max(ultimo, h.Sale + h.Vuelo);
		}

		// --- estallidos al llegar (se reciclan) ---------------------------------------------------
		var pmP = Capas.Esfera(0.05f * s, 0.3f, 1.2f);
		pmP.DampingMin = 2f; pmP.DampingMax = 3f;
		pmP.Gravity = new Vector3(0, 0.25f, 0);
		pmP.ScaleMin = 0.25f * s; pmP.ScaleMax = 0.45f * s;
		pmP.ScaleCurve = Fx.Curva((0f, 0.5f), (1f, 1.3f));
		pmP.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0.9f)), (1f, new Color(1, 1, 1, 0)));
		var polvo = Capas.Humo(new Color(0.16f, 0.42f, 0.18f), new Color(0.03f, 0.14f, 0.05f), 0.55f);
		var pmB = Capas.Esfera(0.05f * s, 0.8f, 2.4f);
		pmB.DampingMin = 2.5f; pmB.DampingMax = 4f;
		pmB.Gravity = new Vector3(0, -0.6f, 0);
		pmB.ColorRamp = Fx.Gradiente((0f, new Color(0.8f, 1f, 0.8f)), (0.3f, VerdeMagico), (1f, new Color(0.05f, 0.3f, 0.1f, 0f)));
		var brillos = Capas.Brillo(new Color(0.45f, 1f, 0.5f), 3.5f * k, centelleo: 0.6f, nucleo: 0.3f);
		for (int i = 0; i < Estallidos; i++)
		{
			var a = Ancla("Estallido" + i, _centroO, false);
			_estallidos.Add((a,
				Capas.Rafaga(Emisor(a, "Polvo", 6, 0.9f, pmP, polvo, 1f), 0.95f),
				Capas.Rafaga(Emisor(a, "Brillos", (int)(12 * k), 0.5f, pmB, brillos, 0.035f), 0.95f)));
		}

		// --- aura psíquica del lanzador -----------------------------------------------------------
		var cuerpo = Ancla("Aura", _centroL, false);
		var pmA = Capas.Esfera(RadioLanzador * 1.05f, 0.2f, 0.6f, superficie: true);
		pmA.Gravity = new Vector3(0, 1.6f, 0);
		pmA.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
		pmA.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.25f, new Color(1, 1, 1, 1)), (1f, new Color(1, 1, 1, 0)));
		_aura = Emisor(cuerpo, "Aura", (int)(50 * k), 0.7f, pmA, Capas.Brillo(Psiquico, 2.5f * k, alinear: true, estirar: 5f, nucleo: 0.25f), 0.05f);
		// motas psíquicas que orbitan entre las hojas
		var pmO = Capas.Esfera(radioBase * 1.3f, 0f, 0f);
		pmO.EmissionShapeOffset = new Vector3(0, 0.6f * s, 0);
		pmO.OrbitVelocityMin = 0.25f; pmO.OrbitVelocityMax = 0.45f;
		pmO.Gravity = new Vector3(0, 0.2f, 0);
		pmO.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.3f, new Color(1, 1, 1, 1)), (1f, new Color(1, 1, 1, 0)));
		_anillo = Emisor(Ancla("Motas", new Vector3(_centroL.X, C.Suelo, _centroL.Z), false), "Motas", (int)(40 * k), 1.2f, pmO,
			Capas.Brillo(Psiquico, 3f * k, centelleo: 0.7f), 0.04f);
		_anillo.LocalCoords = true;

		_luzAura = LuzViva(_centroL + Vector3.Up * 0.6f * s, Psiquico, 4f * s, 0.3f);
		_luzGolpe = LuzViva(_centroO - C.Dir * (RadioObjetivo + 0.5f), VerdeMagico, 4.5f * s, 0.3f);

		return new Fases
		{
			Carga = Levitar,
			Viaje = primero - Levitar,
			Sostener = ultimo - primero + 0.05f,
			Disipar = 0.6f,
			Residuo = 1f,
		};
	}

	protected override void AlCambiarFase(Fase f)
	{
		switch (f)
		{
			case Fase.Carga: _aura.Emitting = _anillo.Emitting = true; break;
			case Fase.Sostener: _aura.Emitting = false; break;
			case Fase.Disipar: _anillo.Emitting = false; break;
		}
	}

	/// <summary>Un punto de la cara del rival que mira al lanzador.</summary>
	private Vector3 Blanco()
	{
		var frente = new Vector3(-C.Dir.X, 0f, -C.Dir.Z).Normalized();
		var lado = frente.Rotated(Vector3.Up, Rng.RandfRange(-1f, 1f));
		float y = Rng.RandfRange(-0.6f, 0.6f);
		return _centroO + lado * RadioObjetivo * Mathf.Sqrt(1f - y * y * 0.5f) + Vector3.Up * y * _altoO * 0.8f;
	}

	protected override void CadaFotograma(float T)
	{
		float s = _escala;
		for (int i = 0; i < _hojas.Count; i++)
		{
			var h = _hojas[i];
			if (h.Llego) continue;
			float escala = 0f, brillo = 1f;
			float roll;
			if (T < h.Sale)
			{
				// levitando: brota, sube y orbita alrededor del lanzador
				float nace = Fx.Clamp01((T - h.Aparece) / 0.35f);
				escala = Fx.Suave(nace) * s;
				float a = h.Angulo + T * h.Giro;
				float sube = h.Altura * (0.4f + 0.6f * Fx.Suave(nace)) + 0.08f * s * Mathf.Sin(T * 2.3f + h.Fase);
				var nuevo = new Vector3(_centroL.X + Mathf.Cos(a) * h.Radio, C.Suelo + 0.15f * s + sube, _centroL.Z + Mathf.Sin(a) * h.Radio);
				h.Pos = nuevo;
				var tangente = new Vector3(-Mathf.Sin(a), 0.25f * Mathf.Sin(T * 1.7f + h.Fase), Mathf.Cos(a)) * Mathf.Sign(h.Giro);
				h.Dir = (tangente + Vector3.Up * 0.4f * Mathf.Sin(T * 1.3f + h.Fase)).Normalized();
				roll = T * 2f + h.Fase;
				brillo = 1f;
			}
			else
			{
				if (!h.Salio)
				{
					// sale: curva propia (cúbica) desde donde levitaba hasta un punto del cuerpo
					h.Salio = true;
					h.P0 = h.Pos;
					h.P3 = Blanco();
					var recta = h.P3 - h.P0;
					float L = recta.Length();
					var eje = recta / L;
					var perp = eje.Cross(Vector3.Up).Normalized().Rotated(eje, Rng.RandfRange(0f, Mathf.Tau));
					var perp2 = eje.Cross(Vector3.Up).Normalized().Rotated(eje, Rng.RandfRange(0f, Mathf.Tau));
					h.P1 = h.P0 + (h.Dir * 0.3f + Vector3.Up * 0.25f) * L * 0.35f + perp * h.Curva * L * 0.45f;
					h.P2 = h.P3 - eje * L * 0.3f + perp2 * h.Curva * L * 0.35f;
					h.Estela.Emitting = true;
				}
				float u = Fx.Clamp01((T - h.Sale) / h.Vuelo);
				u = u * u * (1.6f - 0.6f * u);   // arranca y acelera
				var p = Cubica(h, u);
				var d = CubicaTangente(h, u);
				h.Pos = p;
				h.Dir = d.LengthSquared() > 1e-6f ? d.Normalized() : h.Dir;
				escala = s * (1f - 0.15f * u);
				roll = h.Rueda * (T - h.Sale) + h.Fase;
				brillo = 0.6f;
				h.AnclaEstela.GlobalPosition = p;
				if (u >= 1f) { Llegar(h, T); escala = 0f; }
			}
			// orientación: +Y de la hoja hacia donde va, girando sobre sí misma
			var y = h.Dir;
			var x0 = y.Cross(Mathf.Abs(y.Y) > 0.95f ? Vector3.Right : Vector3.Up).Normalized();
			var x = x0.Rotated(y, roll);
			var z = x.Cross(y).Normalized();
			var b = new Basis(x, y, z).Scaled(Vector3.One * Mathf.Max(escala, 0.001f));
			_mm.SetInstanceTransform(i, new Transform3D(b, h.Pos));
			_mm.SetInstanceCustomData(i, new Color(i * 1.37f, brillo, 0f, 0f));
		}

		// luces
		if (FaseActual == Fase.Carga) _luzAura.Energia = 2.2f * C.K * Fx.Suave(Fx.Clamp01(T / 0.6f));
		else _luzAura.Energia *= 0.94f;
		_destello *= 0.85f;
		_luzGolpe.Energia = _destello;
	}

	private void Llegar(Hoja h, float T)
	{
		h.Llego = true;
		h.Estela.Emitting = false;
		var e = _estallidos[_estallido];
		_estallido = (_estallido + 1) % _estallidos.Count;
		e.ancla.GlobalPosition = h.P3 - h.Dir * 0.05f;
		e.polvo.Restart(); e.polvo.Emitting = true;
		e.brillos.Restart(); e.brillos.Emitting = true;
		_destello = Mathf.Min(_destello + 0.5f * C.K, 1.5f * C.K);
		if (T - _ultimaSacudida > 0.08f)
		{
			_ultimaSacudida = T;
			EmitSignal(SignalName.Sacudida, 0.04f * C.K, 0.08f / C.V);
		}
	}

	private static Vector3 Cubica(Hoja h, float u)
	{
		float a = 1f - u;
		return h.P0 * (a * a * a) + h.P1 * (3f * a * a * u) + h.P2 * (3f * a * u * u) + h.P3 * (u * u * u);
	}

	private static Vector3 CubicaTangente(Hoja h, float u)
	{
		float a = 1f - u;
		return (h.P1 - h.P0) * (3f * a * a) + (h.P2 - h.P1) * (6f * a * u) + (h.P3 - h.P2) * (3f * u * u);
	}
}
