# Plantilla para crear ataques

Todo ataque nuevo hereda de `AtaqueEnFases` (en `ataques/nucleo/`) y se arma con piezas
de `Capas` (en `ataques/piezas/`). El ejemplo más corto para copiar es `ataques/plantilla/`.
Ejemplos completos, en `ataques/tipos/`: `fuego/lanzallamas` (chorro), `hielo/rayo_hielo` (carga y rayo)
y `electrico/trueno` (desde el cielo, con eventos al azar).

## 0. Dónde va y cómo se registra

1. Copia `ataques/plantilla/` a `ataques/tipos/<tipo>/<ataque>/`, por ejemplo
   `ataques/tipos/agua/hidrobomba/`. Renombra el `.cs`, el `.tscn` y la clase (`Hidrobomba`), y en el
   `.tscn` corrige la ruta del script.
2. Cambia el namespace a `Animaciones.Ataques.<Tipo>` (`Animaciones.Ataques.Agua`).
3. Regístralo encima de la clase. Con esto aparece en el `Catalogo` y en la demo; no hay que tocar
   ninguna lista:
   ```csharp
   [Ataque("hidrobomba", TipoElemental.Agua, Nombre = "Hidrobomba")]
   ```
   Añade `Apunta = PuntoObjetivo.Cima` si cae del cielo, o `PuntoObjetivo.Suelo` si sale del suelo.
4. Los shaders propios van en la carpeta del ataque y se cargan con su ruta:
   `const string Ruta = "res://ataques/tipos/agua/hidrobomba/";` y `Fx.Material(Ruta + "chorro_agua")`.
   Si un shader o una pieza la van a usar varios ataques del mismo tipo, muévelos a `tipos/<tipo>/comun/`.
   Si los puede usar cualquier tipo, a `ataques/shaders/` o `ataques/piezas/`; ahí se cargan solo
   con el nombre: `Fx.Material("humo")`.

## 1. Las cinco fases

```
Carga ──► Viaje ──► [impacto] ──► Sostener ──► Disipar ──► Residuo
```

Todo corre en "tiempo de ataque", que avanza más rápido cuanto mayor es la **Velocidad**.
Una fase puede durar 0. Al terminar el Viaje, la plantilla emite la señal `Impacto` (el juego
aplica el daño ahí) y llama a `AlImpactar()`.

| Tipo de ataque | Carga | Viaje | Sostener | Disipar | Residuo |
|---|---|---|---|---|---|
| Chorro sostenido (Lanzallamas, Hidrobomba) | encendido | la punta avanza | el chorro pega | la cola recorre el camino | humo, vapor |
| Rayo (Rayo Hielo, Rayo Solar) | orbe y motas | la punta avanza muy rápido | el rayo pega | se apaga o se congela | esquirlas, niebla |
| Proyectil (Bola Sombra, Pistola Agua) | se forma | vuela con estela | 0 | estallido | chispas, humo |
| Desde el cielo o área (Trueno, Granizo) | nube o círculo | líder, o 0 | descargas o caída | lo que queda | humo, charcos |
| Contacto o estado (Placaje, Protección) | preparación | el lanzador avanza | el golpe o el escudo | vuelta | 0 |

## 2. Qué escribir

```csharp
[Ataque("mi_ataque", TipoElemental.Fuego, Nombre = "Mi Ataque")]
public partial class MiAtaque : AtaqueEnFases
{
    protected override Fases Configurar()
    {
        // C trae todo: C.Origen, C.Destino, C.Choque (la superficie del objetivo), C.Dir,
        // C.Alcance, C.Eje (base con +Y hacia el objetivo), C.Suelo, C.S, C.K, C.V
        // Aquí se crean las capas (ver punto 3).
        return new Fases { Carga = 0.3f, Viaje = C.Alcance / 12f, Sostener = 0.5f, Disipar = 0.4f, Residuo = 1f };
    }
    protected override void AlCambiarFase(Fase f) { /* encender y apagar emisores */ }
    protected override void Cargar(float t01) { }
    protected override void Viajar(float t01) { }
    protected override void AlImpactar() { /* ráfagas del golpe */ }
    protected override void Sostener(float t01) { }
    protected override void Disipar(float t01) { }
    protected override void CadaFotograma(float T) { /* lo que dura varias fases */ }
}
```

