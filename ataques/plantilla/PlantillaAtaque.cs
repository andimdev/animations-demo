using Godot;

namespace Animaciones.Ataques;

/// <summary>
/// EJEMPLO MÍNIMO para copiar al crear un ataque nuevo (aquí, un proyectil genérico):
/// una esfera que se carga, vuela con estela hasta el objetivo y estalla.
/// Para un ataque nuevo: copia esta carpeta a res://ataques/tipos/<tipo>/<ataque>/, cambia el
/// namespace a Animaciones.Ataques.<Tipo>, el nombre de la clase y del archivo, y regístralo con
///   [Ataque("mi_ataque", TipoElemental.Fuego, Nombre = "Mi Ataque")]
/// encima de la clase. Con eso ya aparece en el Catalogo (y en la demo) sin tocar nada más.
/// La plantilla no lleva [Ataque] a propósito, para que no salga en el juego.
/// Para probarlo: instancia una escena con este script, marca "Probar Al Iniciar" y pulsa F6.
/// </summary>
public partial class PlantillaAtaque : AtaqueEnFases
{
	[Export] public Color ColorPrincipal = new(0.6f, 0.4f, 1f);

	private MeshInstance3D _orbe;
	private GpuParticles3D _estela, _estallido;
	private LuzParpadeante _luz;

	// 1) Construye las capas y devuelve cuánto dura cada fase (en tiempo de ataque).
	protected override Fases Configurar()
	{
		float s = C.S, k = C.K;

		_orbe = new MeshInstance3D
		{
			Mesh = new SphereMesh { Radius = 0.25f * s, Height = 0.5f * s },
			MaterialOverride = new StandardMaterial3D
			{
				ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
				AlbedoColor = ColorPrincipal * (2f * k),   // HDR: el glow del entorno lo hace brillar
			},
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			Scale = Vector3.One * 0.01f,
		};
		AddChild(_orbe);
		_orbe.GlobalPosition = C.Origen;

		// estela: emite desde el orbe (lo seguirá porque es su hijo) y deja las partículas en el mundo
		var pmE = Capas.Esfera(0.15f * s, 0.2f, 0.6f);
		pmE.ScaleMin = 0.6f; pmE.ScaleMax = 1.2f;
		_estela = Emisor(_orbe, "Estela", (int)(120 * k), 0.5f, pmE, Capas.Brillo(ColorPrincipal, 4f * k), 0.12f * s);

		var choque = Ancla("Choque", C.Choque);
		var pmX = Capas.Esfera(0.2f, 3f, 7f * s);
		pmX.Gravity = new Vector3(0, -6f, 0);
		pmX.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
		_estallido = Capas.Rafaga(Emisor(choque, "Estallido", (int)(150 * k * s), 0.7f, pmX,
			Capas.Brillo(ColorPrincipal, 6f * k, alinear: true, estirar: 4f), 0.05f));

		_luz = LuzViva(C.Origen, ColorPrincipal, 5f * s);

		return new Fases { Carga = 0.4f, Viaje = C.Alcance / 12f, Sostener = 0f, Disipar = 0.5f, Residuo = 0.8f };
	}

	// 2) Anima cada fase. t01 va de 0 a 1 dentro de la fase.
	protected override void Cargar(float t01)
	{
		_orbe.Scale = Vector3.One * Mathf.Max(0.01f, Fx.Suave(t01));
		_luz.Energia = 2f * C.K * t01;
	}

	protected override void AlCambiarFase(Fase f)
	{
		if (f == Fase.Viaje) _estela.Emitting = true;
	}

	protected override void Viajar(float t01)
	{
		var p = C.Origen.Lerp(C.Choque, t01) + Vector3.Up * Mathf.Sin(t01 * Mathf.Pi) * 0.6f;   // pequeña parábola
		_orbe.GlobalPosition = p;
		_luz.Colocar(p);
	}

	// 3) El impacto (la señal Impacto ya se emitió): aquí van las ráfagas.
	protected override void AlImpactar()
	{
		_orbe.Visible = false;
		_estela.Emitting = false;
		_estallido.Emitting = true;
		EmitSignal(SignalName.Sacudida, 0.15f * C.K, 0.25f / C.V);
	}

	protected override void Disipar(float t01)
	{
		_luz.Energia = 4f * C.K * (1f - t01);
	}
}
