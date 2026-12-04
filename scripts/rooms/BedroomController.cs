using System;
using Godot;

/// <summary>
/// Mengatur seluruh objek interaksi, pencahayaan, dan alur cerita di Bedroom.tscn.
/// Pop-up [E] pada tiap objek hanya aktif saat memang dibutuhkan oleh fase cerita saat itu.
/// </summary>
public partial class BedroomController : Node2D
{
	[ExportGroup("Posisi Objek Interaksi (Bisa diatur di Inspector)")]
	[Export] public Vector2 BedPos = new Vector2(-64, -14);
	[Export] public Vector2 PhonePos = new Vector2(-40, -36);
	[Export] public Vector2 LaptopPos = new Vector2(0, -34);
	[Export] public Vector2 CalendarPos = new Vector2(24, -34);
	[Export] public Vector2 FriendPhotoPos = new Vector2(56, -24);
	[Export] public Vector2 FamilyPhotoPos = new Vector2(-22, -44);

	[ExportGroup("Posisi Event Horor & Aset Opsional")]
	[Export] public Vector2 WallMessagePos = new Vector2(-18, -10);
	[Export] public Vector2 ShadowSpawnPos = new Vector2(36, 12);
	[Export] public Texture2D WallMessageTexture; // Slot aset Aseprite Pesan Dinding (opsional)
	[Export] public Texture2D ShadowTexture;      // Slot aset Aseprite Sosok Bayangan (opsional)

	private InteractableObject _objBed;
	private InteractableObject _objPhone;
	private InteractableObject _objLaptop;
	private InteractableObject _objCalendar;
	private InteractableObject _objFriendPhoto;
	private InteractableObject _objFamilyPhoto;

	private Node2D _wallMessageNode;
	private PassiveShadow _bedroomShadow;
	private bool _isEndingSequenceRunning = false;

	public override void _Ready()
	{
		SetupInteractables();
		SetupWallMessage();
		SetupBedroomShadow();

		CallDeferred(nameof(OnEnterRoom));
	}

	private void SetupInteractables()
	{
		_objBed = CreateInteractable("ObjBed", "bedroom_bed", "[E] Kasur", BedPos, new Vector2(28, 22), HandleBedInteract);
		_objPhone = CreateInteractable("ObjPhone", "bedroom_phone", "[E] HP", PhonePos, new Vector2(22, 22), HandlePhoneInteract);
		_objLaptop = CreateInteractable("ObjLaptop", "bedroom_laptop", "[E] Laptop", LaptopPos, new Vector2(26, 22), HandleLaptopInteract);
		_objCalendar = CreateInteractable("ObjCalendar", "bedroom_calendar", "[E] Kalender", CalendarPos, new Vector2(22, 22), HandleCalendarInteract);
		_objFriendPhoto = CreateInteractable("ObjFriendPhoto", "bedroom_friend_photo", "[E] Foto Teman", FriendPhotoPos, new Vector2(26, 22), HandleFriendPhotoInteract);
		_objFamilyPhoto = CreateInteractable("ObjFamilyPhoto", "bedroom_family_photo", "[E] Foto Keluarga", FamilyPhotoPos, new Vector2(22, 22), HandleFamilyPhotoInteract);
	}

	private InteractableObject CreateInteractable(
		string nodeName,
		string objectId,
		string promptText,
		Vector2 pos,
		Vector2 boxSize,
		Func<bool> handler)
	{
		var obj = new InteractableObject
		{
			Name = nodeName,
			ObjectId = objectId,
			PromptText = promptText,
			Position = pos,
			IsEnabled = false,
			CustomInteractHandler = handler
		};

		var col = new CollisionShape2D
		{
			Name = "CollisionShape2D",
			Shape = new RectangleShape2D { Size = boxSize }
		};
		obj.AddChild(col);
		AddChild(obj);
		return obj;
	}

