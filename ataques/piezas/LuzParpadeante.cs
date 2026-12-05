using Godot;

namespace Animaciones.Ataques;

/// <summary>
/// OmniLight3D que parpadea sola con ruido (no con un seno): para fuego, rayos, cristales...
/// El efecto solo fija Energia (la intensidad media) y la luz se encarga del temblor.
/// </summary>
public partial class LuzParpadeante : OmniLight3D
{
	/// <summary>Energía media; 0 la apaga.</summary>
	public float Energia;
	/// <summary>0 luz quieta, 1 parpadeo total.</summary>
	public float Parpadeo = 0.35f;
	/// <summary>Velocidad del temblor (ciclos aprox. por segundo).</summary>
	public float Frecuencia = 9f;
	/// <summary>Cuánto se mueve la luz alrededor de su posición (m), para que las sombras bailen.</summary>
	public float Vaiven = 0f;

	private readonly FastNoiseLite _ruido = new() { NoiseType = FastNoiseLite.NoiseTypeEnum.Simplex, Frequency = 1f };
	private float _t;
	private Vector3 _base;
	private bool _baseFijada;

	public override void _Ready()
	{
		_ruido.Seed = (int)GD.Randi();
		ShadowEnabled = false;
	}

	public void Colocar(Vector3 posicionGlobal)
	{
		GlobalPosition = posicionGlobal;
		_base = posicionGlobal;
		_baseFijada = true;
	}

	public override void _Process(double delta)
	{
		_t += (float)delta * Frecuencia;
		float n = _ruido.GetNoise1D(_t) * 0.5f + 0.5f;            // 0..1
		float n2 = _ruido.GetNoise1D(_t * 2.7f + 100f) * 0.5f + 0.5f;
		LightEnergy = Mathf.Max(0f, Energia * (1f - Parpadeo + Parpadeo * (0.65f * n + 0.35f * n2) * 1.3f));
		if (Vaiven > 0f && _baseFijada)
		{
			GlobalPosition = _base + new Vector3(
				_ruido.GetNoise1D(_t * 0.7f + 30f),
				_ruido.GetNoise1D(_t * 0.7f + 60f),
				_ruido.GetNoise1D(_t * 0.7f + 90f)) * Vaiven;
		}
	}
}
