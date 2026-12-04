using System;
using Godot;

/// <summary>
/// Mengatur keseluruhan alur Boss Fight (Scene 10) sesuai GDD Bagian 3.4:
/// - Intro dialog -> Tahap 1 Survival (18 detik, canAttack = false)
/// - Detik 18: Cahaya Keberanian meluncur ke Lana -> Tahap 2 Combat (canAttack = true)
/// - HP Boss <= 30%: Tahap 3 Desperation (dialog + tembakan 0.6 detik)
/// - HP Boss == 0 -> Ending 1 (Good Ending di LivingRoom)
/// - HP Lana == 0 -> Ending 2 (Bad Ending di LivingRoom, tanpa Retry)
/// </summary>
public partial class BossFightController : Node2D
{
	[Export] public double SurvivalDurationSeconds = 18.0; // Sesuai GDD Bagian 3.4b
	[Export] public Color ArenaAmbientColor = new Color(0.34f, 0.28f, 0.36f, 1f);
	[Export] public float PlayerLightScale = 1.6f;
	[Export] public Vector2 BossStartPos = new Vector2(0, 55);

	private BattlePlayer _player;
	private ShadowEnemy _boss;
	private BattleUI _battleUI;

	private bool _isSurvivalPhase = false;
	private double _survivalTimeLeft = 18.0;
	private bool _desperationTriggered = false;
	private bool _battleEnded = false;

	public override void _Ready()
	{
		DisableArenaDoor();

		_player = GetNodeOrNull<BattlePlayer>("Player");
		_boss = GetNodeOrNull<ShadowEnemy>("ShadowEnemy");
		_battleUI = GetNodeOrNull<BattleUI>("CanvasLayer/BattleUI");

		SetupBattleEntities();
		CallDeferred(nameof(StartBossIntro));
	}

	private void DisableArenaDoor()
	{
		var doorArea = GetNodeOrNull<Area2D>("DoorToBossFight/InteractionArea");
		if (doorArea != null)
		{
			doorArea.QueueFree();
		}
	}

	private void SetupBattleEntities()
	{
		if (_player != null)
		{
			_player.MaxHp = 100;
			_player.CurrentHp = 100;
			_player.CanAttack = false;
			_player.IsBattleActive = false;

			// Selalu tempatkan Lana di depan pintu masuk (SpawnFromLivingRoom), termasuk saat tes F6
			var spawnMarker = GetNodeOrNull<Marker2D>("SpawnFromLivingRoom");
			if (spawnMarker != null)
			{
				_player.GlobalPosition = spawnMarker.GlobalPosition;
			}

			_player.HpChanged += (hp) => _battleUI?.UpdatePlayerHp(hp, _player.MaxHp);
			_player.DodgeCooldownChanged += (rem, tot) => _battleUI?.UpdateDodgeCooldown(rem, tot);
			_player.PlayerDied += OnPlayerDied;
		}

		if (_boss != null)
		{
			_boss.GlobalPosition = BossStartPos;
			_boss.Mode = ShadowEnemyMode.BossFight;
			_boss.MaxHp = 100;
			_boss.CurrentHp = 100;
			_boss.ProjectileDamage = 15;
			_boss.NormalShootInterval = 1.0;
			_boss.DesperationShootInterval = 0.6;
			_boss.TelegraphDuration = 0.4;
			_boss.IsActive = false;

			_boss.HpChanged += (hp) => _battleUI?.UpdateEnemyHp(hp, _boss.MaxHp);
			_boss.DesperationStarted += OnBossDesperation;
			_boss.EnemyDied += OnBossDied;
		}
	}