Sin olvidar el `[Ataque(...)]` encima de la clase (punto 0).

## 3. Capas disponibles

| Pieza | Para qué |
|---|---|
| `Capas.Llama(energía, Tnace, Tmuere, morir, desgarro)` | fuego por temperatura (cuerpo negro), aditivo |
| `Capas.Humo(claro, oscuro, opacidad, brasa)` | humo, vapor, niebla, polvo (mezcla normal) |
| `Capas.Brillo(color, energía, alinear, estirar, centelleo)` | chispas, brasas, motas, destellos de hielo |
| `Capas.Distorsion(fuerza)` | calor u onda de choque. **Pon `SortingOffset = -100` al emisor.** |
| `Capas.Cono / Esfera / Caja` | formas de emisión (+Y local = hacia el objetivo si usas `Ancla`) |
| `Capas.Rafaga(emisor)` | una sola explosión de partículas |
| `Capas.Rebotar(proceso)` + `Capas.ColisionSuelo(...)` | partículas que rebotan en el suelo |
| `Capas.MarcaSuelo(...)` | escarcha (modo 0) o quemadura (modo 1) en el suelo |
| `Emisor(...)` | crea el GPUParticles3D, con su velocidad ligada a la Velocidad del ataque |
| `Ancla(nombre, pos)` | un nodo colocado y orientado hacia el objetivo |
| `LuzViva(pos, color, alcance, parpadeo, vaivén)` | luz con parpadeo por ruido; solo fijas `.Energia` |
| `new RayoElectrico(...)` | un rayo eléctrico completo (núcleo y halo); fijas `.Estado(...)` en cada fotograma |
| `tipos/<tipo>/comun/` | piezas de un tipo: `electrico/comun` (`RayoElectrico`), `hielo/comun` (`cristal_hielo`) |
| Shaders de cada ataque (`chorro_fuego`, `rayo_hielo`, `nube`) | en la carpeta de su ataque, para reutilizar o copiar |

## 4. Reglas que dan el acabado

1. **Varias capas de dentro hacia fuera**: núcleo caliente, cuerpo, detalle (lenguas, chispas),
   medio (humo, niebla, distorsión), luz y suelo. Una sola capa siempre se ve plana.
2. **Lo continuo con mallas y shader, el detalle con partículas.** Si algo debe llegar entero al
   objetivo (un chorro o un rayo), haz el cuerpo con una malla y deja las partículas para el detalle.
   Las partículas solas se cortan donde mueren.
3. **Que las partículas vivan lo que dura su viaje**: `vida = distancia / velocidad`.
4. **Tamaño, Intensidad y Velocidad**: el tamaño escala radios y escalas, la intensidad la energía
   y las cantidades, y la velocidad ya la aplica la plantilla al tiempo y a las partículas.
5. **Con brillo HDR**, la energía entre 0.1 y 0.5 en `Capas.Llama` ya brilla con el glow del entorno.
   Si todo se ve blanco, baja la energía antes que las cantidades.
6. **El golpe debe tocar el objetivo**: usa `C.Choque`, no `C.Destino` (pon `RadioObjetivo`).
7. **Luces con ruido, nunca con un seno.** `LuzViva` ya lo hace.
8. **Y por último, cosas que el juego decide**: `Sacudida` para la cámara y `Destello` para la
   pantalla. Pide como mucho tres destellos por ataque.

## 5. Texturas (opcional)

Todo está hecho con ruido procedural dentro de Godot, así que no necesitas texturas. Si más
adelante quieres flipbooks de humo o fuego, estas fuentes son gratuitas. Revisa la licencia de
cada archivo:

- Kenney, "Smoke Particles" y "Particle Pack": https://kenney.nl/assets/smoke-particles y
  https://kenney.nl/assets/particle-pack. Son CC0; también están en la Asset Library de Godot.
- OpenGameArt, filtrando por licencia CC0: https://opengameart.org (por ejemplo "smoke particle assets").

Una textura de ruido no hace falta descargarla. En Godot se crea un `NoiseTexture2D` con
`FastNoiseLite` y "Seamless" activado.
