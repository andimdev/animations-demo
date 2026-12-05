using System.Threading.Tasks;
using Godot;

namespace Animaciones.Ataques;

/// <summary>
/// PLANTILLA para ataques nuevos. Todo ataque se cuenta en cinco fases (en "tiempo de ataque",
/// que corre a delta * Velocidad):
///
///   Carga ──► Viaje ──► [impacto] ──► Sostener ──► Disipar ──► (Residuo: humo, cenizas…)
///
/// Cada tipo de ataque usa las fases a su manera (una fase puede durar 0):
///   - Chorro sostenido (Lanzallamas, Rayo Hielo): Viaje = la punta avanza; Sostener = el chorro
///     sigue pegando; Disipar = la cola se despega del lanzador y recorre el camino.
///   - Proyectil (bola, roca, agua): Viaje = el proyectil vuela; Sostener ≈ 0; Disipar = explosión.
///   - Golpe desde el cielo / área (Trueno, lluvia): Carga = se forma la nube o el círculo;
///     Viaje ≈ 0 (o el líder del rayo); Sostener = las descargas; Disipar = el residuo.
///   - Cuerpo a cuerpo / estado (placaje, escudo): Viaje = el lanzador se mueve; casi todo en Sostener.
///
/// Para crear uno: hereda de AtaqueEnFases, construye las capas en Configurar() (usa Capas.*),
/// devuelve los tiempos, y anima en los ganchos. Ver PlantillaAtaque.cs y PLANTILLA.md.
/// </summary>
public abstract partial class AtaqueEnFases : EfectoAtaque
{
	/// <summary>Datos geométricos del lanzamiento, listos para usar en las capas.</summary>
	public struct Contexto
	{
		public Vector3 Origen, Destino, Dir;
		public float Dist;
		/// <summary>Punto donde el ataque toca al objetivo (por defecto su superficie).</summary>
		public Vector3 Choque;
		/// <summary>Distancia de Origen a Choque.</summary>
		public float Alcance;
		/// <summary>Base con +Y apuntando de origen a destino.</summary>
		public Basis Eje;
		public float Suelo;
		public float S, K, V;   // tamaño, intensidad, velocidad
	}

	public struct Fases
	{
		public float Carga, Viaje, Sostener, Disipar, Residuo;
		public float Total => Carga + Viaje + Sostener + Disipar;
	}

	public enum Fase { Carga, Viaje, Sostener, Disipar }

	protected Contexto C;
	protected Fases F;
	/// <summary>Fase en curso (útil en CadaFotograma).</summary>
	protected Fase FaseActual { get; private set; }

	/// <summary>Crea aquí las capas (partículas, mallas, luces) y devuelve la duración de cada fase.</summary>
	protected abstract Fases Configurar();

	/// <summary>t01 = 0..1 dentro de la fase.</summary>
	protected virtual void Cargar(float t01) { }
	protected virtual void Viajar(float t01) { }
	/// <summary>Se llama una vez, al terminar el viaje (también emite la señal Impacto).</summary>
	protected virtual void AlImpactar() { }
	protected virtual void Sostener(float t01) { }
	protected virtual void Disipar(float t01) { }
	/// <summary>Se llama siempre, después del gancho de la fase. T = tiempo de ataque total.</summary>
	protected virtual void CadaFotograma(float T) { }
	/// <summary>Se llama al pasar de una fase a otra (para encender o apagar emisores).</summary>
	protected virtual void AlCambiarFase(Fase nueva) { }

	/// <summary>Dónde toca al objetivo. Por defecto, en su superficie del lado del lanzador.</summary>
	protected virtual Vector3 CalcularChoque(Vector3 origen, Vector3 destino, Vector3 dir, float dist)
		=> origen + dir * Mathf.Max(0.5f, dist - RadioObjetivo * 0.85f);

	protected override async Task Reproducir(Vector3 origen, Vector3 destino)
	{
		var eje = destino - origen;
		float dist = eje.Length();
		var dir = dist > 0.001f ? eje / dist : Vector3.Forward;
		var choque = CalcularChoque(origen, destino, dir, dist);
		C = new Contexto
		{
			Origen = origen, Destino = destino, Dir = dir, Dist = dist,
			Choque = choque, Alcance = origen.DistanceTo(choque),
			Eje = BaseConY(dir), Suelo = AlturaSuelo,
			S = P.Tamano, K = P.Intensidad, V = P.Velocidad,
		};
		F = Configurar();
		bool impacto = false;
		var fase = (Fase)(-1);

		await Bucle(F.Total, T =>
		{
			Fase nueva;
			float t01;
			float t = T;
			if (t < F.Carga) { nueva = Fase.Carga; t01 = t / Mathf.Max(F.Carga, 1e-4f); }
			else if ((t -= F.Carga) < F.Viaje) { nueva = Fase.Viaje; t01 = t / Mathf.Max(F.Viaje, 1e-4f); }
			else if ((t -= F.Viaje) < F.Sostener) { nueva = Fase.Sostener; t01 = t / Mathf.Max(F.Sostener, 1e-4f); }
			else { t -= F.Sostener; nueva = Fase.Disipar; t01 = Fx.Clamp01(t / Mathf.Max(F.Disipar, 1e-4f)); }

			if (nueva != fase)
			{
				// no saltarse fases intermedias si un fotograma largo pasa por encima
				for (var f = fase + 1; f <= nueva; f++)
				{
					if (f >= Fase.Sostener && !impacto)
					{
						impacto = true;
						Impactar(C.S * C.K);
						AlImpactar();
					}
					FaseActual = f;
					AlCambiarFase(f);
				}
				fase = nueva;
			}
			switch (nueva)
			{
				case Fase.Carga: Cargar(t01); break;
				case Fase.Viaje: Viajar(t01); break;
				case Fase.Sostener: Sostener(t01); break;
				default: Disipar(t01); break;
			}
			CadaFotograma(T);
			return true;
		});
		if (!impacto)
		{
			Impactar(C.S * C.K);
			AlImpactar();
		}
		if (F.Residuo > 0f)
			await Esperar(F.Residuo);
	}

	// --- atajos para las capas ----------------------------------------------------------------

	/// <summary>Un nodo vacío colocado en el mundo; +Y local apunta del lanzador al objetivo.</summary>
	protected Node3D Ancla(string nombre, Vector3 posicion, bool orientarAlObjetivo = true)
	{
		var n = new Node3D { Name = nombre };
		AddChild(n);
		n.GlobalTransform = new Transform3D(orientarAlObjetivo ? C.Eje : Basis.Identity, posicion);
		return n;
	}

	protected LuzParpadeante LuzViva(Vector3 pos, Color color, float alcance, float parpadeo = 0.35f, float vaiven = 0f)
	{
		var l = new LuzParpadeante { LightColor = color, OmniRange = alcance, Parpadeo = parpadeo, Vaiven = vaiven };
		AddChild(l);
		l.Colocar(pos);
		return l;
	}
}