	private void RefreshInteractableStates()
	{
		_objBed.IsEnabled = false;
		_objPhone.IsEnabled = false;
		_objLaptop.IsEnabled = false;
		_objCalendar.IsEnabled = false;
		_objFriendPhoto.IsEnabled = false;
		_objFamilyPhoto.IsEnabled = false;

		var gm = GameManager.Instance;
		if (gm == null) return;

		switch (gm.CurrentScene)
		{
			case StoryScene.Scene1_WakeUpAndBathroom:
				if (gm.HasFlag("s1_washed_face") && !gm.HasFlag("s1_used_laptop"))
				{
					_objLaptop.IsEnabled = true;
				}
				else if (gm.HasFlag("s1_used_laptop") && !gm.HasFlag("s1_read_phone"))
				{
					_objPhone.IsEnabled = true;
				}
				break;

			case StoryScene.Scene7_BedroomPhoneAndWall:
				if (!gm.HasFlag("s7_bed_done"))
				{
					_objBed.IsEnabled = true;
				}
				break;

			case StoryScene.Scene8_BedroomConfrontAndInvestigate:
				if (gm.HasFlag("s8_can_investigate"))
				{
					_objLaptop.IsEnabled = !gm.HasFlag("s8_laptop");
					_objPhone.IsEnabled = !gm.HasFlag("s8_phone");
					_objCalendar.IsEnabled = !gm.HasFlag("s8_calendar");
					_objFriendPhoto.IsEnabled = !gm.HasFlag("s8_friend_photo");
					_objFamilyPhoto.IsEnabled = !gm.HasFlag("s8_family_photo");
				}
				break;

			case StoryScene.Ending1_GoodEnding:
				if (!gm.HasFlag("end1_replied"))
				{
					_objPhone.IsEnabled = true;
				}
				break;

			case StoryScene.Ending2_BadEnding:
				if (!gm.HasFlag("end2_ignored"))
				{
					_objPhone.IsEnabled = true;
				}
				else if (!_isEndingSequenceRunning)
				{
					_objBed.IsEnabled = true;
				}
				break;
		}
	}

	private void SetupWallMessage()
	{
		_wallMessageNode = new Node2D
		{
			Name = "WallMessageBurden",
			Position = WallMessagePos,
			ZIndex = 4,
			Visible = false
		};
		AddChild(_wallMessageNode);

		if (WallMessageTexture != null)
		{
			var sprite = new Sprite2D { Texture = WallMessageTexture };
			_wallMessageNode.AddChild(sprite);
		}
		else
		{
			FontFile pixelFont = ResourceLoader.Load<FontFile>("res://assets/fonts/boldpixels.ttf");
			var unshaded = new CanvasItemMaterial { LightMode = CanvasItemMaterial.LightModeEnum.Unshaded };

			var label = new Label
			{
				Text = "YOU ARE A BURDEN",
				HorizontalAlignment = HorizontalAlignment.Center,
				Position = new Vector2(-90, -10),
				Size = new Vector2(180, 24),
				Scale = new Vector2(0.42f, 0.42f),
				Material = unshaded
			};
			if (pixelFont != null) label.AddThemeFontOverride("font", pixelFont);
			label.AddThemeFontSizeOverride("font_size", 18);
			label.AddThemeColorOverride("font_color", new Color(0.78f, 0.08f, 0.12f, 0.92f));
			label.AddThemeColorOverride("font_outline_color", Colors.Black);
			label.AddThemeConstantOverride("outline_size", 4);

			_wallMessageNode.AddChild(label);
		}
	}

	private void SetupBedroomShadow()
	{
		_bedroomShadow = new PassiveShadow
		{
			Name = "BedroomShadow",
			Position = ShadowSpawnPos,
			ShadowTexture = ShadowTexture,
			VanishOnApproach = false,
			Visible = false
		};
		AddChild(_bedroomShadow);
	}

