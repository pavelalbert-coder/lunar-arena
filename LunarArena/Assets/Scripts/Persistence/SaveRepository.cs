using Lunar.Profiles;
using Lunar.Settings;
namespace Lunar.Storage
{
    using System;
    using System.IO;
    using System.Text;
    using UnityEngine;

    internal enum SaveIssue
    {
        None, Busy, InvalidData, LoadFailed, AccessDenied, DiskFull, WriteFailed
    }

    /// <summary>One snapshot per local game instance. Schema is independent of the release number.</summary>
    internal sealed class SaveRepository : IDisposable
    {
        private const int Schema = 1;

        [Serializable]
        private sealed class Snapshot
        {
            public int schema;
            public MatchOptions match;
            public Preferences preferences;
            public Store profiles;
            public bool hasSimulation;
            public MatchOptions simulation;
        }

        private readonly string testDirectory;
        private readonly int testSlot;
        private string path;
        private Snapshot state;
        private bool disposed;
        private FileStream writer;
        private string migrationInput;
        private string lastSavedJson;

        public void Dispose()
        {
            disposed = true;
            writer?.Dispose();
            writer = null;
        }

        internal SaveIssue Issue { get; private set; }
        internal bool ReadOnly => disposed || Issue != SaveIssue.None;
        internal bool WriteFailed { get; private set; }
        internal bool PrimarySlot { get; private set; }
        internal bool MemoryOnly => testDirectory == null && RunMode.Automated;
        // The live Store can contain an unsaved first profile. Only successful I/O changes this flag.
        internal bool HasSavedProfile { get; private set; }
        internal string Warning(bool english) => Issue == SaveIssue.Busy ? GameText.SaveBusy.Get(english)
            : WriteFailed ? GameText.SaveFailed.Get(english)
            : ReadOnly ? GameText.ReadOnlySave.Get(english) : null;

        public SaveRepository() { }

        private readonly Action<string> testError;
        private readonly Action testBeforeFlush;

        internal SaveRepository(string directory, int slot, Action<string> onError = null, Action beforeFlush = null)
        {
            testError = onError;
            testBeforeFlush = beforeFlush;
            testDirectory = directory;
            testSlot = slot;
        }

        private static int Slot(string[] args)
        {
            for (int i = 2; i <= 8; i++)
                if (Array.IndexOf(args, "-lanPlayer" + i) >= 0) return i;
            return Array.IndexOf(args, "-guestProfile") >= 0 ? 2 : 1;
        }

        private static SaveIssue FileIssue(Exception error, SaveIssue fallback)
        {
            if (error is UnauthorizedAccessException) return SaveIssue.AccessDenied;
            // Windows ERROR_HANDLE_DISK_FULL and ERROR_DISK_FULL.
            int code = error.HResult & 0xFFFF;
            return code == 39 || code == 112 ? SaveIssue.DiskFull : fallback;
        }

        // Only retry loading at the profile gate. Never replace a live session with a stale snapshot.
        internal bool RetryLoad()
        {
            if (disposed || !ReadOnly || WriteFailed || HasSavedProfile) return false;
            writer?.Dispose();
            writer = null;
            state = null;
            Issue = SaveIssue.None;
            Load();
            return !ReadOnly || HasSavedProfile;
        }

        private void Load()
        {
            if (state != null) return;
            state = new Snapshot { schema = Schema };
            if (disposed || MemoryOnly) return;

            string folder = testDirectory ?? Path.Combine(Application.persistentDataPath,
                Application.isEditor ? "EditorSaves" : "Saves");
            int slot = testDirectory == null ? Slot(Environment.GetCommandLineArgs()) : testSlot;
            PrimarySlot = slot == 1;
            path = Path.Combine(folder, $"player-{slot}.json");
            try
            {
                Directory.CreateDirectory(folder);
                // Never delete this file. The OS releases the handle even after a crash.
                writer = new FileStream(path + ".lock", FileMode.OpenOrCreate,
                    FileAccess.ReadWrite, FileShare.None);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // A locked or unwritable directory may still have readable profiles.
                int code = ex.HResult & 0xFFFF;
                Issue = code == 32 || code == 33 ? SaveIssue.Busy : FileIssue(ex, SaveIssue.LoadFailed);
            }

            try
            {
                // A second instance must not block atomic replacement by the writer.
                string json;
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                using (var reader = new StreamReader(stream))
                    json = reader.ReadToEnd();
                var saved = Decode<Snapshot>(json);
                if (saved == null || saved.schema != Schema || saved.match == null ||
                    saved.profiles == null || saved.preferences == null)
                {
                    // A newer game may own this file. Never replace it with defaults.
                    Issue = SaveIssue.InvalidData;
                    if (testDirectory == null) Debug.LogWarning("Cannot read save format. Preserving " + path);
                    return;
                }
                SaveRepair.Normalize(saved.match, false);
                if (saved.hasSimulation && saved.simulation != null)
                    SaveRepair.Normalize(saved.simulation, true);
                saved.preferences.Normalize();
                saved.profiles.Repair();
                // Includes old saves whose missing fields were initialized by JsonUtility.
                string normalized = JsonUtility.ToJson(saved);
                if (!ReadOnly)
                {
                    if (SaveJson.Equivalent(json, normalized)) lastSavedJson = normalized;
                    else migrationInput = json;
                }
                state = saved;
                HasSavedProfile = saved.profiles.users.Count != 0;
            }
            // A missing snapshot is normal on first launch. A missing directory or lock failure is not.
            catch (FileNotFoundException) { }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                if (Issue == SaveIssue.None) Issue = FileIssue(ex, SaveIssue.LoadFailed);
                if (testDirectory == null) Debug.LogError("Cannot load game data: " + ex.Message);
            }
        }

