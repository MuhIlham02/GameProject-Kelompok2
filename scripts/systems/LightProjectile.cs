using Godot;

/// <summary>
/// Proyektil Cahaya Keberanian (milik Lana, Damage 10) dan proyektil gelap (milik Bayangan, Damage 15).
/// Otomatis hancur saat mengenai target atau membentur dinding arena.
/// </summary>
public partial class LightProjectile : Area2D
{
	[Export] public float Speed = 280f;
	[Export] public int Damage = 10;

	public Vector2 Direction = Vector2.Zero;
	public bool IsPlayerShot = true;

	private double _lifetime = 3.5;

	public override void _Ready()
	{
		BodyEntered += OnBodyEntered;
		ZIndex = 10;
		QueueRedraw();
	}

	public override void _Draw()
	{
		Color warnaInti;
		Color warnaGlow;

		if (IsPlayerShot)
		{
			// Cahaya Keberanian Lana (emas terang)
			warnaInti = new Color(1.0f, 1.0f, 0.85f, 1.0f);
			warnaGlow = new Color(1.0f, 0.85f, 0.25f, 0.42f);
		}
		else
		{
			// Serangan Sosok Bayangan (ungu gelap bercahaya)
			warnaInti = new Color(0.82f, 0.28f, 1.0f, 1.0f);
			warnaGlow = new Color(0.40f, 0.05f, 0.60f, 0.50f);
		}

		DrawCircle(Vector2.Zero, 6.0f, warnaGlow);
		DrawCircle(Vector2.Zero, 3.0f, warnaInti);
	}

	public override void _PhysicsProcess(double delta)
	{
		if (GameManager.Instance != null && GameManager.Instance.IsDialogueActive)
		{
			return;
		}

		Position += Direction * Speed * (float)delta;

		_lifetime -= delta;
		if (_lifetime <= 0.0)
		{
			QueueFree();
		}
	}

	private void OnBodyEntered(Node2D body)
	{
		if (IsPlayerShot && body is ShadowEnemy enemy)
		{
			enemy.TakeDamage(Damage);
			QueueFree();
		}
		else if (!IsPlayerShot && body is BattlePlayer player)
		{
			player.TakeDamage(Damage);
			QueueFree();
		}
		else if (body is TileMapLayer || body is StaticBody2D)
		{
			// Hancur saat menabrak dinding arena
			QueueFree();
		}
	}
}
