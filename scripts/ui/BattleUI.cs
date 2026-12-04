using Godot;

/// <summary>
/// Antarmuka pertarungan Boss Fight sesuai GDD Bagian 3.4 & 5:
/// - HP Sosok Bayangan (0-100) di atas tengah
/// - HP Lana (0-100) di pojok kanan bawah
/// - Indikator cooldown Dodge (1.2 detik)
/// - Banner fase (Survival 18 dtk / Cahaya Keberanian / Desperation)
/// </summary>
public partial class BattleUI : Control
{
	private Panel _gameOverPanel;
	private Panel _winPanel;
	private TextureProgressBar _playerHpBar;
	private TextureProgressBar _enemyHpBar;

	private Label _enemyHpLabel;
	private Label _playerHpLabel;
	private Label _dodgeLabel;
	private Label _phaseBannerLabel;

	public override void _Ready()
	{
		_gameOverPanel = GetNodeOrNull<Panel>("GameOverPanel");
		_winPanel = GetNodeOrNull<Panel>("WinPanel");
		_playerHpBar = GetNodeOrNull<TextureProgressBar>("PlayerHpBar");
		_enemyHpBar = GetNodeOrNull<TextureProgressBar>("EnemyHpBar");

		// Panel menang/kalah lama disembunyikan karena Boss Fight langsung bercabang ke Good/Bad Ending
		if (_gameOverPanel != null) _gameOverPanel.Visible = false;
		if (_winPanel != null) _winPanel.Visible = false;

		SetupHpBars();
		BuildExtraHudLabels();
		ShowBattleHud(false);
	}

	private void SetupHpBars()
	{
		// Posisikan HP Bar Sosok Bayangan ke ATAS TENGAH sesuai GDD Bagian 3.4a
		if (_enemyHpBar != null)
		{
			_enemyHpBar.AnchorLeft = 0.5f;
			_enemyHpBar.AnchorRight = 0.5f;
			_enemyHpBar.AnchorTop = 0.0f;
			_enemyHpBar.AnchorBottom = 0.0f;
			_enemyHpBar.OffsetLeft = -98f; // Lebar bar 98px * scale 2 = 196px -> tepat di tengah layar
			_enemyHpBar.OffsetRight = 0f;
			_enemyHpBar.OffsetTop = 36f;
			_enemyHpBar.OffsetBottom = 52f;
			_enemyHpBar.Scale = new Vector2(2f, 2f);
			_enemyHpBar.MinValue = 0;
			_enemyHpBar.MaxValue = 100;
			_enemyHpBar.Step = 1;
			_enemyHpBar.Value = 100;
		}

		// HP Bar Lana tetap di POJOK KANAN BAWAH dengan skala 0-100
		if (_playerHpBar != null)
		{
			_playerHpBar.MinValue = 0;
			_playerHpBar.MaxValue = 100;
			_playerHpBar.Step = 1;
			_playerHpBar.Value = 100;
		}
	}

