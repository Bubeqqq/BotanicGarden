using Godot;
using System.IO;
using BotanicGarden.Common.Saves;
using BotanicGarden.Simulation;
using BotanicGarden.Player;

namespace BotanicGarden.UI;

public partial class PauseMenu : Panel
{
	[Export] private WorldRender _worldRender;
	[Export] private CameraMovement _cameraMovement;
	[Export(PropertyHint.File, "*.tscn")] private string _mainMenuScenePath = "res://menu/main_menu.tscn";

	private Button _resumeButton;
	private Button _overwriteButton;
	private Button _saveAsButton;
	private Button _menuButton;
	private Button _optionsButton;
	private LineEdit _saveAsInput;
	private Label _currentSaveLabel;
	private Label _statusLabel;
	private ConfirmationDialog _unsavedDialog;

	private bool _isOpen = false;
	private bool _exitAfterSave = false;
	private Input.MouseModeEnum _previousMouseMode = Input.MouseModeEnum.Visible;

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		Visible = false;

		string root = "VBoxContainer";
		_currentSaveLabel = GetNode<Label>($"{root}/CurrentSaveLabel");
		_resumeButton = GetNode<Button>($"{root}/ResumeButton");
		_overwriteButton = GetNode<Button>($"{root}/OverwriteButton");
		_saveAsInput = GetNode<LineEdit>($"{root}/MarginContainer/SaveAsRow/SaveAsInput");
		_saveAsButton = GetNode<Button>($"{root}/MarginContainer/SaveAsRow/SaveAsButton");
		_statusLabel = GetNode<Label>($"{root}/StatusLabel");
		_menuButton = GetNode<Button>($"{root}/MenuButton");
		_unsavedDialog = GetNode<ConfirmationDialog>("UnsavedDialog");
		_optionsButton = GetNode<Button>($"{root}/OptionsButton");

		_resumeButton.Pressed += CloseMenu;
		_overwriteButton.Pressed += OnOverwritePressed;
		_saveAsButton.Pressed += OnSaveAsPressed;
		_menuButton.Pressed += OnExitToMenuPressed;
		_optionsButton.Pressed += OnOptionsPressed;

		_unsavedDialog.OkButtonText = "Save and Exit";
		_unsavedDialog.CancelButtonText = "Cancel";
		_unsavedDialog.AddButton("Quit without saving", false, "discard_exit");
		_unsavedDialog.Confirmed += OnSaveAndExitConfirmed;
		_unsavedDialog.CustomAction += OnUnsavedCustomAction;

