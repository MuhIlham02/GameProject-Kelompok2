using System;
using Godot;

/// <summary>
/// Mengatur interaksi air minum, kulkas (pesan makanan online), meja makan,
/// serta penampakan Sosok Bayangan di Kitchen.tscn (Scene 3 & Scene 4).
/// </summary>
public partial class KitchenController : Node2D
{
	[ExportGroup("Posisi Objek & Event (Bisa diatur di Inspector)")]
	[Export] public Vector2 WaterPos = new Vector2(364, 110);
	[Export] public Vector2 FridgePos = new Vector2(280, 108);
	[Export] public Vector2 DiningTablePos = new Vector2(328, 132);
	[Export] public Vector2 KitchenShadowPos = new Vector2(388, 148);

	[ExportGroup("Slot Aset Orisinal Aseprite (Opsional)")]
	[Export] public Texture2D ShadowTexture;

	private InteractableObject _objWater;
	private InteractableObject _objFridge;
	private InteractableObject _objDiningTable;
	private PassiveShadow _kitchenShadow;

	public override void _Ready()
	{
		SetupInteractables();
		SetupKitchenShadow();

		CallDeferred(nameof(OnEnterRoom));
	}

	private void SetupInteractables()
	{
		_objWater = CreateInteractable("ObjWater", "kitchen_water", "[E] Minum", WaterPos, new Vector2(36, 26), HandleWaterInteract);
		_objFridge = CreateInteractable("ObjFridge", "kitchen_fridge", "[E] Kulkas", FridgePos, new Vector2(30, 26), HandleFridgeInteract);
		_objDiningTable = CreateInteractable("ObjDiningTable", "kitchen_table", "[E] Makan", DiningTablePos, new Vector2(64, 34), HandleDiningTableInteract);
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

	private void SetupKitchenShadow()
	{
		_kitchenShadow = new PassiveShadow
		{
			Name = "KitchenShadow",
			Position = KitchenShadowPos,
			ShadowTexture = ShadowTexture,
			VanishOnApproach = false,
			FadeDuration = 0.45f,
			Visible = false
		};
		AddChild(_kitchenShadow);
	}

	private void OnEnterRoom()
	{
		var gm = GameManager.Instance;
		if (gm == null) return;

		gm.CanPause = true;

		if (gm.CurrentScene == StoryScene.Ending1_GoodEnding)
		{
			LightingController.Instance?.SetLightingMode(LightingMode.BrightEnding, 4f, true);
		}
		else if (gm.CurrentScene == StoryScene.Ending2_BadEnding)
		{
			LightingController.Instance?.SetLightingMode(LightingMode.Dim, 4f, true);
		}
		else
		{
			LightingController.Instance?.SetLightingMode(LightingMode.Normal, 4f, true);
		}

		RefreshInteractableStates();
	}

	private void RefreshInteractableStates()
	{
		_objWater.IsEnabled = false;
		_objFridge.IsEnabled = false;
		_objDiningTable.IsEnabled = false;

		var gm = GameManager.Instance;
		if (gm == null) return;

		if (gm.CurrentScene == StoryScene.Scene3_KitchenOrderFood)
		{
			if (!gm.HasFlag("s3_drank_water"))
			{
				_objWater.IsEnabled = true;
			}
			else if (!gm.HasFlag("s3_ordered_food"))
			{
				_objFridge.IsEnabled = true;
			}
		}
		else if (gm.CurrentScene == StoryScene.Scene4_KitchenEatAndShadow)
		{
			if (!gm.HasFlag("s4_ate_food"))
			{
				_objDiningTable.IsEnabled = true;
			}
		}
	}

	// ==================== HANDLER INTERAKSI OBJEK ====================

	private bool HandleWaterInteract()
	{
		var gm = GameManager.Instance;
		if (gm == null || gm.CurrentScene != StoryScene.Scene3_KitchenOrderFood || gm.HasFlag("s3_drank_water"))
		{
			return false;
		}

		gm.SetFlag("s3_drank_water");
		RefreshInteractableStates();

		DialogueManager.Instance?.StartDialogue("s3_drink_water", () =>
		{
			gm.SetObjective("Periksa kulkas untuk mencari makanan.");
			RefreshInteractableStates();
		});
		return true;
	}

	private bool HandleFridgeInteract()
	{
		var gm = GameManager.Instance;
		if (gm == null || gm.CurrentScene != StoryScene.Scene3_KitchenOrderFood || gm.HasFlag("s3_ordered_food"))
		{
			return false;
		}

		gm.SetFlag("s3_ordered_food");
		RefreshInteractableStates();

		DialogueManager.Instance?.StartDialogue("s3_fridge_empty", () =>
		{
			gm.SetObjective("Tunggu pesanan makanan tiba...");
			gm.IsDialogueActive = true; // Tahan sebentar menunggu ketukan pintu

			GetTree().CreateTimer(1.5).Timeout += () =>
			{
				gm.IsDialogueActive = false;
				gm.SetFlag("s3_food_arrived");
				CameraShake.Instance?.Shake(2.0f, 8.0f);

				DialogueManager.Instance?.StartDialogue("s3_door_knock", () =>
				{
					gm.SetObjective("Ambil makanan di pintu utama (ruang tengah).");
				});
			};
		});
		return true;
	}

	private bool HandleDiningTableInteract()
	{
		var gm = GameManager.Instance;
		if (gm == null || gm.CurrentScene != StoryScene.Scene4_KitchenEatAndShadow || gm.HasFlag("s4_ate_food"))
		{
			return false;
		}

		gm.SetFlag("s4_ate_food");
		RefreshInteractableStates();

		DialogueManager.Instance?.StartDialogue("s4_eat_and_notif", TriggerScene4KitchenShadow);
		return true;
	}

	private void TriggerScene4KitchenShadow()
	{
		var gm = GameManager.Instance;
		if (gm == null) return;

		gm.IsDialogueActive = true;

		LightingController.Instance?.TriggerFlicker(1.0f, LightingMode.Dim, () =>
		{
			CameraShake.Instance?.Shake(2.0f, 7.0f);
			_kitchenShadow.GlobalPosition = KitchenShadowPos;
			_kitchenShadow.Appear(true);

			// Bayangan berdiri diam di ujung dapur selama 2.2 detik lalu menghilang
			GetTree().CreateTimer(2.2).Timeout += () =>
			{
				_kitchenShadow.Disappear(() =>
				{
					LightingController.Instance?.SetLightingMode(LightingMode.Normal, 3.5f);
					gm.IsDialogueActive = false;

					DialogueManager.Instance?.StartDialogue("s4_kitchen_shadow", () =>
					{
						gm.SetStoryScene(StoryScene.Scene5_BathroomMirrorShadow);
					});
				});
			};
		});
	}
}
