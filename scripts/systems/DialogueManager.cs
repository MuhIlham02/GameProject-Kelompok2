using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;

public class DialogueLine
{
	public string Speaker { get; set; } = "";
	public string Text { get; set; } = "";
}

/// <summary>
/// Autoload pengelola kotak dialog/monolog global dengan efek ketik (typewriter).
/// </summary>
public partial class DialogueManager : CanvasLayer
{
	public static DialogueManager Instance { get; private set; }

	[Export] public float CharsPerSecond = 45f;

	[Signal] public delegate void DialogueStartedEventHandler(string dialogueId);
	[Signal] public delegate void DialogueFinishedEventHandler(string dialogueId);

	public bool IsPlaying { get; private set; } = false;

	private Dictionary<string, List<DialogueLine>> _dialogues = new();
	private List<DialogueLine> _currentLines = new();
	private int _currentIndex = 0;
	private string _currentDialogueId = "";
	private Action _onFinishedCallback;

	private PanelContainer _panel;
	private Label _speakerLabel;
	private Label _textLabel;
	private Label _hintLabel;

	private float _visibleCharFloat = 0f;
	private bool _isTyping = false;
	private double _inputCooldown = 0.0;
	private double _blinkTimer = 0.0;

	public override void _Ready()
	{
		Instance = this;
		Layer = 8; // Di bawah PauseMenu (layer 10) supaya PauseMenu tetap di atas

		LoadDialoguesFromJson("res://dialogues/story_dialogues.json");
		BuildDialogueUI();
		Visible = false;
	}

	private void LoadDialoguesFromJson(string path)
	{
		if (!FileAccess.FileExists(path))
		{
			GD.PrintErr($"[DIALOGUE] File JSON tidak ditemukan: {path}");
			return;
		}

		using var file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
		string jsonText = file.GetAsText();

		try
		{
			var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
			_dialogues = JsonSerializer.Deserialize<Dictionary<string, List<DialogueLine>>>(jsonText, options)
						 ?? new Dictionary<string, List<DialogueLine>>();
			GD.Print($"[DIALOGUE] Berhasil memuat {_dialogues.Count} blok dialog dari JSON.");
		}
		catch (Exception ex)
		{
			GD.PrintErr($"[DIALOGUE] Gagal membaca JSON: {ex.Message}");
		}
	}

	private void BuildDialogueUI()
	{
		FontFile pixelFont = ResourceLoader.Load<FontFile>("res://assets/fonts/boldpixels.ttf");

		var root = new Control();
		root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		root.MouseFilter = Control.MouseFilterEnum.Ignore;
		AddChild(root);

		_panel = new PanelContainer();
		_panel.AnchorLeft = 0.08f;
		_panel.AnchorRight = 0.92f;
		_panel.AnchorTop = 0.72f;
		_panel.AnchorBottom = 0.96f;
		_panel.OffsetLeft = 0;
		_panel.OffsetRight = 0;
		_panel.OffsetTop = 0;
		_panel.OffsetBottom = 0;

		// Styling panel sementara (nanti bisa diganti StyleBoxTexture dengan aset UI Aseprite orisinal)
		var panelStyle = new StyleBoxFlat
		{
			BgColor = new Color(0.06f, 0.05f, 0.08f, 0.92f),
			BorderColor = new Color(0.82f, 0.80f, 0.86f, 0.9f),
			BorderWidthLeft = 3,
			BorderWidthRight = 3,
			BorderWidthTop = 3,
			BorderWidthBottom = 3,
			CornerRadiusTopLeft = 4,
			CornerRadiusTopRight = 4,
			CornerRadiusBottomLeft = 4,
			CornerRadiusBottomRight = 4
		};
		_panel.AddThemeStyleboxOverride("panel", panelStyle);
		root.AddChild(_panel);

		var margin = new MarginContainer();
		margin.AddThemeConstantOverride("margin_left", 22);
		margin.AddThemeConstantOverride("margin_right", 22);
		margin.AddThemeConstantOverride("margin_top", 14);
		margin.AddThemeConstantOverride("margin_bottom", 12);
		_panel.AddChild(margin);

		var vbox = new VBoxContainer();
		vbox.AddThemeConstantOverride("separation", 8);
		margin.AddChild(vbox);

		_speakerLabel = new Label();
		if (pixelFont != null) _speakerLabel.AddThemeFontOverride("font", pixelFont);
		_speakerLabel.AddThemeFontSizeOverride("font_size", 22);
		vbox.AddChild(_speakerLabel);

		_textLabel = new Label();
		if (pixelFont != null) _textLabel.AddThemeFontOverride("font", pixelFont);
		_textLabel.AddThemeFontSizeOverride("font_size", 18);
		_textLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		_textLabel.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
		_textLabel.AddThemeColorOverride("font_color", new Color(0.95f, 0.95f, 0.95f, 1f));
		vbox.AddChild(_textLabel);

		_hintLabel = new Label
		{
			Text = "[E / Space / Klik] Lanjut",
			HorizontalAlignment = HorizontalAlignment.Right
		};
		if (pixelFont != null) _hintLabel.AddThemeFontOverride("font", pixelFont);
		_hintLabel.AddThemeFontSizeOverride("font_size", 13);
		_hintLabel.AddThemeColorOverride("font_color", new Color(0.7f, 0.7f, 0.78f, 0.9f));
		vbox.AddChild(_hintLabel);
	}

