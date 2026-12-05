# Ataques para Godot 4.7 (C#), organizados por tipo

Piloto de efectos de combate nativos de Godot (GPUParticles3D + shaders en Godot Shading Language),
sin simulación de fluidos, pensados para un fan game por turnos. Incluye una batalla de prueba.

## Abrir y probar

1. Abre Godot 4.7 (versión **.NET / C#**) y carga esta carpeta (`project.godot`).
2. Pulsa **Build** (el martillo, arriba a la derecha) o directamente **F5**: compila y abre `demo/batalla.tscn`.
3. En la batalla:
   - Los botones salen solos del catálogo, agrupados por tipo. Ahora: **1** Ascuas y **2** Lanzallamas
     (Fuego), **3** Impactrueno y **4** Trueno (Eléctrico), **5** Rayo Hielo (Hielo) y **6** Tornado
     (Volador). Las teclas 1..9 siguen el orden de los botones.
   - Cada ataque sortea **tamaño, intensidad y velocidad entre 1 y 2** (se muestran arriba).
   - **Rival CPU** (activado por defecto): el cilindro elige solo. Desactívalo para controlar a los dos.
   - **C** hace que el próximo Trueno sea crítico (fuerza el segundo y el tercer trueno) para verlo.
   - **R** reinicia al terminar.

Requiere el SDK de .NET 8 instalado (el mismo que usa Godot .NET).

## Usarlo en tu juego

Copia la carpeta `ataques/` a tu proyecto, en `res://ataques/`. Desde C#:

```csharp
using Animaciones.Ataques;

var fx = Catalogo.Crear("trueno");           // por id; o instancia res://ataques/tipos/electrico/trueno/Trueno.tscn
AddChild(fx);
fx.AlturaSuelo = 0f;                          // altura del suelo para escarcha, quemaduras y cristales
fx.Impacto += potencia => objetivo.RecibirDanio(...);   // el golpe llega
fx.Sacudida += (fuerza, duracion) => camara.Sacudir(fuerza, duracion);
fx.Destello += fuerza => pantalla.Destellar(fuerza);     // Trueno: máx. 3 destellos
await fx.Ejecutar(origen, destino, new ParametrosAtaque(tamano, intensidad, velocidad));
// el nodo se libera solo al terminar
```

- `origen`: boca del atacante (para Trueno no se usa: cae del cielo sobre `destino`).
- `destino`: el punto que pide `Catalogo.Info(id).Apunta` (`Centro`, `Cima` o `Suelo` del objetivo).
- `ParametrosAtaque.Aleatorio(rng, 1, 2)` da una variante al azar.
- Para previsualizar un efecto en el editor, abre su escena, marca **Probar Al Iniciar** y ejecútala (F6).

### Catálogo y tipos

Cada ataque se registra solo con un atributo encima de su clase; no hay ninguna lista central que tocar:

```csharp
[Ataque("trueno", TipoElemental.Electrico, Nombre = "Trueno", Apunta = PuntoObjetivo.Cima)]
public partial class Trueno : AtaqueEnFases { ... }
```

- `Catalogo.Todos`: todos los ataques, ordenados por tipo y nombre.
- `Catalogo.DelTipo(TipoElemental.Fuego)`: los de un tipo.
- `Catalogo.Info("rayo_hielo")`: ficha con `Id`, `Nombre`, `Tipo`, `Apunta`, `Color` y `Crear()`.
- `TipoElemental` tiene los 18 tipos (Normal, Fuego, Agua, Planta, Electrico, Hielo, Lucha, Veneno,
  Tierra, Volador, Psiquico, Bicho, Roca, Fantasma, Dragon, Siniestro, Acero, Hada), con
  `tipo.Nombre()` (con tildes), `tipo.Color()` y `tipo.Carpeta()`.
- El id (`"lanzallamas"`, `"rayo_hielo"`, `"trueno"`) es lo que conviene guardar en los datos del juego.
  Si dos ataques repiten id, Godot muestra un error y se queda con el primero.

### Qué cambia cada parámetro

| | Tamaño | Intensidad | Velocidad |
|---|---|---|---|
| Lanzallamas | ancho de la columna, tamaño de las llamas y del humo | densidad de llamas, brillo, brasas, luz, distorsión | todo el chorro va y dura en proporción (1 / velocidad) |
| Rayo Hielo | grosor del rayo, cristales de la celosía, jaula y escarcha | brillo, nº de picos, motas, esquirlas | carga, viaje, congelación y rotura más rápidas |
| Trueno | nube, grosor del canal, chispas, quemadura | brillo, nº de ramas (2..8) y de descargas (1..4), luz | formación de la nube, líder y descargas más rápidas |
| Ascuas | bola, explosión, humo y quemadura | brillo, llamas, chispas, brasas, luz, distorsión | carga, vuelo y explosión más rápidos (el humo también se va antes) |
| Impactrueno | grosor de los rayos, alcance de los arcos por el suelo | nº de rayos (3..5) y de arcos a tierra, brillo, chispas | carga del cuerpo, descarga y toma de tierra más rápidas |
| Tornado | alto y ancho del embudo, polvo, envergadura de las alas | densidad del polvo y de los escombros, opacidad | aleteo, giro y disolución más rápidos |

## Crear ataques nuevos

Copia `ataques/plantilla/` a `ataques/tipos/<tipo>/<ataque>/`, cambia el namespace a
`Animaciones.Ataques.<Tipo>` y añade `[Ataque("id", TipoElemental.<Tipo>)]` a la clase. La guía está en
[PLANTILLA.md](PLANTILLA.md) y el ejemplo completo en `ataques/tipos/fuego/lanzallamas/Lanzallamas.cs`.

## Organización

```
ataques/
  nucleo/                   lo que usan todos los ataques
    EfectoAtaque.cs         base: Ejecutar(), señales Impacto / Sacudida / Destello / Terminado
    AtaqueEnFases.cs        PLANTILLA: fases Carga / Viaje / Sostener / Disipar / Residuo
    Catalogo.cs             [Ataque(...)], Catalogo, InfoAtaque, PuntoObjetivo
    TipoElemental.cs        los 18 tipos, con nombre, color y carpeta
    ParametrosAtaque.cs     la variante (tamaño, intensidad, velocidad)
    Fx.cs                   atajos de partículas, materiales, gradientes y curvas
  piezas/                   piezas visuales que sirven a cualquier tipo
    Capas.cs                llama, humo, brillo, distorsión, suelo, rebote
    LuzParpadeante.cs       luz con parpadeo por ruido
  shaders/                  shaders compartidos
    comun.gdshaderinc       ruido, fbm, cuerpo negro, billboards de partículas
    llama, humo, brillo, calor, marca_suelo
  plantilla/                PlantillaAtaque.cs + .tscn, ejemplo mínimo para copiar
  tipos/
    <tipo>/                 una carpeta por tipo (fuego, agua, electrico, hielo…)
      comun/                piezas y shaders que comparten los ataques de ese tipo
      <ataque>/             un ataque: su .cs, su .tscn y sus shaders propios
    fuego/
      comun/                bola_fuego.gdshader (bola de fuego que se estira en cola)
      ascuas/               Ascuas.cs, Ascuas.tscn
      lanzallamas/          Lanzallamas.cs, Lanzallamas.tscn, chorro_fuego.gdshader
    hielo/
      comun/                cristal_hielo.gdshader (cristales con refracción)
      rayo_hielo/           RayoHielo.cs, RayoHielo.tscn, rayo_hielo.gdshader
    electrico/
      comun/                RayoElectrico.cs + rayo_electrico.gdshader (rayo de Bolts.js)
                            TomaDeTierra.cs (la descarga baja al suelo y repta por el terreno)
      impactrueno/          Impactrueno.cs, Impactrueno.tscn
      trueno/               Trueno.cs, Trueno.tscn, nube.gdshader
    volador/
      comun/                Aleteo.cs (aleteo de alas con rayas de aire y plumas)
      tornado/              Tornado.cs, Tornado.tscn, embudo.gdshader
demo/
  batalla.tscn  Batalla.cs  Combatiente.cs
```

Reglas de nombres: carpetas en minúsculas, sin tildes y con guiones bajos (`rayo_hielo`); clases en
PascalCase (`RayoHielo`); namespace `Animaciones.Ataques.<Tipo>` (`Animaciones.Ataques.Hielo`);
id igual que la carpeta del ataque. Las carpetas de los otros tipos se crean cuando llegue su primer ataque.

## Referencias de diseño (Ultra Elements, carpeta `elements`)

- **Lanzallamas**: diseño "Flamethrower" de `SPELLBOOK.md`, en 11 capas: ignición azul, núcleo y
  cuerpo continuos (conos con shader que ondulan y suben), lenguas, llamas rodantes, humo negro,
  brasas que rebotan, distorsión por calor, choque en abanico, suelo ardiendo y chamuscado, y luces
  con parpadeo. No usa Fireball como referencia.
- **Rayo Hielo** (referencias): el rayo sostenido de Radiant Lance (núcleo, vaina, motas que corren, destello de
  contacto) con la forma de Frozen Lightning (el rayo se congela en una celosía de cristales que
  guarda la luz y luego estalla), recto y sin efecto eléctrico; picos y escarcha de Glacial Spike /
  Absolute Zero.
- **Trueno**: Thunderstrike (líder escalonado, trazo de retorno, re-descargas, canal residual
  que se enfría, chispas, metralla, quemadura) bajo una nube de Thunderstorm en tres capas (sin lluvia: el clima va en los módulos del juego).
  Tiene un 33,3 % de probabilidad de un segundo trueno más pequeño y corto y, solo si cae el segundo,
  un 2 % de un tercero crítico enorme que deja arcos eléctricos y chispas por el suelo.
  En C#: `ProbSegundo`, `ProbCritico`, `ForzarSegundo`, `ForzarCritico`, las señales
  `ImpactoExtra(potencia, numero)` y `Critico`, y `CayoSegundo` / `CayoCritico`.
- **Rayo Hielo**: primero una bolita helada se carga frente a la boca; cuando está cargada sale el haz.
  Los picos de hielo crecen alrededor del enemigo medio segundo después del impacto, el haz se congela
  en una celosía de cristales y todo estalla en mil pedazos.

- **Ascuas**: el Fireball (bola en forma de gota cuyo ruido corre hacia la cola, lenguas, brasas
  y humo detrás; al chocar, bola de fuego que se expande y sube, chispas, onda de choque y humo).
  Se carga en la boca, se escupe y deja una estela de humo que se desvanece del todo.
- **Impactrueno**: los arcos de Ball Lightning y el canal de Thunderstrike. El cuerpo del lanzador se
  carga (arcos por su superficie, chispas, aura), varios rayos crepitan hasta el rival y lo envuelven,
  y luego toda la carga baja a tierra y repta por el terreno (pieza `TomaDeTierra`).
- **Tornado**: Cyclone y Dust Devils: el lanzador aletea, el polvo empieza a girar bajo el rival,
  y un embudo de láminas de polvo en hélice lo envuelve, con escombros, rayas de viento y una falda
  de polvo; al final se adelgaza, se balancea y se borra de abajo arriba.
- **Regla eléctrica**: en todo ataque eléctrico la electricidad termina buscando la tierra. El Trueno
  también la usa: tras cada golpe, la descarga baja por el objetivo y repta por el suelo.
- `RadioLanzador` (como `RadioObjetivo`): radio del cuerpo del lanzador; Impactrueno y Tornado lo usan
  para cargar el cuerpo y colocar las alas.

Ver `CREDITOS.md` para las licencias.