	private void OnEnterRoom()
	{
		var gm = GameManager.Instance;
		if (gm == null) return;

		gm.CanPause = true;

		// Jika baru saja berhasil kabur dari kejaran Scene 6, langsung lanjut ke Scene 7!
		if (gm.CurrentScene == StoryScene.Scene6_LivingRoomChase)
		{
			gm.SetStoryScene(StoryScene.Scene7_BedroomPhoneAndWall);
		}

		if (gm.HasFlag("s7_wall_shown") && gm.CurrentScene != StoryScene.Ending1_GoodEnding)
		{
			_wallMessageNode.Visible = true;
		}

		switch (gm.CurrentScene)
		{
			case StoryScene.Scene1_WakeUpAndBathroom:
				LightingController.Instance?.SetLightingMode(LightingMode.Normal, 4f, true);

				if (!gm.HasFlag("s1_woke_up"))
				{
					gm.SetFlag("s1_woke_up");
					GetTree().CreateTimer(0.35).Timeout += () =>
					{
						DialogueManager.Instance?.StartDialogue("s1_wakeup");
					};
				}
				else if (gm.HasFlag("s1_washed_face") && !gm.HasFlag("s1_returned_bedroom"))
				{
					gm.SetFlag("s1_returned_bedroom");
					GetTree().CreateTimer(0.25).Timeout += () =>
					{
						DialogueManager.Instance?.StartDialogue("s1_return_bedroom", () =>
						{
							gm.SetObjective("Kerjakan tugas di laptop (meja kamar).");
							RefreshInteractableStates();
						});
					};
				}
				break;

			case StoryScene.Scene7_BedroomPhoneAndWall:
				LightingController.Instance?.SetLightingMode(LightingMode.Normal, 3f, true);
				if (!gm.HasFlag("s7_entered"))
				{
					gm.SetFlag("s7_entered");
					GetTree().CreateTimer(0.3).Timeout += () =>
					{
						DialogueManager.Instance?.StartDialogue("s7_enter_bedroom");
					};
				}
				break;

			case StoryScene.Scene8_BedroomConfrontAndInvestigate:
				LightingController.Instance?.SetLightingMode(LightingMode.Normal, 3f, true);
				UpdateScene8Objective();
				break;

			case StoryScene.Scene9_LivingRoomAmbush:
				LightingController.Instance?.SetLightingMode(LightingMode.Dim, 3f, true);
				break;

			case StoryScene.Ending1_GoodEnding:
				LightingController.Instance?.SetLightingMode(LightingMode.BrightEnding, 4f, true);
				_wallMessageNode.Visible = false;
				break;

			case StoryScene.Ending2_BadEnding:
				LightingController.Instance?.SetLightingMode(LightingMode.Dim, 4f, true);
				if (!gm.HasFlag("end2_ignored"))
				{
					gm.SetObjective("Periksa notifikasi handphone di dekat kasur.");
				}
				break;

			default:
				LightingController.Instance?.SetLightingMode(LightingMode.Normal, 4f, true);
				break;
		}

		RefreshInteractableStates();
	}

	// ==================== HANDLER INTERAKSI OBJEK ====================

	private bool HandleBedInteract()
	{
		var gm = GameManager.Instance;
		if (gm == null) return false;

		if (gm.CurrentScene == StoryScene.Scene7_BedroomPhoneAndWall && !gm.HasFlag("s7_bed_done"))
		{
			gm.SetFlag("s7_bed_done");
			RefreshInteractableStates();
			DialogueManager.Instance?.StartDialogue("s7_bed_and_call", TriggerScene7WallAndScene8);
			return true;
		}

		if (gm.CurrentScene == StoryScene.Ending2_BadEnding && gm.HasFlag("end2_ignored") && !_isEndingSequenceRunning)
		{
			_isEndingSequenceRunning = true;
			RefreshInteractableStates();
			gm.CanPause = false;

			LightingController.Instance?.SetLightingMode(LightingMode.HorrorDark, 1.5f);
			_bedroomShadow.GlobalPosition = ShadowSpawnPos;
			_bedroomShadow.VanishOnApproach = false;
			_bedroomShadow.Appear(true);

			DialogueManager.Instance?.StartDialogue("end2_bed_sleep", () =>
			{
				LightingController.Instance?.FadeOverlay(Colors.Black, 1.8f, ShowBadEndingScreen);
			});
			return true;
		}

		return false;
	}

