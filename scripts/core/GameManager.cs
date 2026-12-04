using System.Collections.Generic;
using Godot;

/// <summary>
/// Fase besar cerita di GDD Behind The Door.
/// </summary>
public enum StoryPhase
{
	Phase1_SafeZone = 1,
	Phase2_SomethingIsWrong = 2,
	Phase3_ShadowGetsCloser = 3,
	Phase4_NoSafePlace = 4,
	Phase5_Confrontation = 5,
	Ending = 6
}

/// <summary>
/// Urutan detail scene cerita (Scene 1 s.d. Scene 10 + 2 Ending).
/// </summary>
public enum StoryScene
{
	Scene1_WakeUpAndBathroom = 1,
	Scene2_LivingRoomFirstShadow = 2,
	Scene3_KitchenOrderFood = 3,
	Scene4_KitchenEatAndShadow = 4,
	Scene5_BathroomMirrorShadow = 5,
	Scene6_LivingRoomChase = 6,
	Scene7_BedroomPhoneAndWall = 7,
	Scene8_BedroomConfrontAndInvestigate = 8,
	Scene9_LivingRoomAmbush = 9,
	Scene10_BossFight = 10,
	Ending1_GoodEnding = 11,
	Ending2_BadEnding = 12
}

/// <summary>
/// Autoload Singleton pengelola state cerita, objektif, flag interaksi, dan transisi antar scene.
/// </summary>
public partial class GameManager : Node
{
	public const string SceneMainMenu = "res://scenes/MainMenu.tscn";
	public const string SceneBedroom = "res://scenes/Bedroom.tscn";
	public const string SceneBathroom = "res://scenes/Bathroom.tscn";
	public const string SceneLivingRoom = "res://scenes/LivingRoom.tscn";
	public const string SceneKitchen = "res://scenes/Kitchen.tscn";
	public const string SceneBossFight = "res://scenes/BossFight.tscn";

	public static GameManager Instance { get; private set; }

	// Tetap dipertahankan agar script lama (Player, BattlePlayer, InteractionArea) tetap jalan
	public static string TargetSpawnPoint { get; set; } = "";

	public StoryScene CurrentScene { get; private set; } = StoryScene.Scene1_WakeUpAndBathroom;
	public StoryPhase CurrentPhase => GetPhaseForScene(CurrentScene);
	public string CurrentObjective { get; private set; } = "";

	public bool IsDialogueActive { get; set; } = false;
	public bool IsTransitioning { get; private set; } = false;
	public bool CanPause { get; set; } = true;

	private readonly HashSet<string> _storyFlags = new();

	// Signal global untuk memberi tahu UI / ruangan saat cerita atau objektif berubah
	[Signal] public delegate void StorySceneChangedEventHandler(int newScene, int newPhase);
	[Signal] public delegate void ObjectiveChangedEventHandler(string newObjective);
	[Signal] public delegate void FlagChangedEventHandler(string flagName, bool value);

	public override void _Ready()
	{
		Instance = this;
		ProcessMode = ProcessModeEnum.Always;

		if (string.IsNullOrEmpty(CurrentObjective))
		{
			CurrentObjective = GetDefaultObjective(CurrentScene);
		}
	}

	public void StartNewGame()
	{
		_storyFlags.Clear();
		IsDialogueActive = false;
		IsTransitioning = false;
		CanPause = true;
		TargetSpawnPoint = "";

		SetStoryScene(StoryScene.Scene1_WakeUpAndBathroom);
		ChangeScene(SceneBedroom, "");
	}

	public void SetStoryScene(StoryScene scene, string customObjective = null)
	{
		CurrentScene = scene;
		EmitSignal(SignalName.StorySceneChanged, (int)CurrentScene, (int)CurrentPhase);

		string nextObjective = customObjective ?? GetDefaultObjective(scene);
		SetObjective(nextObjective);

		GD.Print($"[GAME MANAGER] StoryScene -> {CurrentScene} ({CurrentPhase}) | Objektif: {CurrentObjective}");
	}

	public void SetObjective(string objective)
	{
		CurrentObjective = objective ?? "";
		EmitSignal(SignalName.ObjectiveChanged, CurrentObjective);
	}

	public void SetFlag(string flagName, bool value = true)
	{
		if (string.IsNullOrEmpty(flagName)) return;

		if (value) _storyFlags.Add(flagName);
		else _storyFlags.Remove(flagName);

		EmitSignal(SignalName.FlagChanged, flagName, value);
	}

	public bool HasFlag(string flagName)
	{
		return !string.IsNullOrEmpty(flagName) && _storyFlags.Contains(flagName);
	}

	public void ClearFlag(string flagName)
	{
		SetFlag(flagName, false);
	}

