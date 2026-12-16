using Godot;
using System;
using BotanicGarden.Simulation;

namespace BotanicGarden.Player;

public partial class CameraMovement : CharacterBody3D
{
    [Export] public ColorRect SelectedBlockColor;
    [Export] public Label SelectedBlockLabel;
    public bool IsUiOpen = false;
    [Export] public float Speed = 5;
    [Export] public WorldRender worldRender;
    [Export] public MarginContainer selectedBlockPanel;
    [Export] public MarginContainer hotbarPanel;
    [Export] public float Sensitivity = 0.005f;
    [Export] public int InteractionRadius = 10;
    [Export] public float InteractionDensity = 0.5f;

    [Export] public float RadiusChangeSpeed = 10.0f;
    [Export] public float DensityChangeSpeed = 0.2f;

    [Export] public Label RadiusLabel;
    [Export] public Label DensityLabel;
    public ushort? SelectedVoxelIndex { get; private set; } = null;

    private bool _displayHighlightRay = true;
    private Camera3D _camera;
    private float _exactRadius;
    private bool _transparentSoils = false;
    private bool _solidSteam = false;
    private bool _terrainVisualisation = false;
    private bool _waterLevel = false;
    private bool _rtx = false;
    
    [Signal]
    public delegate void ExpandChunksEventHandler();
    
    [Signal]
    public delegate void ShrinkChunksEventHandler();
    
    [Signal]
    public delegate void ExpandVoxelsEventHandler();
    