	private void BuildExtraHudLabels()
	{
		FontFile pixelFont = ResourceLoader.Load<FontFile>("res://assets/fonts/boldpixels.ttf");

		// Label nama & angka HP Boss di atas tengah
		_enemyHpLabel = CreateHudLabel(pixelFont, "SOSOK BAYANGAN  100 / 100", 16, new Color(0.92f, 0.72f, 1.0f, 1f));
		_enemyHpLabel.HorizontalAlignment = HorizontalAlignment.Center;
		_enemyHpLabel.AnchorLeft = 0.5f;
		_enemyHpLabel.AnchorRight = 0.5f;
		_enemyHpLabel.OffsetLeft = -200f;
		_enemyHpLabel.OffsetRight = 200f;
		_enemyHpLabel.OffsetTop = 12f;
		_enemyHpLabel.OffsetBottom = 34f;
		AddChild(_enemyHpLabel);

		// Banner status fase di bawah HP Bar Boss
		_phaseBannerLabel = CreateHudLabel(pixelFont, "", 15, new Color(1.0f, 0.90f, 0.55f, 1f));
		_phaseBannerLabel.HorizontalAlignment = HorizontalAlignment.Center;
		_phaseBannerLabel.AnchorLeft = 0.5f;
		_phaseBannerLabel.AnchorRight = 0.5f;
		_phaseBannerLabel.OffsetLeft = -320f;
		_phaseBannerLabel.OffsetRight = 320f;
		_phaseBannerLabel.OffsetTop = 74f;
		_phaseBannerLabel.OffsetBottom = 98f;
		AddChild(_phaseBannerLabel);

		// Label angka HP Lana di atas PlayerHpBar (pojok kanan bawah)
		_playerHpLabel = CreateHudLabel(pixelFont, "LANA  100 / 100", 15, new Color(0.85f, 1.0f, 0.85f, 1f));
		_playerHpLabel.HorizontalAlignment = HorizontalAlignment.Right;
		_playerHpLabel.AnchorLeft = 1.0f;
		_playerHpLabel.AnchorRight = 1.0f;
		_playerHpLabel.AnchorTop = 1.0f;
		_playerHpLabel.AnchorBottom = 1.0f;
		_playerHpLabel.OffsetLeft = -260f;
		_playerHpLabel.OffsetRight = -22f;
		_playerHpLabel.OffsetTop = -84f;
		_playerHpLabel.OffsetBottom = -62f;
		AddChild(_playerHpLabel);

		// Indikator Cooldown Dodge [SPACE] di pojok kiri bawah
		_dodgeLabel = CreateHudLabel(pixelFont, "DODGE [SPACE]: SIAP", 15, new Color(0.65f, 0.92f, 1.0f, 1f));
		_dodgeLabel.HorizontalAlignment = HorizontalAlignment.Left;
		_dodgeLabel.AnchorLeft = 0.0f;
		_dodgeLabel.AnchorRight = 0.0f;
		_dodgeLabel.AnchorTop = 1.0f;
		_dodgeLabel.AnchorBottom = 1.0f;
		_dodgeLabel.OffsetLeft = 22f;
		_dodgeLabel.OffsetRight = 340f;
		_dodgeLabel.OffsetTop = -44f;
		_dodgeLabel.OffsetBottom = -18f;
		AddChild(_dodgeLabel);
	}

	private static Label CreateHudLabel(FontFile font, string text, int fontSize, Color color)
	{
		var label = new Label { Text = text };
		if (font != null) label.AddThemeFontOverride("font", font);
		label.AddThemeFontSizeOverride("font_size", fontSize);
		label.AddThemeColorOverride("font_color", color);
		label.AddThemeColorOverride("font_outline_color", Colors.Black);
		label.AddThemeConstantOverride("outline_size", 4);
		return label;
	}

	public void ShowBattleHud(bool show)
	{
		if (_enemyHpBar != null) _enemyHpBar.Visible = show;
		if (_playerHpBar != null) _playerHpBar.Visible = show;
		if (_enemyHpLabel != null) _enemyHpLabel.Visible = show;
		if (_playerHpLabel != null) _playerHpLabel.Visible = show;
		if (_dodgeLabel != null) _dodgeLabel.Visible = show;
		if (_phaseBannerLabel != null) _phaseBannerLabel.Visible = show;
	}

	public void UpdateEnemyHp(int currentHp, int maxHp)
	{
		if (_enemyHpBar != null)
		{
			_enemyHpBar.MaxValue = maxHp;
			_enemyHpBar.Value = currentHp;
		}
		if (_enemyHpLabel != null)
		{
			_enemyHpLabel.Text = $"SOSOK BAYANGAN  {currentHp} / {maxHp}";
		}
	}

	public void UpdatePlayerHp(int currentHp, int maxHp)
	{
		if (_playerHpBar != null)
		{
			_playerHpBar.MaxValue = maxHp;
			_playerHpBar.Value = currentHp;
		}
		if (_playerHpLabel != null)
		{
			_playerHpLabel.Text = $"LANA  {currentHp} / {maxHp}";
		}
	}

	public void UpdateDodgeCooldown(float remaining, float total)
	{
		if (_dodgeLabel == null) return;

		if (remaining <= 0.01f)
		{
			_dodgeLabel.Text = "DODGE [SPACE]: SIAP";
			_dodgeLabel.AddThemeColorOverride("font_color", new Color(0.65f, 0.95f, 1.0f, 1f));
		}
		else
		{
			_dodgeLabel.Text = $"DODGE [SPACE]: {remaining:0.0} dtk";
			_dodgeLabel.AddThemeColorOverride("font_color", new Color(0.70f, 0.70f, 0.75f, 1f));
		}
	}

	public void SetPhaseBanner(string text, Color color)
	{
		if (_phaseBannerLabel == null) return;
		_phaseBannerLabel.Text = text;
		_phaseBannerLabel.AddThemeColorOverride("font_color", color);
	}
}
