using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;

public sealed class MapCollection
{
    [JsonIgnore]
    public string Id { get; set; } = "";

    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("creator")]
    public string Creator { get; set; } = "";

    [JsonPropertyName("image")]
    public string Image { get; set; } = "";

    [JsonPropertyName("outline_color")]
    public string OutlineColorHex { get; set; } = "#FF0055";

    [JsonIgnore]
    public string FolderPath { get; set; } = "";

    [JsonIgnore]
    public Texture2D Cover { get; set; } = Map.DefaultCover;

    [JsonIgnore]
    public Color OutlineColor { get; set; } = Color.FromHtml("#FF0055");

    [JsonIgnore]
    public int MapCount { get; set; }

    public static string CollectionsFolder => Path.Combine(Constants.USER_FOLDER, "ost");

    public static MapCollection Load(string folderPath)
    {
        string configPath = Path.Combine(folderPath, "collection.json");
        MapCollection collection = JsonSerializer.Deserialize<MapCollection>(File.ReadAllText(configPath), new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
        }) ?? throw new InvalidDataException($"Collection config is empty: {configPath}");

        collection.Id = Path.GetFileName(folderPath);
        collection.FolderPath = folderPath;
        if (string.IsNullOrWhiteSpace(collection.Name))
        {
            throw new InvalidDataException($"Collection config must include a name: {configPath}");
        }

        if (string.IsNullOrWhiteSpace(collection.Creator))
        {
            throw new InvalidDataException($"Collection config must include a creator: {configPath}");
        }

        try
        {
            collection.OutlineColor = Color.FromHtml(string.IsNullOrWhiteSpace(collection.OutlineColorHex) ? "#FF0055" : collection.OutlineColorHex);
        }
        catch (Exception exception)
        {
            throw new InvalidDataException($"Invalid outline_color in {configPath}.", exception);
        }

        if (!string.IsNullOrWhiteSpace(collection.Image))
        {
            string imagePath = Path.GetFullPath(Path.Combine(folderPath, collection.Image));
            string rootPath = Path.GetFullPath(folderPath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!imagePath.StartsWith(rootPath, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            {
                throw new InvalidDataException($"Collection image must be inside its folder: {configPath}");
            }

            if (File.Exists(imagePath))
            {
                Image image = new();
                Error error = image.Load(imagePath);
                if (error != Error.Ok)
                {
                    throw new InvalidDataException($"Could not load collection image '{collection.Image}' ({error}).");
                }

                collection.Cover = ImageTexture.CreateFromImage(image);
            }
            else
            {
                throw new FileNotFoundException($"Collection image '{collection.Image}' was not found.", imagePath);
            }
        }

        return collection;
    }
}
