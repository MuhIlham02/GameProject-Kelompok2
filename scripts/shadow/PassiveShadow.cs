using System;
using Godot;

/// <summary>
/// Perilaku pasif Sosok Bayangan (Fase 1-4 & Bad Ending):
/// - Berdiri diam mengawasi dari kejauhan.
/// - Otomatis menghilang saat Player mendekat (atau setelah durasi tertentu).
/// - Bisa berjalan pelan mendekati target (Scene 8 & Scene 9).
/// - Bisa tetap diam tanpa menghilang (Bad Ending).
/// </summary>
public partial class PassiveShadow : Node2D
{
	[Export] public Texture2D ShadowTexture;
	[Export] public float VanishDistance = 52f;
	[Export] public bool VanishOnApproach = true;
	[Export] public float AutoVanishSeconds = 0f; // > 0 jika ingin otomatis hilang setelah X detik
	[Export] public float FadeDuration = 0.45f;

	[Signal] public delegate void ShadowVanishedEventHandler();

	private Sprite2D _sprite;
	private bool _isFadingOut = false;
	private double _aliveTimer = 0.0;
	private double _swayTimer = 0.0;

	private bool _isWalking = false;
	private Vector2 _walkTarget = Vector2.Zero;
	private float _walkSpeed = 40f;
	private Action _onWalkArrived;

	public override void _Ready()
	{
		_sprite = GetNodeOrNull<Sprite2D>("Sprite2D");
		if (_sprite == null)
		{
			_sprite = new Sprite2D { Name = "Sprite2D" };
			AddChild(_sprite);
		}

		Texture2D tex = ShadowTexture ?? ResourceLoader.Load<Texture2D>("res://assets/Blue_Idle_Front_Down.png");
		_sprite.Texture = tex;
		_sprite.Modulate = new Color(0.12f, 0.07f, 0.18f, 0.92f);
		ZIndex = 5;
	}

	public override void _Process(double delta)
	{
		if (!Visible || _isFadingOut || GetTree().Paused) return;

		// Gerakan melayang/bernapas tipis agar terasa hidup namun menyeramkan
		if (_sprite != null)
		{
			_swayTimer += delta * 2.5;
			_sprite.Position = new Vector2(0, Mathf.Sin((float)_swayTimer) * 0.8f);
		}

		if (_isWalking)
		{
			GlobalPosition = GlobalPosition.MoveToward(_walkTarget, _walkSpeed * (float)delta);
			if (GlobalPosition.DistanceTo(_walkTarget) <= 2f)
			{
				_isWalking = false;
				Action arrived = _onWalkArrived;
				_onWalkArrived = null;
				arrived?.Invoke();
			}
			return;
		}

		if (AutoVanishSeconds > 0f)
		{
			_aliveTimer += delta;
			if (_aliveTimer >= AutoVanishSeconds)
			{
				Disappear();
				return;
			}
		}

		if (VanishOnApproach)
		{
			Node2D player = GetTree().GetFirstNodeInGroup("Player") as Node2D;
			if (player != null && GlobalPosition.DistanceTo(player.GlobalPosition) <= VanishDistance)
			{
				Disappear();
			}
		}
	}

	/// <summary>
	/// Memunculkan sosok bayangan di posisi saat ini.
	/// </summary>
	public void Appear(bool fadeIn = true)
	{
		_isFadingOut = false;
		_isWalking = false;
		_aliveTimer = 0.0;
		Visible = true;

		if (fadeIn)
		{
			Modulate = new Color(1, 1, 1, 0);
			Tween tween = CreateTween();
			tween.TweenProperty(this, "modulate:a", 1.0f, FadeDuration);
		}
		else
		{
			Modulate = Colors.White;
		}
	}

	/// <summary>
	/// Memudarkan dan menyembunyikan sosok bayangan.
	/// </summary>
	public void Disappear(Action onDone = null)
	{
		if (_isFadingOut || !Visible) return;

		_isFadingOut = true;
		_isWalking = false;

		Tween tween = CreateTween();
		tween.TweenProperty(this, "modulate:a", 0.0f, FadeDuration);
		tween.Finished += () =>
		{
			Visible = false;
			_isFadingOut = false;
			EmitSignal(SignalName.ShadowVanished);
			onDone?.Invoke();
		};
	}

	/// <summary>
	/// Menggerakkan bayangan berjalan pelan ke target (dipakai di Scene 8 & Scene 9).
	/// </summary>
	public void WalkTo(Vector2 targetGlobalPos, float speed = 40f, Action onArrived = null)
	{
		_walkTarget = targetGlobalPos;
		_walkSpeed = speed;
		_onWalkArrived = onArrived;
		_isWalking = true;
	}
}
