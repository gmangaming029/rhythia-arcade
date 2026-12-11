using System;
using System.Collections.Generic;
using Godot;

namespace Spaces;

public partial class ProceduralSpace : BaseSpace
{
    public enum SpaceStyle
    {
        InfiniteFrames,
        Shattered,
        Helix,
        Gridspace,
        Crystal,
        Orbit,
        Poly,
        Arches,
    }

    private sealed record AnimatedNode(Node3D Node, Vector3 RotationSpeed);

    [Export]
    public SpaceStyle Style { get; set; }

    private readonly List<Node3D> frames = [];
    private readonly List<AnimatedNode> animatedNodes = [];

    private StandardMaterial3D primaryMaterial;
    private StandardMaterial3D secondaryMaterial;
    private StandardMaterial3D accentMaterial;
    private SphereMesh shardMesh;
    private CylinderMesh pyramidMesh;
    private SettingsProfile settings;
    private Random random;
    private double elapsed;

    public override void _Ready()
    {
        random = new Random(9321 + (int)Style * 211);
        createMaterials();
        shardMesh = new SphereMesh { Radius = 1, Height = 2, RadialSegments = 5, Rings = 3 };
        pyramidMesh = new CylinderMesh { TopRadius = 0, BottomRadius = 1, Height = 2, RadialSegments = 5 };
        generateSpace();
        base._Ready();
        settings = SettingsManager.Instance.Settings;
    }

    public override void _Process(double delta)
    {
        base._Process(delta);

        if (settings == null || !settings.SpaceEffects)
        {
            return;
        }

        elapsed += delta;
        foreach (AnimatedNode animated in animatedNodes)
        {
            animated.Node.Rotation += animated.RotationSpeed * (float)delta;
        }

        if (Style == SpaceStyle.InfiniteFrames)
        {
            for (int i = 0; i < frames.Count; i++)
            {
                float depth = 6 + (float)((elapsed * 7 + i * 4.5) % 96);
                frames[i].Position = new Vector3(0, 0, -depth);
                frames[i].Scale = Vector3.One * (1 + depth * 0.008f);
            }
        }
    }

    private void createMaterials()
    {
        Color primary = Style switch
        {
            SpaceStyle.Shattered => new Color(0.17f, 0.66f, 1),
            SpaceStyle.Helix => new Color(0.2f, 0.44f, 1),
            SpaceStyle.Gridspace => new Color(0.12f, 0.8f, 0.98f),
            SpaceStyle.Crystal => new Color(0.36f, 0.7f, 1),
            SpaceStyle.Orbit => new Color(0.16f, 0.57f, 1),
            SpaceStyle.Poly => new Color(0.42f, 0.48f, 1),
            SpaceStyle.Arches => new Color(0.13f, 0.68f, 1),
            _ => new Color(0.17f, 0.63f, 1),
        };
        Color secondary = primary.Lerp(new Color(0.08f, 0.19f, 0.68f), 0.48f);
        Color accent = primary.Lerp(new Color(0.65f, 0.2f, 1), 0.5f);

        primaryMaterial = createMaterial(primary, 1.2f);
        secondaryMaterial = createMaterial(secondary, 0.85f);
        accentMaterial = createMaterial(accent, 0.7f);
    }

