using Godot;

public partial class CinematicPostProcess : ColorRect
{
    private const string ShaderPath = "res://scripts/shaders/cinematic_post_process.gdshader";

    private ShaderMaterial postProcessMaterial;
    private Camera3D targetCamera;
    private CameraAttributes originalCameraAttributes;
    private CameraAttributesPractical depthOfFieldAttributes;

    public static CinematicPostProcess Instance { get; private set; }

    public override void _EnterTree()
    {
        Instance = this;
        if (postProcessMaterial != null)
        {
            applySettings();
        }
    }

    public override void _Ready()
    {
        Instance = this;
        MouseFilter = MouseFilterEnum.Ignore;
        postProcessMaterial = new ShaderMaterial
        {
            Shader = GD.Load<Shader>(ShaderPath),
        };
        Material = postProcessMaterial;
        applySettings();
    }

    public override void _ExitTree()
    {
        restoreCameraAttributes();
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public static void Refresh()
    {
        Instance?.applySettings();
    }

    private void applySettings()
    {
        SettingsProfile settings = SettingsManager.Instance?.Settings;
        if (settings == null || postProcessMaterial == null)
        {
            return;
        }

        float vignette = (float)settings.CinematicVignette.Value;
        float filmGrain = (float)settings.CinematicFilmGrain.Value;
        float chromaticAberration = (float)settings.CinematicChromaticAberration.Value;
        float letterbox = (float)settings.CinematicLetterbox.Value;
        float colorGrading = (float)settings.CinematicColorGrading.Value;
        float bloom = (float)settings.CinematicBloom.Value;
        float emissiveBloom = (float)settings.CinematicEmissiveBloom.Value;
        float lensFlare = (float)settings.CinematicLensFlare.Value;
        float lensDistortion = (float)settings.CinematicLensDistortion.Value;
        float depthOfField = (float)settings.CinematicDepthOfField.Value;

        postProcessMaterial.SetShaderParameter("vignette_strength", vignette);
        postProcessMaterial.SetShaderParameter("film_grain_strength", filmGrain);
        postProcessMaterial.SetShaderParameter("chromatic_aberration", chromaticAberration);
        postProcessMaterial.SetShaderParameter("letterbox_amount", letterbox);
        postProcessMaterial.SetShaderParameter("color_grading", colorGrading);
        postProcessMaterial.SetShaderParameter("bloom_strength", bloom);
        postProcessMaterial.SetShaderParameter("emissive_bloom_strength", emissiveBloom);
        postProcessMaterial.SetShaderParameter("lens_flare_strength", lensFlare);
        postProcessMaterial.SetShaderParameter("lens_distortion", lensDistortion);
        Visible =
            vignette > 0
            || filmGrain > 0
            || chromaticAberration > 0
            || letterbox > 0
            || colorGrading > 0
            || bloom > 0
            || emissiveBloom > 0
            || lensFlare > 0
            || lensDistortion != 0;

        updateDepthOfField(settings, depthOfField);
    }

    private void updateDepthOfField(SettingsProfile settings, float strength)
    {
        Camera3D camera = SceneManager.Scene switch
        {
            Game game => game.Runner?.Camera,
            MainMenu mainMenu => mainMenu.GetSpace()?.Camera,
            _ => null,
        };
        if (camera == null)
        {
            return;
        }

        if (targetCamera != camera)
        {
            restoreCameraAttributes();
            targetCamera = camera;
            originalCameraAttributes = camera.Attributes;
        }

        if (strength <= 0)
        {
            if (camera.Attributes == depthOfFieldAttributes)
            {
                camera.Attributes = originalCameraAttributes;
            }
            return;
        }

        depthOfFieldAttributes ??= new CameraAttributesPractical();
        float focusDistance = (float)settings.CinematicFocusDistance.Value;
        float transition = Mathf.Max(0.1f, focusDistance * 0.25f);

        depthOfFieldAttributes.DofBlurNearEnabled = true;
        depthOfFieldAttributes.DofBlurNearDistance = Mathf.Max(0.1f, focusDistance - transition);
        depthOfFieldAttributes.DofBlurNearTransition = transition;
        depthOfFieldAttributes.DofBlurFarEnabled = true;
        depthOfFieldAttributes.DofBlurFarDistance = focusDistance;
        depthOfFieldAttributes.DofBlurFarTransition = transition;
        depthOfFieldAttributes.DofBlurAmount = 0.2f * strength;
        camera.Attributes = depthOfFieldAttributes;
    }

    private void restoreCameraAttributes()
    {
        if (targetCamera != null && targetCamera.Attributes == depthOfFieldAttributes)
        {
            targetCamera.Attributes = originalCameraAttributes;
        }

        targetCamera = null;
        originalCameraAttributes = null;
        depthOfFieldAttributes = null;
    }
}