	private void TriggerScene7WallAndScene8()
	{
		var gm = GameManager.Instance;
		if (gm == null) return;

		CameraShake.Instance?.Shake(3.5f, 6.0f);
		LightingController.Instance?.FlashScreen(new Color(0.5f, 0.0f, 0.08f, 0.35f), 0.4f);

		LightingController.Instance?.TriggerFlicker(1.3f, LightingMode.Dim, () =>
		{
			gm.SetFlag("s7_wall_shown");
			_wallMessageNode.Visible = true;

			DialogueManager.Instance?.StartDialogue("s7_wall_message", () =>
			{
				gm.SetStoryScene(StoryScene.Scene8_BedroomConfrontAndInvestigate, "");

				_bedroomShadow.GlobalPosition = ShadowSpawnPos;
				_bedroomShadow.VanishOnApproach = false;
				_bedroomShadow.Appear(true);

				Node2D player = GetTree().GetFirstNodeInGroup("Player") as Node2D;
				Vector2 targetPos = player != null
					? player.GlobalPosition + new Vector2(36, 0)
					: new Vector2(-24, -14);

				_bedroomShadow.WalkTo(targetPos, 28f);

				DialogueManager.Instance?.StartDialogue("s8_shadow_bedroom", () =>
				{
					_bedroomShadow.Disappear(() =>
					{
						LightingController.Instance?.SetLightingMode(LightingMode.Normal, 3.0f);
						DialogueManager.Instance?.StartDialogue("s8_after_shadow", () =>
						{
							gm.SetFlag("s8_can_investigate");
							UpdateScene8Objective();
							RefreshInteractableStates();
						});
					});
				});
			});
		});
	}

	private bool HandleLaptopInteract()
	{
		var gm = GameManager.Instance;
		if (gm == null) return false;

		if (gm.CurrentScene == StoryScene.Scene1_WakeUpAndBathroom && gm.HasFlag("s1_washed_face") && !gm.HasFlag("s1_used_laptop"))
		{
			gm.SetFlag("s1_used_laptop");
			RefreshInteractableStates();
			DialogueManager.Instance?.StartDialogue("s1_laptop", () =>
			{
				gm.SetObjective("Periksa handphone di dekat kasur.");
				RefreshInteractableStates();
			});
			return true;
		}

		if (gm.CurrentScene == StoryScene.Scene8_BedroomConfrontAndInvestigate && gm.HasFlag("s8_can_investigate"))
		{
			InspectScene8Object("s8_laptop", "s8_inspect_laptop");
			return true;
		}

		return false;
	}

	private bool HandlePhoneInteract()
	{
		var gm = GameManager.Instance;
		if (gm == null) return false;

		if (gm.CurrentScene == StoryScene.Scene1_WakeUpAndBathroom && gm.HasFlag("s1_used_laptop") && !gm.HasFlag("s1_read_phone"))
		{
			gm.SetFlag("s1_read_phone");
			RefreshInteractableStates();
			DialogueManager.Instance?.StartDialogue("s1_phone_diana", () =>
			{
				gm.SetStoryScene(StoryScene.Scene2_LivingRoomFirstShadow);
				RefreshInteractableStates();
			});
			return true;
		}

		if (gm.CurrentScene == StoryScene.Scene8_BedroomConfrontAndInvestigate && gm.HasFlag("s8_can_investigate"))
		{
			InspectScene8Object("s8_phone", "s8_inspect_phone");
			return true;
		}

		if (gm.CurrentScene == StoryScene.Ending1_GoodEnding && !gm.HasFlag("end1_replied"))
		{
			gm.SetFlag("end1_replied");
			RefreshInteractableStates();
			DialogueManager.Instance?.StartDialogue("end1_phone_reply", () =>
			{
				gm.SetObjective("Keluar rumah melalui pintu utama di ruang tengah.");
			});
			return true;
		}

		if (gm.CurrentScene == StoryScene.Ending2_BadEnding && !gm.HasFlag("end2_ignored"))
		{
			gm.SetFlag("end2_ignored");
			RefreshInteractableStates();
			DialogueManager.Instance?.StartDialogue("end2_phone_ignore", () =>
			{
				gm.SetObjective("Berbaring di kasur.");
				RefreshInteractableStates();
			});
			return true;
		}

		return false;
	}

	private bool HandleCalendarInteract()
	{
		var gm = GameManager.Instance;
		if (gm != null && gm.CurrentScene == StoryScene.Scene8_BedroomConfrontAndInvestigate && gm.HasFlag("s8_can_investigate"))
		{
			InspectScene8Object("s8_calendar", "s8_inspect_calendar");
			return true;
		}
		return false;
	}

	private bool HandleFriendPhotoInteract()
	{
		var gm = GameManager.Instance;
		if (gm != null && gm.CurrentScene == StoryScene.Scene8_BedroomConfrontAndInvestigate && gm.HasFlag("s8_can_investigate"))
		{
			InspectScene8Object("s8_friend_photo", "s8_inspect_friend_photo");
			return true;
		}
		return false;
	}

