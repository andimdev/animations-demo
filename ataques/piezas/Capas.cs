using Godot;

namespace Animaciones.Ataques;

/// <summary>
/// Capas reutilizables para montar ataques: materiales de partícula con ajustes de partida,
/// formas de emisión típicas, marcas en el suelo y colisión con el suelo.
/// Cada ataque las combina y les da sus propios matices (colores, tiempos, cantidades).
/// </summary>
public static class Capas
{
	// --- materiales ---------------------------------------------------------------------------

	/// <summary>Llama de cuerpo negro (aditiva). T en Kelvin; morir = fracción de vida en que se apaga.</summary>
	public static ShaderMaterial Llama(float energia, float tNace = 3000f, float tMuere = 1100f, float morir = 0.55f, float desgarro = 0.9f)
	{
		var m = Fx.Material("llama");
		m.SetShaderParameter("energia", energia);
		m.SetShaderParameter("temp_nacimiento", tNace);
		m.SetShaderParameter("temp_muerte", tMuere);
		m.SetShaderParameter("empieza_a_morir", morir);
		m.SetShaderParameter("desgarro", desgarro);
		return m;
	}

	/// <summary>Humo, vapor o niebla (mezcla normal). brasa = brillo cálido por debajo al nacer.</summary>
	public static ShaderMaterial Humo(Color claro, Color oscuro, float opacidad, float brasa = 0f)
	{
		var m = Fx.Material("humo");
		m.SetShaderParameter("color_claro", claro);
		m.SetShaderParameter("color_oscuro", oscuro);
		m.SetShaderParameter("opacidad", opacidad);
		m.SetShaderParameter("brasa", brasa);
		return m;
	}

	/// <summary>Punto de luz: chispa (alinear), brasa, destello de hielo (centelleo), mota.</summary>
	public static ShaderMaterial Brillo(Color color, float energia, bool alinear = false, float estirar = 3f, float centelleo = 0f, float nucleo = 0.35f)
	{
		var m = Fx.Material("brillo");
		m.SetShaderParameter("color", color);
		m.SetShaderParameter("energia", energia);
		m.SetShaderParameter("alinear", alinear ? 1f : 0f);
		m.SetShaderParameter("estirar", estirar);
		m.SetShaderParameter("centelleo", centelleo);
		m.SetShaderParameter("nucleo", nucleo);
		return m;
	}

	/// <summary>
	/// Distorsión por calor o por onda de choque. Al emisor que la use ponle SortingOffset muy negativo
	/// (p. ej. -100): lee una copia de la pantalla y, si se dibuja después del fuego, lo borra.
	/// </summary>
	public static ShaderMaterial Distorsion(float fuerza)
	{
		var m = Fx.Material("calor");
		m.SetShaderParameter("fuerza", fuerza);
		return m;
	}

	// --- formas de emisión --------------------------------------------------------------------

	/// <summary>Cono hacia +Y local del emisor.</summary>
	public static ParticleProcessMaterial Cono(float radio, float aperturaGrados, float velMin, float velMax)
	{
		var pm = Fx.Proceso();
		pm.EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere;
		pm.EmissionSphereRadius = radio;
		pm.Direction = Vector3.Up;
		pm.Spread = aperturaGrados;
		pm.InitialVelocityMin = velMin;
		pm.InitialVelocityMax = velMax;
		return pm;
	}

	public static ParticleProcessMaterial Esfera(float radio, float velMin = 0f, float velMax = 0f, bool superficie = false)
	{
		var pm = Fx.Proceso();
		pm.EmissionShape = superficie ? ParticleProcessMaterial.EmissionShapeEnum.SphereSurface : ParticleProcessMaterial.EmissionShapeEnum.Sphere;
		pm.EmissionSphereRadius = radio;
		pm.Direction = Vector3.Up;
		pm.Spread = 180f;
		pm.InitialVelocityMin = velMin;
		pm.InitialVelocityMax = velMax;
		return pm;
	}

	/// <summary>Caja (en ejes locales del emisor): a lo largo de un rayo, una franja del suelo…</summary>
	public static ParticleProcessMaterial Caja(Vector3 semiejes, Vector3 dir, float apertura = 180f, float velMin = 0f, float velMax = 0f)
	{
		var pm = Fx.Proceso();
		pm.EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box;
		pm.EmissionBoxExtents = semiejes;
		pm.Direction = dir;
		pm.Spread = apertura;
		pm.InitialVelocityMin = velMin;
		pm.InitialVelocityMax = velMax;
		return pm;
	}

	/// <summary>Vuelve un emisor una ráfaga única (explosión, esquirlas).</summary>
	public static GpuParticles3D Rafaga(GpuParticles3D e, float explosividad = 0.95f)
	{
		e.OneShot = true;
		e.Explosiveness = explosividad;
		return e;
	}

	/// <summary>Hace que las partículas reboten en el suelo (necesita ColisionSuelo en la escena).</summary>
	public static ParticleProcessMaterial Rebotar(ParticleProcessMaterial pm, float rebote = 0.35f, float friccion = 0.4f)
	{
		pm.CollisionMode = ParticleProcessMaterial.CollisionModeEnum.Rigid;
		pm.CollisionBounce = rebote;
		pm.CollisionFriction = friccion;
		pm.CollisionUseScale = true;
		return pm;
	}

	/// <summary>Suelo invisible para partículas que rebotan. Se crea dentro del efecto.</summary>
	public static GpuParticlesCollisionBox3D ColisionSuelo(Node3D efecto, float alturaSuelo, Vector3 centro, float tamano = 30f)
	{
		var c = new GpuParticlesCollisionBox3D { Name = "SueloParticulas", Size = new Vector3(tamano, 1f, tamano) };
		efecto.AddChild(c);
		c.GlobalPosition = new Vector3(centro.X, alturaSuelo - 0.5f, centro.Z);
		return c;
	}

	// --- suelo --------------------------------------------------------------------------------

	/// <summary>
	/// Marca en el suelo (escarcha = modo 0, quemadura = modo 1). Su largo (Z local) sigue dirSuelo.
	/// Anima "frente" (0..1), "opacidad" y "energia" desde el efecto.
	/// </summary>
	public static ShaderMaterial MarcaSuelo(Node3D efecto, Vector3 pos, Vector2 tamano, Vector3 dirSuelo, int modo,
		Color baseColor, Color vena, Color brillo, float semilla)
	{
		var m = Fx.Material("marca_suelo");
		m.SetShaderParameter("modo", modo);
		m.SetShaderParameter("frente", 0f);
		m.SetShaderParameter("semilla", semilla);
		m.SetShaderParameter("color_base", baseColor);
		m.SetShaderParameter("color_vena", vena);
		m.SetShaderParameter("color_brillo", brillo);
		var mi = new MeshInstance3D
		{
			Mesh = new PlaneMesh { Size = tamano },
			MaterialOverride = m,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
		};
		efecto.AddChild(mi);
		var z = dirSuelo.LengthSquared() > 0.01f ? dirSuelo.Normalized() : Vector3.Forward;
		var x = Vector3.Up.Cross(z).Normalized();
		mi.GlobalTransform = new Transform3D(new Basis(x, Vector3.Up, z), pos);
		return m;
	}
}
