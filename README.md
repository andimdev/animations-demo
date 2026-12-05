# Ataques para Godot 4.7 (C#), organizados por tipo

Piloto de efectos de combate nativos de Godot (GPUParticles3D + shaders en Godot Shading Language),
sin simulación de fluidos, pensados para un fan game por turnos. Incluye una batalla de prueba.

## Abrir y probar

1. Abre Godot 4.7 (versión **.NET / C#**) y carga esta carpeta (`project.godot`).
2. Pulsa **Build** (el martillo, arriba a la derecha) o directamente **F5**: compila y abre `demo/batalla.tscn`.
3. En la batalla:
   - Los botones salen solos del catálogo, agrupados por tipo. Ahora: **1** Tri Ataque (Normal),
     **2** Hoja Mágica (Planta), **3** A Bocajarro (Lucha), **4** Bomba Fango (Veneno), **5** Tijera X
     (Bicho) y **6** Bola Sombra (Fantasma). Las teclas 1..9 siguen el orden de los botones.
   - Lanzallamas, Trueno, Rayo Hielo, Impactrueno, Ascuas y Tornado siguen en el catálogo y en el juego,
     pero la demo los oculta con la lista `OcultosEnDemo` de `Batalla` (se puede editar desde el
     inspector del nodo de la batalla).
   - Cada ataque sortea **tamaño, intensidad y velocidad entre 1 y 2** (se muestran arriba).
   - **Rival CPU** (activado por defecto): el cilindro elige solo. Desactívalo para controlar a los dos.
   - **C** hace que el próximo Trueno sea crítico (solo si quitas "trueno" de `OcultosEnDemo`).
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
| A Bocajarro | ancho de las ráfagas, estallidos y polvo | brillo, chispas, luz y sacudida (25..40 golpes siempre) | la andanada entera dura menos |
| Tri Ataque | bola de la boca, grosor de los haces, explosiones | brillo de la bola y los haces, partículas, luz | carga, salida de los haces y choque más rápidos |
| Bola Sombra | bola, esfera de tiniebla, jirones | arcos violetas, motas, chispas, luz | formación, disparo y disolución más rápidos |
| Tijera X | largo de los zarpazos, destello, explosión | brillo, chispas, motas, luz | los dos zarpazos y el estallido más rápidos |
| Bomba Fango | bomba, salpicadura, charco y hedor | pegotes, goteo, gas, burbujas | formación, lanzamiento y evaporación más rápidos |
| Hoja Mágica | hojas, órbita de levitación, polvo | motas psíquicas, brillo de las estelas y estallidos (30..50 hojas siempre) | levitación, salva y vuelo más rápidos |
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
    normal/
      tri_ataque/           TriAtaque.cs, TriAtaque.tscn, nucleo_inestable.gdshader, haz_tri.gdshader
    planta/
      comun/                hoja.gdshader (hoja afilada para MultiMesh, con borde de brillo psíquico)
      hoja_magica/          HojaMagica.cs, HojaMagica.tscn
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
    veneno/
      comun/                lodo_toxico.gdshader (bola de lodo viscosa, iluminada), gota_lodo.gdshader
                            (pegotes y gotas en partículas), charco_toxico.gdshader (charco corrosivo)
      bomba_fango/          BombaFango.cs, BombaFango.tscn
    bicho/
      tijera_x/             TijeraX.cs, TijeraX.tscn, zarpazo.gdshader
    lucha/
      a_bocajarro/          ABocajarro.cs, ABocajarro.tscn, rafaga_golpe.gdshader, impacto_golpe.gdshader
    volador/
      comun/                Aleteo.cs (aleteo de alas con rayas de aire y plumas)
      tornado/              Tornado.cs, Tornado.tscn, embudo.gdshader
    fantasma/
      comun/                tiniebla.gdshader (materia oscura que se arremolina y se disuelve)
                            aura_sombra.gdshader (aura morada en llamas alrededor de una esfera)
      bola_sombra/          BolaSombra.cs, BolaSombra.tscn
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
- **A Bocajarro**: entre 25 y 40 ráfagas de aire muy rápidas (al azar en cada uso) que golpean al rival
  en puntos distintos. Cada golpe sortea su tipo y su trayectoria: directo (jab / cruzado, recto),
  gancho (sale abierto por un lado y entra en arco al costado), uppercut (nace abajo y sube a la
  barbilla), golpe al cuerpo (gancho bajo) y mazazo (cae en arco desde arriba). La estela es una cinta
  curva que sigue esa trayectoria (`TipoGolpe` en `ABocajarro.cs`) y termina en un estallido en
  estrella con anillo, chispas y polvo, una sacudida pequeña y un golpe de luz. El último golpe es doble
  y levanta polvo bajo el rival. No anima puños ni mueve al atacante.
- **Tri Ataque**: hecho desde cero (no reutiliza Lanzallamas, Rayo Hielo ni Impactrueno). Una bola de luz
  con tres bandas de color crece en la boca hasta volverse inestable (tiembla, hierve, chispea y la luz
  salta entre los tres colores) y revienta en tres haces que salen de lados distintos: columna de fuego,
  rayo de hielo facetado y rayo eléctrico en zigzag. Cada uno golpea por separado (arriba, abajo a un
  lado y abajo al otro) y explota en sus propias partículas frente al cuerpo. La parte eléctrica también
  baja a tierra.
- **Bola Sombra**: una bola de tiniebla negra con vetas moradas, aura
  violeta en llamas y arcos violetas crece frente al lanzador mientras absorbe jirones y motas; sale a
  gran velocidad dejando jirones, estalla contra el rival (fogonazo violeta, onda, chispas), lo sumerge
  en una esfera de tiniebla con arcos que reptan por ella y al final la esfera se disuelve en una
  explosión de partículas oscuras, trozos negros y motas que flotan.
- **Tijera X**: animación sencilla. Las garras se cargan de luz verde frente al lanzador; dos zarpazos en
  media luna (con dos garras finas a los lados) se dibujan uno tras otro y se cruzan en X delante del
  rival; la X suelta un destello verde claro y una explosión ligera de energía verde. El `Impacto`
  llega con ese estallido, no con el primer zarpazo.
- **Bomba Fango**: pegotes de lodo llegan y se funden en una bomba verde amarronada que crece a
  borbotones, tiembla como gelatina, gotea y echa vapor; sale lanzada con un arco corto, goteando,
  revienta contra el rival (pegotes que salpican, lodo que resbala por el cuerpo) y se derrama en un
  charco que burbujea, corroe su borde y suelta un hedor verde y morado que se queda flotando mientras
  el charco se evapora. Es la única con materiales iluminados (lodo húmedo que refleja las luces).
- **Hoja Mágica** (tipo Planta): un aura psíquica rosa levanta entre 30 y 50 hojas afiladas que
  levitan girando alrededor del lanzador; salen en salva y cada una persigue al rival por su propia
  curva (unas casi rectas, otras muy abiertas), girando sobre sí misma y dejando una micro estela de
  polvo mágico; al llegar revientan en polvo verde oscuro con destellos.
- **Regla eléctrica**: en todo ataque eléctrico la electricidad termina buscando la tierra. El Trueno
  también la usa: tras cada golpe, la descarga baja por el objetivo y repta por el suelo.
- `RadioLanzador` (como `RadioObjetivo`): radio del cuerpo del lanzador; Impactrueno y Tornado lo usan
  para cargar el cuerpo y colocar las alas.

Ver `CREDITOS.md` para las licencias.
