using Godot;

/// <summary>
/// Autoload utilitas untuk menggetarkan Camera2D yang sedang aktif di scene mana pun.
/// Pemakaian: CameraShake.Instance?.Shake(3.5f, 8.0f);
/// </summary>
public partial class CameraShake : Node
{
	public static CameraShake Instance { get; private set; }

	private float _shakeStrength = 0f;
	private float _shakeFade = 8f;
	private readonly RandomNumberGenerator _rng = new();

	public override void _Ready()
	{
		Instance = this;
		_rng.Randomize();
	}

	/// <summary>
	/// Memicu efek screen shake.
	/// strength: kuat getaran dalam piksel (3.0 - 5.0 cocok untuk zoom kamera 5x).
	/// fadeSpeed: seberapa cepat getaran mereda (makin besar makin cepat berhenti).
	/// </summary>
	public void Shake(float strength = 3.5f, float fadeSpeed = 8.0f)
	{
		_shakeStrength = Mathf.Max(_shakeStrength, strength);
		_shakeFade = Mathf.Max(fadeSpeed, 0.1f);
	}

	public override void _Process(double delta)
	{
		Camera2D camera = GetViewport()?.GetCamera2D();
		if (camera == null || !GodotObject.IsInstanceValid(camera)) return;

		if (_shakeStrength > 0.05f)
		{
			_shakeStrength = Mathf.Lerp(_shakeStrength, 0f, _shakeFade * (float)delta);
			camera.Offset = new Vector2(
				_rng.RandfRange(-_shakeStrength, _shakeStrength),
				_rng.RandfRange(-_shakeStrength, _shakeStrength)
			);
		}
		else if (camera.Offset != Vector2.Zero)
		{
			_shakeStrength = 0f;
			camera.Offset = Vector2.Zero;
		}
	}
}
