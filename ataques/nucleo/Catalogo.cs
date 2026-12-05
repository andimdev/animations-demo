using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;

namespace Animaciones.Ataques;

/// <summary>A qué punto del objetivo apunta el ataque.</summary>
public enum PuntoObjetivo
{
	/// <summary>Centro del cuerpo (rayos, chorros, proyectiles).</summary>
	Centro,
	/// <summary>Parte de arriba (lo que cae del cielo).</summary>
	Cima,
	/// <summary>Suelo bajo el objetivo (temblores, raíces, trampas).</summary>
	Suelo,
}

/// <summary>
/// Registra un ataque en el catálogo. Basta con ponerlo sobre la clase; no hay que tocar
/// ninguna lista central:
///   [Ataque("lanzallamas", TipoElemental.Fuego, Nombre = "Lanzallamas")]
///   public partial class Lanzallamas : AtaqueEnFases { ... }
/// El id es único, en minúsculas y con guiones bajos (es el que guardará el juego).
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class AtaqueAttribute : Attribute
{
	public string Id { get; }
	public TipoElemental Tipo { get; }
	/// <summary>Nombre para mostrar. Si falta, se usa el nombre de la clase.</summary>
	public string Nombre { get; set; }
	public PuntoObjetivo Apunta { get; set; } = PuntoObjetivo.Centro;

	public AtaqueAttribute(string id, TipoElemental tipo)
	{
		Id = id;
		Tipo = tipo;
	}
}

/// <summary>Ficha de un ataque del catálogo.</summary>
public sealed class InfoAtaque
{
	public string Id { get; init; }
	public string Nombre { get; init; }
	public TipoElemental Tipo { get; init; }
	public PuntoObjetivo Apunta { get; init; }
	public Type Clase { get; init; }

	/// <summary>Color del golpe en el objetivo (el del tipo).</summary>
	public Color Color => Tipo.Color();

	public EfectoAtaque Crear()
	{
		var fx = (EfectoAtaque)Activator.CreateInstance(Clase);
		fx.Name = Clase.Name;
		return fx;
	}

	public override string ToString() => $"{Nombre} ({Tipo.Nombre()})";
}

/// <summary>
/// Catálogo de todos los ataques del juego, construido solo a partir de las clases marcadas con
/// [Ataque]. Uso:
///   var fx = Catalogo.Crear("trueno");
///   foreach (var info in Catalogo.DelTipo(TipoElemental.Fuego)) ...
/// </summary>
public static class Catalogo
{
	private static Dictionary<string, InfoAtaque> _porId;
	private static List<InfoAtaque> _todos;

	private static void Cargar()
	{
		if (_porId != null) return;
		_porId = new Dictionary<string, InfoAtaque>();
		foreach (var clase in typeof(EfectoAtaque).Assembly.GetTypes())
		{
			if (clase.IsAbstract || !typeof(EfectoAtaque).IsAssignableFrom(clase)) continue;
			var a = clase.GetCustomAttribute<AtaqueAttribute>();
			if (a == null) continue;
			if (_porId.TryGetValue(a.Id, out var previo))
			{
				GD.PushError($"Catalogo: el id '{a.Id}' está repetido en {previo.Clase.Name} y {clase.Name}.");
				continue;
			}
			_porId[a.Id] = new InfoAtaque
			{
				Id = a.Id,
				Nombre = string.IsNullOrEmpty(a.Nombre) ? clase.Name : a.Nombre,
				Tipo = a.Tipo,
				Apunta = a.Apunta,
				Clase = clase,
			};
		}
		_todos = _porId.Values.OrderBy(i => i.Tipo).ThenBy(i => i.Nombre, StringComparer.CurrentCulture).ToList();
	}

	/// <summary>Todos los ataques, ordenados por tipo y nombre.</summary>
	public static IReadOnlyList<InfoAtaque> Todos { get { Cargar(); return _todos; } }

	public static IEnumerable<InfoAtaque> DelTipo(TipoElemental tipo) => Todos.Where(i => i.Tipo == tipo);

	public static bool Existe(string id) { Cargar(); return _porId.ContainsKey(id); }

	public static InfoAtaque Info(string id)
	{
		Cargar();
		if (_porId.TryGetValue(id, out var i)) return i;
		throw new KeyNotFoundException($"No hay ningún ataque con id '{id}'.");
	}

	/// <summary>Ficha del ataque al que pertenece este efecto (null si la clase no está registrada).</summary>
	public static InfoAtaque Info(EfectoAtaque fx)
	{
		var a = fx.GetType().GetCustomAttribute<AtaqueAttribute>();
		return a != null && Existe(a.Id) ? _porId[a.Id] : null;
	}

	public static EfectoAtaque Crear(string id) => Info(id).Crear();
}