    [Signal]
    public delegate void ShrinkVoxelsEventHandler();
    
    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);

        var velocity = Vector3.Zero;
        
        if (Input.IsActionPressed("move_right"))
        {
            velocity.X += 1.0f;
        }

        if (Input.IsActionPressed("move_left"))
        {
            velocity.X -= 1.0f;
        }
        
        if (Input.IsActionPressed("move_up"))
        {
            velocity.Y += 1.0f;
        }
        
        if (Input.IsActionPressed("move_down"))
        {
            velocity.Y -= 1.0f;
        }
        
        if (Input.IsActionPressed("move_forward"))
        {
            velocity.Z -= 1.0f;
        }
        
        if (Input.IsActionPressed("move_back"))
        {
            velocity.Z += 1.0f;
        }
        
        var targetVelocity = Vector3.Zero;
        
        targetVelocity = velocity * Speed * (Input.IsActionPressed("sprint") ? 2 : 1);
        
        targetVelocity = targetVelocity.Rotated(Vector3.Up, _camera.Rotation.Y);
        
        
        Velocity = targetVelocity;
        MoveAndSlide();
    }

    public override void _Process(double delta)
    {
        bool uiNeedsUpdate = false;
        float fDelta = (float)delta;

        if (Input.IsActionJustPressed("Transparent_Soil"))
        {
            _transparentSoils = !_transparentSoils;
            worldRender.SetTransparentSoil(_transparentSoils);
        }

        if (Input.IsActionJustPressed("Solid_Steam"))
        {
            _solidSteam = !_solidSteam;
            worldRender.SetSolidSteam(_solidSteam);
        }
        
        if (Input.IsActionJustPressed("Water_Level"))
        {
            _waterLevel = !_waterLevel;
            worldRender.SetVisibleWaterLevel(_waterLevel);
        }
        
        if (Input.IsActionJustPressed("RTX"))
        {
            _rtx = !_rtx;
            worldRender.SetRTX(_rtx);
        }
        
        if (Input.IsActionJustPressed("Terrain_Visualisation"))
        {
            _terrainVisualisation = !_terrainVisualisation;
            worldRender.SetTerrainVisualisation(_terrainVisualisation);
        }
        
        if (Input.IsActionPressed("radius_up"))
        {
            _exactRadius += RadiusChangeSpeed * fDelta;
            uiNeedsUpdate = true;
        }
        if (Input.IsActionPressed("radius_down"))
        {
            _exactRadius -= RadiusChangeSpeed * fDelta;
            _exactRadius = Mathf.Max(0.0f, _exactRadius); 
            uiNeedsUpdate = true;
        }
        
        if (uiNeedsUpdate)
        {
            InteractionRadius = Mathf.RoundToInt(_exactRadius); 
        }

        
        if (Input.IsActionPressed("density_up"))
        {
            InteractionDensity += DensityChangeSpeed * fDelta;
            InteractionDensity = Mathf.Min(1.0f, InteractionDensity);
            uiNeedsUpdate = true;
        }
        if (Input.IsActionPressed("density_down"))
        {
            InteractionDensity -= DensityChangeSpeed * fDelta;
            InteractionDensity = Mathf.Max(0.0f, InteractionDensity);
            uiNeedsUpdate = true;
        }
        if (Input.IsActionJustPressed("change_ui_visibility"))
        {
            ChangeUiVisibility(!_displayHighlightRay);
        }

        if (uiNeedsUpdate)
        {
            UpdateUI();
        }
        if (worldRender != null )
        {
            Vector3 rayDir = -_camera.GlobalTransform.Basis.Z.Normalized();
            if(!_displayHighlightRay)
            {
                worldRender.UpdateHighlightRay(_camera.GlobalPosition, rayDir, 0.0f, InteractionRadius);
            }
            else 
            {
                worldRender.UpdateHighlightRay(_camera.GlobalPosition, rayDir, 20.0f, InteractionRadius);
            }
        }
    }
    public void ChangeUiVisibility(bool visibility)
    {
        _displayHighlightRay = visibility;
        selectedBlockPanel.Visible = visibility;
        hotbarPanel.Visible = visibility;
    }
    public override void _Ready()
    {
        Input.SetMouseMode(Input.MouseModeEnum.Captured);

        _camera = GetNode<Node3D>("Camera3D") as Camera3D;
        _exactRadius = InteractionRadius;
        UpdateUI();
        SetSelectedBlock(null);
    }
    private void UpdateUI()
    {
        if (RadiusLabel != null)
            RadiusLabel.Text = $"Radius: {InteractionRadius}";
            
        if (DensityLabel != null)
            DensityLabel.Text = $"Density: {InteractionDensity:F2}";
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (IsUiOpen) return;

        if (@event is InputEventMouseMotion mouseMotion)
        {
            var rotation = _camera.Rotation;
            rotation.X -= mouseMotion.Relative.Y * Sensitivity;
            rotation.Y -= mouseMotion.Relative.X * Sensitivity;
            rotation.X = Mathf.Clamp(rotation.X, Mathf.DegToRad(-89f), Mathf.DegToRad(89f));
            _camera.Rotation = rotation;
        }

        if (@event is InputEventMouseButton mouseButton && mouseButton.Pressed)
        {
            if (worldRender == null) return; 
            Vector3 rayDir = -_camera.GlobalTransform.Basis.Z.Normalized();
            Vector3 startPos = _camera.GlobalPosition;
            float interactionRange = 20.0f; 

            if (mouseButton.ButtonIndex == MouseButton.Left)
            {
                worldRender.RequestGpuRaycast(startPos, rayDir, interactionRange, 0, InteractionRadius);
            }
            else if (mouseButton.ButtonIndex == MouseButton.Right)
            {
                if (SelectedVoxelIndex.HasValue)
                {
                    worldRender.RequestGpuRaycast(startPos, rayDir, interactionRange, SelectedVoxelIndex.Value, InteractionRadius, InteractionDensity);
                    GD.Print($"Clicked right - AoE Place (Index: {SelectedVoxelIndex.Value})");
                }
            }
        }
    }
    public void SetSelectedBlock(ushort? index, string blockName = "", Color? blockColor = null)
    {
        SelectedVoxelIndex = index;

        if (index.HasValue)
        {
            if (SelectedBlockLabel != null)
                SelectedBlockLabel.Text = $"{blockName} ({index.Value})";

            if (SelectedBlockColor != null)
            {
                SelectedBlockColor.Visible = true;
                SelectedBlockColor.Color = blockColor ?? Colors.Black;
            }
        }
        else
        {
            if (SelectedBlockLabel != null)
                SelectedBlockLabel.Text = "Empty";

            if (SelectedBlockColor != null)
                SelectedBlockColor.Visible = false;
        }
    }
}
