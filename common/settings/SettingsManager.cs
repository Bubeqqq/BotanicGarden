using System;
using Godot;

namespace BotanicGarden.Common.Settings;

public static class SettingsManager
{
	private const string _configPath = "user://settings.cfg";
	static readonly ConfigFile _cfg = new();
	// Camera
	static readonly string CameraSection = "camera";

	private const float MinActualSensitivity = 0.0002f;
	private const float MaxActualSensitivity = 0.01f;

	public static float Fov
	{
		get => Mathf.Clamp((float)_cfg.GetValue(CameraSection, "fov", 75f), 50f, 110f);
		set => _cfg.SetValue(CameraSection, "fov", Mathf.Clamp(value, 50f, 110f));
	}

	public static int Sensitivity
	{
		get => Mathf.Clamp(Mathf.RoundToInt((float)_cfg.GetValue(CameraSection, "sensitivity", 50f)), 1, 100);
		set => _cfg.SetValue(CameraSection, "sensitivity", Mathf.Clamp(value, 1, 100));
	}

	public static float ActualSensitivity =>
		Mathf.Lerp(MinActualSensitivity, MaxActualSensitivity, Mathf.Pow((Sensitivity - 1f) / 99f, 2f));


	public static void Startup()
	{
		Load();
		ApplySettings();
	}

	public static void Load() => _cfg.Load(_configPath);
	public static void Save() => _cfg.Save(_configPath);

	public static void ApplySettings()
	{
		ApplyBindings();
		ApplyAudio();
	}

	// Audio
	static readonly string AudioSection = "audio";
	public static double Volume {
		get => Mathf.Clamp((float)_cfg.GetValue(AudioSection, "volume", 0.5f), 0f, 1f);
		set {
			_cfg.SetValue(AudioSection, "volume", Mathf.Clamp(value, 0f, 1f));
			SettingsManager.ApplyAudio();
		}
	}

	public static void ApplyAudio()
	{
		int master = AudioServer.GetBusIndex("Master");
		float db = Volume <= 0.0001 ? -80f : Mathf.LinearToDb((float)Volume);
		AudioServer.SetBusVolumeDb(master, db);
	}


	// Input
	static readonly string InputSection = "input";
	public static void SetBinding(StringName action, InputEvent ev)
	{
		InputMap.ActionEraseEvents(action); // remove this line to allow multiple binds (I think?)
		InputMap.ActionAddEvent(action, ev);
		_cfg.SetValue(InputSection, action, InputMap.ActionGetEvents(action));
		Save();
	}

	public static void RemoveBinding(StringName action)
	{
		InputMap.ActionEraseEvents(action);
		_cfg.SetValue(InputSection, action, new Godot.Collections.Array<InputEvent>());
		Save();
	}

	public static void ApplyBindings()
	{
		if (!_cfg.HasSection(InputSection)) return;
		foreach (StringName action in _cfg.GetSectionKeys(InputSection))
		{
			if (!InputMap.HasAction(action)) continue;

			InputMap.ActionEraseEvents(action);
			foreach (InputEvent ev in _cfg.GetValue(InputSection, action).AsGodotArray<InputEvent>())
			{
				InputMap.ActionAddEvent(action, ev);
			}
		}
	}

	public static void ResetBindings()
	{
		_cfg.EraseSection(InputSection);
		InputMap.LoadFromProjectSettings();
		Save();
	}
}
