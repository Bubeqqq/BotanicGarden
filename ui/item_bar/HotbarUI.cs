using Godot;
using BotanicGarden.Player;

namespace BotanicGarden.Ui.BlockSelector;

public struct HotbarSlotData
{
	public ushort VoxelIndex;
	public string Name;
	public Color Color;

	public HotbarSlotData(ushort voxelIndex, string name, Color color)
	{
		VoxelIndex = voxelIndex;
		Name = name;
		Color = color;
	}
}

public partial class HotbarUI : HBoxContainer
{
	private const int SlotCount = 10;

	[Export] public CameraMovement CameraController;
	[Export] public int SlotSize = 56;
	[Export] public int ColorPadding = 10;

	private readonly HotbarSlotData?[] _slots = new HotbarSlotData?[SlotCount];
	private readonly PanelContainer[] _slotPanels = new PanelContainer[SlotCount];
	private readonly ColorRect[] _slotColorRects = new ColorRect[SlotCount];

	private int _selectedSlotIndex = 0;

	private StyleBoxFlat _normalStyle;
	private StyleBoxFlat _selectedStyle;

	public override void _Ready()
	{
		AddThemeConstantOverride("separation", 6);
		CreateStyles();
		BuildSlotNodes();
		SelectSlot(0);
	}

	private void CreateStyles()
	{
		_normalStyle = new StyleBoxFlat
		{
			BgColor = new Color(0.1f, 0.1f, 0.1f, 0.7f),
			BorderColor = new Color(0.45f, 0.45f, 0.45f, 0.9f)
		};
		_normalStyle.SetBorderWidthAll(2);
		_normalStyle.SetCornerRadiusAll(4);

		_selectedStyle = new StyleBoxFlat
		{
			BgColor = new Color(0.2f, 0.2f, 0.2f, 0.85f),
			BorderColor = Colors.White
		};
		_selectedStyle.SetBorderWidthAll(3);
		_selectedStyle.SetCornerRadiusAll(4);
	}

	private void BuildSlotNodes()
	{
		for (int i = 0; i < SlotCount; i++)
		{
			int slotIndex = i;

			var panel = new PanelContainer
			{
				CustomMinimumSize = new Vector2(SlotSize, SlotSize)
			};
			panel.AddThemeStyleboxOverride("panel", _normalStyle);

			panel.GuiInput += (@event) =>
			{
				if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
				{
					SelectSlot(slotIndex);
				}
			};

			var margin = new MarginContainer
			{
				MouseFilter = MouseFilterEnum.Ignore
			};
			margin.AddThemeConstantOverride("margin_left", ColorPadding);
			margin.AddThemeConstantOverride("margin_right", ColorPadding);
			margin.AddThemeConstantOverride("margin_top", ColorPadding);
			margin.AddThemeConstantOverride("margin_bottom", ColorPadding);

			var colorRect = new ColorRect
			{
				Visible = false,
				MouseFilter = MouseFilterEnum.Ignore
			};
			margin.AddChild(colorRect);
			panel.AddChild(margin);

			int keyNumber = (i + 1) % 10;
			var keyLabel = new Label
			{
				Text = keyNumber.ToString(),
				HorizontalAlignment = HorizontalAlignment.Left,
				VerticalAlignment = VerticalAlignment.Top,
				SizeFlagsVertical = SizeFlags.Fill,
				MouseFilter = MouseFilterEnum.Ignore
			};
			keyLabel.AddThemeFontSizeOverride("font_size", 11);
			keyLabel.AddThemeColorOverride("font_color", new Color(1f, 1f, 1f, 0.85f));
			panel.AddChild(keyLabel);

			AddChild(panel);
			_slotPanels[i] = panel;
			_slotColorRects[i] = colorRect;
		}
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventKey keyEvent && keyEvent.Pressed && !keyEvent.Echo)
		{
			if (@event.IsActionPressed("clear_slot"))
			{
				ClearCurrentSlot();
				return;
			}

			int? targetSlot = keyEvent.Keycode switch
			{
				Key.Key1 => 0,
				Key.Key2 => 1,
				Key.Key3 => 2,
				Key.Key4 => 3,
				Key.Key5 => 4,
				Key.Key6 => 5,
				Key.Key7 => 6,
				Key.Key8 => 7,
				Key.Key9 => 8,
				Key.Key0 => 9,
				_ => null
			};

			if (targetSlot.HasValue)
			{
				SelectSlot(targetSlot.Value);
				return;
			}
		}

		bool isUiOpen = CameraController != null && CameraController.IsUiOpen;
		if (!isUiOpen && @event is InputEventMouseButton mouseEvent && mouseEvent.Pressed)
		{
			if (mouseEvent.ButtonIndex == MouseButton.WheelUp)
			{
				SelectSlot((_selectedSlotIndex - 1 + SlotCount) % SlotCount);
			}
			else if (mouseEvent.ButtonIndex == MouseButton.WheelDown)
			{
				SelectSlot((_selectedSlotIndex + 1) % SlotCount);
			}
		}
	}

	public void SelectSlot(int index)
	{
		if (index < 0 || index >= SlotCount) return;

		_slotPanels[_selectedSlotIndex].AddThemeStyleboxOverride("panel", _normalStyle);
		_selectedSlotIndex = index;
		_slotPanels[_selectedSlotIndex].AddThemeStyleboxOverride("panel", _selectedStyle);

		SyncCameraSelection();
	}

	public void AssignBlockToCurrentSlot(ushort voxelIndex, string blockName, Color blockColor)
	{
		_slots[_selectedSlotIndex] = new HotbarSlotData(voxelIndex, blockName, blockColor);

		_slotColorRects[_selectedSlotIndex].Color = blockColor;
		_slotColorRects[_selectedSlotIndex].Visible = true;

		SyncCameraSelection();
	}

	public void ClearCurrentSlot()
	{
		_slots[_selectedSlotIndex] = null;
		_slotColorRects[_selectedSlotIndex].Visible = false;
		SyncCameraSelection();
	}

	private void SyncCameraSelection()
	{
		if (CameraController == null) return;

		HotbarSlotData? current = _slots[_selectedSlotIndex];
		if (current.HasValue)
		{
			CameraController.SetSelectedBlock(current.Value.VoxelIndex, current.Value.Name, current.Value.Color);
		}
		else
		{
			CameraController.SetSelectedBlock(null);
		}
	}
}
