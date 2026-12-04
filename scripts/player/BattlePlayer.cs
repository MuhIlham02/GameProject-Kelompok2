using Godot;

/// <summary>
/// Karakter Lana khusus pada Arena Boss Fight (Scene 10):
/// - 100 HP
/// - Gerak WASD + Animation State Machine 2 threshold (0.1 / 0.05)
/// - Dodge (Space): cooldown 1.2 detik + kebal serangan selama dash
/// - Tembak (Klik Kiri ke arah kursor): Damage 10 HP, cooldown 0.6 detik, terkunci sampai Cahaya Keberanian
/// </summary>
public partial class BattlePlayer : CharacterBody2D
{
	[ExportGroup("Statistik & Gerakan")]
	[Export] public int MaxHp = 100;
	public int CurrentHp;
	[Export] public float Speed = 155f;
	[Export] public float WalkEnterThreshold = 0.1f;
	[Export] public float WalkExitThreshold = 0.05f;

	[ExportGroup("Mekanik Dodge (Space)")]
	[Export] public float DodgeSpeed = 340f;
	[Export] public double DodgeDuration = 0.22;
	[Export] public double DodgeCooldown = 1.2; // Sesuai GDD 3.4b

	[ExportGroup("Mekanik Serangan Cahaya (Klik Kiri)")]
	[Export] public PackedScene ProjectileScene;
	[Export] public int ProjectileDamage = 10;   // Sesuai GDD 3.4c (10 tembakan = 100 HP)
	[Export] public float ProjectileSpeed = 300f;
	[Export] public double ShootCooldown = 0.6;  // Sesuai GDD 3.4c
	[Export] public bool CanShoot = false;       // Tetap dipertahankan agar kompatibel dengan BossFight.tscn

	public bool CanAttack
	{
		get => CanShoot;
		set => CanShoot = value;
	}

	public bool IsBattleActive { get; set; } = false;
	public PlayerAnimState CurrentAnimState { get; private set; } = PlayerAnimState.Idle;

	[Signal] public delegate void PlayerDiedEventHandler();
	[Signal] public delegate void HpChangedEventHandler(int currentHp);
	[Signal] public delegate void DodgeCooldownChangedEventHandler(float remaining, float total);

	private AnimatedSprite2D _animasi;
	private Vector2 _facingDirection = Vector2.Up;

	private bool _isDodging = false;
	private double _dodgeTimeLeft = 0.0;
	private double _dodgeCooldownLeft = 0.0;
	private Vector2 _dodgeDirection = Vector2.Up;

	private double _shootCooldownLeft = 0.0;
	private double _hitInvulnLeft = 0.0;
	private double _hurtAnimLeft = 0.0;

	public override void _Ready()
	{
		// Paksa 100 HP sesuai GDD (menimpa nilai lama MaxHp=6 yang sempat tersimpan di BossFight.tscn)
		MaxHp = 100;
		CurrentHp = MaxHp;
		CanShoot = false;

		AddToGroup("Player");
		MotionMode = MotionModeEnum.Floating;

		_animasi = GetNode<AnimatedSprite2D>("Sprite2D");
		CallDeferred(nameof(SetSpawnPosition));
	}

	private void SetSpawnPosition()
	{
		if (!string.IsNullOrEmpty(GameManager.TargetSpawnPoint))
		{
			var spawnPoint = GetParent().GetNodeOrNull<Marker2D>(GameManager.TargetSpawnPoint);
			if (spawnPoint != null)
			{
				GlobalPosition = spawnPoint.GlobalPosition;
			}
		}
	}

	public override void _PhysicsProcess(double delta)
	{
		if (CurrentHp <= 0) return;

		bool sedangDialog = GameManager.Instance != null && GameManager.Instance.IsDialogueActive;
		if (sedangDialog || !IsBattleActive)
		{
			Velocity = Vector2.Zero;
			UpdateAnimation(delta);
			return;
		}

		// Update semua timer cooldown
		if (_shootCooldownLeft > 0.0) _shootCooldownLeft = Mathf.Max(0.0, _shootCooldownLeft - delta);
		if (_hitInvulnLeft > 0.0) _hitInvulnLeft = Mathf.Max(0.0, _hitInvulnLeft - delta);
		if (_hurtAnimLeft > 0.0) _hurtAnimLeft = Mathf.Max(0.0, _hurtAnimLeft - delta);

		if (_dodgeCooldownLeft > 0.0)
		{
			_dodgeCooldownLeft = Mathf.Max(0.0, _dodgeCooldownLeft - delta);
			EmitSignal(SignalName.DodgeCooldownChanged, (float)_dodgeCooldownLeft, (float)DodgeCooldown);
		}

		Vector2 arah = Input.GetVector("MoveLeft", "MoveRight", "MoveUp", "MoveDown");
		if (arah.Length() > WalkEnterThreshold)
		{
			_facingDirection = arah.Normalized();
		}

		// Cek input Dodge (Space)
		if (!_isDodging && _dodgeCooldownLeft <= 0.0 && Input.IsActionJustPressed("Dodge"))
		{
			StartDodge(arah.Length() > 0.1f ? arah.Normalized() : _facingDirection);
		}

		// Pergerakan Dodge atau Gerak Normal
		if (_isDodging)
		{
			_dodgeTimeLeft -= delta;
			Velocity = _dodgeDirection * DodgeSpeed;
			MoveAndSlide();

			if (_dodgeTimeLeft <= 0.0)
			{
				EndDodge();
			}
		}
		else
		{
			Velocity = arah * Speed;
			MoveAndSlide();
		}

		// Cek input Menembak (Klik Kiri ke arah kursor mouse)
		if (CanAttack && _shootCooldownLeft <= 0.0 && Input.IsActionPressed("Attack"))
		{
			ShootTowardCursor();
		}

		UpdateAnimation(delta);
	}

