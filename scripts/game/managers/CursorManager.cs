using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// Class containing all gameplay related logic regarding the cursor.
/// </summary>
public partial class CursorManager : Node
{
    [Export]
    private Runner runner;

    [Export]
    private PlayerInputController playerInputController;

    [Export]
    private ReplayManager replayManager;

    [Export]
    private MeshInstance3D cursorMesh;

    [Export]
    private Camera3D camera;

    private SettingsProfile settings;
    private float sensitivity;
    private List<MeshInstance3D> cursors;
    private List<Sprite2D> cursorOverlays;
    private Transform3D defaultCameraTransform = Transform3D.Identity;

    [Signal]
    public delegate void OnCursorUpdatedEventHandler(Vector2 position);

    public override void _Ready()
    {
        defaultCameraTransform = camera.Transform;

        cursorMesh ??= GetNode<MeshInstance3D>("Cursor");
        playerInputController ??= GetNode<PlayerInputController>("/PlayerInputController");
        replayManager ??= GetNode<ReplayManager>("ReplayManager");

        var overlayLayer = new CanvasLayer { Name = "CursorOverlay", Layer = 127 };
        AddChild(overlayLayer);
        cursorOverlays = new List<Sprite2D>(cursors.Count);
        for (int i = 0; i < cursors.Count; i++)
        {
            cursors[i].Visible = false;
            var overlay = new Sprite2D
            {
                Name = $"CursorOverlay{i}",
                Centered = true,
                ZIndex = 4096,
                Visible = false,
            };
            overlayLayer.AddChild(overlay);
            cursorOverlays.Add(overlay);
        }
    }

    public override void _EnterTree()
    {
        settings = Game.Attempt.IsReplay ? Game.Attempt.Replays[0].Settings : Game.Attempt.Settings;
        cursorMesh.Transform = Transform3D.Identity;
        cursors = [cursorMesh];

        if (defaultCameraTransform != Transform3D.Identity)
        {
            camera.Transform = defaultCameraTransform;
        }

        var parent = cursorMesh.GetParent();

        if (Game.Attempt.IsReplay)
        {
            for (int i = 1; i < Game.Attempt.Replays.Length; i++)
            {
                cursors.Add(cursorMesh.Duplicate() as MeshInstance3D);
                parent.AddChild(cursors[i]);
            }
        }
    }

    public override void _ExitTree()
    {
        if (cursors.Count > 1)
        {
            for (int i = 1; i < cursors.Count; i++)
            {
                cursors[i].QueueFree();
            }

            cursors.RemoveRange(1, cursors.Count - 1);
        }
    }

    public override void _Process(double delta)
    {
        updateCursorOverlays();

        if (!runner.Playing)
            return;

        updateCursorRotation(delta);
    }

    private void updateCursorOverlays()
    {
        for (int i = 0; i < cursors.Count; i++)
        {
            MeshInstance3D cursor = cursors[i];
            Sprite2D overlay = cursorOverlays[i];
            if (!runner.Playing || !IsInstanceValid(cursor) || cursor.Transparency >= 1)
            {
                overlay.Visible = false;
                continue;
            }

            if (
                cursor.GetActiveMaterial(0) is not StandardMaterial3D material
                || material.AlbedoTexture == null
                || cursor.Mesh is not QuadMesh quad
            )
            {
                overlay.Visible = false;
                continue;
            }

            Vector3 cursorInCameraSpace = camera.ToLocal(cursor.GlobalPosition);
            if (cursorInCameraSpace.Z >= 0)
            {
                overlay.Visible = false;
                continue;
            }

            Vector2 center = camera.UnprojectPosition(cursor.GlobalPosition);
            Vector2 right = camera
                .UnprojectPosition(cursor.GlobalPosition + cursor.GlobalBasis.X * (quad.Size.X / 2))
                - center;
            Vector2 up = camera
                .UnprojectPosition(cursor.GlobalPosition + cursor.GlobalBasis.Y * (quad.Size.Y / 2))
                - center;
            Vector2 textureSize = material.AlbedoTexture.GetSize();
            if (textureSize.X <= 0 || textureSize.Y <= 0)
            {
                overlay.Visible = false;
                continue;
            }

            overlay.Texture = material.AlbedoTexture;
            overlay.Position = center;
            overlay.Rotation = right.Angle();
            overlay.Scale = new Vector2(right.Length() * 2 / textureSize.X, up.Length() * 2 / textureSize.Y);
            overlay.Modulate = new Color(
                material.AlbedoColor.R,
                material.AlbedoColor.G,
                material.AlbedoColor.B,
                1 - cursor.Transparency
            );
            overlay.Visible = true;
        }
    }