        // Deserialize into a fresh object so a parse failure cannot leave a partial update.
        internal static T Decode<T>(string json) where T : class, new()
        {
            if (string.IsNullOrWhiteSpace(json) || !json.TrimStart().StartsWith('{') ||
                !json.TrimEnd().EndsWith('}')) return null;
            try
            {
                var value = new T();
                JsonUtility.FromJsonOverwrite(json, value);
                return value;
            }
            catch (System.ArgumentException)
            {
                return null;
            }
        }

        public MatchOptions LoadMatch()
        {
            Load();
            var opt = state.match;
            if (!MatchOptions.ValidRoster(opt) || opt.local == 0) opt = new MatchOptions();
            // Initialize before editing map density, which is only a migration input.
            _ = opt.Bonuses;
            if (!TankInput.ValidBindings(opt.keys)) opt.keys = TankInput.Defaults();
            return opt;
        }

        public void SaveSimulation(MatchOptions opt, MatchOptions beforeSimulation)
        {
            if (beforeSimulation == null || opt.local != 0 || !MatchOptions.ValidRoster(opt))
                return;
            // Keep local controls even when storage is unavailable on return from simulation.
            beforeSimulation.en = opt.en;
            beforeSimulation.keys = opt.keys;
            beforeSimulation.hideTankNames = opt.hideTankNames;
            beforeSimulation.health = opt.health;
            beforeSimulation.bars = opt.bars;
            Load();
            state.simulation = opt.Copy();
            state.hasSimulation = true;
        }

        public void LoadSimulation(MatchOptions opt)
        {
            Load();
            if (!state.hasSimulation || !MatchOptions.ValidRoster(state.simulation) || state.simulation.local != 0)
                return;
            var saved = state.simulation.Copy();
            opt.bots = saved.bots;
            opt.split = saved.split;
            opt.model = saved.model;
            opt.style = saved.style;
            opt.level = saved.level;
            opt.roundCount = saved.roundCount;
            opt.newMap = saved.newMap;
            opt.size = saved.size;
            opt.density = saved.density;
            opt.mud = saved.mud;
            opt.mirror = saved.mirror;
            opt.mines = saved.mines;
            opt.Physics = saved.Physics;
            opt.bonuses = saved.Bonuses;
        }

        public bool Save(MatchOptions opt, MatchOptions beforeSimulation, MatchOptions localCopy, Preferences pref,
            Store data, bool retry = false)
        {
            Load();
            if (disposed) return false;
            if (MemoryOnly) return true;
            // Only a player-requested retry may write after a failure. A failed load is never retried here.
            if (writer == null || (ReadOnly && !(retry && WriteFailed))) return false;
            SaveSimulation(opt, beforeSimulation);
            state.match = beforeSimulation ?? localCopy ?? opt;
            state.preferences = pref;
            state.profiles = data;
            // These objects are edited in place. Compare their contents, not their references.
            string json = JsonUtility.ToJson(state);
            bool create = (lastSavedJson == null && migrationInput == null) || !File.Exists(path);
            if (!create && !WriteFailed && json == lastSavedJson) return true;
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var bytes = Encoding.UTF8.GetBytes(json);
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    testBeforeFlush?.Invoke();
                    stream.Flush(true);
                }
                // A missing target must never turn into permission to replace a newly arrived file.
                if (create || !File.Exists(path)) File.Move(temp, path);
                else if (migrationInput != null)
                {
                    if (!string.Equals(File.ReadAllText(path), migrationInput, StringComparison.Ordinal))
                        throw new IOException("The save file changed while migration was pending.");
                    // Atomic replacement retains the exact input, including unrecognized fields.
                    File.Replace(temp, path, path + "." + Guid.NewGuid().ToString("N") + ".bak");
                }
                else File.Replace(temp, path, null);
                migrationInput = null;
                lastSavedJson = json;
                HasSavedProfile = data.users.Count != 0;
                WriteFailed = false;
                Issue = SaveIssue.None;
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                bool firstFailure = !WriteFailed;
                WriteFailed = true;
                Issue = FileIssue(ex, SaveIssue.WriteFailed);
                if (firstFailure)
                {
                    if (testDirectory == null) Debug.LogError("Cannot save game data: " + ex.Message);
                    else testError?.Invoke(ex.Message);
                }
                try { File.Delete(temp); }
                catch (Exception cleanup) when (cleanup is IOException || cleanup is UnauthorizedAccessException)
                {
                    if (firstFailure && testDirectory == null) Debug.LogWarning(cleanup.Message);
                }
                return false;
            }
        }

        public Preferences LoadPreferences()
        {
            Load();
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            var pref = state.preferences ?? Preferences.FirstWindowsLaunch();
#else
            var pref = state.preferences ?? new Preferences();
#endif
            pref.Normalize();
            return pref;
        }

        public Store LoadProfiles()
        {
            Load();
            var data = state.profiles ?? new Store();
            data.Repair();
            return data;
        }
    }
}
