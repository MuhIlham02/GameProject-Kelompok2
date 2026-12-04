using System;
using Godot;

/// <summary>
/// Mengatur seluruh event cerita di LivingRoom.tscn:
/// Scene 2 (Bayangan pertama), Scene 3 (Pintu Utama ambil makanan),
/// Scene 6 (Chase Sequence + Game Over/Retry), Scene 9 (Ambush -> BossFight),
/// Ending 1 (Good Ending), dan Ending 2 (Bad Ending).
/// </summary>
public partial class LivingRoomController : Node2D
{
	[ExportGroup("Posisi Objek & Event (Bisa diatur di Inspector)")]
	[Export] public Vector2 FrontDoorPos = new Vector2(192, -38);
	[Export] public Vector2 FirstShadowPos = new Vector2(214, 136);
	[Export] public Vector2 ChaseShadowSpawnPos = new Vector2(218, 148);
	[Export] public float ChaseSpeed = 155f;           // Sedikit lebih cepat dari Player (150f)
	[Export] public float ChaseTriggerDistance = 96f;  // Jarak saat Lana mendekat untuk memicu kejaran
	[Export] public Vector2 AmbushTriggerPos = new Vector2(168, 64);
	[Export] public Vector2 AmbushShadowPos = new Vector2(168, 8);
	[Export] public float AmbushTriggerRadius = 56f;

	[ExportGroup("Slot Aset Orisinal Aseprite (Opsional)")]
	[Export] public Texture2D ShadowTexture;

	private InteractableObject _objFrontDoor;
	private PassiveShadow _livingShadow;
	private ShadowEnemy _chaseEnemy;
	private bool _waitingForChaseTrigger = false;
	private bool _ambushTriggered = false;
	private bool _endingRunning = false;
	private bool _chaseGameOverShown = false;

	public override void _Ready()
	{
		DisableOldBossDoorTrigger();
		SetupFrontDoor();
		SetupPassiveShadow();

		CallDeferred(nameof(OnEnterRoom));
	}

	private void DisableOldBossDoorTrigger()
	{
		var oldDoor = GetNodeOrNull<Node>("DoorToBossFight");
		if (oldDoor != null)
		{
			oldDoor.QueueFree();
		}
	}

	private void SetupFrontDoor()
	{
		_objFrontDoor = new InteractableObject
		{
			Name = "ObjFrontDoor",
			ObjectId = "livingroom_front_door",
			PromptText = "[E] Pintu Utama",
			Position = FrontDoorPos,
			IsEnabled = false,
			CustomInteractHandler = HandleFrontDoorInteract
		};

		var col = new CollisionShape2D
		{
			Name = "CollisionShape2D",
			Shape = new RectangleShape2D { Size = new Vector2(36, 26) }
		};
		_objFrontDoor.AddChild(col);
		AddChild(_objFrontDoor);
	}

	private void SetupPassiveShadow()
	{
		_livingShadow = new PassiveShadow
		{
			Name = "LivingRoomShadow",
			Position = FirstShadowPos,
			ShadowTexture = ShadowTexture,
			VanishDistance = 58f,
			VanishOnApproach = true,
			Visible = false
		};
		_livingShadow.ShadowVanished += OnPassiveShadowVanished;
		AddChild(_livingShadow);
	}