    private static StandardMaterial3D createMaterial(Color color, float emissionEnergy)
    {
        return new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = color,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = emissionEnergy,
        };
    }

    private void generateSpace()
    {
        switch (Style)
        {
            case SpaceStyle.InfiniteFrames:
                createInfiniteFrames();
                break;
            case SpaceStyle.Shattered:
                createShatteredField();
                break;
            case SpaceStyle.Helix:
                createHelix();
                break;
            case SpaceStyle.Gridspace:
                createGridspace();
                break;
            case SpaceStyle.Crystal:
                createCrystalField();
                break;
            case SpaceStyle.Orbit:
                createOrbit();
                break;
            case SpaceStyle.Poly:
                createPolyField();
                break;
            case SpaceStyle.Arches:
                createArches();
                break;
        }
    }

    private void createInfiniteFrames()
    {
        for (int i = 0; i < 22; i++)
        {
            float depth = 6 + i * 4.5f;
            float width = 5.2f + i * 0.55f;
            float height = 4.4f + i * 0.46f;
            float thickness = 0.045f + i * 0.002f;
            Node3D frame = new()
            {
                Name = $"Frame{i + 1}",
                Position = new Vector3(0, 0, -depth),
            };
            AddChild(frame);
            addBox(frame, new Vector3(0, height / 2, 0), new Vector3(width, thickness, thickness), i % 3 == 0 ? accentMaterial : primaryMaterial);
            addBox(frame, new Vector3(0, -height / 2, 0), new Vector3(width, thickness, thickness), primaryMaterial);
            addBox(frame, new Vector3(-width / 2, 0, 0), new Vector3(thickness, height, thickness), secondaryMaterial);
            addBox(frame, new Vector3(width / 2, 0, 0), new Vector3(thickness, height, thickness), secondaryMaterial);
            frames.Add(frame);
        }
    }

    private void createShatteredField()
    {
        for (int i = 0; i < 84; i++)
        {
            float depth = random.Next(12, 100);
            float side = random.Next(0, 2) == 0 ? -1 : 1;
            float x = side * (3.4f + depth * 0.12f + (float)random.NextDouble() * 5);
            float y = ((float)random.NextDouble() - 0.5f) * (3 + depth * 0.18f);
            Node3D fragment = new()
            {
                Name = $"Fragment{i + 1}",
                Position = new Vector3(x, y, -depth),
                Rotation = randomRotation(),
                Scale = new Vector3(
                    0.18f + (float)random.NextDouble() * 0.75f,
                    0.18f + (float)random.NextDouble() * 0.95f,
                    0.18f + (float)random.NextDouble() * 0.7f
                ),
            };
            AddChild(fragment);
            addMesh(fragment, shardMesh, i % 4 == 0 ? accentMaterial : (i % 2 == 0 ? primaryMaterial : secondaryMaterial));
            addAnimated(fragment, randomRotationSpeed(0.12f, 0.5f));
        }
    }

    private void createHelix()
    {
        for (int strand = 0; strand < 3; strand++)
        {
            for (int i = 0; i < 46; i++)
            {
                float depth = 5 + i * 2.2f;
                float angle = depth * 0.19f + Mathf.Tau * strand / 3;
                float radius = 3.8f + depth * 0.095f;
                Node3D link = new()
                {
                    Name = $"Helix{strand + 1}Link{i + 1}",
                    Position = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, -depth),
                    Rotation = new Vector3(0, 0, angle),
                };
                AddChild(link);
                Material material = strand == 1 ? accentMaterial : (i % 2 == 0 ? primaryMaterial : secondaryMaterial);
                addBox(link, Vector3.Zero, new Vector3(0.42f + depth * 0.002f, 0.16f, 0.12f), material);
            }
        }
    }

    private void createGridspace()
    {
        for (int i = 0; i < 18; i++)
        {
            float depth = 8 + i * 5.2f;
            float width = 6 + depth * 0.16f;
            float height = 4.8f + depth * 0.13f;
            float xOffset = 4.4f + depth * 0.1f;
            for (int side = -1; side <= 1; side += 2)
            {
                Node3D platform = new()
                {
                    Name = $"Platform{side}_{i + 1}",
                    Position = new Vector3(side * xOffset, -2.6f - depth * 0.02f, -depth),
                    Rotation = new Vector3(0, 0, side * 0.06f),
                };
                AddChild(platform);
                Material material = i % 3 == 0 ? accentMaterial : primaryMaterial;
                addBox(platform, new Vector3(0, height * 0.45f, 0), new Vector3(width, 0.045f, 0.045f), material);
                addBox(platform, new Vector3(0, -height * 0.45f, 0), new Vector3(width, 0.045f, 0.045f), material);
                addBox(platform, new Vector3(-width * 0.48f, 0, 0), new Vector3(0.045f, height, 0.045f), secondaryMaterial);
                addBox(platform, new Vector3(width * 0.48f, 0, 0), new Vector3(0.045f, height, 0.045f), secondaryMaterial);

                if (i % 2 == 0)
                {
                    Node3D cube = new()
                    {
                        Name = $"FloatingCube{side}_{i + 1}",
                        Position = new Vector3(side * (width * 0.2f), height * 0.6f, 0),
                        Rotation = randomRotation(),
                    };
                    platform.AddChild(cube);
                    addBox(cube, Vector3.Zero, Vector3.One * (0.32f + depth * 0.004f), accentMaterial);
                    addAnimated(cube, randomRotationSpeed(0.04f, 0.18f));
                }
            }
        }
    }

    private void createCrystalField()
    {
        for (int i = 0; i < 22; i++)
        {
            float depth = 9 + i * 4.2f;
            float side = i % 2 == 0 ? -1 : 1;
            float x = side * (3.5f + depth * 0.09f);
            float y = ((i % 5) - 2) * (0.75f + depth * 0.015f);
            Node3D cluster = new()
            {
                Name = $"CrystalCluster{i + 1}",
                Position = new Vector3(x, y, -depth),
            };
            AddChild(cluster);

            for (int crystal = 0; crystal < 3; crystal++)
            {
                Node3D shard = new()
                {
                    Name = $"Shard{crystal + 1}",
                    Position = new Vector3(
                        (crystal - 1) * (0.52f + depth * 0.01f),
                        crystal == 1 ? 0.25f : -0.15f,
                        (crystal - 1) * 0.12f
                    ),
                    Rotation = randomRotation(),
                    Scale = new Vector3(
                        0.38f + (float)random.NextDouble() * 0.38f,
                        0.65f + (float)random.NextDouble() * 0.9f,
                        0.38f + (float)random.NextDouble() * 0.38f
                    ),
                };
                cluster.AddChild(shard);
                Material material = crystal == 1 ? accentMaterial : primaryMaterial;
                addMesh(shard, pyramidMesh, material);
                addMesh(shard, pyramidMesh, secondaryMaterial, new Vector3(Mathf.Pi, 0, 0));
            }
        }
    }

    private void createOrbit()
    {
        for (int i = 0; i < 12; i++)
        {
            float depth = 7 + i * 7.5f;
            float radius = 3.8f + depth * 0.085f;
            Node3D ring = new()
            {
                Name = $"Orbit{i + 1}",
                Position = new Vector3(0, 0, -depth),
                Rotation = new Vector3(0, 0, i % 2 == 0 ? 0.2f : -0.2f),
            };
            AddChild(ring);

            addRingSegments(ring, radius, 32, 0.055f, i % 3 == 0 ? accentMaterial : primaryMaterial);
            Node3D orb = new()
            {
                Name = "Satellite",
                Position = new Vector3(radius, 0, 0),
                Scale = Vector3.One * (0.22f + depth * 0.003f),
            };
            ring.AddChild(orb);
            addMesh(orb, shardMesh, secondaryMaterial);
            addAnimated(ring, new Vector3(0, 0, (i % 2 == 0 ? 1 : -1) * (0.06f + i * 0.004f)));
        }
    }

    private void createPolyField()
    {
        for (int i = 0; i < 54; i++)
        {
            float depth = 9 + (i % 18) * 4.8f;
            float side = i % 2 == 0 ? -1 : 1;
            float x = side * (3.8f + depth * 0.105f + (float)random.NextDouble() * 3);
            float y = ((float)random.NextDouble() - 0.5f) * (3 + depth * 0.12f);
            Node3D polygon = new()
            {
                Name = $"Polygon{i + 1}",
                Position = new Vector3(x, y, -depth),
                Rotation = randomRotation(),
                Scale = new Vector3(0.35f, 0.45f + (float)random.NextDouble() * 0.7f, 0.35f),
            };
            AddChild(polygon);
            addMesh(polygon, pyramidMesh, i % 5 == 0 ? accentMaterial : (i % 2 == 0 ? primaryMaterial : secondaryMaterial));
            addAnimated(polygon, randomRotationSpeed(0.08f, 0.28f));
        }
    }

    private void createArches()
    {
        const int segments = 28;
        for (int i = 0; i < 14; i++)
        {
            float depth = 8 + i * 7.2f;
            float radius = 4.2f + i * 0.62f;
            Node3D arch = new()
            {
                Name = $"Arch{i + 1}",
                Position = new Vector3(0, -0.35f, -depth),
                Rotation = new Vector3(0, 0, i % 2 == 0 ? 0.04f : -0.04f),
            };
            AddChild(arch);

            float segmentLength = 2 * radius * Mathf.Sin(Mathf.Pi / segments) * 1.15f;
            for (int segment = 0; segment < segments; segment++)
            {
                float angle = Mathf.Tau * segment / segments;
                Vector3 position = new(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0);
                Node3D support = new()
                {
                    Name = $"Segment{segment + 1}",
                    Position = position,
                    Rotation = new Vector3(0, 0, angle + Mathf.Pi / 2),
                };
                arch.AddChild(support);
                Material material = segment % 4 == 0 ? accentMaterial : (i % 2 == 0 ? primaryMaterial : secondaryMaterial);
                addBox(support, Vector3.Zero, new Vector3(segmentLength, 0.12f, 0.12f), material);
            }

            addAnimated(arch, new Vector3(0, 0, i % 2 == 0 ? 0.025f : -0.025f));
        }
    }

    private void addRingSegments(Node3D parent, float radius, int segments, float thickness, Material material)
    {
        float segmentLength = 2 * radius * Mathf.Sin(Mathf.Pi / segments) * 1.1f;
        for (int i = 0; i < segments; i++)
        {
            float angle = Mathf.Tau * i / segments;
            Node3D segment = new()
            {
                Name = $"Segment{i + 1}",
                Position = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0),
                Rotation = new Vector3(0, 0, angle + Mathf.Pi / 2),
            };
            parent.AddChild(segment);
            addBox(segment, Vector3.Zero, new Vector3(segmentLength, thickness, thickness), material);
        }
    }

    private MeshInstance3D addBox(Node3D parent, Vector3 position, Vector3 size, Material material)
    {
        MeshInstance3D instance = new()
        {
            Mesh = new BoxMesh { Size = size },
            MaterialOverride = material,
            Position = position,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        parent.AddChild(instance);
        return instance;
    }

    private static MeshInstance3D addMesh(Node3D parent, Mesh mesh, Material material, Vector3 rotation = default)
    {
        MeshInstance3D instance = new()
        {
            Mesh = mesh,
            MaterialOverride = material,
            Rotation = rotation,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        parent.AddChild(instance);
        return instance;
    }

    private void addAnimated(Node3D node, Vector3 rotationSpeed)
    {
        animatedNodes.Add(new AnimatedNode(node, rotationSpeed));
    }

    private Vector3 randomRotation()
    {
        return new Vector3(
            (float)random.NextDouble() * Mathf.Tau,
            (float)random.NextDouble() * Mathf.Tau,
            (float)random.NextDouble() * Mathf.Tau
        );
    }

    private Vector3 randomRotationSpeed(float minimum, float maximum)
    {
        float range = maximum - minimum;
        return new Vector3(
            minimum + (float)random.NextDouble() * range,
            minimum + (float)random.NextDouble() * range,
            minimum + (float)random.NextDouble() * range
        );
    }
}
