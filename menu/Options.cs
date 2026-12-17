using BotanicGarden.Common.UI;
using Godot;

namespace BotanicGarden.Menu;

public partial class Options : Button
{
	[Export] private ControlsPanel _controlsPanel;
	[Export] private VBoxContainer _mainButtons;

	public override void _Ready()
	{
		_mainButtons ??= GetNode<VBoxContainer>("..");

		if (_controlsPanel != null)
		{
			_controlsPanel.Visible = false;
			_controlsPanel.CloseRequested += OnOptionsClosed;
		}
	}

	public void _on_options_pressed()
	{
		if (_controlsPanel == null) return;

		_controlsPanel.Visible = true;
		_mainButtons.Visible = false;
	}

	private void OnOptionsClosed()
	{
		_controlsPanel.Visible = false;
		_mainButtons.Visible = true;
	}
}
