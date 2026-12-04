using Godot;

public partial class PauseMenu : CanvasLayer
{
	private Control _mainBox;
	private Button _btnResume;
	private Button _btnSettings;
	private Button _btnQuit;

	private PanelContainer _settingsPanel;
	private HSlider _sliderMaster;
	private HSlider _sliderBgm;
	private HSlider _sliderSfx;
	private CheckBox _checkFullscreen;

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;

		_mainBox = GetNode<Control>("VBoxContainer");
		_btnResume = GetNode<Button>("VBoxContainer/BtnResume");
		_btnSettings = GetNode<Button>("VBoxContainer/BtnSettings");
		_btnQuit = GetNode<Button>("VBoxContainer/BtnQuit");

		_btnResume.Pressed += OnResumePressed;
		_btnSettings.Pressed += OnSettingsPressed;
		_btnQuit.Pressed += OnQuitPressed;

		BuildSettingsPanel();
		Hide();
	}

	private void BuildSettingsPanel()
	{
		FontFile pixelFont = ResourceLoader.Load<FontFile>("res://assets/fonts/boldpixels.ttf");

		_settingsPanel = new PanelContainer
		{
			Visible = false
		};
		_settingsPanel.SetAnchorsPreset(Control.LayoutPreset.Center);
		_settingsPanel.OffsetLeft = -210;
		_settingsPanel.OffsetRight = 210;
		_settingsPanel.OffsetTop = -155;
		_settingsPanel.OffsetBottom = 155;

		var style = new StyleBoxFlat
		{
			BgColor = new Color(0.08f, 0.06f, 0.10f, 0.95f),
			BorderColor = new Color(0.80f, 0.78f, 0.85f, 0.9f),
			BorderWidthLeft = 3,
			BorderWidthRight = 3,
			BorderWidthTop = 3,
			BorderWidthBottom = 3,
			CornerRadiusTopLeft = 6,
			CornerRadiusTopRight = 6,
			CornerRadiusBottomLeft = 6,
			CornerRadiusBottomRight = 6
		};
		_settingsPanel.AddThemeStyleboxOverride("panel", style);
		AddChild(_settingsPanel);

		var margin = new MarginContainer();
		margin.AddThemeConstantOverride("margin_left", 24);
		margin.AddThemeConstantOverride("margin_right", 24);
		margin.AddThemeConstantOverride("margin_top", 18);
		margin.AddThemeConstantOverride("margin_bottom", 18);
		_settingsPanel.AddChild(margin);

		var vbox = new VBoxContainer();
		vbox.AddThemeConstantOverride("separation", 12);
		margin.AddChild(vbox);

		var title = new Label
		{
			Text = "SETTINGS",
			HorizontalAlignment = HorizontalAlignment.Center
		};
		if (pixelFont != null) title.AddThemeFontOverride("font", pixelFont);
		title.AddThemeFontSizeOverride("font_size", 24);
		title.AddThemeColorOverride("font_color", new Color(1.0f, 0.90f, 0.55f, 1f));
		vbox.AddChild(title);

		float initMaster = AudioManager.Instance?.MasterVolume ?? 0.85f;
		float initBgm = AudioManager.Instance?.BgmVolume ?? 0.70f;
		float initSfx = AudioManager.Instance?.SfxVolume ?? 0.85f;

		_sliderMaster = AddVolumeRow(vbox, pixelFont, "Master Volume", initMaster, (val) =>
		{
			AudioManager.Instance?.SetMasterVolume((float)val);
		});
		_sliderBgm = AddVolumeRow(vbox, pixelFont, "BGM Volume", initBgm, (val) =>
		{
			AudioManager.Instance?.SetBgmVolume((float)val);
		});
		_sliderSfx = AddVolumeRow(vbox, pixelFont, "SFX Volume", initSfx, (val) =>
		{
			AudioManager.Instance?.SetSfxVolume((float)val);
		});

		_checkFullscreen = new CheckBox
		{
			Text = "  Mode Layar Penuh (Fullscreen)",
			ButtonPressed = DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen
		};
		if (pixelFont != null) _checkFullscreen.AddThemeFontOverride("font", pixelFont);
		_checkFullscreen.AddThemeFontSizeOverride("font_size", 15);
		_checkFullscreen.Toggled += (pressed) =>
		{
			DisplayServer.WindowSetMode(pressed
				? DisplayServer.WindowMode.Fullscreen
				: DisplayServer.WindowMode.Windowed);
		};
		vbox.AddChild(_checkFullscreen);

		var btnBack = new Button
		{
			Text = "KEMBALI",
			CustomMinimumSize = new Vector2(160, 38),
			SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter
		};
		if (pixelFont != null) btnBack.AddThemeFontOverride("font", pixelFont);
		btnBack.AddThemeFontSizeOverride("font_size", 18);
		btnBack.Pressed += () =>
		{
			_settingsPanel.Visible = false;
			_mainBox.Visible = true;
		};
		vbox.AddChild(btnBack);
	}

	private static HSlider AddVolumeRow(VBoxContainer parent, FontFile font, string labelText, float initValue, Godot.Range.ValueChangedEventHandler onChanged)
	{
		var row = new VBoxContainer();
		row.AddThemeConstantOverride("separation", 4);
		parent.AddChild(row);

		var lbl = new Label { Text = $"{labelText}: {Mathf.RoundToInt(initValue * 100)}%" };
		if (font != null) lbl.AddThemeFontOverride("font", font);
		lbl.AddThemeFontSizeOverride("font_size", 14);
		row.AddChild(lbl);

		var slider = new HSlider
		{
			MinValue = 0.0,
			MaxValue = 1.0,
			Step = 0.05,
			Value = initValue
		};
		slider.ValueChanged += (val) =>
		{
			lbl.Text = $"{labelText}: {Mathf.RoundToInt((float)val * 100)}%";
			onChanged?.Invoke(val);
		};
		row.AddChild(slider);
		return slider;
	}

	public override void _Process(double delta)
	{
		if (GameManager.Instance != null && !GameManager.Instance.CanPause) return;

		if (Input.IsActionJustPressed("pause") || Input.IsActionJustPressed("ui_cancel"))
		{
			GetViewport().SetInputAsHandled();
			TogglePause();
		}
	}

	private void TogglePause()
	{
		bool isPaused = !GetTree().Paused;
		GetTree().Paused = isPaused;

		if (isPaused)
		{
			_settingsPanel.Visible = false;
			_mainBox.Visible = true;
			Show();
		}
		else
		{
			_settingsPanel.Visible = false;
			Hide();
		}
	}

	private void OnResumePressed()
	{
		GetTree().Paused = false;
		_settingsPanel.Visible = false;
		Hide();
	}

	private void OnSettingsPressed()
	{
		if (_checkFullscreen != null)
		{
			_checkFullscreen.ButtonPressed = DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen;
		}
		_mainBox.Visible = false;
		_settingsPanel.Visible = true;
	}

	private void OnQuitPressed()
	{
		GetTree().Paused = false;
		_settingsPanel.Visible = false;

		if (GameManager.Instance != null)
		{
			GameManager.Instance.ChangeScene(GameManager.SceneMainMenu);
		}
		else
		{
			GameManager.TargetSpawnPoint = "";
			GetTree().ChangeSceneToFile("res://scenes/MainMenu.tscn");
		}
	}
}