	/// <summary>
	/// Memulai dialog berdasarkan ID yang ada di story_dialogues.json.
	/// </summary>
	public void StartDialogue(string dialogueId, Action onFinished = null)
	{
		if (!_dialogues.TryGetValue(dialogueId, out var lines) || lines == null || lines.Count == 0)
		{
			GD.PrintErr($"[DIALOGUE] ID dialog '{dialogueId}' tidak ditemukan di JSON.");
			onFinished?.Invoke();
			return;
		}

		BeginLines(dialogueId, lines, onFinished);
	}

	/// <summary>
	/// Memulai monolog/pesan singkat langsung tanpa perlu ID JSON (mis. pintu terkunci).
	/// </summary>
	public void StartCustomDialogue(string speaker, string text, Action onFinished = null)
	{
		var lines = new List<DialogueLine>
		{
			new DialogueLine { Speaker = speaker, Text = text }
		};
		BeginLines("custom", lines, onFinished);
	}

	private void BeginLines(string dialogueId, List<DialogueLine> lines, Action onFinished)
	{
		_currentDialogueId = dialogueId;
		_currentLines = lines;
		_currentIndex = 0;
		_onFinishedCallback = onFinished;
		_inputCooldown = 0.15; // Mencegah tombol E pemicu interaksi langsung men-skip baris pertama

		IsPlaying = true;
		Visible = true;

		if (GameManager.Instance != null)
		{
			GameManager.Instance.IsDialogueActive = true;
		}

		EmitSignal(SignalName.DialogueStarted, dialogueId);
		ShowCurrentLine();
	}

	private void ShowCurrentLine()
	{
		DialogueLine line = _currentLines[_currentIndex];
		_speakerLabel.Text = line.Speaker;
		_speakerLabel.AddThemeColorOverride("font_color", GetSpeakerColor(line.Speaker));

		_textLabel.Text = line.Text;
		_textLabel.VisibleCharacters = 0;
		_visibleCharFloat = 0f;
		_isTyping = true;
		_hintLabel.Visible = false;
	}

	private static Color GetSpeakerColor(string speaker)
	{
		if (string.IsNullOrEmpty(speaker)) return Colors.White;
		if (speaker.Contains("Bayangan")) return new Color(0.85f, 0.42f, 1.0f, 1f);
		if (speaker.Contains("Diana") || speaker.Contains("Teman")) return new Color(0.50f, 0.85f, 1.0f, 1f);
		if (speaker.Contains("Narasi")) return new Color(0.72f, 0.75f, 0.80f, 1f);
		return new Color(1.0f, 0.94f, 0.78f, 1f); // Lana
	}

	public override void _Process(double delta)
	{
		if (!IsPlaying || GetTree().Paused) return;

		if (_inputCooldown > 0.0)
		{
			_inputCooldown -= delta;
		}

		if (_isTyping)
		{
			_visibleCharFloat += CharsPerSecond * (float)delta;
			int charCount = Mathf.FloorToInt(_visibleCharFloat);

			if (charCount >= _textLabel.Text.Length)
			{
				_textLabel.VisibleCharacters = -1;
				_isTyping = false;
				_hintLabel.Visible = true;
			}
			else
			{
				_textLabel.VisibleCharacters = charCount;
			}
		}
		else
		{
			_blinkTimer += delta * 4.0;
			float alpha = 0.5f + 0.5f * Mathf.Sin((float)_blinkTimer);
			_hintLabel.Modulate = new Color(1f, 1f, 1f, alpha);
		}
	}

	public override void _Input(InputEvent @event)
	{
		if (!IsPlaying || GetTree().Paused || _inputCooldown > 0.0) return;

		bool advancePressed =
			@event.IsActionPressed("Interact") ||
			@event.IsActionPressed("Dodge") ||
			@event.IsActionPressed("Attack") ||
			@event.IsActionPressed("ui_accept");

		if (!advancePressed) return;

		GetViewport().SetInputAsHandled();

		if (_isTyping)
		{
			// Tekan sekali saat masih mengetik -> langsung tampilkan kalimat penuh
			_textLabel.VisibleCharacters = -1;
			_isTyping = false;
			_hintLabel.Visible = true;
		}
		else
		{
			_currentIndex++;
			if (_currentIndex < _currentLines.Count)
			{
				ShowCurrentLine();
			}
			else
			{
				FinishDialogue();
			}
		}
	}

	private void FinishDialogue()
	{
		string finishedId = _currentDialogueId;
		Action callback = _onFinishedCallback;

		IsPlaying = false;
		Visible = false;
		_currentLines = new List<DialogueLine>();
		_onFinishedCallback = null;

		if (GameManager.Instance != null)
		{
			GameManager.Instance.IsDialogueActive = false;
		}

		EmitSignal(SignalName.DialogueFinished, finishedId);
		callback?.Invoke();
	}
}
