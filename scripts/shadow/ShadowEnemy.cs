using System.Collections.Generic;
using Godot;

public enum ShadowEnemyMode
{
	BossFight,
	ChaseOnly
}

public enum ShadowAiState
{
	Idle,
	Chase,
	Attack,
	Flee
}

/// <summary>
/// AI Sosok Bayangan berbasis Finite State Machine (IDLE, CHASE, ATTACK, FLEE),
/// Pathfinding Grid A*/BFS, hysteresis HP (<=30% masuk agresif, >40% keluar),
/// serta isyarat visual berkedip (0.3-0.5 detik) sebelum menyerang.
/// </summary>
public partial class ShadowEnemy : CharacterBody2D
{
	[ExportGroup("Mode & Statistik")]
	[Export] public ShadowEnemyMode Mode = ShadowEnemyMode.BossFight;
	[Export] public int MaxHp = 100;
	public int CurrentHp;
	[Export] public float Speed = 150f;
	[Export] public float BossMoveSpeed = 65f;
	[Export] public int ProjectileDamage = 15;
	[Export] public PackedScene ProjectileScene;

	[ExportGroup("Radius FSM (Dual Threshold)")]
	[Export] public float DetectionRange = 160f;
	[Export] public float ChaseExitRange = 260f;
	[Export] public float AttackEnterDistance = 120f;
	[Export] public float AttackExitDistance = 145f;
	[Export] public float RetreatDistance = 42f;
	[Export] public float CatchDistance = 18f;

	[ExportGroup("Serangan & Isyarat Visual (Telegraph)")]
	[Export] public double NormalShootInterval = 1.0;
	[Export] public double DesperationShootInterval = 0.6;
	[Export] public double TelegraphDuration = 0.4; // Sesuai GDD: 0.3 - 0.5 detik

	[ExportGroup("Sprite Arah (Opsional)")]
	[Export] public Texture2D TextureDepan;
	[Export] public Texture2D TextureBelakang;
	[Export] public Texture2D TextureKiri;
	[Export] public Texture2D TextureKanan;

	[Signal] public delegate void BattleStartedEventHandler();
	[Signal] public delegate void EnemyDiedEventHandler();
	[Signal] public delegate void HpChangedEventHandler(int currentHp);
	[Signal] public delegate void DesperationStartedEventHandler();
	[Signal] public delegate void PlayerCaughtEventHandler();

	public ShadowAiState CurrentState { get; private set; } = ShadowAiState.Idle;
	public bool IsDesperationMode { get; private set; } = false;
	public bool IsActive { get; set; } = true;

	private CharacterBody2D _targetPlayer;
	private AnimatedSprite2D _animSprite;
	private Sprite2D _normalSprite;
	private Color _baseSpriteColor = new Color(0.28f, 0.20f, 0.36f, 1f);

	private GridPathfinder _pathfinder;
	private List<Vector2> _currentPath = new();
	private int _pathIndex = 0;
	private double _pathRefreshTimer = 0.0;

	private bool _isAggro = false;
	private bool _caughtEmitted = false;
	private double _shootTimer = 0.0;
	private bool _isTelegraphing = false;
	private double _telegraphTimer = 0.0;
	private Vector2 _lockedAimDirection = Vector2.Down;
	private double _contactDamageTimer = 0.0;

	public override void _Ready()
	{
		CurrentHp = MaxHp;
		AddToGroup("Enemy");
		MotionMode = MotionModeEnum.Floating;

		_animSprite = GetNodeOrNull<AnimatedSprite2D>("Sprite2D");
		_normalSprite = GetNodeOrNull<Sprite2D>("Sprite2D");

		if (_normalSprite != null) _baseSpriteColor = _normalSprite.Modulate;
		else if (_animSprite != null) _baseSpriteColor = _animSprite.Modulate;

		CallDeferred(nameof(InitPathfinder));
	}

	private void InitPathfinder()
	{
		Node parent = GetParent();
		if (parent == null) return;

		var floorLayer = parent.GetNodeOrNull<TileMapLayer>("Lantai");
		var furnitureLayer = parent.GetNodeOrNull<TileMapLayer>("Perabotan");

		if (floorLayer != null)
		{
			_pathfinder = new GridPathfinder { UseBfs = false }; // A* Grid Pathfinding
			_pathfinder.BuildFromTileMaps(floorLayer, furnitureLayer);
		}
	}

	/// <summary>
	/// Mengaktifkan pengejaran langsung (dipanggil oleh LivingRoomController di Scene 6).
	/// </summary>
	public void StartChaseImmediately()
	{
		Mode = ShadowEnemyMode.ChaseOnly;
		IsActive = true;
		_isAggro = true;
		_caughtEmitted = false;
		CurrentState = ShadowAiState.Chase;
	}

	/// <summary>
	/// Memulai pertarungan Boss langsung (dipanggil oleh BossFightController di Scene 10).
	/// </summary>
	public void StartBossBattle()
	{
		Mode = ShadowEnemyMode.BossFight;
		IsActive = true;
		if (!_isAggro)
		{
			_isAggro = true;
			EmitSignal(SignalName.BattleStarted);
		}
		CurrentState = ShadowAiState.Chase;
	}