	private void OnEnterRoom()
	{
		var gm = GameManager.Instance;
		if (gm == null) return;

		gm.CanPause = true;

		switch (gm.CurrentScene)
		{
			case StoryScene.Scene2_LivingRoomFirstShadow:
				if (!gm.HasFlag("s2_shadow_done"))
				{
					LightingController.Instance?.SetLightingMode(LightingMode.Normal, 4f, true);
					GetTree().CreateTimer(0.35).Timeout += () =>
					{
						LightingController.Instance?.TriggerFlicker(0.9f, LightingMode.Dim, () =>
						{
							_livingShadow.GlobalPosition = FirstShadowPos;
							_livingShadow.VanishOnApproach = true;
							_livingShadow.Appear(true);
						});
					};
				}
				else
				{
					LightingController.Instance?.SetLightingMode(LightingMode.Normal, 4f, true);
				}
				break;

			case StoryScene.Scene6_LivingRoomChase:
				StartScene6ChaseSequence();
				break;

			case StoryScene.Scene9_LivingRoomAmbush:
				LightingController.Instance?.SetLightingMode(LightingMode.Dim, 3f, true);
				break;

			case StoryScene.Ending1_GoodEnding:
				LightingController.Instance?.SetLightingMode(LightingMode.BrightEnding, 4f, true);
				_livingShadow.Visible = false;

				if (!gm.HasFlag("end1_livingroom_seen"))
				{
					gm.SetFlag("end1_livingroom_seen");
					GetTree().CreateTimer(0.4).Timeout += () =>
					{
						DialogueManager.Instance?.StartDialogue("end1_livingroom_normal");
					};
				}
				break;

			case StoryScene.Ending2_BadEnding:
				LightingController.Instance?.SetLightingMode(LightingMode.Dim, 4f, true);
				_livingShadow.GlobalPosition = FirstShadowPos;
				_livingShadow.VanishOnApproach = false;
				_livingShadow.Appear(false);

				if (!gm.HasFlag("end2_livingroom_seen"))
				{
					gm.SetFlag("end2_livingroom_seen");
					GetTree().CreateTimer(0.4).Timeout += () =>
					{
						DialogueManager.Instance?.StartDialogue("end2_livingroom_dim");
					};
				}
				break;

			default:
				LightingController.Instance?.SetLightingMode(LightingMode.Normal, 4f, true);
				break;
		}

		RefreshInteractableStates();
	}

	// ==================== SCENE 6: CHASE SEQUENCE ====================

	private void StartScene6ChaseSequence()
	{
		var gm = GameManager.Instance;
		if (gm == null) return;

		_chaseGameOverShown = false;
		_waitingForChaseTrigger = false;
		LightingController.Instance?.SetLightingMode(LightingMode.HorrorDark, 3f, true);
		gm.SetObjective("Periksa sosok di ruang tengah...");

		PackedScene enemyScene = ResourceLoader.Load<PackedScene>("res://scenes/ShadowEnemy.tscn");
		if (enemyScene == null)
		{
			GD.PrintErr("[LIVINGROOM] Gagal memuat res://scenes/ShadowEnemy.tscn!");
			return;
		}

		_chaseEnemy = enemyScene.Instantiate<ShadowEnemy>();
		_chaseEnemy.Name = "ChaseShadowEnemy";
		_chaseEnemy.GlobalPosition = ChaseShadowSpawnPos;
		_chaseEnemy.Mode = ShadowEnemyMode.ChaseOnly;
		_chaseEnemy.Speed = ChaseSpeed;
		_chaseEnemy.CatchDistance = 20f;
		_chaseEnemy.IsActive = false; // Diam dulu sampai Lana mulai mendekat!

		var col = _chaseEnemy.GetNodeOrNull<CollisionShape2D>("CollisionShape2D");
		if (col != null)
		{
			col.Position = new Vector2(0, 8);
			col.Shape = new RectangleShape2D { Size = new Vector2(12, 8) };
		}

		_chaseEnemy.TextureDepan = ShadowTexture ?? ResourceLoader.Load<Texture2D>("res://assets/Blue_Idle_Front_Down.png");
		_chaseEnemy.TextureBelakang = ShadowTexture ?? ResourceLoader.Load<Texture2D>("res://assets/Blue_Idle_Back_Up.png");
		_chaseEnemy.TextureKiri = ShadowTexture ?? ResourceLoader.Load<Texture2D>("res://assets/Blue_Idle_Left.png");
		_chaseEnemy.TextureKanan = ShadowTexture ?? ResourceLoader.Load<Texture2D>("res://assets/Blue_Idle_Right.png");

		_chaseEnemy.PlayerCaught += OnPlayerCaughtInChase;
		AddChild(_chaseEnemy);

		if (!gm.HasFlag("s6_intro_shown"))
		{
			gm.SetFlag("s6_intro_shown");
			DialogueManager.Instance?.StartDialogue("s6_chase_start", () =>
			{
				// Tetap diam menatap Lana sampai Lana bergerak mendekat
				_waitingForChaseTrigger = true;
			});
		}
		else
		{
			// Saat Retry Scene 6: tetap diam dulu sampai Lana mulai bergerak
			_waitingForChaseTrigger = true;
		}
	}

