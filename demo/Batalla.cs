using System.Threading.Tasks;
using Godot;
using Animaciones.Ataques;
using Animaciones.Ataques.Electrico;

namespace Animaciones.Demo;

/// <summary>
/// Batalla de prueba por turnos: dos oponentes frente a frente a 10 m. Cada turno el oponente activo
/// elige un ataque del Catalogo (botones agrupados por tipo, o teclas 1..9) y el tamaño, la intensidad y la
/// velocidad salen al azar entre 1 y 2. Con "Rival CPU" el segundo oponente elige solo.
/// Tecla C: el próximo Trueno será crítico (fuerza el segundo y el tercer trueno).
/// </summary>
public partial class Batalla : Node3D
{
	const float Separacion = 10f;

	/// <summary>
	/// Ataques que no salen en la demo (ya están terminados y siguen en el catálogo y en el código).
	/// Edítalo en el inspector para volver a mostrarlos.
	/// </summary>
	[Export] public string[] OcultosEnDemo = { "lanzallamas", "trueno", "rayo_hielo", "impactrueno", "ascuas", "tornado" };

	private System.Collections.Generic.List<InfoAtaque> _enDemo;
	private System.Collections.Generic.List<InfoAtaque> EnDemo => _enDemo ??=
		System.Linq.Enumerable.ToList(System.Linq.Enumerable.Where(Catalogo.Todos, i => System.Array.IndexOf(OcultosEnDemo, i.Id) < 0));

	private readonly RandomNumberGenerator _rng = new();
	private Combatiente[] _luchadores;
	private int _turno;
	private bool _ocupado;
	private Camera3D _camara;
	private Vector3 _camaraBase;
	private float _sacudida, _sacudidaT, _sacudidaDur;
	private ColorRect _flash;
	private Label _lblTurno, _lblParametros;
	private ProgressBar[] _barras;
	private Label[] _lblVida;
	private Button[] _botones;
	private Button _btnReiniciar;
	private CheckBox _chkCpu;
	private bool _forzarCritico;
	private Label _lblAviso;

	public override void _Ready()
	{
		_rng.Randomize();
		CrearEscenario();
		_luchadores = new[]
		{
			CrearLuchador("Esfera", true, new Color(0.3f, 0.55f, 1f), new Vector3(-Separacion / 2f, 0, 0)),
			CrearLuchador("Cilindro", false, new Color(1f, 0.35f, 0.3f), new Vector3(Separacion / 2f, 0, 0)),
		};
		CrearInterfaz();
		ActualizarInterfaz();
	}

	// --- escena --------------------------------------------------------------------------------