		if (_worldRender != null)
			_worldRender.SaveCompleted += OnSaveCompleted;
	}

	public override void _ExitTree()
	{
		if (_worldRender != null)
			_worldRender.SaveCompleted -= OnSaveCompleted;
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (!IsInsideTree())
			return;

		if (@event.IsActionPressed("sim_menu_close"))
		{
			if (_unsavedDialog.Visible)
				_unsavedDialog.Hide();
			else if (_isOpen)
				CloseMenu();
			else
				OpenMenu();

			GetViewport().SetInputAsHandled();
		}
	}

	private void OpenMenu()
	{
		_isOpen = true;
		Visible = true;
		_previousMouseMode = Input.MouseMode;
		Input.MouseMode = Input.MouseModeEnum.Visible;
		GetTree().Paused = true;

		_statusLabel.Text = string.Empty;
		_saveAsInput.Text = string.Empty;
		RefreshUiState();
	}
	private void OnOptionsPressed()
	{
		CloseMenu();
		_cameraMovement.SetOptionsOpen(true);
	}
	private void CloseMenu()
	{
		if (_worldRender != null && _worldRender.IsSaving)
			return;

		_isOpen = false;
		Visible = false;
		GetTree().Paused = false;
		Input.MouseMode = _previousMouseMode;
	}

	private void RefreshUiState()
	{
		bool hasCurrentSave = !string.IsNullOrEmpty(SaveManager.CurrentSavePath);
		string saveName = hasCurrentSave ? Path.GetFileName(SaveManager.CurrentSavePath) : "Missing (new simulation)";

		if (!hasCurrentSave)
		{
			_currentSaveLabel.Text = $"Save: {saveName} (was never saved)";
		}
		else
		{
			double elapsed = _worldRender?.TimeSinceLastSave ?? 0.0;
			string timeText = elapsed < 1.0 ? "just now" : $"{FormatElapsedTime(elapsed)} ago";
			_currentSaveLabel.Text = $"Save: {saveName}\nLast save: {timeText}";
		}

		bool busy = _worldRender != null && _worldRender.IsSaving;
		_overwriteButton.Disabled = !hasCurrentSave || busy;
		_saveAsButton.Disabled = busy;
		_menuButton.Disabled = busy;
		_resumeButton.Disabled = busy;
	}

	private void OnOverwritePressed()
	{
		if (_worldRender == null || string.IsNullOrEmpty(SaveManager.CurrentSavePath))
			return;

		_statusLabel.Text = "Saving...";
		_worldRender.SaveSimulationToFile(SaveManager.CurrentSavePath);
		RefreshUiState();
	}

	private void OnSaveAsPressed()
	{
		if (_worldRender == null)
			return;

		if (!SaveManager.TryPrepareSaveAs(_saveAsInput.Text, out string newPath, out string error))
		{
			_statusLabel.Text = error;
			return;
		}

		_saveAsInput.Text = string.Empty;
		_statusLabel.Text = "Saving as new simulation...";
		_worldRender.SaveSimulationToFile(newPath);
		RefreshUiState();
	}

	private void OnSaveCompleted()
	{
		if (_exitAfterSave)
		{
			_exitAfterSave = false;
			ReturnToMainMenu();
			return;
		}

		_statusLabel.Text = "Saved successfully.";
		RefreshUiState();
	}

	private void OnExitToMenuPressed()
	{
		bool hasCurrentSave = !string.IsNullOrEmpty(SaveManager.CurrentSavePath);
		double elapsed = _worldRender?.TimeSinceLastSave ?? 0.0;

		if (!hasCurrentSave)
		{
			_unsavedDialog.GetOkButton().Visible = false;
			_unsavedDialog.DialogText = "This simulation has not been saved yet. Use the \"Save As\" option or exit without saving.";
			_unsavedDialog.PopupCentered();
			return;
		}

		if (elapsed > 10.0)
		{
			_unsavedDialog.GetOkButton().Visible = true;
			_unsavedDialog.DialogText = $"It has been {FormatElapsedTime(elapsed)} since the last save.\nDo you want to save before exiting?";
			_unsavedDialog.PopupCentered();
			return;
		}

		ReturnToMainMenu();
	}

	private void OnSaveAndExitConfirmed()
	{
		if (_worldRender == null || string.IsNullOrEmpty(SaveManager.CurrentSavePath))
			return;

		_exitAfterSave = true;
		_statusLabel.Text = "Saving before exiting...";
		_worldRender.SaveSimulationToFile(SaveManager.CurrentSavePath);
		RefreshUiState();
	}

	private void OnUnsavedCustomAction(StringName action)
	{
		if (action == "discard_exit")
		{
			_unsavedDialog.Hide();
			ReturnToMainMenu();
		}
	}

	private void ReturnToMainMenu()
	{
		GetTree().Paused = false;
		Input.MouseMode = Input.MouseModeEnum.Visible;
		GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, _mainMenuScenePath);
	}
	private static string FormatElapsedTime(double totalSeconds)
	{
		int secs = Mathf.FloorToInt(totalSeconds);
		if (secs < 60)
			return $"{secs} s";

		int mins = secs / 60;
		int remSecs = secs % 60;
		if (mins < 60)
			return $"{mins} min {remSecs} s";

		int hours = mins / 60;
		int remMins = mins % 60;
		return $"{hours} godz. {remMins} min";
	}
}
