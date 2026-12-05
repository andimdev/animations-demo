using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Animaciones.Ataques;

/// <summary>
/// Base de los ataques. Uso:
///   var fx = Catalogo.Crear("trueno");
///   AddChild(fx);
///   fx.Impacto += potencia => ...;           // el golpe llega al objetivo
///   await fx.Ejecutar(origen, destino, ParametrosAtaque.Aleatorio(rng));
/// El nodo se libera solo al terminar (LiberarAlTerminar).
/// Las señales Sacudida y Destello son peticiones para la cámara y la pantalla: el juego decide.
/// </summary>
public abstract partial class EfectoAtaque : Node3D
{
	[Signal] public delegate void ImpactoEventHandler(float potencia);
	[Signal] public delegate void SacudidaEventHandler(float fuerza, float duracion);
	[Signal] public delegate void DestelloEventHandler(float fuerza);
	[Signal] public delegate void TerminadoEventHandler();

	/// <summary>Altura del suelo (para escarcha, quemaduras y cristales).</summary>
	[Export] public float AlturaSuelo = 0f;
	[Export] public bool LiberarAlTerminar = true;
	/// <summary>Radio del objetivo: los ataques que chocan se detienen en su superficie.</summary>
	[Export] public float RadioObjetivo = 0.6f;
	/// <summary>
	/// Radio del cuerpo del lanzador. El origen es su boca; los ataques que cargan el cuerpo
	/// (Impactrueno) suponen su centro a RadioLanzador + 0.15 m detrás del origen.
	/// </summary>
	[Export] public float RadioLanzador = 0.6f;

	[ExportGroup("Vista previa en el editor")]
	[Export] public bool ProbarAlIniciar = false;
	[Export] public Vector3 DestinoPrueba = new(0, 1, -10);
	[Export(PropertyHint.Range, "0.25,3,0.05")] public float Tamano = 1f;
	[Export(PropertyHint.Range, "0.25,3,0.05")] public float Intensidad = 1f;
	[Export(PropertyHint.Range, "0.25,3,0.05")] public float Velocidad = 1f;

	protected ParametrosAtaque P;
	protected readonly RandomNumberGenerator Rng = new();
	private readonly List<GpuParticles3D> _emisores = new();
	private bool _impactado;

	public override void _Ready()
	{
		if (ProbarAlIniciar)
			_ = Ejecutar(GlobalPosition, DestinoPrueba, new ParametrosAtaque(Tamano, Intensidad, Velocidad));
	}

	/// <summary>Reproduce el ataque de origen a destino (coordenadas globales).</summary>
	public async Task Ejecutar(Vector3 origen, Vector3 destino, ParametrosAtaque p)
	{
		P = p;
		Tamano = p.Tamano; Intensidad = p.Intensidad; Velocidad = p.Velocidad;
		Rng.Randomize();
		TopLevel = true;
		GlobalTransform = Transform3D.Identity;
		await Reproducir(origen, destino);
		EmitSignal(SignalName.Terminado);
		if (LiberarAlTerminar && IsInstanceValid(this))
			QueueFree();
	}

	protected abstract Task Reproducir(Vector3 origen, Vector3 destino);

	/// <summary>Avisa del impacto una sola vez.</summary>
	protected void Impactar(float potencia)
	{
		if (_impactado) return;
		_impactado = true;
		EmitSignal(SignalName.Impacto, potencia);
	}

	/// <summary>Un emisor cuyo SpeedScale sigue a la velocidad del ataque.</summary>
	public GpuParticles3D Emisor(Node3D padre, string nombre, int cantidad, float vida,
		ParticleProcessMaterial proceso, Material material, float tamanoQuad = 1f)
	{
		var e = Fx.Particulas(padre, nombre, cantidad, vida, proceso, material, tamanoQuad);
		e.SpeedScale = P.Velocidad;
		_emisores.Add(e);
		return e;
	}

	/// <summary>
	/// Bucle por fotograma en "tiempo del ataque": avanza a delta * Velocidad.
	/// La función recibe el tiempo T y devuelve false para terminar antes.
	/// </summary>
	protected async Task Bucle(float duracion, Func<float, bool> paso)
	{
		float T = 0f;
		while (T < duracion)
		{
			if (!paso(T)) return;
			await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
			T += (float)GetProcessDeltaTime() * P.Velocidad;
		}
		paso(duracion);
	}

	protected async Task Esperar(float segundosAtaque)
	{
		await ToSignal(GetTree().CreateTimer(segundosAtaque / P.Velocidad), SceneTreeTimer.SignalName.Timeout);
	}

	protected static Basis BaseConY(Vector3 y)
	{
		y = y.Normalized();
		var x = y.Cross(Vector3.Up);
		if (x.LengthSquared() < 1e-4f) x = y.Cross(Vector3.Right);
		x = x.Normalized();
		var z = x.Cross(y).Normalized();
		return new Basis(x, y, z);
	}

	public OmniLight3D Luz(Vector3 pos, Color color, float alcance)
	{
		var l = new OmniLight3D
		{
			Position = pos,
			LightColor = color,
			OmniRange = alcance,
			LightEnergy = 0f,
			ShadowEnabled = false,
		};
		AddChild(l);
		return l;
	}
}