	private void StartBossIntro()
	{
		if (GameManager.Instance != null)
		{
			GameManager.Instance.CanPause = true;
		}

		// Pastikan posisi Lana tetap di depan pintu setelah CallDeferred selesai
		var spawnMarker = GetNodeOrNull<Marker2D>("SpawnFromLivingRoom");
		if (_player != null && spawnMarker != null)
		{
			_player.GlobalPosition = spawnMarker.GlobalPosition;
		}

		var canvasMod = GetNodeOrNull<CanvasModulate>("CanvasModulate");
		if (canvasMod != null)
		{
			canvasMod.Color = ArenaAmbientColor;
		}

		var playerLight = _player?.GetNodeOrNull<PointLight2D>("PointLight2D");
		if (playerLight != null)
		{
			playerLight.TextureScale = PlayerLightScale;
		}

		_battleUI?.UpdatePlayerHp(100, 100);
		_battleUI?.UpdateEnemyHp(100, 100);
		_battleUI?.UpdateDodgeCooldown(0f, 1.2f);
		_battleUI?.ShowBattleHud(false);

		GetTree().CreateTimer(0.45).Timeout += () =>
		{
			DialogueManager.Instance?.StartDialogue("s10_boss_intro", StartPhase1Survival);
		};
	}

	// ==================== TAHAP 1: SURVIVAL PHASE (0 - 18 DETIK) ====================

	private void StartPhase1Survival()
	{
		_isSurvivalPhase = true;
		_survivalTimeLeft = SurvivalDurationSeconds;

		_battleUI?.ShowBattleHud(true);
		_battleUI?.SetPhaseBanner(
			$"BERTAHAN HIDUP: {Mathf.CeilToInt((float)_survivalTimeLeft)} dtk  |  [WASD] Gerak  |  [SPACE] Dodge",
			new Color(0.85f, 0.88f, 1.0f, 1f)
		);

		if (_player != null)
		{
			_player.CanAttack = false;
			_player.IsBattleActive = true;
		}

		_boss?.StartBossBattle();
	}

	public override void _Process(double delta)
	{
		if (!_isSurvivalPhase || _battleEnded || GetTree().Paused) return;
		if (GameManager.Instance != null && GameManager.Instance.IsDialogueActive) return;

		_survivalTimeLeft -= delta;
		int detikTersisa = Mathf.Max(0, Mathf.CeilToInt((float)_survivalTimeLeft));
		_battleUI?.SetPhaseBanner(
			$"BERTAHAN HIDUP: {detikTersisa} dtk  |  [WASD] Gerak  |  [SPACE] Dodge",
			new Color(0.85f, 0.88f, 1.0f, 1f)
		);

		if (_survivalTimeLeft <= 0.0)
		{
			_isSurvivalPhase = false;
			TriggerCourageLight();
		}
	}

	// ==================== TAHAP 2: CAHAYA KEBERANIAN & COMBAT PHASE ====================

	private void TriggerCourageLight()
	{
		if (_battleEnded || _player == null) return;

		ClearAllProjectiles();
		_player.IsBattleActive = false;
		if (_boss != null) _boss.IsActive = false;

		Node2D orb = CreateCourageLightOrb();
		orb.GlobalPosition = _player.GlobalPosition + new Vector2(0, -110);
		AddChild(orb);

		Tween tween = CreateTween();
		tween.TweenProperty(orb, "global_position", _player.GlobalPosition, 1.0f)
			 .SetTrans(Tween.TransitionType.Quad)
			 .SetEase(Tween.EaseType.In);

		tween.Finished += () =>
		{
			if (GodotObject.IsInstanceValid(orb)) orb.QueueFree();

			CameraShake.Instance?.Shake(3.2f, 7.0f);
			LightingController.Instance?.FlashScreen(new Color(1.0f, 0.93f, 0.55f, 0.55f), 0.55f);

			DialogueManager.Instance?.StartDialogue("s10_courage_light", () =>
			{
				if (_battleEnded) return;

				_player.CanAttack = true;
				_player.IsBattleActive = true;
				if (_boss != null) _boss.IsActive = true;

				_battleUI?.SetPhaseBanner(
					"CAHAYA KEBERANIAN AKTIF!  —  [KLIK KIRI] Serang ke Kursor  |  [SPACE] Dodge",
					new Color(1.0f, 0.92f, 0.45f, 1f)
				);
			});
		};
	}

