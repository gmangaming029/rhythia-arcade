using System.Collections.Generic;
using Godot;

public partial class SettingsGameplayPreview : Panel
{
    private readonly List<Note> previewNotes = [];

    private SubViewport viewport;
    private Node3D worldRoot;
    private Camera3D camera;
    private MeshInstance3D playfield;
    private MeshInstance3D gridGuides;
    private MeshInstance3D cursor;
    private StandardMaterial3D playfieldMaterial;
    private StandardMaterial3D gridGuidesMaterial;
    private StandardMaterial3D cursorMaterial;
    private NoteRenderer noteRenderer;
    private Attempt previewAttempt;
    private BaseSpace previewSpace;
    private double elapsed;

    public override void _Ready()
    {
        viewport = GetNode<SubViewport>("ViewportContainer/Viewport");
        worldRoot = new Node3D { Name = "GameplayWorld" };
        viewport.AddChild(worldRoot);

        camera = new Camera3D
        {
            Name = "Camera3D",
            Position = new Vector3(0, 0, 3.75f),
            Current = true,
        };
        worldRoot.AddChild(camera);

        playfieldMaterial = createTextureMaterial();
        playfield = new MeshInstance3D
        {
            Name = "Grid",
            Mesh = new QuadMesh { Size = new Vector2(4, 4), Material = playfieldMaterial },
        };
        worldRoot.AddChild(playfield);

        gridGuidesMaterial = createTextureMaterial();
        gridGuides = new MeshInstance3D
        {
            Name = "GridGuides",
            Position = new Vector3(0, 0, -0.2f),
            Mesh = new QuadMesh { Size = new Vector2(4.04f, 4.04f), Material = gridGuidesMaterial },
        };
        worldRoot.AddChild(gridGuides);

        cursorMaterial = createTextureMaterial();
        cursor = new MeshInstance3D
        {
            Name = "Cursor",
            Position = new Vector3(0, 0, 0.02f),
            Mesh = new QuadMesh { Size = new Vector2(0.263f, 0.263f), Material = cursorMaterial },
        };
        worldRoot.AddChild(cursor);

        Node3D renderers = new() { Name = "Renderers" };
        worldRoot.AddChild(renderers);
        noteRenderer = new NoteRenderer { Name = "Notes" };
        renderers.AddChild(noteRenderer);

        createPreviewChart();
        previewAttempt = new Attempt(new Map { Name = "SettingsPreview", Length = 2400, Notes = [.. previewNotes] }, 1, 0, new CameraLock(), []);

        if (SkinManager.Instance != null)
        {
            SkinManager.Instance.Loaded += updateSkin;
            updateSkin(SkinManager.Instance.Skin);
        }

        ApplySettings();
        addLabel("LIVE GAMEPLAY PREVIEW", 10, 36, 16, Colors.White);
        addLabel("ACTUAL PLAYFIELD RENDER  •  SAMPLE CHART", -34, -10, 11, new Color(0.82f, 0.78f, 0.9f), true);
    }

    public override void _ExitTree()
    {
        if (SkinManager.Instance != null)
        {
            SkinManager.Instance.Loaded -= updateSkin;
        }
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree() || previewAttempt == null)
        {
            return;
        }

        SettingsProfile settings = SettingsManager.Instance.Settings;
        elapsed += delta;
        previewAttempt.Progress = elapsed * 1000 % 2400;

        float cursorTime = (float)elapsed;
        cursorMaterial.AlbedoTexture = SkinManager.Instance.Skin.GetCursorFrame();
        cursor.Position = new Vector3(
            Mathf.Sin(cursorTime * 1.2f) * 1.35f,
            Mathf.Cos(cursorTime * 0.85f) * 1.35f,
            0.02f
        );
        camera.Fov = (float)settings.FoV.Value;
        playfield.Visible = !settings.NoPlayfieldOutline.Value;
        gridGuides.Visible = settings.GridGuides.Value;
        cursor.Visible = settings.CursorOpacity.Value > 0;
        cursor.Transparency = 1f - Mathf.Clamp((float)settings.CursorOpacity.Value, 0, 1);
        ((QuadMesh)cursor.Mesh).Size = Vector2.One * (float)(0.263f * settings.CursorScale.Value);
        noteRenderer.RenderPreview(delta, previewAttempt.Progress, previewNotes, previewAttempt);
    }

    private void ApplySettings()
    {
        SettingsProfile settings = SettingsManager.Instance.Settings;
        camera.Fov = (float)settings.FoV.Value;
        playfield.Visible = !settings.NoPlayfieldOutline.Value;
        gridGuides.Visible = settings.GridGuides.Value;
        cursor.Visible = settings.CursorOpacity.Value > 0;
        cursor.Transparency = 1f - Mathf.Clamp((float)settings.CursorOpacity.Value, 0, 1);
        ((QuadMesh)cursor.Mesh).Size = Vector2.One * (float)(0.263f * settings.CursorScale.Value);
    }

    private void updateSkin(SkinProfile skin)
    {
        playfieldMaterial.AlbedoTexture = skin.GridImage;
        gridGuidesMaterial.AlbedoTexture = skin.GridGuidesImage;
        cursorMaterial.AlbedoTexture = skin.GetCursorFrame();
        noteRenderer.Setup(SettingsManager.Instance.Settings, skin);

        if (previewSpace != null)
        {
            previewSpace.QueueFree();
        }

        previewSpace = SkinManager.CreateSpaceForEditor(true);
        worldRoot.AddChild(previewSpace);
        previewSpace.Load();
        previewSpace.UpdateState(false);
        camera.Current = true;
    }

    private static StandardMaterial3D createTextureMaterial()
    {
        return new StandardMaterial3D
        {
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            DisableFog = true,
            AlbedoColor = Colors.White,
        };
    }

    private void addLabel(string text, float offsetTop, float offsetBottom, int fontSize, Color color, bool alignBottom = false)
    {
        Label label = new()
        {
            Text = text,
            AnchorLeft = 0,
            AnchorRight = 1,
            AnchorTop = alignBottom ? 1 : 0,
            AnchorBottom = alignBottom ? 1 : 0,
            OffsetLeft = 18,
            OffsetRight = -18,
            OffsetTop = offsetTop,
            OffsetBottom = offsetBottom,
            MouseFilter = MouseFilterEnum.Ignore,
            VerticalAlignment = alignBottom ? VerticalAlignment.Bottom : VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        label.AddThemeFontOverride("font", ThemeDB.FallbackFont);
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color);
        AddChild(label);
    }

    private void createPreviewChart()
    {
        Vector2[] positions =
        [
            new(-1.15f, 1.15f), new(-0.2f, 0.75f), new(0.8f, 1.2f), new(1.2f, 0.3f),
            new(0.5f, -0.6f), new(-0.55f, -0.95f), new(-1.25f, -0.15f), new(0.05f, 0.2f),
        ];

        for (int i = 0; i < 32; i++)
        {
            Vector2 position = positions[i % positions.Length];
            previewNotes.Add(new Note(i, 300 + i * 65, position.X, position.Y));
        }
    }
}
