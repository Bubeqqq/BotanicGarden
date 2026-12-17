using Godot;
using BotanicGarden.Common.Settings;
using BotanicGarden.Common.Saves;

namespace BotanicGarden.Menu;

public partial class MainMenu : Control
{
	[Export(PropertyHint.File, "*.tscn")] private string _simulationScenePath = "res://simulation/simulation.tscn";

	private VBoxContainer _mainButtons;
	private Label titleLabel;
	private Panel _optionsPanel;
	private Panel _savesPanel;
	private VBoxContainer _savesList;
	private LineEdit _saveNameInput;
	private Label _errorLabel;

	private SpinBox _widthSpin;
	private SpinBox _depthSpin;
	private SpinBox _heightSpin;
	private SpinBox _minHeightSpin;
	private SpinBox _maxHeightSpin;
	private SpinBox _waterLevelSpin;

	private ConfirmationDialog _deleteConfirmDialog;
	private string _pendingDeletePath = string.Empty;
	private bool _isUpdatingBounds;

	public override void _Ready()
	{
		_optionsPanel = GetNode<Panel>("OptionsPanel");
		_mainButtons = GetNode<VBoxContainer>("MainButtons");
		_savesPanel = GetNode<Panel>("SavesPanel");
		titleLabel = GetNode<Label>("Title");

		string root = "SavesPanel/VBoxContainer";
		_savesList = GetNode<VBoxContainer>($"{root}/ScrollContainer/SavesList");
		_saveNameInput = GetNode<LineEdit>($"{root}/SaveNameInput");
		_errorLabel = GetNode<Label>($"{root}/ErrorLabel");

		string grid = $"{root}/WorldParamsGrid";
		_widthSpin = GetNode<SpinBox>($"{grid}/WidthSpinBox");
		_depthSpin = GetNode<SpinBox>($"{grid}/DepthSpinBox");
		_heightSpin = GetNode<SpinBox>($"{grid}/HeightSpinBox");
		_minHeightSpin = GetNode<SpinBox>($"{grid}/MinHeightSpinBox");
		_maxHeightSpin = GetNode<SpinBox>($"{grid}/MaxHeightSpinBox");
		_waterLevelSpin = GetNode<SpinBox>($"{grid}/WaterSpinBox");

		_deleteConfirmDialog = GetNode<ConfirmationDialog>("SavesPanel/DeleteConfirmDialog");
		_deleteConfirmDialog.Confirmed += OnDeleteConfirmed;

		_optionsPanel.Visible = false;
		_savesPanel.Visible = false;
		_mainButtons.Visible = true;
		_errorLabel.Text = string.Empty;

		GetNode<Button>($"{root}/SaveFolderButton").Pressed += SaveManager.OpenSavesFolder;

		GetNode<Button>("MainButtons/Start").Pressed += OpenSavesPanel;
		GetNode<Button>($"{root}/SavePanelButtons/CreateButton").Pressed += OnCreateNewSavePressed;
		GetNode<Button>($"{root}/SavePanelButtons/BackButton").Pressed += CloseSavesPanel;
		_heightSpin.ValueChanged += _ => SyncHeightBounds();
		_maxHeightSpin.ValueChanged += _ => SyncHeightBounds();
		_minHeightSpin.ValueChanged += _ => SyncHeightBounds();

		SyncHeightBounds();
	}

	private void OpenSavesPanel()
	{
		_mainButtons.Visible = false;
		_savesPanel.Visible = true;
		_errorLabel.Text = string.Empty;
		_saveNameInput.Text = string.Empty;
		titleLabel.Visible=false;
		RefreshSavesList();
	}

	private void CloseSavesPanel()
	{
		_savesPanel.Visible = false;
		_mainButtons.Visible = true;
		titleLabel.Visible=true;
	}

	private void RefreshSavesList()
	{
		foreach (Node child in _savesList.GetChildren())
			child.QueueFree();

		var saves = SaveManager.GetAllSaves();

		if (saves.Count == 0)
		{
			_savesList.AddChild(new Label
			{
				Text = "Brak zapisanych światów.",
				HorizontalAlignment = HorizontalAlignment.Center
			});
			return;
		}

		foreach (var save in saves)
		{
			var row = new HBoxContainer
			{
				SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
				CustomMinimumSize = new Vector2(400, 0)
			};
			var loadBtn = new Button
			{
				Text = $"{save.Name}   |   {save.LastModified:dd.MM.yyyy HH:mm}",
				Alignment = HorizontalAlignment.Center,
				CustomMinimumSize = new Vector2(0, 40),
				SizeFlagsHorizontal = SizeFlags.ExpandFill
			};


			var deleteBtn = new Button
			{
				Text = "Delete",
				CustomMinimumSize = new Vector2(75, 40),
				Modulate = new Color(1f, 0.55f, 0.55f)
			};

			string pathCopy = save.FullPath;
			string nameCopy = save.Name;

			loadBtn.Pressed += () => OnSaveSelected(pathCopy);
			deleteBtn.Pressed += () => RequestDeleteSave(pathCopy, nameCopy);

			row.AddChild(loadBtn);
			row.AddChild(deleteBtn);
			_savesList.AddChild(row);
		}
	}

	private void RequestDeleteSave(string fullPath, string saveName)
	{
		_pendingDeletePath = fullPath;
		_deleteConfirmDialog.DialogText = $"Are you sure you want to permanently delete the save \"{saveName}\"?";
		_deleteConfirmDialog.PopupCentered();
	}

	private void OnDeleteConfirmed()
	{
		if (!string.IsNullOrEmpty(_pendingDeletePath))
		{
			SaveManager.DeleteSave(_pendingDeletePath);
			_pendingDeletePath = string.Empty;
			RefreshSavesList();
		}
	}

	private void OnSaveSelected(string fullPath)
	{
		SaveManager.SelectExistingSave(fullPath);
		GetTree().ChangeSceneToFile(_simulationScenePath);
	}

	private void OnCreateNewSavePressed()
	{
		var worldParams = new WorldGenParams(
			GridWidth: (int)_widthSpin.Value,
			GridDepth: (int)_depthSpin.Value,
			GridHeight: (int)_heightSpin.Value,
			MinTerrainHeight: (int)_minHeightSpin.Value,
			MaxTerrainHeight: (int)_maxHeightSpin.Value,
			WaterLevel: (int)_waterLevelSpin.Value
		);

		if (!SaveManager.TryPrepareNewSave(_saveNameInput.Text, worldParams, out string error))
		{
			_errorLabel.Text = error;
			return;
		}

		GetTree().ChangeSceneToFile(_simulationScenePath);
	}
	private void SyncHeightBounds()
	{
		if (_isUpdatingBounds)
			return;

		_isUpdatingBounds = true;

		double height = _heightSpin.Value;

		_maxHeightSpin.MinValue = _minHeightSpin.MinValue + 1;
		_maxHeightSpin.MaxValue = height - 1;
		_waterLevelSpin.MaxValue = height - 1;

		if (_maxHeightSpin.Value >= height)
			_maxHeightSpin.Value = height - 1;
		if (_waterLevelSpin.Value >= height)
			_waterLevelSpin.Value = height - 1;


		_minHeightSpin.MaxValue = _maxHeightSpin.Value - 1;

		if (_minHeightSpin.Value >= _maxHeightSpin.Value)
			_minHeightSpin.Value = _maxHeightSpin.Value - 1;

		_isUpdatingBounds = false;
	}
	public override void _Notification(int what)
	{
		if (what == NotificationApplicationFocusIn && _savesPanel != null && _savesPanel.Visible)
		{
			RefreshSavesList();
		}
	}
}