	private static Node2D CreateCourageLightOrb()
	{
		var orb = new Node2D { Name = "CourageLightOrb", ZIndex = 20 };

		var unshaded = new CanvasItemMaterial { LightMode = CanvasItemMaterial.LightModeEnum.Unshaded };

		var outer = new Polygon2D
		{
			Polygon = CreateCirclePolygon(11f, 16),
			Color = new Color(1.0f, 0.88f, 0.35f, 0.45f),
			Material = unshaded
		};
		orb.AddChild(outer);

		var inner = new Polygon2D
		{
			Polygon = CreateCirclePolygon(5.5f, 16),
			Color = new Color(1.0f, 1.0f, 0.90f, 1.0f),
			Material = unshaded
		};
		orb.AddChild(inner);

		return orb;
	}

	private static Vector2[] CreateCirclePolygon(float radius, int segments)
	{
		var pts = new Vector2[segments];
		for (int i = 0; i < segments; i++)
		{
			float angle = (Mathf.Tau / segments) * i;
			pts[i] = new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
		}
		return pts;
	}

	// ==================== TAHAP 3: DESPERATION PHASE (HP BOSS <= 30%) ====================

	private void OnBossDesperation()
	{
		if (_desperationTriggered || _battleEnded) return;
		_desperationTriggered = true;

		ClearAllProjectiles();
		CameraShake.Instance?.Shake(4.0f, 6.0f);
		LightingController.Instance?.FlashScreen(new Color(0.45f, 0.05f, 0.55f, 0.45f), 0.45f);

		_battleUI?.SetPhaseBanner(
			"FASE AKHIR — SOSOK BAYANGAN SEMAKIN AGRESIF!",
			new Color(1.0f, 0.42f, 0.52f, 1f)
		);

		DialogueManager.Instance?.StartDialogue("s10_boss_desperation");
	}

	// ==================== PERCABANGAN ENDING (GOOD / BAD ENDING) ====================

	private void OnBossDied()
	{
		if (_battleEnded) return;
		_battleEnded = true;
		_isSurvivalPhase = false;

		ClearAllProjectiles();
		if (_player != null) _player.IsBattleActive = false;
		if (_boss != null) _boss.IsActive = false;
		if (GameManager.Instance != null) GameManager.Instance.CanPause = false;

		_battleUI?.ShowBattleHud(false);
		CameraShake.Instance?.Shake(5.0f, 5.0f);
		LightingController.Instance?.FlashScreen(new Color(1.0f, 0.96f, 0.85f, 0.70f), 0.6f);

		DialogueManager.Instance?.StartDialogue("s10_boss_defeated", () =>
		{
			if (_boss != null && GodotObject.IsInstanceValid(_boss))
			{
				Tween bossFade = CreateTween();
				bossFade.TweenProperty(_boss, "modulate:a", 0.0f, 0.7f);
			}

			LightingController.Instance?.FadeOverlay(new Color(1.0f, 0.97f, 0.90f, 1.0f), 1.1f, () =>
			{
				GameManager.Instance?.SetStoryScene(StoryScene.Ending1_GoodEnding);
				GameManager.Instance?.ChangeScene(GameManager.SceneLivingRoom, "SpawnFromBossFight");
				LightingController.Instance?.ClearOverlay(0.8f);
			});
		});
	}

	private void OnPlayerDied()
	{
		if (_battleEnded) return;
		_battleEnded = true;
		_isSurvivalPhase = false;

		ClearAllProjectiles();
		if (_player != null) _player.IsBattleActive = false;
		if (_boss != null) _boss.IsActive = false;
		if (GameManager.Instance != null) GameManager.Instance.CanPause = false;

		_battleUI?.ShowBattleHud(false);
		CameraShake.Instance?.Shake(6.0f, 4.0f);

		DialogueManager.Instance?.StartDialogue("s10_player_defeated", () =>
		{
			LightingController.Instance?.FadeOverlay(Colors.Black, 1.2f, () =>
			{
				GameManager.Instance?.SetStoryScene(StoryScene.Ending2_BadEnding);
				GameManager.Instance?.ChangeScene(GameManager.SceneLivingRoom, "SpawnFromBossFight");
				LightingController.Instance?.ClearOverlay(0.8f);
			});
		});
	}

	private void ClearAllProjectiles()
	{
		foreach (Node child in GetChildren())
		{
			if (child is LightProjectile proj)
			{
				proj.QueueFree();
			}
		}
	}
}