	private void CrearEscenario()
	{
		var cielo = new ProceduralSkyMaterial
		{
			SkyTopColor = new Color(0.08f, 0.1f, 0.2f),
			SkyHorizonColor = new Color(0.35f, 0.3f, 0.38f),
			GroundBottomColor = new Color(0.05f, 0.05f, 0.06f),
			GroundHorizonColor = new Color(0.3f, 0.27f, 0.3f),
			SunAngleMax = 30f,
		};
		var env = new Godot.Environment
		{
			BackgroundMode = Godot.Environment.BGMode.Sky,
			Sky = new Sky { SkyMaterial = cielo },
			AmbientLightSource = Godot.Environment.AmbientSource.Sky,
			AmbientLightEnergy = 0.6f,
			TonemapMode = Godot.Environment.ToneMapper.Aces,
			TonemapExposure = 1f,
			GlowEnabled = true,
			GlowIntensity = 0.9f,
			GlowBloom = 0.08f,
			GlowHdrThreshold = 1f,
			GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive,
		};
		AddChild(new WorldEnvironment { Environment = env });

		var sol = new DirectionalLight3D
		{
			LightColor = new Color(1f, 0.88f, 0.75f),
			LightEnergy = 0.7f,
			ShadowEnabled = true,
			RotationDegrees = new Vector3(-50f, -35f, 0f),
		};
		AddChild(sol);

		var suelo = new MeshInstance3D
		{
			Name = "Suelo",
			Mesh = new PlaneMesh { Size = new Vector2(40, 40) },
			MaterialOverride = new StandardMaterial3D
			{
				AlbedoColor = new Color(0.22f, 0.24f, 0.2f),
				Roughness = 0.9f,
				Uv1Scale = new Vector3(20, 20, 1),
			},
		};
		AddChild(suelo);
		// líneas de la arena
		var lineaMat = new StandardMaterial3D { AlbedoColor = new Color(0.75f, 0.75f, 0.7f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
		var circulo = new MeshInstance3D
		{
			Mesh = new TorusMesh { InnerRadius = 2.9f, OuterRadius = 3f, Rings = 64, RingSegments = 4 },
			MaterialOverride = lineaMat,
			Scale = new Vector3(1, 0.02f, 1),
			Position = new Vector3(0, 0.005f, 0),
		};
		AddChild(circulo);
		var linea = new MeshInstance3D
		{
			Mesh = new BoxMesh { Size = new Vector3(0.08f, 0.01f, 14f) },
			MaterialOverride = lineaMat,
		};
		AddChild(linea);

		_camaraBase = new Vector3(0f, 3.6f, 13f);
		_camara = new Camera3D { Fov = 55f, Current = true };
		AddChild(_camara);
		_camara.Position = _camaraBase;
		_camara.LookAt(new Vector3(0, 3.0f, 0));
	}

	private Combatiente CrearLuchador(string nombre, bool esfera, Color color, Vector3 pos)
	{
		var c = new Combatiente { Name = nombre, Nombre = nombre, EsEsfera = esfera, ColorBase = color };
		AddChild(c);
		c.Position = pos;
		return c;
	}

	// --- interfaz ------------------------------------------------------------------------------

	private void CrearInterfaz()
	{
		var capa = new CanvasLayer();
		AddChild(capa);

		_flash = new ColorRect { Color = new Color(0.85f, 0.9f, 1f, 0f), MouseFilter = Control.MouseFilterEnum.Ignore };
		_flash.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		capa.AddChild(_flash);

		var raiz = new MarginContainer();
		raiz.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		foreach (var lado in new[] { "left", "right", "top", "bottom" })
			raiz.AddThemeConstantOverride("margin_" + lado, 20);
		raiz.MouseFilter = Control.MouseFilterEnum.Ignore;
		capa.AddChild(raiz);

		var col = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
		raiz.AddChild(col);

		// barras de vida
		var arriba = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
		col.AddChild(arriba);
		_barras = new ProgressBar[2];
		_lblVida = new Label[2];
		for (int i = 0; i < 2; i++)
		{
			var caja = new VBoxContainer { CustomMinimumSize = new Vector2(320, 0) };
			_lblVida[i] = new Label();
			_lblVida[i].AddThemeFontSizeOverride("font_size", 20);
			_barras[i] = new ProgressBar { MaxValue = 100, Value = 100, ShowPercentage = false, CustomMinimumSize = new Vector2(320, 18) };
			var relleno = new StyleBoxFlat { BgColor = _luchadores[i].ColorBase };
			_barras[i].AddThemeStyleboxOverride("fill", relleno);
			caja.AddChild(_lblVida[i]);
			caja.AddChild(_barras[i]);
			arriba.AddChild(caja);
			if (i == 0)
				arriba.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });
		}
		_lblVida[1].HorizontalAlignment = HorizontalAlignment.Right;

		_lblTurno = new Label { HorizontalAlignment = HorizontalAlignment.Center };
		_lblTurno.AddThemeFontSizeOverride("font_size", 26);
		col.AddChild(_lblTurno);
		_lblParametros = new Label { HorizontalAlignment = HorizontalAlignment.Center };
		_lblParametros.AddThemeFontSizeOverride("font_size", 18);
		col.AddChild(_lblParametros);
		_lblAviso = new Label { HorizontalAlignment = HorizontalAlignment.Center };
		_lblAviso.AddThemeFontSizeOverride("font_size", 22);
		_lblAviso.AddThemeColorOverride("font_color", new Color(1f, 0.9f, 0.4f));
		col.AddChild(_lblAviso);

		col.AddChild(new Control { SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });

		var abajo = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		abajo.AddThemeConstantOverride("separation", 14);
		col.AddChild(abajo);
		// Un grupo por tipo con sus ataques; todo sale del Catalogo, así que un ataque nuevo
		// aparece aquí solo con registrarlo con [Ataque].
		var ataques = EnDemo;
		_botones = new Button[ataques.Count];
		VBoxContainer grupo = null;
		TipoElemental? tipoGrupo = null;
		for (int i = 0; i < ataques.Count; i++)
		{
			var info = ataques[i];
			if (tipoGrupo != info.Tipo)
			{
				tipoGrupo = info.Tipo;
				grupo = new VBoxContainer();
				var titulo = new Label { Text = info.Tipo.Nombre().ToUpperInvariant(), HorizontalAlignment = HorizontalAlignment.Center };
				titulo.AddThemeColorOverride("font_color", info.Tipo.Color());
				grupo.AddChild(titulo);
				abajo.AddChild(grupo);
			}
			string tecla = i < 9 ? $"[{i + 1}] " : "";
			var b = new Button { Text = tecla + info.Nombre, CustomMinimumSize = new Vector2(200, 48) };
			b.AddThemeFontSizeOverride("font_size", 20);
			b.AddThemeColorOverride("font_color", info.Tipo.Color().Lerp(Colors.White, 0.5f));
			b.Pressed += () => _ = Atacar(info);
			grupo.AddChild(b);
			_botones[i] = b;
		}
		_chkCpu = new CheckBox { Text = "Rival CPU", ButtonPressed = true };
		_chkCpu.Toggled += activado => { if (!_ocupado && _turno == 1 && _chkCpu.ButtonPressed) _ = TurnoCpu(); };
		abajo.AddChild(_chkCpu);
		_btnReiniciar = new Button { Text = "[R] Reiniciar", Visible = false, CustomMinimumSize = new Vector2(160, 48) };
		_btnReiniciar.Pressed += Reiniciar;
		abajo.AddChild(_btnReiniciar);
	}

