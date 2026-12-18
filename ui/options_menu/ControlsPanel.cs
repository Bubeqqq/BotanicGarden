using System.Collections.Generic;
using Godot;
using BotanicGarden.Player;
using BotanicGarden.Simulation;
using BotanicGarden.Common.Settings;
namespace BotanicGarden.Common.UI;
public partial class ControlsPanel : PanelContainer
{
	 [Signal] public delegate void FovChangedEventHandler(float newFov);
	[Signal] public delegate void SensitivityChangedEventHandler(float newSensitivity);
	[Signal] public delegate void CloseRequestedEventHandler();

	[Export] public bool ShowCloseButton = true;
	[Export] public AudioStreamPlayer _audioPlayer;

	private static readonly Dictionary<string, (string Key, string Action)[]> Controls = new()
	{
		["Movement"] =
		[
			("W", "Forward"),
			("S", "Backward"),
			("A", "Left"),
			("D", "Right"),
			("Space", "Up"),
			("Shift", "Down"),
			("Ctrl", "Sprint"),
		],
		["Block Editing"] =
		[
			("LMB", "Destroy"),
			("RMB", "Place"),
			("Alt", "Block selection"),
			("X", "Radius up"),
			("Z", "Radius down"),
			("V", "Density up"),
			("C", "Density down"),
			
		],
		["Simulation"] =
		[
			("T", "Transparent soil"),
			("R", "Terrain vis"),
			("F", "RTX"),
			("Y", "Water level"),
			("G", "Turn off UI"),
			("E", "Analysis"),
			("Q", "Solid steam"),			
		],
	};

	private TabContainer _tabContainer;
	private HSlider _fovSlider;
	private Label _fovValueLabel;
	private HSlider _sensSlider;
	private Label _sensValueLabel;
	private HSlider _volumeSlider;
	private Label _volumeValueLabel;
	private Button _closeButton;
	private bool _hasUnsavedChanges;

	public override void _Ready()
{
	_tabContainer = GetNode<TabContainer>("%TabContainer");
	_fovSlider = GetNode<HSlider>("%FovSlider");
	_fovValueLabel = GetNode<Label>("%FovValue");
	_sensSlider = GetNode<HSlider>("%SensSlider");
	_sensValueLabel = GetNode<Label>("%SensValue");
	_volumeSlider = GetNode<HSlider>("%VolumeSlider");
	_volumeValueLabel = GetNode<Label>("%VolumeValue");
	_closeButton = GetNode<Button>("%CloseButton");

	_closeButton.Visible = ShowCloseButton;
	_closeButton.Pressed += () => EmitSignal(SignalName.CloseRequested);

	BuildControlsTabs();
	SettingsManager.ApplyAudio();
	SyncFromSettings();

	_fovSlider.ValueChanged += OnFovChanged;
	_sensSlider.ValueChanged += OnSensChanged;
	_volumeSlider.ValueChanged += OnVolumeChanged;

	_fovSlider.DragEnded += OnSliderDragEnded;
	_sensSlider.DragEnded += OnSliderDragEnded;
	_volumeSlider.DragEnded += OnSliderDragEnded;

	VisibilityChanged += OnVisibilityChanged;
	Visible = false;

	if (_audioPlayer != null)
		_audioPlayer.Playing = true;
}
	public void SyncFromSettings()
	{
		if (_volumeSlider == null) return;

		_fovSlider.SetValueNoSignal(SettingsManager.Fov);
		_sensSlider.SetValueNoSignal(SettingsManager.Sensitivity);
		_volumeSlider.SetValueNoSignal(SettingsManager.Volume);
		UpdateLabels();
	}

	private void BuildControlsTabs()
	{
		string[] marginSides = ["margin_left", "margin_right", "margin_top", "margin_bottom"];

		foreach (var (sectionName, bindings) in Controls)
		{
			var margin = new MarginContainer { Name = sectionName };
			foreach (string side in marginSides)
				margin.AddThemeConstantOverride(side, 10);

			var grid = new GridContainer { Columns = 2 };
			grid.AddThemeConstantOverride("h_separation", 24);
			grid.AddThemeConstantOverride("v_separation", 6);

			foreach (var (key, action) in bindings)
			{
				var keyLabel = new Label
				{
					Text = $"[{key}]",
					CustomMinimumSize = new Vector2(70, 0)
				};
				keyLabel.AddThemeColorOverride("font_color", new Color(0.0f, 0.84f, 0.44f));

				var actionLabel = new Label
				{
					Text = action,
					SizeFlagsHorizontal = SizeFlags.ExpandFill
				};

				grid.AddChild(keyLabel);
				grid.AddChild(actionLabel);
			}

			margin.AddChild(grid);
			_tabContainer.AddChild(margin);
		}
	}

	private void OnFovChanged(double value)
	{
		_fovValueLabel.Text = $"{(int)value}°";
		 SettingsManager.Fov = (float)value;
		_hasUnsavedChanges = true;
		EmitSignal(SignalName.FovChanged, (float)value);
	}

	private void OnSensChanged(double value)
	{
		int displayValue = Mathf.RoundToInt(value);
		_sensValueLabel.Text = $"{displayValue}";
		SettingsManager.Sensitivity = displayValue;
		_hasUnsavedChanges = true;
		EmitSignal(SignalName.SensitivityChanged, SettingsManager.ActualSensitivity);
	}
	private void OnVolumeChanged(double value)
	{
		_volumeValueLabel.Text = $"{Mathf.RoundToInt(value * 100)}%";
		SettingsManager.Volume = value; 
		_hasUnsavedChanges = true;
	}

	private void OnSliderDragEnded(bool valueChanged)
	{
		if (valueChanged)
			FlushSave();
	}

	private void OnVisibilityChanged()
	{
		if (Visible)
		{
			SyncFromSettings();
		}
		else if (_hasUnsavedChanges)
		{
			FlushSave();
		}
	}

	private void FlushSave()
	{
		SettingsManager.Save();
		_hasUnsavedChanges = false;
	}

	private void UpdateLabels()
	{
		_fovValueLabel.Text = $"{(int)_fovSlider.Value}°";
		_sensValueLabel.Text = $"{Mathf.RoundToInt(_sensSlider.Value)}";
		_volumeValueLabel.Text = $"{Mathf.RoundToInt(_volumeSlider.Value * 100)}%";
	}

}
