using Godot;

namespace Animaciones.Ataques.Electrico;

/// <summary>
/// Pieza reutilizable: un rayo eléctrico (núcleo + halo) cuya forma entera se calcula en
/// rayo_electrico.gdshader. Sirve para descargas del cielo, arcos que reptan por el suelo,
/// cadenas entre objetivos… El efecto fija extremos, semillas y, cada fotograma, Energia/Ancho.
/// </summary>
public class RayoElectrico
{
	const string Ruta = "res://ataques/tipos/electrico/comun/";
	private static ArrayMesh _malla;
	public readonly MeshInstance3D Nucleo, Halo;
	public readonly ShaderMaterial MatNucleo, MatHalo;

	public RayoElectrico(Node3D padre, string nombre, Vector3 a, Vector3 b, int semilla, int semillaRamas,
		int ramas = 8, int subramas = 12, float irregularidad = 0.085f)
	{
		_malla ??= CrearMalla();
		MatNucleo = Fx.Material(Ruta + "rayo_electrico");
		MatHalo = Fx.Material(Ruta + "rayo_electrico");
		MatHalo.SetShaderParameter("halo", 1f);
		Nucleo = new MeshInstance3D { Name = nombre, Mesh = _malla, MaterialOverride = MatNucleo, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
		Halo = new MeshInstance3D { Name = nombre + "Halo", Mesh = _malla, MaterialOverride = MatHalo, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
		padre.AddChild(Nucleo);
		padre.AddChild(Halo);
		Nucleo.GlobalTransform = Transform3D.Identity;
		Halo.GlobalTransform = Transform3D.Identity;
		Ambos("punto_a", a);
		Ambos("punto_b", b);
		Ambos("semilla", semilla);
		Ambos("semilla_ramas", semillaRamas);
		Ambos("ramas", ramas);
		Ambos("subramas", subramas);
		Ambos("irregularidad", irregularidad);
		Ambos("revelado", 0f);
	}

	public void Ambos(string p, Variant v)
	{
		MatNucleo.SetShaderParameter(p, v);
		MatHalo.SetShaderParameter(p, v);
	}

	public bool Visible
	{
		get => Nucleo.Visible;
		set { Nucleo.Visible = value; Halo.Visible = value; }
	}

	/// <summary>Fija el aspecto de un fotograma. anchoHalo en metros.</summary>
	public void Estado(float energia, float ancho, float anchoHalo, Color color, Color colorHalo, float halo = 0.35f)
	{
		MatNucleo.SetShaderParameter("energia", energia);
		MatHalo.SetShaderParameter("energia", energia * halo);
		MatNucleo.SetShaderParameter("ancho", ancho);
		MatHalo.SetShaderParameter("ancho", anchoHalo);
		MatNucleo.SetShaderParameter("color", color);
		MatHalo.SetShaderParameter("color", colorHalo);
		Visible = energia > 0.02f;
	}

	/// <summary>Tiras (t, lado, hebra): hebra 0 con 128 segmentos, 1..8 con 32, 9..20 con 12.</summary>
	private static ArrayMesh CrearMalla()
	{
		var verts = new System.Collections.Generic.List<Vector3>();
		var idx = new System.Collections.Generic.List<int>();
		void Hebra(int id, int segs)
		{
			int b = verts.Count;
			for (int i = 0; i <= segs; i++)
			{
				float t = i / (float)segs;
				verts.Add(new Vector3(t, -1f, id));
				verts.Add(new Vector3(t, 1f, id));
			}
			for (int i = 0; i < segs; i++)
			{
				int a = b + i * 2;
				idx.Add(a); idx.Add(a + 1); idx.Add(a + 2);
				idx.Add(a + 1); idx.Add(a + 3); idx.Add(a + 2);
			}
		}
		Hebra(0, 128);
		for (int h = 1; h <= 8; h++) Hebra(h, 32);
		for (int h = 9; h <= 20; h++) Hebra(h, 12);
		var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Mesh.ArrayType.Max);
		arrays[(int)Mesh.ArrayType.Vertex] = verts.ToArray();
		arrays[(int)Mesh.ArrayType.Index] = idx.ToArray();
		var mesh = new ArrayMesh();
		mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
		mesh.CustomAabb = new Aabb(new Vector3(-60, -60, -60), new Vector3(120, 120, 120));
		return mesh;
	}
}
