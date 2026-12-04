using Godot;

/// <summary>
/// State animasi Lana sesuai GDD Bagian 3.5 (Idle, Walk, Dodge/Hurt).
/// </summary>
public enum PlayerAnimState
{
	Idle,
	Walk,
	Dodge,
	Hurt
}

public partial class Player : CharacterBody2D
{
	[Export] public float Speed = 150f;
	[Export] public float WalkEnterThreshold = 0.1f; // Idle -> Walk jika kecepatan > 0.1
	[Export] public float WalkExitThreshold = 0.05f; // Walk -> Idle jika kecepatan < 0.05

	public bool CanMove { get; set; } = true;
	public PlayerAnimState CurrentAnimState { get; private set; } = PlayerAnimState.Idle;
	public Vector2 FacingDirection { get; private set; } = Vector2.Down;

	private AnimatedSprite2D _animasi;
	private double _overrideAnimTimer = 0.0;

	public override void _Ready()
	{
		AddToGroup("Player");
		MotionMode = MotionModeEnum.Floating;

		_animasi = GetNode<AnimatedSprite2D>("Sprite2D");
		CallDeferred(nameof(SetSpawnPosition));
	}

	private void SetSpawnPosition()
	{
		GD.Print($"[PLAYER] Membaca TargetSpawnPoint dari GameManager: '{GameManager.TargetSpawnPoint}'");

		if (!string.IsNullOrEmpty(GameManager.TargetSpawnPoint))
		{
			var spawnPoint = GetParent().GetNodeOrNull<Marker2D>(GameManager.TargetSpawnPoint);

			if (spawnPoint != null)
			{
				GlobalPosition = spawnPoint.GlobalPosition;
				GD.Print($"[PLAYER] Berhasil pindah posisi ke: {spawnPoint.Name}");
			}
			else
			{
				GD.PrintErr($"[PLAYER] GAGAL! Marker2D '{GameManager.TargetSpawnPoint}' tidak ditemukan di {GetParent().Name}");
			}
		}
	}

	public override void _PhysicsProcess(double delta)
	{
		// Jika dialog sedang tampil atau gerak dikunci, hentikan pergerakan Lana
		bool terkunciDialog = GameManager.Instance != null &&
			(GameManager.Instance.IsDialogueActive || GameManager.Instance.IsTransitioning);

		if (!CanMove || terkunciDialog)
		{
			Velocity = Vector2.Zero;
			UpdateAnimationStateMachine(delta);
			return;
		}

		// Membaca input WASD dan Panah yang sudah kita buat di Tahap 1
		Vector2 arah = Input.GetVector("MoveLeft", "MoveRight", "MoveUp", "MoveDown");
		Velocity = arah * Speed;
		MoveAndSlide();

		if (arah.Length() > WalkEnterThreshold)
		{
			FacingDirection = arah.Normalized();
		}

		UpdateAnimationStateMachine(delta);
	}

	/// <summary>
	/// Animation State Machine dengan 2 ambang (threshold): > 0.1 masuk Walk, < 0.05 kembali Idle.
	/// </summary>
	private void UpdateAnimationStateMachine(double delta)
	{
		// Jika sedang memutar animasi Dodge atau Hurt, tunggu durasinya selesai dulu
		if (_overrideAnimTimer > 0.0)
		{
			_overrideAnimTimer -= delta;
			if (_overrideAnimTimer > 0.0)
			{
				PlayCurrentStateAnimation();
				return;
			}
		}

		float normalizedSpeed = Speed > 0f ? Velocity.Length() / Speed : 0f;

		if (CurrentAnimState == PlayerAnimState.Idle || CurrentAnimState == PlayerAnimState.Dodge || CurrentAnimState == PlayerAnimState.Hurt)
		{
			if (normalizedSpeed > WalkEnterThreshold)
			{
				CurrentAnimState = PlayerAnimState.Walk;
			}
			else
			{
				CurrentAnimState = PlayerAnimState.Idle;
			}
		}
		else if (CurrentAnimState == PlayerAnimState.Walk)
		{
			if (normalizedSpeed < WalkExitThreshold)
			{
				CurrentAnimState = PlayerAnimState.Idle;
			}
		}

		PlayCurrentStateAnimation();
	}

	private void PlayCurrentStateAnimation()
	{
		if (_animasi == null || _animasi.SpriteFrames == null) return;

		string suffixArah = GetDirectionSuffix(FacingDirection);
		string targetAnim = CurrentAnimState switch
		{
			PlayerAnimState.Walk => $"walk_{suffixArah}",
			PlayerAnimState.Dodge => $"dodge_{suffixArah}",
			PlayerAnimState.Hurt => $"hurt_{suffixArah}",
			_ => $"idle_{suffixArah}"
		};

		// Fallback aman jika spritesheet placeholder belum punya klip walk/dodge/hurt
		if (_animasi.SpriteFrames.HasAnimation(targetAnim))
		{
			_animasi.Play(targetAnim);
		}
		else if (CurrentAnimState == PlayerAnimState.Dodge && _animasi.SpriteFrames.HasAnimation("dodge"))
		{
			_animasi.Play("dodge");
		}
		else if (CurrentAnimState == PlayerAnimState.Hurt && _animasi.SpriteFrames.HasAnimation("hurt"))
		{
			_animasi.Play("hurt");
		}
		else
		{
			string fallbackIdle = $"idle_{suffixArah}";
			if (_animasi.SpriteFrames.HasAnimation(fallbackIdle))
			{
				_animasi.Play(fallbackIdle);
			}
		}
	}

	private static string GetDirectionSuffix(Vector2 dir)
	{
		if (Mathf.Abs(dir.X) > Mathf.Abs(dir.Y))
		{
			return dir.X > 0 ? "kanan" : "kiri";
		}

		return dir.Y < 0 ? "atas" : "bawah";
	}

	/// <summary>
	/// Memicu state animasi Hurt + kilatan merah singkat (dipakai saat terkena serangan).
	/// </summary>
	public void PlayHurtFeedback(double duration = 0.25)
	{
		CurrentAnimState = PlayerAnimState.Hurt;
		_overrideAnimTimer = duration;

		if (_animasi != null)
		{
			_animasi.Modulate = new Color(1f, 0.3f, 0.3f, 1f);
			GetTree().CreateTimer(duration).Timeout += () =>
			{
				if (GodotObject.IsInstanceValid(_animasi))
				{
					_animasi.Modulate = Colors.White;
				}
			};
		}
	}
}
