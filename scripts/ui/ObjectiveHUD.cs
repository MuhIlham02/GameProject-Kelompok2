using Godot;

/// <summary>
/// Autoload HUD yang menampilkan objektif aktif di pojok kiri atas layar.
/// Otomatis sembunyi di MainMenu dan BossFight.
/// </summary>
public partial class ObjectiveHUD : CanvasLayer
{
	public static ObjectiveHUD Instance { get; private set; }

	private PanelContainer _panel;
	private Label _titleLabel;
	private Label _objectiveLabel;

	public override void _Ready()
	{
		Instance = this;
		Layer = 5; // Di bawah DialogueManager (8) dan PauseMenu (10)

		BuildUI();

		if (GameManager.Instance != null)
		{
			GameManager.Instance.ObjectiveChanged += OnObjectiveChanged;
			OnObjectiveChanged(GameManager.Instance.CurrentObjective);
		}
	}

	private void BuildUI()
	{
		FontFile pixelFont = ResourceLoader.Load<FontFile>("res://assets/fonts/boldpixels.ttf");

		var root = new Control();
		root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		root.MouseFilter = Control.MouseFilterEnum.Ignore;
		AddChild(root);

		_panel = new PanelContainer
		{
			Position = new Vector2(20, 18),
			CustomMinimumSize = new Vector2(300, 0),
			MouseFilter = Control.MouseFilterEnum.Ignore
		};

		var style = new StyleBoxFlat
		{
			BgColor = new Color(0.06f, 0.05f, 0.08f, 0.78f),
			BorderColor = new Color(0.75f, 0.72f, 0.80f, 0.75f),
			BorderWidthLeft = 2,
			BorderWidthRight = 2,
			BorderWidthTop = 2,
			BorderWidthBottom = 2,
			CornerRadiusTopLeft = 4,
			CornerRadiusTopRight = 4,
			CornerRadiusBottomLeft = 4,
			CornerRadiusBottomRight = 4
		};
		_panel.AddThemeStyleboxOverride("panel", style);
		root.AddChild(_panel);

		var margin = new MarginContainer();
		margin.AddThemeConstantOverride("margin_left", 14);
		margin.AddThemeConstantOverride("margin_right", 14);
		margin.AddThemeConstantOverride("margin_top", 8);
		margin.AddThemeConstantOverride("margin_bottom", 8);
		_panel.AddChild(margin);

		var vbox = new VBoxContainer();
		vbox.AddThemeConstantOverride("separation", 4);
		margin.AddChild(vbox);

		_titleLabel = new Label
		{
			Text = "OBJEKTIF"
		};
		if (pixelFont != null) _titleLabel.AddThemeFontOverride("font", pixelFont);
		_titleLabel.AddThemeFontSizeOverride("font_size", 14);
		_titleLabel.AddThemeColorOverride("font_color", new Color(1.0f, 0.85f, 0.45f, 1f));
		vbox.AddChild(_titleLabel);

		_objectiveLabel = new Label
		{
			Text = "",
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
			CustomMinimumSize = new Vector2(280, 0)
		};
		if (pixelFont != null) _objectiveLabel.AddThemeFontOverride("font", pixelFont);
		_objectiveLabel.AddThemeFontSizeOverride("font_size", 15);
		_objectiveLabel.AddThemeColorOverride("font_color", new Color(0.95f, 0.95f, 0.95f, 1f));
		vbox.AddChild(_objectiveLabel);
	}

	private void OnObjectiveChanged(string newObjective)
	{
		if (_objectiveLabel != null)
		{
			_objectiveLabel.Text = newObjective ?? "";
		}
	}

	public override void _Process(double delta)
	{
		Node currentScene = GetTree().CurrentScene;
		if (currentScene == null)
		{
			Visible = false;
			return;
		}

		string sceneName = currentScene.Name;
		bool sembunyiDiSceneIni = sceneName == "MainMenu" || sceneName == "BossFight";
		bool adaTeks = _objectiveLabel != null && !string.IsNullOrWhiteSpace(_objectiveLabel.Text);

		Visible = !sembunyiDiSceneIni && adaTeks;
	}
}
