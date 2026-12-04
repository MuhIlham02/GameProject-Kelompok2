using System;
using Godot;

public enum LightingMode
{
	Normal,       // Terang normal (Fase 1 awal)
	Dim,          // Remang-remang horor (Fase 2-4 & Bad Ending)
	HorrorDark,   // Gelap mencekam (Chase Scene 6 & Ambush Scene 9)
	BrightEnding, // Terang hangat cerah (Good Ending)
	Blackout      // Hampir gelap total
}

/// <summary>
/// Autoload pengelola pencahayaan ruangan (CanvasModulate), efek flicker berkedip,
/// serta overlay fade/flash layar (Layer 7, tepat di bawah DialogueManager Layer 8).
/// </summary>
public partial class LightingController : CanvasLayer
{
	public static LightingController Instance { get; private set; }

	private ColorRect _overlayRect;
	private Node _lastScene;

	private bool _isControllingModulate = false;
	private Color _targetModulate = new Color(0.55f, 0.53f, 0.52f, 1f);
	private float _lerpSpeed = 4.0f;

	// Variabel untuk efek lampu berkedip (flicker)
	private bool _isFlickering = false;
	private double _flickerTimeLeft = 0.0;
	private double _nextFlickerStep = 0.0;
	private LightingMode _modeAfterFlicker = LightingMode.Dim;
	private Action _onFlickerFinished;
	private readonly RandomNumberGenerator _rng = new();

	public override void _Ready()
	{
		Instance = this;
		Layer = 7; // Di atas ObjectiveHUD (5), di bawah DialogueManager (8) & PauseMenu (10)
		_rng.Randomize();

		_overlayRect = new ColorRect
		{
			Color = new Color(0, 0, 0, 0),
			MouseFilter = Control.MouseFilterEnum.Ignore
		};
		_overlayRect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		AddChild(_overlayRect);
	}

	public override void _Process(double delta)
	{
		Node currentScene = GetTree().CurrentScene;
		if (currentScene != _lastScene)
		{
			// Reset kontrol tiap berpindah ruangan agar tidak membawa flicker dari ruangan sebelumnya
			_lastScene = currentScene;
			_isFlickering = false;
			_isControllingModulate = false;
			_onFlickerFinished = null;
		}

		CanvasModulate mod = GetActiveCanvasModulate();
		if (mod == null) return;

		if (_isFlickering)
		{
			_flickerTimeLeft -= delta;
			_nextFlickerStep -= delta;

			if (_nextFlickerStep <= 0.0)
			{
				_nextFlickerStep = _rng.RandfRange(0.05f, 0.14f);
				bool gelap = _rng.Randf() > 0.45f;
				mod.Color = gelap
					? new Color(0.08f, 0.06f, 0.12f, 1f)
					: new Color(0.52f, 0.50f, 0.52f, 1f);
			}

			if (_flickerTimeLeft <= 0.0)
			{
				_isFlickering = false;
				SetLightingMode(_modeAfterFlicker, 5.0f);

				Action callback = _onFlickerFinished;
				_onFlickerFinished = null;
				callback?.Invoke();
			}
		}
		else if (_isControllingModulate)
		{
			mod.Color = mod.Color.Lerp(_targetModulate, Mathf.Clamp(_lerpSpeed * (float)delta, 0f, 1f));
		}
	}

	/// <summary>
	/// Mengubah suasana pencahayaan ruangan (CanvasModulate) secara halus atau instan.
	/// </summary>
	public void SetLightingMode(LightingMode mode, float transitionSpeed = 4.0f, bool instant = false)
	{
		_isFlickering = false;
		_targetModulate = GetModeColor(mode);
		_lerpSpeed = transitionSpeed;
		_isControllingModulate = true;

		if (instant)
		{
			CanvasModulate mod = GetActiveCanvasModulate();
			if (mod != null) mod.Color = _targetModulate;
		}
	}

	/// <summary>
	/// Memicu lampu ruangan berkedip-kedip horor selama beberapa detik lalu menetap ke endMode.
	/// </summary>
	public void TriggerFlicker(float duration = 1.2f, LightingMode endMode = LightingMode.Dim, Action onFinished = null)
	{
		_isFlickering = true;
		_isControllingModulate = true;
		_flickerTimeLeft = duration;
		_nextFlickerStep = 0.0;
		_modeAfterFlicker = endMode;
		_onFlickerFinished = onFinished;
	}

	/// <summary>
	/// Memunculkan kilatan layar sesaat (mis. kilat merah/gelap horor atau kilat cahaya).
	/// </summary>
	public void FlashScreen(Color flashColor, float duration = 0.35f)
	{
		if (_overlayRect == null) return;

		_overlayRect.Color = flashColor;
		Tween tween = CreateTween();
		tween.TweenProperty(_overlayRect, "color:a", 0.0f, duration);
	}

	/// <summary>
	/// Memudarkan layar ke warna tertentu (mis. hitam untuk transisi/Bad Ending, putih hangat untuk Good Ending).
	/// </summary>
	public void FadeOverlay(Color targetColor, float duration = 0.7f, Action onFinished = null)
	{
		if (_overlayRect == null)
		{
			onFinished?.Invoke();
			return;
		}

		Tween tween = CreateTween();
		tween.TweenProperty(_overlayRect, "color", targetColor, duration);
		if (onFinished != null)
		{
			tween.Finished += () => onFinished.Invoke();
		}
	}

	/// <summary>
	/// Menghilangkan overlay fade (kembali transparan penuh).
	/// </summary>
	public void ClearOverlay(float duration = 0.5f)
	{
		if (_overlayRect == null) return;

		Color clear = new Color(_overlayRect.Color.R, _overlayRect.Color.G, _overlayRect.Color.B, 0f);
		Tween tween = CreateTween();
		tween.TweenProperty(_overlayRect, "color", clear, duration);
	}

	private CanvasModulate GetActiveCanvasModulate()
	{
		return GetTree().CurrentScene?.GetNodeOrNull<CanvasModulate>("CanvasModulate");
	}

	public static Color GetModeColor(LightingMode mode)
	{
		return mode switch
		{
			LightingMode.Normal => new Color(0.58f, 0.56f, 0.54f, 1f),
			LightingMode.Dim => new Color(0.22f, 0.20f, 0.25f, 1f),
			LightingMode.HorrorDark => new Color(0.10f, 0.08f, 0.14f, 1f),
			LightingMode.BrightEnding => new Color(0.92f, 0.90f, 0.84f, 1f),
			LightingMode.Blackout => new Color(0.02f, 0.02f, 0.03f, 1f),
			_ => new Color(0.58f, 0.56f, 0.54f, 1f)
		};
	}
}