	private void OnPlayerCaughtInChase()
	{
		if (_chaseGameOverShown) return;
		_chaseGameOverShown = true;
		_waitingForChaseTrigger = false;

		if (GameManager.Instance != null)
		{
			GameManager.Instance.CanPause = false;
		}

		var player = GetTree().GetFirstNodeInGroup("Player") as Player;
		if (player != null)
		{
			player.CanMove = false;
			player.PlayHurtFeedback(0.4);
		}

		CameraShake.Instance?.Shake(6.5f, 4.0f);
		LightingController.Instance?.FlashScreen(new Color(0.75f, 0.02f, 0.08f, 0.55f), 0.35f);

		GetTree().CreateTimer(0.45).Timeout += ShowChaseGameOverScreen;
	}

	private void ShowChaseGameOverScreen()
	{
		FontFile pixelFont = ResourceLoader.Load<FontFile>("res://assets/fonts/boldpixels.ttf");

		var layer = new CanvasLayer { Layer = 15 };
		AddChild(layer);

		var root = new Control();
		root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		layer.AddChild(root);

		var bg = new ColorRect { Color = new Color(0.05f, 0.02f, 0.04f, 0.85f) };
		bg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		root.AddChild(bg);

		var vbox = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		vbox.SetAnchorsPreset(Control.LayoutPreset.Center);
		vbox.OffsetLeft = -260;
		vbox.OffsetRight = 260;
		vbox.OffsetTop = -110;
		vbox.OffsetBottom = 110;
		vbox.AddThemeConstantOverride("separation", 16);
		root.AddChild(vbox);

		var title = new Label
		{
			Text = "GAME OVER",
			HorizontalAlignment = HorizontalAlignment.Center
		};
		if (pixelFont != null) title.AddThemeFontOverride("font", pixelFont);
		title.AddThemeFontSizeOverride("font_size", 42);
		title.AddThemeColorOverride("font_color", new Color(0.92f, 0.25f, 0.30f, 1f));
		vbox.AddChild(title);

		var subtitle = new Label
		{
			Text = "Sosok bayangan berhasil menangkapmu.\nCepat lari menuju pintu kamar tidur tanpa tersangkut!",
			HorizontalAlignment = HorizontalAlignment.Center,
			AutowrapMode = TextServer.AutowrapMode.WordSmart
		};
		if (pixelFont != null) subtitle.AddThemeFontOverride("font", pixelFont);
		subtitle.AddThemeFontSizeOverride("font_size", 16);
		subtitle.AddThemeColorOverride("font_color", new Color(0.90f, 0.90f, 0.92f, 1f));
		vbox.AddChild(subtitle);

		var btnRetry = new Button
		{
			Text = "RETRY (SCENE 6)",
			CustomMinimumSize = new Vector2(220, 44),
			SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter
		};
		if (pixelFont != null) btnRetry.AddThemeFontOverride("font", pixelFont);
		btnRetry.AddThemeFontSizeOverride("font_size", 20);
		btnRetry.Pressed += () =>
		{
			GameManager.Instance?.RetryChaseScene();
		};
		vbox.AddChild(btnRetry);
	}

	// ==================== INTERAKSI & EVENT LAINNYA ====================

