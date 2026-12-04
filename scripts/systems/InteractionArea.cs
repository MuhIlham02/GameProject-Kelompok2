using Godot;

public partial class InteractionArea : Area2D
{
	[Export] public string TargetScenePath = "";
	[Export] public string TargetSpawnPoint = "";
	[Export] public string PromptText = "[E]";
	[Export] public Vector2 PromptOffset = new Vector2(0, -16);

	private bool _isPlayerNear = false;
	private Node2D _promptHolder;
	private Label _promptLabel;
	private double _floatTimer = 0.0;
	private Vector2 _basePromptPos = Vector2.Zero;

	public override void _Ready()
	{
		BodyEntered += OnBodyEntered;
		BodyExited += OnBodyExited;

		BuildPromptUI();
	}

	private void BuildPromptUI()
	{
		// Ambil posisi CollisionShape2D agar pop-up [E] muncul tepat di posisi pintu
		var col = GetNodeOrNull<CollisionShape2D>("CollisionShape2D");
		_basePromptPos = (col != null ? col.Position : Vector2.Zero) + PromptOffset;

		_promptHolder = new Node2D
		{
			Position = _basePromptPos,
			ZIndex = 100,
			Scale = new Vector2(0.32f, 0.32f),
			Visible = false
		};
		AddChild(_promptHolder);

		FontFile pixelFont = ResourceLoader.Load<FontFile>("res://assets/fonts/boldpixels.ttf");
		var unshadedMat = new CanvasItemMaterial
		{
			LightMode = CanvasItemMaterial.LightModeEnum.Unshaded
		};

		_promptLabel = new Label
		{
			Text = PromptText,
			HorizontalAlignment = HorizontalAlignment.Center,
			Position = new Vector2(-40, -14),
			Size = new Vector2(80, 24),
			Material = unshadedMat
		};

		if (pixelFont != null) _promptLabel.AddThemeFontOverride("font", pixelFont);
		_promptLabel.AddThemeFontSizeOverride("font_size", 18);
		_promptLabel.AddThemeColorOverride("font_color", new Color(1.0f, 0.94f, 0.65f, 1f));
		_promptLabel.AddThemeColorOverride("font_outline_color", Colors.Black);
		_promptLabel.AddThemeConstantOverride("outline_size", 5);

		_promptHolder.AddChild(_promptLabel);
	}

	public override void _Process(double delta)
	{
		if (_promptHolder == null) return;

		bool sedangDialog = GameManager.Instance != null && GameManager.Instance.IsDialogueActive;
		bool tampil = _isPlayerNear && !sedangDialog && !GetTree().Paused;
		_promptHolder.Visible = tampil;

		if (tampil)
		{
			// Animasi mengambang halus naik-turun
			_floatTimer += delta * 4.5;
			float offsetY = Mathf.Sin((float)_floatTimer) * 1.5f;
			_promptHolder.Position = _basePromptPos + new Vector2(0, offsetY);
		}
	}

	private void OnBodyEntered(Node2D body)
	{
		if (body.IsInGroup("Player") || body.Name == "Player")
		{
			_isPlayerNear = true;
		}
	}

	private void OnBodyExited(Node2D body)
	{
		if (body.IsInGroup("Player") || body.Name == "Player")
		{
			_isPlayerNear = false;
		}
	}

	public override void _Input(InputEvent @event)
	{
		if (!_isPlayerNear || GetTree().Paused) return;
		if (GameManager.Instance != null && (GameManager.Instance.IsDialogueActive || GameManager.Instance.IsTransitioning)) return;

		if (@event.IsActionPressed("Interact"))
		{
			if (string.IsNullOrEmpty(TargetScenePath)) return;

			GetViewport().SetInputAsHandled();

			// Cek ke GameManager apakah pintu ini boleh dibuka pada fase cerita sekarang
			if (GameManager.Instance != null && !GameManager.Instance.IsDoorAllowed(TargetScenePath, out string lockedReason))
			{
				DialogueManager.Instance?.StartCustomDialogue("Lana", lockedReason);
				return;
			}

			if (GameManager.Instance != null)
			{
				GameManager.Instance.ChangeScene(TargetScenePath, TargetSpawnPoint);
			}
			else
			{
				GameManager.TargetSpawnPoint = TargetSpawnPoint;
				GetTree().ChangeSceneToFile(TargetScenePath);
			}
		}
	}
}