	private void ActualizarInterfaz()
	{
		for (int i = 0; i < 2; i++)
		{
			_barras[i].Value = _luchadores[i].Vida;
			_lblVida[i].Text = $"{_luchadores[i].Nombre}  {_luchadores[i].Vida}/{_luchadores[i].VidaMax}";
			_luchadores[i].MarcarTurno(i == _turno && !Terminada);
		}
		bool cpu = _turno == 1 && _chkCpu.ButtonPressed;
		foreach (var b in _botones)
			b.Disabled = _ocupado || Terminada || cpu;
		_btnReiniciar.Visible = Terminada;
		if (Terminada)
			_lblTurno.Text = $"¡{Ganador.Nombre} gana!";
		else if (!_ocupado)
			_lblTurno.Text = cpu ? $"Turno de {_luchadores[_turno].Nombre} (CPU)" : $"Turno de {_luchadores[_turno].Nombre}: elige un ataque";
	}

	private bool Terminada => _luchadores[0].Vida == 0 || _luchadores[1].Vida == 0;
	private Combatiente Ganador => _luchadores[0].Vida == 0 ? _luchadores[1] : _luchadores[0];

	// --- turnos --------------------------------------------------------------------------------

	public override void _UnhandledInput(InputEvent e)
	{
		if (e is not InputEventKey { Pressed: true, Echo: false } k) return;
		switch (k.Keycode)
		{
			case >= Key.Key1 and <= Key.Key9: IntentarAtaque((int)(k.Keycode - Key.Key1)); break;
			case >= Key.Kp1 and <= Key.Kp9: IntentarAtaque((int)(k.Keycode - Key.Kp1)); break;
			case Key.R: if (Terminada) Reiniciar(); break;
			case Key.C:
				_forzarCritico = !_forzarCritico;
				_lblAviso.Text = _forzarCritico ? "El próximo Trueno será CRÍTICO (tecla C para quitar)" : "";
				break;
		}
	}

	private void IntentarAtaque(int indice)
	{
		if (indice >= EnDemo.Count) return;
		if (_ocupado || Terminada || (_turno == 1 && _chkCpu.ButtonPressed)) return;
		_ = Atacar(EnDemo[indice]);
	}