	private void RefreshInteractableStates()
	{
		_objFrontDoor.IsEnabled = false;

		var gm = GameManager.Instance;
		if (gm == null) return;

		if (gm.CurrentScene == StoryScene.Scene3_KitchenOrderFood &&
			gm.HasFlag("s3_food_arrived") &&
			!gm.HasFlag("s3_took_food"))
		{
			_objFrontDoor.PromptText = "[E] Pintu Utama";
			_objFrontDoor.IsEnabled = true;
		}
		else if (gm.CurrentScene == StoryScene.Ending1_GoodEnding &&
				 gm.HasFlag("end1_replied") &&
				 !_endingRunning)
		{
			_objFrontDoor.PromptText = "[E] Keluar Rumah";
			_objFrontDoor.IsEnabled = true;
		}
	}

	private void OnPassiveShadowVanished()
	{
		var gm = GameManager.Instance;
		if (gm == null) return;

		if (gm.CurrentScene == StoryScene.Scene2_LivingRoomFirstShadow && !gm.HasFlag("s2_shadow_done"))
		{
			gm.SetFlag("s2_shadow_done");
			LightingController.Instance?.SetLightingMode(LightingMode.Normal, 3.5f);

			DialogueManager.Instance?.StartDialogue("s2_first_shadow", () =>
			{
				gm.SetStoryScene(StoryScene.Scene3_KitchenOrderFood);
			});
		}
	}

	public override void _Process(double delta)
	{
		var gm = GameManager.Instance;
		if (gm == null || gm.IsDialogueActive) return;

		Node2D player = GetTree().GetFirstNodeInGroup("Player") as Node2D;
		if (player == null) return;

		// SCENE 6: Bayangan diam dulu, baru mulai mengejar ketika Lana bergerak mendekat / naik
		if (_waitingForChaseTrigger && !_chaseGameOverShown && GodotObject.IsInstanceValid(_chaseEnemy))
		{
			float jarakKeBayangan = player.GlobalPosition.DistanceTo(_chaseEnemy.GlobalPosition);
			if (jarakKeBayangan <= ChaseTriggerDistance || player.GlobalPosition.Y < 118f)
			{
				_waitingForChaseTrigger = false;
				CameraShake.Instance?.Shake(3.0f, 7.0f);
				gm.SetObjective("Cepat lari masuk ke kamar tidur!");
				_chaseEnemy.StartChaseImmediately();
			}
		}

		// SCENE 9: Ambush di tengah ruang tengah
		if (!_ambushTriggered && gm.CurrentScene == StoryScene.Scene9_LivingRoomAmbush)
		{
			if (player.GlobalPosition.DistanceTo(AmbushTriggerPos) <= AmbushTriggerRadius)
			{
				TriggerScene9Ambush(player);
			}
		}
	}

	private void TriggerScene9Ambush(Node2D player)
	{
		_ambushTriggered = true;
		var gm = GameManager.Instance;
		if (gm == null) return;

		gm.CanPause = false;
		LightingController.Instance?.TriggerFlicker(0.8f, LightingMode.HorrorDark, () =>
		{
			_livingShadow.GlobalPosition = AmbushShadowPos;
			_livingShadow.VanishOnApproach = false;
			_livingShadow.Appear(true);
			_livingShadow.WalkTo(player.GlobalPosition + new Vector2(0, -24), 38f);

			CameraShake.Instance?.Shake(3.0f, 6.0f);

			DialogueManager.Instance?.StartDialogue("s9_livingroom_ambush", () =>
			{
				CameraShake.Instance?.Shake(6.5f, 4.0f);
				LightingController.Instance?.FlashScreen(new Color(0.28f, 0.0f, 0.38f, 0.65f), 0.3f);

				LightingController.Instance?.FadeOverlay(Colors.Black, 1.0f, () =>
				{
					gm.SetStoryScene(StoryScene.Scene10_BossFight);
					gm.ChangeScene(GameManager.SceneBossFight, "SpawnFromLivingRoom");
					LightingController.Instance?.ClearOverlay(0.6f);
				});
			});
		});
	}