	public override void _PhysicsProcess(double delta)
	{
		if (CurrentHp <= 0 || !IsActive)
		{
			Velocity = Vector2.Zero;
			return;
		}

		// Berhenti bergerak ketika dialog sedang terbuka
		if (GameManager.Instance != null && GameManager.Instance.IsDialogueActive)
		{
			Velocity = Vector2.Zero;
			return;
		}

		if (_targetPlayer == null || !GodotObject.IsInstanceValid(_targetPlayer))
		{
			_targetPlayer = GetTree().GetFirstNodeInGroup("Player") as CharacterBody2D
							?? GetParent()?.GetNodeOrNull<CharacterBody2D>("Player");
		}
		if (_targetPlayer == null) return;

		float jarak = GlobalPosition.DistanceTo(_targetPlayer.GlobalPosition);
		Vector2 arahKePlayer = (_targetPlayer.GlobalPosition - GlobalPosition).Normalized();
		UpdateArahMusuh(arahKePlayer);

		if (Mode == ShadowEnemyMode.ChaseOnly)
		{
			ProcessChaseOnlyMode(delta, jarak, arahKePlayer);
		}
		else
		{
			ProcessBossFightMode(delta, jarak, arahKePlayer);
		}
	}

	// ==================== MODE 1: CHASE SEQUENCE (SCENE 6) ====================

	private void ProcessChaseOnlyMode(double delta, float jarak, Vector2 arahKePlayer)
	{
		if (!_isAggro)
		{
			if (jarak <= DetectionRange)
			{
				_isAggro = true;
				CurrentState = ShadowAiState.Chase;
			}
			else
			{
				CurrentState = ShadowAiState.Idle;
				Velocity = Vector2.Zero;
				return;
			}
		}

		CurrentState = ShadowAiState.Chase;
		MoveAlongPath(delta, Speed, arahKePlayer);

		// Cek apakah berhasil menangkap Player (via jarak atau tabrakan hitbox)
		bool menyentuh = jarak <= CatchDistance;
		if (!menyentuh)
		{
			for (int i = 0; i < GetSlideCollisionCount(); i++)
			{
				if (GetSlideCollision(i).GetCollider() == _targetPlayer)
				{
					menyentuh = true;
					break;
				}
			}
		}

		if (menyentuh && !_caughtEmitted)
		{
			_caughtEmitted = true;
			IsActive = false;
			Velocity = Vector2.Zero;
			EmitSignal(SignalName.PlayerCaught);
		}
	}

	// ==================== MODE 2: BOSS FIGHT (SCENE 10) ====================

	private void ProcessBossFightMode(double delta, float jarak, Vector2 arahKePlayer)
	{
		// Hysteresis HP untuk mode agresif / Desperation (<= 30% masuk, > 40% keluar)
		float hpRatio = MaxHp > 0 ? (float)CurrentHp / MaxHp : 0f;
		if (!IsDesperationMode && hpRatio <= 0.30f)
		{
			IsDesperationMode = true;
			EmitSignal(SignalName.DesperationStarted);
		}
		else if (IsDesperationMode && hpRatio > 0.40f)
		{
			IsDesperationMode = false;
		}

		// Transisi state FSM menggunakan 2 ambang jarak (hysteresis)
		if (!_isAggro)
		{
			if (jarak <= DetectionRange)
			{
				_isAggro = true;
				CurrentState = ShadowAiState.Chase;
				EmitSignal(SignalName.BattleStarted);
			}
			else
			{
				CurrentState = ShadowAiState.Idle;
				Velocity = Vector2.Zero;
				return;
			}
		}

		switch (CurrentState)
		{
			case ShadowAiState.Idle:
				if (jarak <= DetectionRange) CurrentState = ShadowAiState.Chase;
				Velocity = Vector2.Zero;
				break;

			case ShadowAiState.Chase:
				if (jarak > ChaseExitRange && !_isAggro) CurrentState = ShadowAiState.Idle;
				else if (jarak < RetreatDistance) CurrentState = ShadowAiState.Flee;
				else if (jarak <= AttackEnterDistance) CurrentState = ShadowAiState.Attack;

				MoveAlongPath(delta, BossMoveSpeed, arahKePlayer);
				break;

			case ShadowAiState.Flee:
				if (jarak >= RetreatDistance + 18f) CurrentState = ShadowAiState.Attack;
				Velocity = -arahKePlayer * (BossMoveSpeed * 0.9f);
				MoveAndSlide();
				break;

			case ShadowAiState.Attack:
				if (jarak > AttackExitDistance) CurrentState = ShadowAiState.Chase;
				else if (jarak < RetreatDistance) CurrentState = ShadowAiState.Flee;

				Velocity = Vector2.Zero;
				break;
		}

		// Serangan proyektil dengan isyarat visual berkedip (telegraph 0.3-0.5 detik)
		ProcessBossShooting(delta, arahKePlayer);

		// Contact damage jika Player menabrak badan Boss
		_contactDamageTimer += delta;
		for (int i = 0; i < GetSlideCollisionCount(); i++)
		{
			if (GetSlideCollision(i).GetCollider() is BattlePlayer bp && _contactDamageTimer >= 1.0)
			{
				bp.TakeDamage(ProjectileDamage);
				_contactDamageTimer = 0.0;
				break;
			}
		}
	}

