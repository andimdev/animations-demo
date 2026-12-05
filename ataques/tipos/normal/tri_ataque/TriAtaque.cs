using Godot;
using Animaciones.Ataques.Electrico;

namespace Animaciones.Ataques.Normal;

/// <summary>
/// Tri Ataque, hecho desde cero (no usa Lanzallamas, Rayo Hielo ni Impactrueno).
///   Carga    : una bola de luz se concentra en la boca, con motas de tres colores que caen en ella;
///              al final se vuelve inestable: hierve, tiembla, parpadea y suelta chispas.
///   Viaje    : la bola revienta y salen tres haces, uno detrás de otro: fuego, hielo y electricidad,
///              cada uno hacia un punto distinto del cuerpo del rival (en triángulo).
///   Sostener : cada haz golpea por separado y estalla en partículas frente al cuerpo: llamas y brasas,
///              esquirlas de hielo y escarcha, chispas eléctricas (que buscan la tierra).
///   Disipar  : las colas de los haces se despegan de la boca y recorren el camino hasta el rival.
/// </summary>
[Ataque("tri_ataque", TipoElemental.Normal, Nombre = "Tri Ataque")]
public partial class TriAtaque : AtaqueEnFases
{
	const string Ruta = "res://ataques/tipos/normal/tri_ataque/";
	const float CargaT = 1.35f;
	const float VueloHaz = 0.14f;
	const float Escalon = 0.13f;     // separación entre los tres haces
	const float Mantener = 0.7f;
	const float Recoger = 0.4f;

	static readonly Color[] Colores = { new(1f, 0.42f, 0.12f), new(0.45f, 0.85f, 1f), new(1f, 0.92f, 0.3f) };

	private ShaderMaterial _matBola;
	private MeshInstance3D _bola;
	private readonly ShaderMaterial[] _haz = new ShaderMaterial[3];
	private readonly Vector3[] _golpe = new Vector3[3];
	private readonly bool[] _golpeo = new bool[3];
	private readonly GpuParticles3D[] _motas = new GpuParticles3D[3];
	private readonly GpuParticles3D[] _estallido = new GpuParticles3D[3];
	private readonly GpuParticles3D[] _extra = new GpuParticles3D[3];
	private readonly GpuParticles3D[] _salpica = new GpuParticles3D[3];
	private readonly GpuParticles3D[] _fogonazo = new GpuParticles3D[3];
	private GpuParticles3D _chispasBola, _revienta;
	private LuzParpadeante _luzBola, _luzGolpe;
	private TomaDeTierra _tierra;
	private Vector3 _boca;
	private float _destello;
	private Color _colorLuz = Colors.White;

	protected override Vector3 CalcularChoque(Vector3 origen, Vector3 destino, Vector3 dir, float dist) => destino;

	private float Sale(int i) => CargaT + i * Escalon;
	private float Llega(int i) => Sale(i) + VueloHaz;

