using System.Text.Json;
using SmallBizTrackG4.Models;

namespace SmallBizTrackG4.Services
{
    /// <summary>Reads / writes the JSON save file. All file errors are turned into DataStoreException.</summary>
    public class DataStore
    {
        public string FilePath { get; }
        public string? LoadWarning { get; private set; }

        public static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

        public DataStore(string? filePath = null)
        {
            FilePath = filePath ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "SmallBizTrack", "store.json");
        }

        public StoreData Load()
        {
            LoadWarning = null;
            try
            {
                if (!File.Exists(FilePath)) return new StoreData();

                string json = File.ReadAllText(FilePath);
                if (string.IsNullOrWhiteSpace(json)) return new StoreData();
                return JsonSerializer.Deserialize<StoreData>(json, JsonOptions) ?? new StoreData();
            }
            catch (JsonException)
            {
                // Corrupt file: keep a copy so nothing is lost, then start fresh.
                string backup = FilePath + $".corrupt-{DateTime.Now:yyyyMMdd-HHmmss}";
                try { File.Move(FilePath, backup); } catch (IOException) { /* ignore */ }
                LoadWarning = $"The save file was damaged. A copy was kept at:\n{backup}\nStarting with empty data.";
                return new StoreData();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new DataStoreException($"Cannot read the save file:\n{FilePath}\n\n{ex.Message}", ex);
            }
        }

        public void Save(string json)
        {
            try
            {
                string? dir = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                // write to a temp file first so a crash mid-write can't destroy the real data
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, json);
                File.Move(tmp, FilePath, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new DataStoreException($"Cannot save data to:\n{FilePath}\n\n{ex.Message}", ex);
            }
        }
    }
}
