# Créditos

Los efectos de `ataques/` son una reimplementación para Godot basada en el diseño y en partes del
código de **Ultra Elements** (adaptado como "Elements" por Patch). En particular,
`ataques/shaders/rayo_electrico.gdshader` es un port de `src/vfx/Bolts.js`, los tiempos de
`Trueno.cs` siguen `src/spells/lightning.js`, y `comun.gdshaderinc` usa la tabla de cuerpo negro de
`src/vfx/noise.js` y el hash "Hash without Sine" de Dave Hoskins (MIT).

Distribuido bajo licencia MIT:

```
MIT License

Copyright (c) 2026 Patch
Copyright (c) 2026 Humpalumps (Ultra Elements, in lib/ultra-elements, and elements.js, adapted from it)

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

Ultra Elements: https://github.com/Humpalumps/ultra-elements
Referencias que Ultra Elements adapta (todas MIT): three.js, Hash without Sine (Dave Hoskins),
Inigo Quilez. Algoritmos citados: Reed & Wyvill 1994 (forma del rayo), Jarzynski & Olano 2020 (PCG),
Wyman, Sloan & Shirley 2013 (ajuste CIE).

Si publicas el juego, incluye este aviso en los créditos.