	private void StartDodge(Vector2 dir)
	{
		_isDodging = true;
		_dodgeTimeLeft = DodgeDuration;
		_dodgeCooldownLeft = DodgeCooldown;
		_dodgeDirection = dir;
		CurrentAnimState = PlayerAnimState.Dodge;

		EmitSignal(SignalName.DodgeCooldownChanged, (float)_dodgeCooldownLeft, (float)DodgeCooldown);

		if (_animasi != null)
		{
			// Efek visual semburan dash semi-transparan kebiruan
			_animasi.Modulate = new Color(0.70f, 0.92f, 1.0f, 0.55f);
		}
	}

	private void EndDodge()
	{
		_isDodging = false;
		if (_animasi != null && _hurtAnimLeft <= 0.0)
		{
			_animasi.Modulate = Colors.White;
		}
	}

	private void ShootTowardCursor()
	{
		if (ProjectileScene == null) return;

		Vector2 mousePos = GetGlobalMousePosition();
		Vector2 aimDir = (mousePos - GlobalPosition).Normalized();
		if (aimDir == Vector2.Zero) aimDir = _facingDirection;

		var shot = ProjectileScene.Instantiate<LightProjectile>();
		shot.GlobalPosition = GlobalPosition + aimDir * 10f;
		shot.Direction = aimDir;
		shot.Speed = ProjectileSpeed;
		shot.Damage = ProjectileDamage;
		shot.IsPlayerShot = true;

		GetParent().AddChild(shot);
		_shootCooldownLeft = ShootCooldown;

		// Arahkan hadap Lana sebentar ke arah tembakan
		_facingDirection = aimDir;
	}

	private void UpdateAnimation(double delta)
	{
		if (_animasi == null || _animasi.SpriteFrames == null) return;

		if (_isDodging)
		{
			CurrentAnimState = PlayerAnimState.Dodge;
		}
		else if (_hurtAnimLeft > 0.0)
		{
			CurrentAnimState = PlayerAnimState.Hurt;
		}
		else
		{
			float normSpeed = Speed > 0f ? Velocity.Length() / Speed : 0f;
			if (CurrentAnimState != PlayerAnimState.Walk && normSpeed > WalkEnterThreshold)
			{
				CurrentAnimState = PlayerAnimState.Walk;
			}
			else if (CurrentAnimState == PlayerAnimState.Walk && normSpeed < WalkExitThreshold)
			{
				CurrentAnimState = PlayerAnimState.Idle;
			}
		}

		string suffix = GetDirectionSuffix(_facingDirection);
		string targetAnim = CurrentAnimState switch
		{
			PlayerAnimState.Walk => $"walk_{suffix}",
			PlayerAnimState.Dodge => $"dodge_{suffix}",
			PlayerAnimState.Hurt => $"hurt_{suffix}",
			_ => $"idle_{suffix}"
		};

		if (_animasi.SpriteFrames.HasAnimation(targetAnim))
		{
			_animasi.Play(targetAnim);
		}
		else
		{
			string fallback = $"idle_{suffix}";
			if (_animasi.SpriteFrames.HasAnimation(fallback)) _animasi.Play(fallback);
		}
	}

	private static string GetDirectionSuffix(Vector2 dir)
	{
		if (Mathf.Abs(dir.X) > Mathf.Abs(dir.Y)) return dir.X > 0 ? "kanan" : "kiri";
		return dir.Y < 0 ? "atas" : "bawah";
	}

	public void TakeDamage(int damage)
	{
		// Kebal saat sedang Dodge (i-frames) atau baru saja kena hit
		if (_isDodging || _hitInvulnLeft > 0.0 || CurrentHp <= 0) return;

		CurrentHp = Mathf.Max(0, CurrentHp - damage);
		_hitInvulnLeft = 0.30;
		_hurtAnimLeft = 0.25;

		// Umpan balik visual sesuai GDD Tabel 5: Screen Shake + sprite berkedip merah terang
		CameraShake.Instance?.Shake(4.5f, 7.0f);
		if (_animasi != null)
		{
			_animasi.Modulate = new Color(1.0f, 0.2f, 0.2f, 1.0f);
			GetTree().CreateTimer(0.22).Timeout += () =>
			{
				if (GodotObject.IsInstanceValid(_animasi) && !_isDodging)
				{
					_animasi.Modulate = Colors.White;
				}
			};
		}

		EmitSignal(SignalName.HpChanged, CurrentHp);

		if (CurrentHp <= 0)
		{
			IsBattleActive = false;
			EmitSignal(SignalName.PlayerDied);
		}
	}
}