	private async Task Atacar(InfoAtaque info)
	{
		if (_ocupado || Terminada) return;
		_ocupado = true;
		var atacante = _luchadores[_turno];
		var defensor = _luchadores[1 - _turno];
		var p = ParametrosAtaque.Aleatorio(_rng, 1f, 2f);
		_lblTurno.Text = $"{atacante.Nombre} usa {info.Nombre}";
		_lblParametros.Text = p.ToString();
		ActualizarInterfaz();

		var fx = info.Crear();
		fx.RadioObjetivo = defensor.Radio;
		fx.RadioLanzador = atacante.Radio;
		AddChild(fx);
		var dir = (defensor.GlobalPosition - atacante.GlobalPosition);
		dir.Y = 0;
		dir = dir.Normalized();
		Vector3 origen = atacante.Centro + dir * (atacante.Radio + 0.15f);
		Vector3 destino = info.Apunta switch
		{
			PuntoObjetivo.Cima => defensor.Cima + Vector3.Up * 0.02f,
			PuntoObjetivo.Suelo => new Vector3(defensor.GlobalPosition.X, 0f, defensor.GlobalPosition.Z),
			_ => defensor.Centro,
		};
		fx.Impacto += potencia =>
		{
			int dano = Mathf.RoundToInt(9f * p.Tamano * p.Intensidad * _rng.RandfRange(0.85f, 1.15f));
			defensor.RecibirGolpe(info.Tipo, dano, atacante.GlobalPosition);
			ActualizarInterfaz();
		};
		if (fx is Trueno trueno)
		{
			trueno.ForzarCritico = _forzarCritico;
			_forzarCritico = false;
			_lblAviso.Text = "";
			trueno.ImpactoExtra += (potencia, numero) =>
			{
				float mult = numero == 3 ? 1.5f : 0.4f;
				int extra = Mathf.RoundToInt(9f * p.Tamano * p.Intensidad * mult * _rng.RandfRange(0.85f, 1.15f));
				defensor.RecibirGolpe(info.Tipo, extra, atacante.GlobalPosition);
				if (numero == 2) _lblAviso.Text = "¡Cae un segundo trueno!";
				ActualizarInterfaz();
			};
			trueno.Critico += () => _lblAviso.Text = "¡GOLPE CRÍTICO BAJO LA LLUVIA!";
		}
		fx.Sacudida += (fuerza, dur) => Sacudir(fuerza, dur);
		fx.Destello += Destellar;
		await fx.Ejecutar(origen, destino, p);
		if (fx is Trueno && !_forzarCritico) _lblAviso.Text = "";

		_ocupado = false;
		if (!Terminada)
			_turno = 1 - _turno;
		ActualizarInterfaz();
		if (!Terminada && _turno == 1 && _chkCpu.ButtonPressed)
			await TurnoCpu();
	}

	private async Task TurnoCpu()
	{
		await ToSignal(GetTree().CreateTimer(0.9), SceneTreeTimer.SignalName.Timeout);
		if (_ocupado || Terminada || _turno != 1 || !_chkCpu.ButtonPressed) return;
		await Atacar(EnDemo[_rng.RandiRange(0, EnDemo.Count - 1)]);
	}

	private void Reiniciar()
	{
		foreach (var l in _luchadores) l.Reiniciar();
		_turno = 0;
		_lblParametros.Text = "";
		ActualizarInterfaz();
	}

	// --- cámara y pantalla ---------------------------------------------------------------------

	private void Sacudir(float fuerza, float duracion)
	{
		if (fuerza < _sacudida * (1f - _sacudidaT / Mathf.Max(_sacudidaDur, 0.001f))) return;
		_sacudida = fuerza;
		_sacudidaDur = Mathf.Max(duracion, 0.05f);
		_sacudidaT = 0f;
	}

	private void Destellar(float fuerza)
	{
		var t = CreateTween();
		_flash.Color = new Color(_flash.Color, Mathf.Clamp(fuerza * 0.55f, 0f, 0.6f));
		t.TweenProperty(_flash, "color:a", 0f, 0.18f);
	}

	public override void _Process(double delta)
	{
		if (_sacudidaT < _sacudidaDur)
		{
			_sacudidaT += (float)delta;
			float a = _sacudida * (1f - _sacudidaT / _sacudidaDur);
			_camara.Position = _camaraBase + new Vector3(_rng.RandfRange(-a, a), _rng.RandfRange(-a, a), 0f);
		}
		else
		{
			_camara.Position = _camaraBase;
		}
	}
}
