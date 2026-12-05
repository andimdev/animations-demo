using System.Collections.Generic;
using Godot;

namespace Animaciones.Ataques;

/// <summary>Atajos para montar partículas y materiales desde código.</summary>
public static class Fx
{
	public const string RutaShaders = "res://ataques/shaders/";
	private static readonly Dictionary<string, Shader> _shaders = new();

	/// <summary>
	/// Material con un shader. "llama" busca en los compartidos (res://ataques/shaders/);
	/// una ruta completa ("res://ataques/tipos/fuego/lanzallamas/chorro_fuego") carga ese archivo.
	/// </summary>
	public static ShaderMaterial Material(string nombre)
	{
		if (!_shaders.TryGetValue(nombre, out var shader))
		{
			string ruta = nombre.StartsWith("res://") ? nombre : RutaShaders + nombre;
			if (!ruta.EndsWith(".gdshader")) ruta += ".gdshader";
			shader = GD.Load<Shader>(ruta);
			_shaders[nombre] = shader;
		}
		return new ShaderMaterial { Shader = shader };
	}

	public static GradientTexture1D Gradiente(params (float pos, Color color)[] paradas)
	{
		var g = new Gradient();
		var offsets = new float[paradas.Length];
		var colores = new Color[paradas.Length];
		for (int i = 0; i < paradas.Length; i++)
		{
			offsets[i] = paradas[i].pos;
			colores[i] = paradas[i].color;
		}
		g.Offsets = offsets;
		g.Colors = colores;
		return new GradientTexture1D { Gradient = g };
	}

	/// <summary>Curva 0..1 → 0..1 (los valores se escalan con ScaleMin/ScaleMax).</summary>
	public static CurveTexture Curva(params (float x, float y)[] puntos)
	{
		var c = new Curve();
		foreach (var (x, y) in puntos)
			c.AddPoint(new Vector2(x, y));
		return new CurveTexture { Curve = c };
	}

	/// <summary>Un emisor GPUParticles3D con un quad dibujado por un ShaderMaterial.</summary>
	public static GpuParticles3D Particulas(Node3D padre, string nombre, int cantidad, float vida,
		ParticleProcessMaterial proceso, Material material, float tamanoQuad = 1f)
	{
		var quad = new QuadMesh { Size = new Vector2(tamanoQuad, tamanoQuad), Material = material };
		var p = new GpuParticles3D
		{
			Name = nombre,
			Amount = Mathf.Max(1, cantidad),
			Lifetime = Mathf.Max(0.05f, vida),
			ProcessMaterial = proceso,
			DrawPass1 = quad,
			LocalCoords = false,
			Emitting = false,
			VisibilityAabb = new Aabb(new Vector3(-20, -20, -20), new Vector3(40, 40, 40)),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
		};
		padre.AddChild(p);
		return p;
	}

	public static ParticleProcessMaterial Proceso() => new()
	{
		AngleMin = 0f,
		AngleMax = 360f,
		Gravity = Vector3.Zero,
	};

	public static float Suave(float x) => x * x * (3f - 2f * x);
	public static float Clamp01(float x) => Mathf.Clamp(x, 0f, 1f);
}