	public void RetryChaseScene()
	{
		GetTree().Paused = false;
		IsDialogueActive = false;
		IsTransitioning = false;
		CanPause = true;

		SetStoryScene(StoryScene.Scene6_LivingRoomChase);
		ChangeScene(SceneLivingRoom, "SpawnFromBathroom");
	}

	public void ChangeScene(string scenePath, string spawnPointName = "")
	{
		if (string.IsNullOrEmpty(scenePath))
		{
			GD.PrintErr("[GAME MANAGER] ChangeScene gagal: scenePath kosong.");
			return;
		}

		IsTransitioning = true;
		GetTree().Paused = false;
		TargetSpawnPoint = spawnPointName ?? "";

		GD.Print($"[GAME MANAGER] Pindah ke '{scenePath}' | SpawnPoint: '{TargetSpawnPoint}'");

		Error err = GetTree().ChangeSceneToFile(scenePath);
		if (err != Error.Ok)
		{
			GD.PrintErr($"[GAME MANAGER] Gagal membuka scene '{scenePath}': {err}");
		}

		IsTransitioning = false;
	}

	public bool IsDoorAllowed(string targetScenePath, out string lockedReason)
	{
		// Saat Scene 6, tetap boleh keluar dari kamar mandi ke ruang tengah atau lari masuk kamar tidur
		if (CurrentScene == StoryScene.Scene6_LivingRoomChase &&
			targetScenePath != SceneBedroom &&
			targetScenePath != SceneLivingRoom)
		{
			lockedReason = "Tidak ada waktu! Aku harus segera masuk ke kamar!";
			return false;
		}

		if (targetScenePath == SceneBossFight)
		{
			lockedReason = "Pintu utama terasa berat...";
			return false;
		}

		lockedReason = "";
		return true;
	}

	public static StoryPhase GetPhaseForScene(StoryScene scene)
	{
		return scene switch
		{
			StoryScene.Scene1_WakeUpAndBathroom => StoryPhase.Phase1_SafeZone,
			StoryScene.Scene2_LivingRoomFirstShadow => StoryPhase.Phase1_SafeZone,
			StoryScene.Scene3_KitchenOrderFood => StoryPhase.Phase2_SomethingIsWrong,
			StoryScene.Scene4_KitchenEatAndShadow => StoryPhase.Phase2_SomethingIsWrong,
			StoryScene.Scene5_BathroomMirrorShadow => StoryPhase.Phase3_ShadowGetsCloser,
			StoryScene.Scene6_LivingRoomChase => StoryPhase.Phase3_ShadowGetsCloser,
			StoryScene.Scene7_BedroomPhoneAndWall => StoryPhase.Phase4_NoSafePlace,
			StoryScene.Scene8_BedroomConfrontAndInvestigate => StoryPhase.Phase4_NoSafePlace,
			StoryScene.Scene9_LivingRoomAmbush => StoryPhase.Phase5_Confrontation,
			StoryScene.Scene10_BossFight => StoryPhase.Phase5_Confrontation,
			StoryScene.Ending1_GoodEnding => StoryPhase.Ending,
			StoryScene.Ending2_BadEnding => StoryPhase.Ending,
			_ => StoryPhase.Phase1_SafeZone
		};
	}

	public static string GetDefaultObjective(StoryScene scene)
	{
		return scene switch
		{
			StoryScene.Scene1_WakeUpAndBathroom => "Pergi ke kamar mandi untuk mencuci muka.",
			StoryScene.Scene2_LivingRoomFirstShadow => "Ambil air minum di dapur.",
			StoryScene.Scene3_KitchenOrderFood => "Ambil air minum, lalu cari makanan di kulkas.",
			StoryScene.Scene4_KitchenEatAndShadow => "Kembali ke meja makan di dapur untuk makan.",
			StoryScene.Scene5_BathroomMirrorShadow => "Pergi ke kamar mandi untuk mencuci muka.",
			StoryScene.Scene6_LivingRoomChase => "Cepat lari masuk ke kamar tidur!",
			StoryScene.Scene7_BedroomPhoneAndWall => "Tenangkan diri dan pergi ke kasur.",
			StoryScene.Scene8_BedroomConfrontAndInvestigate => "Periksa barang-barang di kamarmu.",
			StoryScene.Scene9_LivingRoomAmbush => "Keluar ke ruang tengah.",
			StoryScene.Scene10_BossFight => "Bertahan hidup dan hadapi bayanganmu.",
			StoryScene.Ending1_GoodEnding => "Hubungi Diana lewat handphone di kamar.",
			StoryScene.Ending2_BadEnding => "Kembali ke kamar.",
			_ => ""
		};
	}
}
