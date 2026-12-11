using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Godot;

public static class OstCollectionManager
{
    private const string BundledCollectionsPath = "res://OST";
    private static List<MapCollection> collections = [];

    public static IReadOnlyList<MapCollection> Collections => collections;

    public static void InstallBundledCollections()
    {
        Directory.CreateDirectory(MapCollection.CollectionsFolder);

        foreach (string collectionName in DirAccess.GetDirectoriesAt(BundledCollectionsPath))
        {
            string sourcePath = $"{BundledCollectionsPath}/{collectionName}";
            if (!DirAccess.GetFilesAt(sourcePath).Contains("collection.json"))
            {
                continue;
            }

            string destination = Path.Combine(MapCollection.CollectionsFolder, collectionName);
            try
            {
                copyDirectory(sourcePath, destination);
            }
            catch (Exception exception)
            {
                Logger.Error($"Unable to install bundled OST collection '{collectionName}': {exception}");
            }
        }
    }

    public static async Task ImportMaps()
    {
        List<MapCollection> loadedCollections = loadCollections();
        if (loadedCollections.Count == 0)
        {
            collections = [];
            return;
        }

        await Task.Run(() =>
        {
            List<Map> cachedMaps = MapCache.FetchAll();

            foreach (MapCollection collection in loadedCollections)
            {
                string[] chartFiles = Directory.GetFiles(collection.FolderPath, "*.phxm", SearchOption.AllDirectories);

                foreach (string chartPath in chartFiles)
                {
                    string chartName = Path.GetFileNameWithoutExtension(chartPath);
                    Map existingMap = cachedMaps.FirstOrDefault(map => map.Name == chartName);
                    string mapFolderPath = Path.Combine(MapUtil.MapsFolder, chartName);

                    if (existingMap != null && !Directory.Exists(existingMap.FolderPath))
                    {
                        MapCache.RemoveMap(existingMap);
                        cachedMaps.Remove(existingMap);
                        existingMap = null;
                    }

                    if (existingMap != null)
                    {
                        if (existingMap.Collection != collection.Id)
                        {
                            if (!string.IsNullOrWhiteSpace(existingMap.Collection))
                            {
                                Logger.Log($"Skipping OST chart '{chartName}' because a map with that name is already assigned to another collection.");
                                continue;
                            }

                            try
                            {
                                assignCollection(existingMap, collection.Id);
                                MapCache.UpdateMap(existingMap);
                            }
                            catch (Exception exception)
                            {
                                Logger.Error($"Unable to assign installed OST chart '{chartName}' to collection '{collection.Id}': {exception}");
                            }
                        }
                        continue;
                    }

                    if (Directory.Exists(mapFolderPath))
                    {
                        try
                        {
                            Map existingFolderMap = MapParser.Decode(mapFolderPath);
                            if (existingFolderMap.Collection != collection.Id)
                            {
                                if (!string.IsNullOrWhiteSpace(existingFolderMap.Collection))
                                {
                                    Logger.Log($"Skipping OST chart '{chartName}' because a map with that name is already assigned to another collection.");
                                    continue;
                                }

                                assignCollection(existingFolderMap, collection.Id);
                            }

                            existingFolderMap.FolderPath = mapFolderPath;
                            existingFolderMap.MetadataObjectHash = MapCache.GetMd5Checksum(mapFolderPath);
                            MapCache.InsertMap(existingFolderMap);
                            cachedMaps.Add(existingFolderMap);
                        }
                        catch (Exception exception)
                        {
                            Logger.Error($"Unable to index installed OST chart '{chartName}': {exception}");
                        }
                        continue;
                    }

                    try
                    {
                        Map map = MapParser.Decode(chartPath);
                        map.Collection = collection.Id;
                        MapParser.Encode(map);
                        cachedMaps.Add(map);
                    }
                    catch (Exception exception)
                    {
                        Logger.Error($"Unable to import OST chart '{chartPath}': {exception}");
                    }
                }

                collection.MapCount = cachedMaps.Count(map => map.Collection == collection.Id);
            }

            loadedCollections.RemoveAll(collection => collection.MapCount == 0);
        });

        collections = loadedCollections;
    }

    public static MapCollection Find(string id) => collections.FirstOrDefault(collection => collection.Id == id);

    public static string GetDisplayName(string id) => Find(id)?.Name ?? id;

    private static List<MapCollection> loadCollections()
    {
        List<MapCollection> result = [];
        if (!Directory.Exists(MapCollection.CollectionsFolder))
        {
            return result;
        }

        foreach (string folder in Directory.GetDirectories(MapCollection.CollectionsFolder))
        {
            try
            {
                result.Add(MapCollection.Load(folder));
            }
            catch (Exception exception)
            {
                Logger.Error($"Unable to load OST collection '{folder}': {exception}");
            }
        }

        return result.OrderBy(collection => collection.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private static void assignCollection(Map map, string collectionId)
    {
        string metadataPath = Path.Combine(map.FolderPath, "metadata.json");
        JsonNode metadataNode = JsonNode.Parse(File.ReadAllText(metadataPath))
            ?? throw new InvalidDataException($"Map metadata is empty: {metadataPath}");
        if (metadataNode is not JsonObject metadata)
        {
            throw new InvalidDataException($"Map metadata must be a JSON object: {metadataPath}");
        }

        metadata["Collection"] = collectionId;
        File.WriteAllText(metadataPath, metadata.ToJsonString());

        string objectsPath = Path.Combine(map.FolderPath, "objects.phxmo");
        map.Collection = collectionId;
        map.MetadataObjectHash = MapCache.GetMd5Checksum(map.FolderPath);
        map.LastModifiedMetadata = File.GetLastWriteTime(metadataPath).ToString("O", CultureInfo.InvariantCulture);
        map.LastModifiedNotes = File.GetLastWriteTime(objectsPath).ToString("O", CultureInfo.InvariantCulture);
    }

    private static void copyDirectory(string sourcePath, string destinationPath)
    {
        Directory.CreateDirectory(destinationPath);

        foreach (string sourceFile in DirAccess.GetFilesAt(sourcePath))
        {
            if (sourceFile.EndsWith(".import", StringComparison.OrdinalIgnoreCase) || sourceFile.EndsWith(".uid", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string destinationFile = Path.Combine(destinationPath, sourceFile);
            if (File.Exists(destinationFile))
            {
                continue;
            }

            Godot.FileAccess source = Godot.FileAccess.Open($"{sourcePath}/{sourceFile}", Godot.FileAccess.ModeFlags.Read);
            if (source == null)
            {
                throw new IOException($"Could not read bundled OST file '{sourcePath}/{sourceFile}': {Godot.FileAccess.GetOpenError()}");
            }

            byte[] buffer = source.GetBuffer((long)source.GetLength());
            source.Close();
            File.WriteAllBytes(destinationFile, buffer);
        }

        foreach (string subdirectory in DirAccess.GetDirectoriesAt(sourcePath))
        {
            copyDirectory($"{sourcePath}/{subdirectory}", Path.Combine(destinationPath, subdirectory));
        }
    }
}