	private bool HandleFamilyPhotoInteract()
	{
		var gm = GameManager.Instance;
		if (gm != null && gm.CurrentScene == StoryScene.Scene8_BedroomConfrontAndInvestigate && gm.HasFlag("s8_can_investigate"))
		{
			InspectScene8Object("s8_family_photo", "s8_inspect_family_photo");
			return true;
		}
		return false;
	}

	// ==================== LOGIKA INVESTIGASI SCENE 8 ====================

	private void InspectScene8Object(string flagName, string dialogueId)
	{
		var gm = GameManager.Instance;
		if (gm == null) return;

		gm.SetFlag(flagName);
		RefreshInteractableStates();
		DialogueManager.Instance?.StartDialogue(dialogueId, CheckScene8Completion);
	}

	private int GetScene8InspectCount()
	{
		var gm = GameManager.Instance;
		if (gm == null) return 0;

		int count = 0;
		if (gm.HasFlag("s8_laptop")) count++;
		if (gm.HasFlag("s8_phone")) count++;
		if (gm.HasFlag("s8_calendar")) count++;
		if (gm.HasFlag("s8_friend_photo")) count++;
		if (gm.HasFlag("s8_family_photo")) count++;
		return count;
	}

	private void UpdateScene8Objective()
	{
		var gm = GameManager.Instance;
		if (gm == null) return;

		int count = GetScene8InspectCount();
		gm.SetObjective($"Periksa barang-barang di kamarmu ({count}/5).");
	}

	private void CheckScene8Completion()
	{
		var gm = GameManager.Instance;
		if (gm == null || gm.CurrentScene != StoryScene.Scene8_BedroomConfrontAndInvestigate) return;

		int count = GetScene8InspectCount();
		if (count < 5)
		{
			UpdateScene8Objective();
			return;
		}

		CameraShake.Instance?.Shake(2.5f, 7.0f);
		LightingController.Instance?.TriggerFlicker(1.0f, LightingMode.Dim, () =>
		{
			DialogueManager.Instance?.StartDialogue("s9_bedroom_dim", () =>
			{
				gm.SetStoryScene(StoryScene.Scene9_LivingRoomAmbush);
			});
		});
	}

	// ==================== LAYAR PENUTUP BAD ENDING ====================

	private void ShowBadEndingScreen()
	{
		FontFile pixelFont = ResourceLoader.Load<FontFile>("res://assets/fonts/boldpixels.ttf");

		var layer = new CanvasLayer { Layer = 15 };
		AddChild(layer);

		var root = new Control();
		root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		layer.AddChild(root);

		var bg = new ColorRect { Color = new Color(0.03f, 0.02f, 0.04f, 0.96f) };
		bg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		root.AddChild(bg);

		var vbox = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		vbox.SetAnchorsPreset(Control.LayoutPreset.Center);
		vbox.OffsetLeft = -320;
		vbox.OffsetRight = 320;
		vbox.OffsetTop = -140;
		vbox.OffsetBottom = 140;
		vbox.AddThemeConstantOverride("separation", 18);
		root.AddChild(vbox);

		var title = new Label
		{
			Text = "ENDING 2 — BAD ENDING",
			HorizontalAlignment = HorizontalAlignment.Center
		};
		if (pixelFont != null) title.AddThemeFontOverride("font", pixelFont);
		title.AddThemeFontSizeOverride("font_size", 34);
		title.AddThemeColorOverride("font_color", new Color(0.85f, 0.35f, 0.45f, 1f));
		vbox.AddChild(title);

		var desc = new Label
		{
			Text = "Lana memilih tetap bersembunyi di balik pintu dan hidup bersama rasa takutnya.\n\nTerkadang, langkah tersulit bukan melawan dunia — melainkan mengakui bahwa kita butuh bantuan.",
			HorizontalAlignment = HorizontalAlignment.Center,
			AutowrapMode = TextServer.AutowrapMode.WordSmart
		};
		if (pixelFont != null) desc.AddThemeFontOverride("font", pixelFont);
		desc.AddThemeFontSizeOverride("font_size", 18);
		desc.AddThemeColorOverride("font_color", new Color(0.88f, 0.88f, 0.90f, 1f));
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
