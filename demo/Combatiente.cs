using Godot;
using Animaciones.Ataques;

namespace Animaciones.Demo;

/// <summary>Un oponente de prueba: una esfera o un cilindro con vida y reacciones al golpe.</summary>
public partial class Combatiente : Node3D
{
	public string Nombre = "Oponente";
	public bool EsEsfera = true;
	public Color ColorBase = Colors.White;
	public int VidaMax = 100;
	public int Vida = 100;
	public float Alto => EsEsfera ? 1.8f : 2.2f;
	public float Radio => EsEsfera ? 0.9f : 0.65f;
	public Vector3 Centro => GlobalPosition + Vector3.Up * Alto * 0.5f;
	public Vector3 Cima => GlobalPosition + Vector3.Up * Alto;

	private MeshInstance3D _cuerpo;
	private StandardMaterial3D _mat;
	private MeshInstance3D _anillo;
	private Tween _tween;
	private Vector3 _posCuerpo;

	public override void _Ready()
	{
		_mat = new StandardMaterial3D { AlbedoColor = ColorBase, Roughness = 0.45f, Metallic = 0.1f, EmissionEnabled = true, Emission = Colors.Black };
		Mesh malla = EsEsfera
			? new SphereMesh { Radius = Radio, Height = Alto }
			: new CylinderMesh { TopRadius = Radio, BottomRadius = Radio, Height = Alto };
		_cuerpo = new MeshInstance3D { Mesh = malla, MaterialOverride = _mat };
		_posCuerpo = new Vector3(0, Alto * 0.5f, 0);
		_cuerpo.Position = _posCuerpo;
		AddChild(_cuerpo);

		// anillo que marca el turno
		_anillo = new MeshInstance3D
		{
			Mesh = new TorusMesh { InnerRadius = Radio + 0.25f, OuterRadius = Radio + 0.4f, Rings = 48, RingSegments = 8 },
			MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.9f, 0.4f), EmissionEnabled = true, Emission = new Color(1f, 0.8f, 0.3f), EmissionEnergyMultiplier = 2f, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
			Position = new Vector3(0, 0.03f, 0),
			Scale = new Vector3(1, 0.15f, 1),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			Visible = false,
		};
		AddChild(_anillo);
	}

	public void MarcarTurno(bool activo) => _anillo.Visible = activo;

	public override void _Process(double delta)
	{
		if (_anillo.Visible)
			_anillo.RotateY((float)delta * 1.5f);
	}

	/// <summary>Reacción visual al golpe: destello del color del elemento y un empujón.</summary>
	public void RecibirGolpe(TipoElemental tipo, int dano, Vector3 desde)
	{
		Vida = Mathf.Max(0, Vida - dano);
		_tween?.Kill();
		_tween = CreateTween();
		var col = tipo.Color();
		var empuje = (GlobalPosition - desde);
		empuje.Y = 0;
		empuje = empuje.Normalized() * 0.25f;
		_cuerpo.Position = _posCuerpo;
		_mat.AlbedoColor = ColorBase;
		_tween.SetParallel();
		_tween.TweenProperty(_cuerpo, "position", _posCuerpo + empuje, 0.08f);
		_tween.TweenMethod(Callable.From<float>(e => _mat.Emission = col * e), 2.5f, 0f, tipo == TipoElemental.Hielo ? 1.6f : 0.6f);
		if (tipo == TipoElemental.Hielo)
		{
			// queda escarchado un momento
			_mat.AlbedoColor = ColorBase.Lerp(new Color(0.75f, 0.9f, 1f), 0.7f);
			_tween.TweenProperty(_mat, "albedo_color", ColorBase, 1.8f).SetDelay(0.6f);
		}
		else if (tipo == TipoElemental.Fuego)
		{
			// chamuscado: se oscurece y recupera el color poco a poco
			_mat.AlbedoColor = ColorBase.Darkened(0.6f);
			_tween.TweenProperty(_mat, "albedo_color", ColorBase, 2.5f).SetDelay(1.2f);
		}
		else if (tipo == TipoElemental.Volador)
		{
			// el tornado lo hace girar y lo levanta un poco
			_tween.TweenProperty(_cuerpo, "rotation:y", _cuerpo.Rotation.Y + Mathf.Tau * 2f, 2f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
			_tween.TweenProperty(_cuerpo, "position:y", _posCuerpo.Y + 0.35f, 1f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
			_tween.Chain().TweenProperty(_cuerpo, "position:y", _posCuerpo.Y, 0.6f).SetTrans(Tween.TransitionType.Bounce).SetEase(Tween.EaseType.Out);
		}
		_tween.Chain().TweenProperty(_cuerpo, "position", _posCuerpo, 0.35f).SetTrans(Tween.TransitionType.Elastic).SetEase(Tween.EaseType.Out);
		if (Vida == 0)
			_tween.Chain().TweenProperty(_cuerpo, "scale", new Vector3(1.2f, 0.15f, 1.2f), 0.5f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.In);
	}

	public void Reiniciar()
	{
		_tween?.Kill();
		Vida = VidaMax;
		_cuerpo.Scale = Vector3.One;
		_cuerpo.Position = _posCuerpo;
		_mat.AlbedoColor = ColorBase;
		_mat.Emission = Colors.Black;
	}
}
