using Godot;

namespace Animaciones.Ataques.Volador;

/// <summary>
/// Pieza de los ataques voladores: el aleteo de unas alas invisibles a los lados del lanzador.
/// Cada ala es una línea de partículas que gira alrededor del eje de avance; en cada bajada deja
/// una lámina de rayas de aire empujadas hacia delante y algunas plumas que caen.
/// Llama a Actualizar(t) cada fotograma mientras aletea y a Parar() al terminar.
/// </summary>
public class Aleteo
{
	public float Frecuencia = 2.2f;     // aleteos por segundo
	public float Amplitud = 1.0f;       // radianes de arriba abajo (± la mitad)

	private readonly Node3D[] _pivote = new Node3D[2];
	private readonly GpuParticles3D[] _aire = new GpuParticles3D[2];
	private readonly GpuParticles3D[] _plumas = new GpuParticles3D[2];
	private readonly Basis[] _base = new Basis[2];
	private readonly Vector3 _dir;
	private float _ultimoAngulo;

	/// <param name="centro">Centro del cuerpo del lanzador.</param>
	/// <param name="dir">Hacia dónde empuja el aire (hacia el rival).</param>
	public Aleteo(EfectoAtaque fx, Vector3 centro, Vector3 dir, float radioCuerpo, float s, float k, Color color)
	{
		_dir = new Vector3(dir.X, 0f, dir.Z).Normalized();
		var derecha = _dir.Cross(Vector3.Up).Normalized();
		float envergadura = 1.5f * s;
		for (int i = 0; i < 2; i++)
		{
			var lado = i == 0 ? derecha : -derecha;
			var z = lado.Cross(Vector3.Up).Normalized();      // X = lado, Y = arriba, Z = X × Y
			_base[i] = new Basis(lado, Vector3.Up, z);
			float zSigno = z.Dot(_dir) > 0f ? 1f : -1f;
			_pivote[i] = new Node3D { Name = "Ala" + i };
			fx.AddChild(_pivote[i]);
			_pivote[i].GlobalTransform = new Transform3D(_base[i], centro + lado * radioCuerpo * 0.7f + Vector3.Up * 0.25f);
			var ala = new Node3D { Position = new Vector3(envergadura * 0.5f + 0.1f, 0f, 0f) };
			_pivote[i].AddChild(ala);

			// rayas de aire: empujadas hacia delante y "abajo" del ala (perpendicular a su superficie)
			var pm = Capas.Caja(new Vector3(envergadura * 0.5f, 0.03f, 0.12f), new Vector3(0f, -0.45f, zSigno), 20f, 4f, 7f);
			pm.DampingMin = 5f; pm.DampingMax = 8f;
			pm.ScaleMin = 0.7f; pm.ScaleMax = 1.3f;
			pm.SetParticleFlag(ParticleProcessMaterial.ParticleFlags.AlignYToVelocity, true);
			pm.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.15f, new Color(1, 1, 1, 0.9f)), (1f, new Color(1, 1, 1, 0)));
			_aire[i] = fx.Emisor(ala, "Aire", (int)(140 * k * s), 0.45f, pm, Capas.Brillo(color, 1.8f * k, alinear: true, estirar: 7f, nucleo: 0.25f), 0.07f * s);
			_aire[i].FixedFps = 0;

			// plumas: pocas, caen despacio dando vueltas
			var pp = Capas.Caja(new Vector3(envergadura * 0.5f, 0.03f, 0.1f), new Vector3(0f, -0.2f, zSigno), 40f, 1f, 2.5f);
			pp.Gravity = new Vector3(0, -1.2f, 0);
			pp.DampingMin = 1.5f; pp.DampingMax = 2.5f;
			pp.TurbulenceEnabled = true;
			pp.TurbulenceNoiseStrength = 2f;
			pp.TurbulenceInfluenceMin = 0.15f; pp.TurbulenceInfluenceMax = 0.3f;
			pp.ScaleMin = 0.6f; pp.ScaleMax = 1f;
			pp.ColorRamp = Fx.Gradiente((0f, new Color(1, 1, 1, 0)), (0.1f, new Color(1, 1, 1, 1)), (0.7f, new Color(1, 1, 1, 0.8f)), (1f, new Color(1, 1, 1, 0)));
			_plumas[i] = fx.Emisor(ala, "Plumas", (int)(10 * k), 1.6f, pp, Capas.Brillo(color, 1.6f * k, centelleo: 0.3f, nucleo: 0.5f), 0.07f * s);
			_plumas[i].FixedFps = 0;
		}
	}

	/// <summary>t: segundos de aleteo (tiempo del ataque).</summary>
	public void Actualizar(float t)
	{
		float ang = Mathf.Sin(t * Frecuencia * Mathf.Tau) * Amplitud * 0.5f + 0.15f;
		bool baja = ang < _ultimoAngulo;
		_ultimoAngulo = ang;
		for (int i = 0; i < 2; i++)
		{
			// el eje del giro es el avance; el signo hace que la punta suba con ang > 0 en ambos lados
			var eje = _base[i].Z;
			float signo = _base[i].X.Cross(Vector3.Up).Dot(eje) > 0f ? -1f : 1f;
			var b = new Basis(eje, -signo * ang) * _base[i];
			_pivote[i].GlobalTransform = new Transform3D(b, _pivote[i].GlobalPosition);
			_aire[i].Emitting = baja;
			_plumas[i].Emitting = baja;
		}
	}

	public void Parar()
	{
		for (int i = 0; i < 2; i++) { _aire[i].Emitting = false; _plumas[i].Emitting = false; }
	}
}