	protected override Fases Configurar()
	{
		float s = C.S, k = C.K;
		_boca = C.Origen + C.Dir * 0.35f * s;
		float alto = Mathf.Max(0.3f, C.Destino.Y - C.Suelo);
		var frente = C.Destino - C.Dir * RadioObjetivo * 0.95f;
		var derecha = C.Dir.Cross(Vector3.Up).Normalized();
		// triángulo de impactos: arriba, abajo a un lado, abajo al otro
		_golpe[0] = frente + Vector3.Up * alto * 0.38f;
		_golpe[1] = frente - Vector3.Up * alto * 0.25f + derecha * RadioObjetivo * 0.8f;
		_golpe[2] = frente - Vector3.Up * alto * 0.25f - derecha * RadioObjetivo * 0.8f;
		Capas.ColisionSuelo(this, C.Suelo, (C.Origen + C.Destino) * 0.5f);

		// --- la bola inestable ---------------------------------------------------------------
		_matBola = Fx.Material(Ruta + "nucleo_inestable");
		_matBola.SetShaderParameter("radio", 0.05f);
		_matBola.SetShaderParameter("energia", 0.9f * k);
		_bola = new MeshInstance3D
		{
			Mesh = new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 32, Rings = 16 },
			MaterialOverride = _matBola,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			ExtraCullMargin = 2f,
		};
		AddChild(_bola);
		_bola.GlobalPosition = _boca;
		var anclaBola = Ancla("Bola", _boca, false);
		for (int i = 0; i < 3; i++)
		{
			var pm = Capas.Esfera(1.3f * s, 0f, 0f, superficie: true);
			pm.RadialAccelMin = -16f; pm.RadialAccelMax = -11f;
			pm.DampingMin = 2.5f; pm.DampingMax = 3.5f;
			pm.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
			_motas[i] = Emisor(anclaBola, "Motas" + i, (int)(30 * k), 0.38f, pm, Capas.Brillo(Colores[i], 5f * k, alinear: true, estirar: 3f), 0.05f);
		}
		var pmCh = Capas.Esfera(0.1f, 3f, 7f);
		pmCh.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
		pmCh.Gravity = new Vector3(0, -4f, 0);
		pmCh.ColorRamp = Fx.Gradiente((0f, Colores[0]), (0.5f, Colores[1]), (1f, Colores[2]));
		_chispasBola = Emisor(anclaBola, "Chispas", (int)(40 * k), 0.3f, pmCh, Capas.Brillo(Colors.White, 6f * k, alinear: true, estirar: 4f), 0.035f);
		var pmR = Capas.Esfera(0.05f);
		pmR.ScaleMin = 1.6f * s; pmR.ScaleMax = 2f * s;
		pmR.ScaleCurve = Fx.Curva((0f, 0.3f), (1f, 1f));
		pmR.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 1)), (1f, new Color(1, 1, 1, 0)));
		_revienta = Capas.Rafaga(Emisor(anclaBola, "Revienta", 3, 0.25f, pmR, Capas.Brillo(new Color(1f, 0.95f, 0.85f), 0.5f * k, nucleo: 0.05f), 1f), 1f);

		// --- los tres haces ------------------------------------------------------------------
		float[] radios = { 0.13f, 0.08f, 0.04f };
		// cada haz sale de su propio lado de la bola (arriba, derecha, izquierda) para que se lean los tres por separado
		var lado = C.Dir.Cross(Vector3.Up).Normalized();
		Vector3[] salida = { Vector3.Up * 0.16f * s, (lado - Vector3.Up * 0.6f).Normalized() * 0.16f * s, (-lado - Vector3.Up * 0.6f).Normalized() * 0.16f * s };
		for (int i = 0; i < 3; i++)
		{
			var a = _boca + salida[i];
			var b = _golpe[i];
			float largo = a.DistanceTo(b);
			var ancla = new Node3D { Name = "Haz" + i };
			AddChild(ancla);
			ancla.GlobalTransform = new Transform3D(BaseConY(b - a), (a + b) * 0.5f);
			var m = Fx.Material(Ruta + "haz_tri");
			m.SetShaderParameter("modo", i);
			m.SetShaderParameter("altura", largo);
			m.SetShaderParameter("progreso", 0f);
			m.SetShaderParameter("energia", (i == 0 ? 0.32f : i == 1 ? 1.0f : 1.0f) * k);
			m.SetShaderParameter("color", Colores[i]);
			m.SetShaderParameter("semilla", Rng.RandfRange(0f, 50f));
			m.SetShaderParameter("zigzag", 0.16f * s);
			ancla.AddChild(new MeshInstance3D
			{
				Mesh = new CylinderMesh { TopRadius = radios[i] * s * 1.2f, BottomRadius = radios[i] * s * 0.7f, Height = largo, RadialSegments = 20, CapTop = false, CapBottom = false, Rings = (int)(largo * 8f) },
				MaterialOverride = m,
				CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
				ExtraCullMargin = 2f,
			});
			_haz[i] = m;
			Impactos(i, s, k);
		}

		// la parte eléctrica también busca la tierra
		_tierra = new TomaDeTierra(this, Rng, C.Destino, RadioObjetivo, C.Suelo, s * 0.8f, k * 0.8f,
			new Color(1f, 0.97f, 0.8f), Colores[2], bajan: 2, reptan: 4, alcance: 1.8f) { Duracion = 1f };

		_luzBola = LuzViva(_boca, Colors.White, 4f * s, 0.4f);
		_luzGolpe = LuzViva(C.Destino - C.Dir * (RadioObjetivo + 0.6f) + Vector3.Up * 0.3f, Colors.White, 6f * s, 0.3f);

		return new Fases
		{
			Carga = CargaT,
			Viaje = VueloHaz,
			Sostener = 2f * Escalon + Mantener,
			Disipar = Recoger + VueloHaz,
			Residuo = 1.3f,
		};
	}

	/// <summary>Las partículas del choque de cada haz, frente al cuerpo, con su propio carácter.</summary>
	private void Impactos(int i, float s, float k)
	{
		var ancla = Ancla("Choque" + i, _golpe[i]);
		ancla.GlobalTransform = new Transform3D(BaseConY(-C.Dir), _golpe[i]);   // +Y hacia el lanzador
		var pmF = Capas.Esfera(0.05f);
		pmF.ScaleMin = 0.6f * s; pmF.ScaleMax = 0.8f * s;
		pmF.ScaleCurve = Fx.Curva((0f, 0.3f), (1f, 1f));
		pmF.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 1)), (1f, new Color(1, 1, 1, 0)));
		_fogonazo[i] = Capas.Rafaga(Emisor(ancla, "Fogonazo", 2, 0.2f, pmF, Capas.Brillo(Colores[i], 0.25f * k, nucleo: 0.06f), 1f), 1f);

		if (i == 0)
		{
			// fuego: bola de llamas que se abre hacia el lanzador, brasas y un poco de humo
			var pm = Capas.Cono(0.1f, 75f, 3f, 6f);
			pm.DampingMin = 6f; pm.DampingMax = 8f;
			pm.Gravity = new Vector3(0, 3f, 0);
			pm.AngularVelocityMin = -120f; pm.AngularVelocityMax = 120f;
			pm.ScaleMin = 0.5f * s; pm.ScaleMax = 0.9f * s;
			pm.ScaleCurve = Fx.Curva((0f, 0.4f), (0.3f, 1f), (1f, 1.1f));
			_estallido[i] = Capas.Rafaga(Emisor(ancla, "Llamas", (int)(45 * k), 0.6f, pm, Capas.Llama(0.2f * k, 3400f, 1000f, 0.45f), 1f), 0.95f);
			var pb = Capas.Rebotar(Capas.Cono(0.1f, 80f, 2f, 6f), 0.35f, 0.4f);
			pb.Gravity = new Vector3(0, -8f, 0);
			pb.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
			pb.ColorRamp = Fx.Gradiente((0f, new Color(1f, 0.9f, 0.6f)), (0.6f, new Color(1f, 0.4f, 0.1f)), (1f, new Color(0.5f, 0.08f, 0.02f)));
			_extra[i] = Capas.Rafaga(Emisor(ancla, "Brasas", (int)(40 * k), 1.1f, pb, Capas.Brillo(new Color(1f, 0.55f, 0.2f), 5f * k, alinear: true, estirar: 3f), 0.035f), 0.9f);
			_extra[i].CollisionBaseSize = 0.02f;
			var ps = Capas.Cono(0.15f, 60f, 1.5f, 3f);
			ps.DampingMin = 4f; ps.DampingMax = 6f;
			ps.Gravity = new Vector3(0, 2f, 0);
			ps.ScaleMin = 0.35f * s; ps.ScaleMax = 0.6f * s;
			_salpica[i] = Emisor(ancla, "Lenguas", (int)(40 * k), 0.35f, ps, Capas.Llama(0.13f * k, 2800f, 1100f, 0.5f), 1f);
		}
		else if (i == 1)
		{
			// hielo: esquirlas que rebotan y centellean, y un soplo de escarcha
			var pm = Capas.Rebotar(Capas.Cono(0.1f, 80f, 3f, 8f), 0.45f, 0.3f);
			pm.Gravity = new Vector3(0, -9.8f, 0);
			pm.AngularVelocityMin = -500f; pm.AngularVelocityMax = 500f;
			pm.ScaleMin = 0.6f; pm.ScaleMax = 1.3f;
			pm.ColorRamp = Fx.Gradiente((0f, Colors.White), (1f, Colores[1]));
			_estallido[i] = Capas.Rafaga(Emisor(ancla, "Esquirlas", (int)(70 * k), 1.2f, pm,
				Capas.Brillo(Colores[1], 6f * k, centelleo: 0.9f, nucleo: 0.5f), 0.07f), 0.95f);
			_estallido[i].CollisionBaseSize = 0.03f;
			var pe = Capas.Cono(0.15f, 70f, 1.5f, 3f);
			pe.DampingMin = 3f; pe.DampingMax = 5f;
			pe.ScaleMin = 0.7f * s; pe.ScaleMax = 1.2f * s;
			pe.ScaleCurve = Fx.Curva((0f, 0.4f), (1f, 1.3f));
			pe.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0.8f)), (1f, new Color(1, 1, 1, 0)));
			_extra[i] = Capas.Rafaga(Emisor(ancla, "Escarcha", (int)(16 * k), 1f, pe,
				Capas.Humo(new Color(0.85f, 0.95f, 1f), new Color(0.55f, 0.7f, 0.85f), 0.45f), 1f), 0.9f);
			var ps = Capas.Cono(0.12f, 50f, 2f, 5f);
			ps.Gravity = new Vector3(0, -5f, 0);
			ps.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
			_salpica[i] = Emisor(ancla, "Destellos", (int)(40 * k), 0.4f, ps, Capas.Brillo(Colores[1], 5f * k, alinear: true, estirar: 2f, centelleo: 0.8f), 0.04f);
		}
		else
		{
			// electricidad: chispas que saltan y caen al suelo, con un resplandor
			var pm = Capas.Rebotar(Capas.Cono(0.08f, 95f, 4f, 10f), 0.4f, 0.3f);
			pm.Gravity = new Vector3(0, -9.8f, 0);
			pm.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
			pm.ColorRamp = Fx.Gradiente((0f, Colors.White), (0.5f, Colores[2]), (1f, new Color(1f, 0.6f, 0.1f)));
			_estallido[i] = Capas.Rafaga(Emisor(ancla, "Chispas", (int)(90 * k), 0.8f, pm,
				Capas.Brillo(new Color(1f, 0.95f, 0.7f), 8f * k, alinear: true, estirar: 5f), 0.03f), 0.95f);
			_estallido[i].CollisionBaseSize = 0.02f;
			var pr = Capas.Esfera(0.1f);
			pr.ScaleMin = 1.2f * s; pr.ScaleMax = 1.6f * s;
			pr.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.3f, new Color(1, 1, 1, 1)), (1f, new Color(1, 1, 1, 0)));
			_extra[i] = Emisor(ancla, "Resplandor", 4, 0.15f, pr, Capas.Brillo(Colores[2], 0.35f * k, nucleo: 0.04f), 1f);
			var ps = Capas.Cono(0.08f, 90f, 3f, 7f);
			ps.Gravity = new Vector3(0, -8f, 0);
			ps.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
			_salpica[i] = Emisor(ancla, "Crepita", (int)(45 * k), 0.3f, ps, Capas.Brillo(new Color(1f, 0.95f, 0.7f), 7f * k, alinear: true, estirar: 4f), 0.03f);
		}
	}

	protected override void AlCambiarFase(Fase f)
	{
		switch (f)
		{
			case Fase.Carga:
				foreach (var m in _motas) m.Emitting = true;
				break;
			case Fase.Viaje:
				foreach (var m in _motas) m.Emitting = false;
				_chispasBola.Emitting = false;
				_revienta.Emitting = true;
				EmitSignal(SignalName.Sacudida, 0.15f * C.K, 0.2f / C.V);
				break;
			case Fase.Disipar:
				foreach (var p in _salpica) p.Emitting = false;
				_extra[2].Emitting = false;
				break;
		}
	}

	protected override void Cargar(float t01)
	{
		float s = C.S;
		float crece = Fx.Suave(Fx.Clamp01(t01 / 0.75f));
		float inestable = Fx.Clamp01((t01 - 0.55f) / 0.45f);
		_matBola.SetShaderParameter("radio", (0.05f + 0.33f * crece) * s * (1f + 0.15f * inestable * Rng.RandfRange(-1f, 1f)));
		_matBola.SetShaderParameter("inestable", inestable);
		_bola.GlobalPosition = _boca + new Vector3(Rng.RandfRange(-1f, 1f), Rng.RandfRange(-1f, 1f), Rng.RandfRange(-1f, 1f)) * 0.04f * inestable * s;
		_chispasBola.Emitting = inestable > 0.1f;
		if (inestable > 0f && Rng.Randf() < 0.25f) _colorLuz = Colores[Rng.RandiRange(0, 2)];
		_luzBola.LightColor = _colorLuz.Lerp(Colors.White, 0.4f);
		_luzBola.Energia = (1f + 3f * crece + 3f * inestable * Rng.Randf()) * C.K;
	}

	protected override void Viajar(float t01) => Haces(F.Carga + t01 * F.Viaje);
	protected override void Sostener(float t01) => Haces(F.Carga + F.Viaje + t01 * F.Sostener);
	protected override void Disipar(float t01) => Haces(F.Carga + F.Viaje + F.Sostener + t01 * F.Disipar);

	private void Haces(float T)
	{
		float fin = F.Carga + F.Viaje + F.Sostener;   // empieza a recogerse
		for (int i = 0; i < 3; i++)
		{
			float progreso = Fx.Clamp01((T - Sale(i)) / VueloHaz);
			float cola = Fx.Clamp01((T - fin - i * Escalon * 0.5f) / Recoger);
			_haz[i].SetShaderParameter("progreso", progreso);
			_haz[i].SetShaderParameter("cola", cola);
			if (!_golpeo[i] && T >= Llega(i)) Golpear(i, T);
		}
		// la bola se apaga al salir los haces
		float apaga = Fx.Clamp01((T - CargaT) / 0.2f);
		_matBola.SetShaderParameter("radio", 0.38f * C.S * (1f - apaga));
		_bola.Visible = apaga < 1f;
		_luzBola.Energia = 3f * C.K * (1f - apaga);
	}

	private void Golpear(int i, float T)
	{
		_golpeo[i] = true;
		_fogonazo[i].Emitting = _estallido[i].Emitting = true;
		_extra[i].Emitting = true;
		_salpica[i].Emitting = true;
		_destello = 6f * C.K;
		_colorLuz = Colores[i];
		EmitSignal(SignalName.Sacudida, 0.12f * C.K * Mathf.Sqrt(C.S), 0.18f / C.V);
		if (i == 2)
		{
			_tierra.Disparar(T + 0.1f);
			EmitSignal(SignalName.Destello, 0.15f);
		}
	}

	protected override void CadaFotograma(float T)
	{
		_matBola.SetShaderParameter("tiempo", T);
		foreach (var m in _haz) m.SetShaderParameter("tiempo", T);
		_destello *= 0.9f;
		_luzGolpe.LightColor = _colorLuz;
		_luzGolpe.Energia = _destello + (FaseActual == Fase.Sostener ? 1.5f * C.K : 0f);
		_tierra.Actualizar(T, F.Total + F.Residuo);
	}
}
