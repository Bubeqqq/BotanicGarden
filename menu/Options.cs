using BotanicGarden.Common.UI;
using Godot;

namespace BotanicGarden.Menu;

public partial class Options : Button
{
	[Export] private ControlsPanel _controlsPanel;
	[Export] private VBoxContainer _mainButtons;
	private Label _titleLabel;

	public override void _Ready()
	{
		_titleLabel ??= GetNode<Label>("../../Title");
		_mainButtons ??= GetNode<VBoxContainer>("..");

		if (_controlsPanel != null)
		{
			_controlsPanel.Visible = false;
			_controlsPanel.CloseRequested += OnOptionsClosed;
		}
	}

	public void _on_options_pressed()
	{
		_titleLabel.Visible = false;
		if (_controlsPanel == null) return;

		_controlsPanel.Visible = true;
		_mainButtons.Visible = false;
	}

	private void OnOptionsClosed()
	{
		_titleLabel.Visible = true;
		_controlsPanel.Visible = false;
		_mainButtons.Visible = true;
	}
}