	private bool HandleFrontDoorInteract()
	{
		var gm = GameManager.Instance;
		if (gm == null) return false;

		if (gm.CurrentScene == StoryScene.Scene3_KitchenOrderFood && gm.HasFlag("s3_food_arrived"))
		{
			if (!gm.HasFlag("s3_driver_checked"))
			{
				gm.SetFlag("s3_driver_checked");
				DialogueManager.Instance?.StartDialogue("s3_door_driver_waiting", () =>
				{
					gm.SetObjective("Ambil makanan di depan pintu utama.");
				});
				return true;
			}

			if (!gm.HasFlag("s3_took_food"))
			{
				gm.SetFlag("s3_took_food");
				RefreshInteractableStates();
				DialogueManager.Instance?.StartDialogue("s3_door_take_food", () =>
				{
					gm.SetStoryScene(StoryScene.Scene4_KitchenEatAndShadow);
				});
				return true;
			}
		}

		if (gm.CurrentScene == StoryScene.Ending1_GoodEnding && gm.HasFlag("end1_replied") && !_endingRunning)
		{
			_endingRunning = true;
			RefreshInteractableStates();
			gm.CanPause = false;

			LightingController.Instance?.FadeOverlay(new Color(1.0f, 0.97f, 0.90f, 1.0f), 1.6f);
			DialogueManager.Instance?.StartDialogue("end1_front_door", ShowGoodEndingScreen);
			return true;
		}

		return false;
	}

	private void ShowGoodEndingScreen()
	{
		FontFile pixelFont = ResourceLoader.Load<FontFile>("res://assets/fonts/boldpixels.ttf");

		var layer = new CanvasLayer { Layer = 15 };
		AddChild(layer);

		var root = new Control();
		root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		layer.AddChild(root);

		var bg = new ColorRect { Color = new Color(0.96f, 0.93f, 0.87f, 0.96f) };
		bg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		root.AddChild(bg);

		var vbox = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		vbox.SetAnchorsPreset(Control.LayoutPreset.Center);
		vbox.OffsetLeft = -330;
		vbox.OffsetRight = 330;
		vbox.OffsetTop = -150;
		vbox.OffsetBottom = 150;
		vbox.AddThemeConstantOverride("separation", 18);
		root.AddChild(vbox);

		var title = new Label
		{
			Text = "ENDING 1 — GOOD ENDING",
			HorizontalAlignment = HorizontalAlignment.Center
		};
		if (pixelFont != null) title.AddThemeFontOverride("font", pixelFont);
		title.AddThemeFontSizeOverride("font_size", 34);
		title.AddThemeColorOverride("font_color", new Color(0.18f, 0.36f, 0.28f, 1f));
		vbox.AddChild(title);

		var desc = new Label
		{
			Text = "Lana akhirnya membuka pintu dan memilih untuk tidak menghadapi rasa takutnya sendirian.\n\nMengakui bahwa kita membutuhkan bantuan bukanlah kelemahan — itu adalah langkah pertama untuk pulih.",
			HorizontalAlignment = HorizontalAlignment.Center,
			AutowrapMode = TextServer.AutowrapMode.WordSmart
		};
		if (pixelFont != null) desc.AddThemeFontOverride("font", pixelFont);
		desc.AddThemeFontSizeOverride("font_size", 18);
		desc.AddThemeColorOverride("font_color", new Color(0.18f, 0.16f, 0.20f, 1f));
		vbox.AddChild(desc);

		var btnMenu = new Button
		{
			Text = "KEMBALI KE MENU UTAMA",
			CustomMinimumSize = new Vector2(260, 44),
			SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter
		};
		if (pixelFont != null) btnMenu.AddThemeFontOverride("font", pixelFont);
		btnMenu.AddThemeFontSizeOverride("font_size", 18);
		btnMenu.Pressed += () =>
		{
			LightingController.Instance?.ClearOverlay(0.2f);
			GameManager.Instance?.ChangeScene(GameManager.SceneMainMenu);
		};
		vbox.AddChild(btnMenu);
	}
}
