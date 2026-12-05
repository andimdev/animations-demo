using Godot;

namespace Animaciones.Ataques;

/// <summary>
/// Los 18 tipos elementales. Cada ataque declara el suyo con [Ataque(...)] y vive en
/// res://ataques/tipos/&lt;tipo&gt;/&lt;ataque&gt;/ (la carpeta usa el nombre en minúsculas y sin tildes).
/// </summary>
public enum TipoElemental
{
	Normal,
	Fuego,
	Agua,
	Planta,
	Electrico,
	Hielo,
	Lucha,
	Veneno,
	Tierra,
	Volador,
	Psiquico,
	Bicho,
	Roca,
	Fantasma,
	Dragon,
	Siniestro,
	Acero,
	Hada,
}

public static class Tipos
{
	/// <summary>Nombre para mostrar, con tildes.</summary>
	public static string Nombre(this TipoElemental t) => t switch
	{
		TipoElemental.Electrico => "Eléctrico",
		TipoElemental.Psiquico => "Psíquico",
		TipoElemental.Dragon => "Dragón",
		_ => t.ToString(),
	};

	/// <summary>Carpeta del tipo: res://ataques/tipos/&lt;carpeta&gt;/.</summary>
	public static string Carpeta(this TipoElemental t) => "res://ataques/tipos/" + t.ToString().ToLowerInvariant() + "/";

	/// <summary>Color representativo del tipo (para golpes, interfaz, luces de apoyo).</summary>
	public static Color Color(this TipoElemental t) => t switch
	{
		TipoElemental.Normal => new Color(0.85f, 0.83f, 0.75f),
		TipoElemental.Fuego => new Color(1f, 0.45f, 0.1f),
		TipoElemental.Agua => new Color(0.3f, 0.55f, 1f),
		TipoElemental.Planta => new Color(0.4f, 0.85f, 0.3f),
		TipoElemental.Electrico => new Color(1f, 0.95f, 0.5f),
		TipoElemental.Hielo => new Color(0.5f, 0.85f, 1f),
		TipoElemental.Lucha => new Color(0.85f, 0.3f, 0.2f),
		TipoElemental.Veneno => new Color(0.7f, 0.3f, 0.85f),
		TipoElemental.Tierra => new Color(0.85f, 0.7f, 0.4f),
		TipoElemental.Volador => new Color(0.65f, 0.7f, 1f),
		TipoElemental.Psiquico => new Color(1f, 0.35f, 0.6f),
		TipoElemental.Bicho => new Color(0.65f, 0.75f, 0.15f),
		TipoElemental.Roca => new Color(0.75f, 0.65f, 0.35f),
		TipoElemental.Fantasma => new Color(0.45f, 0.35f, 0.7f),
		TipoElemental.Dragon => new Color(0.45f, 0.3f, 1f),
		TipoElemental.Siniestro => new Color(0.4f, 0.32f, 0.28f),
		TipoElemental.Acero => new Color(0.72f, 0.75f, 0.85f),
		TipoElemental.Hada => new Color(1f, 0.6f, 0.85f),
		_ => Colors.White,
	};
}
