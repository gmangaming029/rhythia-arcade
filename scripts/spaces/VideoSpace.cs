using System;
using System.IO;
using Godot;

public partial class VideoSpace : BaseSpace
{
    private const float DefaultBackgroundDistance = 100f;
    private const float SpawnClearance = 5f;
    private const float CursorPlaneDepth = 0f;

    public string VideoPath { get; set; }

    private Camera3D videoCamera;
    private Camera3D projectionCamera;
    private MeshInstance3D videoBackground;
    private ShaderMaterial videoMaterial;
    private float videoAspectRatio = 16f / 9f;
    private double backgroundDistance = DefaultBackgroundDistance;

    public override void _Ready()
    {
        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = Colors.Black,
        };
        AddChild(new WorldEnvironment { Name = "WorldEnvironment", Environment = environment });
        videoCamera = new Camera3D { Name = "Camera3D", Current = true, Fov = 70 };
        AddChild(videoCamera);
        SetBackgroundDistance(
            SettingsManager.Instance == null
                ? DefaultBackgroundDistance
                : SettingsManager.Instance.Settings.VideoBackgroundDistance
        );

        if (
            string.IsNullOrWhiteSpace(VideoPath)
            || !Path.IsPathRooted(VideoPath)
            || !string.Equals(Path.GetExtension(VideoPath), ".ogv", StringComparison.OrdinalIgnoreCase)
            || !File.Exists(VideoPath)
        )
        {
            Logger.Log($"Could not load background video: {VideoPath}", true);
            base._Ready();
            return;
        }

        string fileName = Path.GetFileName(VideoPath);
        string playbackPath;
        if (
            string.Equals(
                Path.GetFullPath(Constants.USER_FOLDER),
                Path.GetFullPath(OS.GetUserDataDir()),
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            playbackPath = $"user://spaces/{fileName}";
        }
        else
        {
            string playbackDirectory = Path.Combine(OS.GetUserDataDir(), "video-backgrounds");
            string playbackFile = Path.Combine(playbackDirectory, fileName);
            try
            {
                Directory.CreateDirectory(playbackDirectory);
                File.Copy(VideoPath, playbackFile, true);
                playbackPath = $"user://video-backgrounds/{fileName}";
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Logger.Error($"Unable to prepare the background video: {exception.Message}");
                base._Ready();
                return;
            }
        }

        VideoStream stream = ResourceLoader.Load<VideoStream>(playbackPath);
        if (stream == null)
        {
            Logger.Log($"Could not load background video: {VideoPath}", true);
            base._Ready();
            return;
        }

        var viewport = new SubViewport
        {
            Name = "VideoViewport",
            Size = new Vector2I(1280, 720),
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        videoAspectRatio = viewport.Size.X / (float)viewport.Size.Y;
        AddChild(viewport);

        var player = new VideoStreamPlayer
        {
            Name = "VideoPlayer",
            Stream = stream,
            Loop = true,
            Expand = true,
            VolumeDb = -80,
            ProcessMode = Node.ProcessModeEnum.Always,
            SpeedScale = 1,
        };
        player.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        viewport.AddChild(player);

        videoMaterial = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://scripts/shaders/video_background_projection.gdshader"),
        };
        videoMaterial.SetShaderParameter("video_texture", viewport.GetTexture());
        videoMaterial.SetShaderParameter("cursor_uv", new Vector2(-1, -1));
        videoBackground = new MeshInstance3D
        {
            Name = "VideoBackground",
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Mesh = new QuadMesh { Material = videoMaterial },
        };
        AddChild(videoBackground);

        base._Ready();
        setProjectionCamera(videoCamera);
        player.Play();
    }

    public override void UpdateState(bool playing)
    {
        base.UpdateState(playing);
        setProjectionCamera(playing ? Game.Instance?.Runner?.Camera : videoCamera);
    }

    public override void _Process(double delta)
    {
        base._Process(delta);

        if (projectionCamera == null || videoBackground == null)
        {
            return;
        }

        updateBackgroundTransform();
        updateCursorGuard();
    }

    public void SetBackgroundDistance(double distance)
    {
        double spawnDistance = SettingsManager.Instance?.Settings.ApproachDistance.Value ?? 0;
        double playfieldDistance = Math.Max(spawnDistance, CursorPlaneDepth) + SpawnClearance;
        backgroundDistance = Math.Clamp(Math.Max(distance, playfieldDistance), 20, 200);
        updateBackgroundTransform();
    }

    private void setProjectionCamera(Camera3D camera)
    {
        if (camera == null || videoBackground == null)
        {
            return;
        }

        projectionCamera = camera;
        updateBackgroundTransform();
    }

    private void updateBackgroundTransform()
    {
        if (projectionCamera == null || videoBackground?.Mesh is not QuadMesh quad)
        {
            return;
        }

        float distance = (float)backgroundDistance;
        Rect2 visibleRect = projectionCamera.GetViewport().GetVisibleRect();
        Vector2 viewportSize = visibleRect.Size;
        float aspectRatio = viewportSize.Y > 0 ? viewportSize.X / viewportSize.Y : videoAspectRatio;
        float frustumHeight = 2f * distance * Mathf.Tan(Mathf.DegToRad(projectionCamera.Fov / 2f));
        float frustumWidth = frustumHeight * aspectRatio;
        float height = Mathf.Max(frustumHeight, frustumWidth / videoAspectRatio) * 1.1f;
        float width = height * videoAspectRatio;

        quad.Size = new Vector2(width, height);
        Vector3 position = projectionCamera.GlobalPosition + projectionCamera.GlobalBasis * new Vector3(0, 0, -distance);
        videoBackground.GlobalTransform = new Transform3D(projectionCamera.GlobalBasis, position);
    }

    private void updateCursorGuard()
    {
        if (videoMaterial == null)
        {
            return;
        }

        MeshInstance3D cursor = Playing ? Game.Instance?.Runner?.Cursor : null;
        if (cursor == null || !IsInstanceValid(cursor) || projectionCamera == null)
        {
            videoMaterial.SetShaderParameter("cursor_uv", new Vector2(-1, -1));
            return;
        }

        if (videoBackground?.Mesh is not QuadMesh quad)
        {
            return;
        }

        Vector3 cursorInCameraSpace = projectionCamera.ToLocal(cursor.GlobalPosition);
        float cursorDepth = -cursorInCameraSpace.Z;
        if (cursorDepth <= 0)
        {
            videoMaterial.SetShaderParameter("cursor_uv", new Vector2(-1, -1));
            return;
        }

        Vector3 cursorAtPlane = cursorInCameraSpace * ((float)backgroundDistance / cursorDepth);
        Vector2 cursorUv = new(
            0.5f + cursorAtPlane.X / quad.Size.X,
            0.5f - cursorAtPlane.Y / quad.Size.Y
        );
        float cursorSize = (cursor.Mesh as QuadMesh)?.Size.Y ?? 0.263f;
        float cursorScale = cursor.GlobalBasis.Y.Length();
        float cursorRadius = cursorSize * cursorScale * (float)backgroundDistance / cursorDepth / (2f * quad.Size.Y);

        videoMaterial.SetShaderParameter("cursor_uv", cursorUv);
        videoMaterial.SetShaderParameter("cursor_radius", Mathf.Clamp(cursorRadius * 1.5f + 0.01f, 0.025f, 0.12f));
    }
}
