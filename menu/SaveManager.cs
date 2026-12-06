using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BotanicGarden.Common.Saves;

public record SaveInfo(string Name, string FullPath, DateTime LastModified);

public record WorldGenParams(
    int GridWidth = 256,
    int GridDepth = 256,
    int GridHeight = 128,
    int MinTerrainHeight = 10,
    int MaxTerrainHeight = 45
);

public static class SaveManager
{
    public static string CurrentSavePath { get; set; } = string.Empty;
    public static bool IsNewSave { get; set; } = true;
    public static WorldGenParams CurrentWorldParams { get; set; } = new();

    public static string SavesRootDir
    {
        get
        {
            string path = ProjectSettings.GlobalizePath("user://saves");
            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);
            return path;
        }
    }

    public static List<SaveInfo> GetAllSaves()
    {
        var saves = new List<SaveInfo>();

        foreach (string dir in Directory.GetDirectories(SavesRootDir))
        {
            string simFile = Path.Combine(dir, "save.sim");
            string optFile = Path.Combine(dir, "options.conf");

            if (File.Exists(simFile) && File.Exists(optFile))
            {
                string name = Path.GetFileName(dir);
                DateTime modified = File.GetLastWriteTime(simFile);
                saves.Add(new SaveInfo(name, dir, modified));
            }
        }

        return saves.OrderByDescending(s => s.LastModified).ToList();
    }

    public static bool TryPrepareNewSave(string rawName, WorldGenParams worldParams, out string error)
    {
        error = string.Empty;
        string cleanName = rawName.Trim();

        if (string.IsNullOrWhiteSpace(cleanName))
        {
            error = "File name cannot be empty or whitespace.";
            return false;
        }

        if (cleanName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            error = "File name contains invalid characters.";
            return false;
        }

        if (worldParams.MinTerrainHeight >= worldParams.MaxTerrainHeight)
        {
            error = "Minimal height of terrain must be less than the maximum height.";
            return false;
        }

        if (worldParams.MaxTerrainHeight >= worldParams.GridHeight)
        {
            error = "Maximum height of terrain must be less than the world height.";
            return false;
        }

        string fullPath = Path.Combine(SavesRootDir, cleanName);
        if (Directory.Exists(fullPath))
        {
            bool isValidSave = File.Exists(Path.Combine(fullPath, "save.sim")) &&
                            File.Exists(Path.Combine(fullPath, "options.conf"));

            error = isValidSave
                ? "Save with that name already exists."
                : "A folder with that name already exists in the saves directory (but it's not a valid save).";
            return false;
        }

        Directory.CreateDirectory(fullPath);
        CurrentSavePath = fullPath;
        CurrentWorldParams = worldParams;
        IsNewSave = true;
        return true;
    }

    public static void SelectExistingSave(string fullPath)
    {
        CurrentSavePath = fullPath;
        IsNewSave = false;
    }

    public static bool DeleteSave(string fullPath)
    {
        string normalizedRoot = Path.GetFullPath(SavesRootDir);
        string normalizedTarget = Path.GetFullPath(fullPath);

        if (!normalizedTarget.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase) ||
            normalizedTarget == normalizedRoot)
        {
            return false;
        }

        if (!Directory.Exists(normalizedTarget))
            return false;

        Directory.Delete(normalizedTarget, recursive: true);

        if (CurrentSavePath == fullPath)
            CurrentSavePath = string.Empty;

        return true;
    }
    public static void OpenSavesFolder()
    {
        OS.ShellOpen(SavesRootDir);
    }
}