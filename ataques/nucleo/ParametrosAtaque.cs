using Godot;

namespace Animaciones.Ataques;

/// <summary>
/// Variante de un ataque. 1 es el tamaño, la intensidad y la velocidad "normales"; 2 es el doble.
/// Tamaño: radio, anchura y cantidad de piezas. Intensidad: brillo, densidad de partículas, luz,
/// número de ramas y descargas. Velocidad: toda la animación corre más rápido (y dura menos).
/// </summary>
public struct ParametrosAtaque
{
	public float Tamano;
	public float Intensidad;
	public float Velocidad;

	public ParametrosAtaque(float tamano, float intensidad, float velocidad)
	{
		Tamano = tamano;
		Intensidad = intensidad;
		Velocidad = velocidad;
	}

	public static ParametrosAtaque Normal => new(1f, 1f, 1f);

	/// <summary>Valores al azar entre min y max (por defecto 1..2), cada uno por separado.</summary>
	public static ParametrosAtaque Aleatorio(RandomNumberGenerator rng, float min = 1f, float max = 2f)
		=> new(rng.RandfRange(min, max), rng.RandfRange(min, max), rng.RandfRange(min, max));

	public override string ToString()
		=> $"Tamaño {Tamano:0.00}  ·  Intensidad {Intensidad:0.00}  ·  Velocidad {Velocidad:0.00}";
}
