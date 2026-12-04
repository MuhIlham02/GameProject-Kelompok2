using System.Collections.Generic;
using Godot;

public enum BgmTrack
{
	None,
	Ambience,
	Chase,
	Battle
}

public enum SfxType
{
	Footstep,
	Interact,
	Door,
	HorrorStinger,
	Shoot,
	Hit,
	Dodge
}

/// <summary>
/// Autoload pengelola 3 BGM (Ambience, Chase, Battle) & 7 SFX sesuai GDD Bagian 5 & 6.1.
/// Aman walau file audio belum dimasukkan ke folder res://assets/audio/.
/// </summary>
public partial class AudioManager : Node
{
	public static AudioManager Instance { get; private set; }

	public float MasterVolume { get; private set; } = 0.85f;
	public float BgmVolume { get; private set; } = 0.70f;
	public float SfxVolume { get; private set; } = 0.85f;

	private AudioStreamPlayer _bgmPlayer;
	private readonly List<AudioStreamPlayer> _sfxPool = new();
	private int _nextSfxIndex = 0;

	private BgmTrack _currentBgm = BgmTrack.None;
	private readonly Dictionary<BgmTrack, AudioStream> _bgmStreams = new();
	private readonly Dictionary<SfxType, AudioStream> _sfxStreams = new();

	private static readonly string[] SupportedExts = { ".ogg", ".wav", ".mp3" };

	public override void _Ready()
	{
		Instance = this;
		ProcessMode = ProcessModeEnum.Always;

		// Buat 1 player untuk BGM dan 6 pool player untuk SFX agar suara tidak saling memotong
		_bgmPlayer = new AudioStreamPlayer { Name = "BgmPlayer" };
		AddChild(_bgmPlayer);

		for (int i = 0; i < 6; i++)
		{
			var sfx = new AudioStreamPlayer { Name = $"SfxPlayer_{i}" };
			AddChild(sfx);
			_sfxPool.Add(sfx);
		}

		LoadAvailableAudioFiles();
		ApplyVolumes();

		if (GameManager.Instance != null)
		{
			GameManager.Instance.StorySceneChanged += OnStorySceneChanged;
		}
	}

	private void LoadAvailableAudioFiles()
	{
		TryLoadBgm(BgmTrack.Ambience, "bgm_ambience");
		TryLoadBgm(BgmTrack.Chase, "bgm_chase");
		TryLoadBgm(BgmTrack.Battle, "bgm_battle");

		TryLoadSfx(SfxType.Footstep, "sfx_footstep");
		TryLoadSfx(SfxType.Interact, "sfx_interact");
		TryLoadSfx(SfxType.Door, "sfx_door");
		TryLoadSfx(SfxType.HorrorStinger, "sfx_horror");
		TryLoadSfx(SfxType.Shoot, "sfx_shoot");
		TryLoadSfx(SfxType.Hit, "sfx_hit");
		TryLoadSfx(SfxType.Dodge, "sfx_dodge");

		GD.Print($"[AUDIO] Siap: {_bgmStreams.Count}/3 BGM dan {_sfxStreams.Count}/7 SFX termuat dari res://assets/audio/");
	}

	private void TryLoadBgm(BgmTrack track, string baseName)
	{
		AudioStream stream = FindAudioStream(baseName);
		if (stream != null) _bgmStreams[track] = stream;
	}

	private void TryLoadSfx(SfxType sfx, string baseName)
	{
		AudioStream stream = FindAudioStream(baseName);
		if (stream != null) _sfxStreams[sfx] = stream;
	}

	private static AudioStream FindAudioStream(string baseName)
	{
		foreach (string ext in SupportedExts)
		{
			string path = $"res://assets/audio/{baseName}{ext}";
			if (ResourceLoader.Exists(path))
			{
				return ResourceLoader.Load<AudioStream>(path);
			}
		}
		return null;
	}

	private void OnStorySceneChanged(int newSceneInt, int newPhaseInt)
	{
		var scene = (StoryScene)newSceneInt;
		switch (scene)
		{
			case StoryScene.Scene6_LivingRoomChase:
				PlayBgm(BgmTrack.Chase);
				break;
			case StoryScene.Scene10_BossFight:
				PlayBgm(BgmTrack.Battle);
				break;
			default:
				PlayBgm(BgmTrack.Ambience);
				break;
		}
	}

	public void PlayBgm(BgmTrack track)
	{
		if (_currentBgm == track && _bgmPlayer.Playing) return;
		_currentBgm = track;

		if (track == BgmTrack.None || !_bgmStreams.TryGetValue(track, out AudioStream stream))
		{
			_bgmPlayer.Stop();
			return;
		}

		_bgmPlayer.Stream = stream;
		_bgmPlayer.Play();
		ApplyVolumes();
	}

	public void PlaySfx(SfxType sfx, float pitchScale = 1.0f)
	{
		if (!_sfxStreams.TryGetValue(sfx, out AudioStream stream) || _sfxPool.Count == 0) return;

		AudioStreamPlayer player = _sfxPool[_nextSfxIndex];
		_nextSfxIndex = (_nextSfxIndex + 1) % _sfxPool.Count;

		player.Stream = stream;
		player.PitchScale = pitchScale;
		player.VolumeDb = LinearToDbSafe(MasterVolume * SfxVolume);
		player.Play();
	}

	public void SetMasterVolume(float value)
	{
		MasterVolume = Mathf.Clamp(value, 0f, 1f);
		ApplyVolumes();
	}

	public void SetBgmVolume(float value)
	{
		BgmVolume = Mathf.Clamp(value, 0f, 1f);
		ApplyVolumes();
	}

	public void SetSfxVolume(float value)
	{
		SfxVolume = Mathf.Clamp(value, 0f, 1f);
		ApplyVolumes();
	}

	private void ApplyVolumes()
	{
		if (_bgmPlayer != null)
		{
			_bgmPlayer.VolumeDb = LinearToDbSafe(MasterVolume * BgmVolume);
		}

		float sfxDb = LinearToDbSafe(MasterVolume * SfxVolume);
		foreach (var sfx in _sfxPool)
		{
			sfx.VolumeDb = sfxDb;
		}
	}

	private static float LinearToDbSafe(float linear)
	{
		if (linear <= 0.001f) return -80f;
		return Mathf.LinearToDb(linear);
	}
}
