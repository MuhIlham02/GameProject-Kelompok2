using System;
using Godot;

/// <summary>
/// Mengatur objek wastafel, penampakan Cermin Horor (Scene 5), dan suara BRAK di Bathroom.tscn.
/// </summary>
public partial class BathroomController : Node2D
{
	[ExportGroup("Posisi Objek & Event (Bisa diatur di Inspector)")]
	[Export] public Vector2 SinkPos = new Vector2(36, 120);
	[Export] public Vector2 MirrorShadowPos = new Vector2(16, 98);

	[ExportGroup("Slot Aset Orisinal Aseprite (Opsional)")]
	[Export] public Texture2D MirrorHorrorTexture; // Slot aset Cermin Horor / Bayangan Cermin

	private InteractableObject _objSink;
	private PassiveShadow _mirrorShadow;

	public override void _Ready()
	{
		SetupInteractables();
		SetupMirrorShadow();

		CallDeferred(nameof(OnEnterRoom));
	}

	private void SetupInteractables()
	{
		_objSink = new InteractableObject
		{
			Name = "ObjSink",
			ObjectId = "bathroom_sink",
			PromptText = "[E] Wastafel",
			Position = SinkPos,
			IsEnabled = false, // Hanya nyala saat Scene 1 & Scene 5
			CustomInteractHandler = HandleSinkInteract
		};

		var col = new CollisionShape2D
		{
			Name = "CollisionShape2D",
			Shape = new RectangleShape2D { Size = new Vector2(44, 28) }
		};
		_objSink.AddChild(col);
		AddChild(_objSink);
	}

	private void SetupMirrorShadow()
	{
		_mirrorShadow = new PassiveShadow
		{
			Name = "MirrorShadow",
			Position = MirrorShadowPos,
			ShadowTexture = MirrorHorrorTexture,
			VanishOnApproach = false,
			FadeDuration = 0.35f,
			Visible = false
		};
		AddChild(_mirrorShadow);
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
		_objSink.IsEnabled = false;

		var gm = GameManager.Instance;
		if (gm == null) return;

		if (gm.CurrentScene == StoryScene.Scene1_WakeUpAndBathroom && !gm.HasFlag("s1_washed_face"))
		{
			_objSink.IsEnabled = true;
		}
		else if (gm.CurrentScene == StoryScene.Scene5_BathroomMirrorShadow && !gm.HasFlag("s5_mirror_done"))
		{
			_objSink.IsEnabled = true;
		}
	}

	private bool HandleSinkInteract()
	{
		var gm = GameManager.Instance;
		if (gm == null) return false;

		// SCENE 1: Cuci muka normal
		if (gm.CurrentScene == StoryScene.Scene1_WakeUpAndBathroom && !gm.HasFlag("s1_washed_face"))
		{
			gm.SetFlag("s1_washed_face");
			RefreshInteractableStates();

			DialogueManager.Instance?.StartDialogue("s1_wash_face", () =>
			{
				gm.SetObjective("Kembali ke kamar tidur.");
			});
			return true;
		}

		// SCENE 5: Cuci muka -> Lampu berkedip -> Bayangan muncul di cermin -> Suara BRAK dari ruang tengah
		if (gm.CurrentScene == StoryScene.Scene5_BathroomMirrorShadow && !gm.HasFlag("s5_mirror_done"))
		{
			gm.SetFlag("s5_mirror_done");
			RefreshInteractableStates();
			TriggerScene5MirrorScare();
			return true;
		}

		return false;
	}

	private void TriggerScene5MirrorScare()
	{
		var gm = GameManager.Instance;
		if (gm == null) return;

		// Tahan gerak Lana sejenak selama adegan horor cermin berlangsung
		gm.IsDialogueActive = true;

		LightingController.Instance?.TriggerFlicker(0.9f, LightingMode.Dim, () =>
		{
			CameraShake.Instance?.Shake(2.5f, 7.0f);
			LightingController.Instance?.FlashScreen(new Color(0.15f, 0.0f, 0.22f, 0.35f), 0.3f);

			_mirrorShadow.Appear(true);

			// Tahan penampakan di cermin selama 1.8 detik supaya terlihat jelas oleh pemain
			GetTree().CreateTimer(1.8).Timeout += () =>
			{
				LightingController.Instance?.SetLightingMode(LightingMode.Normal, 4.0f);
				_mirrorShadow.Disappear(() =>
				{
					gm.IsDialogueActive = false;

					DialogueManager.Instance?.StartDialogue("s5_mirror_shadow", () =>
					{
						// Suara BRAK!! keras dari ruang tengah + Screen Shake kuat
						CameraShake.Instance?.Shake(5.5f, 5.0f);
						LightingController.Instance?.FlashScreen(new Color(0.05f, 0.0f, 0.08f, 0.55f), 0.35f);

						DialogueManager.Instance?.StartDialogue("s5_loud_bang", () =>
						{
							gm.SetStoryScene(
								StoryScene.Scene6_LivingRoomChase,
								"Keluar ke ruang tengah untuk memeriksa suara keras."
							);
						});
					});
				});
			};
		});
	}
}