    public void ShowCursor(int cursorIndex = 0, bool instant = true)
    {
        if (instant)
        {
            cursors[cursorIndex].Transparency = 1 - (float)(double)settings.CursorOpacity;
        }
        else
        {
            CreateTween().TweenProperty(cursors[cursorIndex], "transparency", 1, 0.5);
        }
    }

    public void HideCursor(int cursorIndex = 0, bool instant = true)
    {
        ShowCursor(cursorIndex, instant);
    }

    public void UpdateCursor(Vector2 inputDelta, int cursorIndex = 0)
    {
        EmitSignalOnCursorUpdated(inputDelta);

        sensitivity = (float)(double)settings.Sensitivity;

        if (settings.AbsoluteInput && !runner.Attempt.IsReplay)
        {
            sensitivity = (float)(double)settings.AbsoluteSensitivity;
        }

        sensitivity *= (float)(double)settings.FoV / 70f;

        if (settings.AbsoluteInput || runner.Attempt.IsReplay)
        {
            repositionAbsolute();
        }

        var attempt = runner.Attempt;

        attempt.CameraMode.Process(attempt, replayManager, camera, cursors[cursorIndex], inputDelta, sensitivity);
    }

    public void UpdateAutoplayCursor(Vector2 position)
    {
        if (!position.IsFinite())
            return;

        EmitSignalOnCursorUpdated(position);

        var attempt = runner.Attempt;
        position = position.Clamp(-Constants.BOUNDS, Constants.BOUNDS);

        if (attempt.CameraMode is CameraSpin)
        {
            Vector3 target = new(position.X, position.Y, 0);
            Vector3 previousCursor = new(attempt.CursorPosition.X, attempt.CursorPosition.Y, 0);
            var origin = new Vector3(0, 0, 3.5f) + previousCursor * (float)attempt.Settings.CameraParallax;

            var targetRotation = Basis.LookingAt(target - origin, Vector3.Up);
            var targetEuler = targetRotation.GetEuler();
            float pitch = targetEuler.X - camera.Rotation.X;
            float yaw = Mathf.AngleDifference(camera.Rotation.Y, targetEuler.Y);

            var mouseDelta = new Vector2(-yaw, -pitch) * (120f * Mathf.Pi);

            attempt.CameraMode.Process(attempt, replayManager, camera, cursors[0], mouseDelta, 1f);
            return;
        }

        attempt.RawCursorPosition = position;
        attempt.CursorPosition = position;

        Vector3 cursorPosition = new(position.X, position.Y, 0);
        camera.Position = new Vector3(0, 0, 3.76f) + cursorPosition * (float)settings.CameraParallax;
        camera.Rotation = Vector3.Zero;

        cursors[0].Position = cursorPosition;
    }

    // Reset everything to zero so it doesn't have infinite sensitivity
    private void repositionAbsolute()
    {
        camera.Rotation = Vector3.Zero;
        runner.Attempt.RawCursorPosition = Vector2.Zero;
        runner.Attempt.CursorPosition = Vector2.Zero;
    }

    private void updateCursorRotation(double delta) =>
        cursorMesh.RotationDegrees += Vector3.Back * (float)(double)settings.CursorRotation * (float)delta;
}