	private void ProcessBossShooting(double delta, Vector2 arahKePlayer)
	{
		double interval = IsDesperationMode ? DesperationShootInterval : NormalShootInterval;

		if (_isTelegraphing)
		{
			_telegraphTimer -= delta;

			// Efek berkedip terang sebagai isyarat sebelum menembak
			bool flashOn = Mathf.FloorToInt((float)(_telegraphTimer * 22.0)) % 2 == 0;
			SetSpriteTint(flashOn ? new Color(1.0f, 0.55f, 1.0f, 1f) : _baseSpriteColor);

			if (_telegraphTimer <= 0.0)
			{
				_isTelegraphing = false;
				SetSpriteTint(_baseSpriteColor);
				ShootDarkLight(_lockedAimDirection);
				_shootTimer = 0.0;
			}
			return;
		}

		_shootTimer += delta;
		if (_shootTimer >= interval)
		{
			_isTelegraphing = true;
			_telegraphTimer = TelegraphDuration;
			_lockedAimDirection = arahKePlayer;
		}
	}

	// ==================== PERGERAKAN A* PATHFINDING ====================

	private void MoveAlongPath(double delta, float moveSpeed, Vector2 fallbackDir)
	{
		_pathRefreshTimer -= delta;
		if (_pathfinder != null && _pathRefreshTimer <= 0.0)
		{
			_pathRefreshTimer = 0.18;
			_currentPath = _pathfinder.FindPath(GlobalPosition, _targetPlayer.GlobalPosition);
			_pathIndex = 0;
		}

		Vector2 moveDir = fallbackDir;
		if (_currentPath != null && _pathIndex < _currentPath.Count)
		{
			Vector2 nextPoint = _currentPath[_pathIndex];
			if (GlobalPosition.DistanceTo(nextPoint) <= 6f)
			{
				_pathIndex++;
			}

			if (_pathIndex < _currentPath.Count)
			{
				moveDir = (_currentPath[_pathIndex] - GlobalPosition).Normalized();
			}
		}

		Velocity = moveDir * moveSpeed;
		MoveAndSlide();
	}

	private void UpdateArahMusuh(Vector2 arah)
	{
		if (_animSprite != null)
		{
			if (Mathf.Abs(arah.X) > Mathf.Abs(arah.Y))
			{
				_animSprite.Play(arah.X > 0 ? "idle_kanan" : "idle_kiri");
			}
			else
			{
				_animSprite.Play(arah.Y > 0 ? "idle_bawah" : "idle_atas");
			}
		}
		else if (_normalSprite != null)
		{
			if (Mathf.Abs(arah.X) > Mathf.Abs(arah.Y))
			{
				if (arah.X > 0 && TextureKanan != null) _normalSprite.Texture = TextureKanan;
				else if (arah.X < 0 && TextureKiri != null) _normalSprite.Texture = TextureKiri;
			}
			else
			{
				if (arah.Y > 0 && TextureDepan != null) _normalSprite.Texture = TextureDepan;
				else if (arah.Y < 0 && TextureBelakang != null) _normalSprite.Texture = TextureBelakang;
			}
		}
	}

	private void SetSpriteTint(Color color)
	{
		if (_normalSprite != null) _normalSprite.Modulate = color;
		else if (_animSprite != null) _animSprite.Modulate = color;
	}

	private void ShootDarkLight(Vector2 arah)
	{
		if (ProjectileScene == null || _targetPlayer == null) return;

		var shot = ProjectileScene.Instantiate<LightProjectile>();
		shot.GlobalPosition = GlobalPosition;
		shot.Direction = arah;
		shot.Damage = ProjectileDamage;
		shot.IsPlayerShot = false;

		GetParent().AddChild(shot);
	}

	public void TakeDamage(int damage)
	{
		if (Mode == ShadowEnemyMode.ChaseOnly || CurrentHp <= 0) return;

		if (!_isAggro)
		{
			_isAggro = true;
			EmitSignal(SignalName.BattleStarted);
		}

		CurrentHp = Mathf.Max(0, CurrentHp - damage);
		EmitSignal(SignalName.HpChanged, CurrentHp);

		// Efek kilat singkat saat Boss terkena tembakan cahaya Lana
		SetSpriteTint(Colors.White);
		GetTree().CreateTimer(0.1).Timeout += () =>
		{
			if (GodotObject.IsInstanceValid(this) && !_isTelegraphing)
			{
				SetSpriteTint(_baseSpriteColor);
			}
		};

		if (CurrentHp <= 0)
		{
			IsActive = false;
			EmitSignal(SignalName.EnemyDied);
		}
	}
}
