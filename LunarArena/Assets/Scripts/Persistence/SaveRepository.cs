using Lunar.Profiles;
using Lunar.Settings;
namespace Lunar.Storage
{
    using System;
    using System.IO;
    using System.Text;
    using UnityEngine;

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
        private bool readOnly;
        private FileStream writer;
        private bool backupRequired;
        private bool busy;
        private string lastSavedJson;

        public void Dispose()
        {
            readOnly = true;
            writer?.Dispose();
            writer = null;
        }
        internal bool WriteFailed { get; private set; }
        internal string Warning(bool english) => busy ? GameText.SaveBusy.Get(english)
            : ReadOnly ? GameText.ReadOnlySave.Get(english)
            : WriteFailed ? GameText.SaveFailed.Get(english) : null;
        internal bool ReadOnly => readOnly; // Never replace a snapshot from an unknown schema.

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

        private void Load()
        {
            if (state != null) return;
            state = new Snapshot { schema = Schema };
            var args = Environment.GetCommandLineArgs();
            if (testDirectory == null && RunMode.Automated)
                return;

            string folder = testDirectory ?? Path.Combine(Application.persistentDataPath,
                Application.isEditor ? "EditorSaves" : "Saves");
            int slot = testDirectory == null ? Slot(args) : testSlot;
            path = Path.Combine(folder, $"player-{slot}.json");
            try
            {
                Directory.CreateDirectory(folder);
                try
                {
                    // Keep the handle until shutdown. The OS releases it even after a crash.
                    // Never delete the lock file: a waiting process may already own it.
                    writer = new FileStream(path + ".lock", FileMode.OpenOrCreate,
                        FileAccess.ReadWrite, FileShare.None);
                }
                catch (IOException ex) when ((ex.HResult & 0xFFFF) == 32 || (ex.HResult & 0xFFFF) == 33)
                {
                    busy = readOnly = true;
                }
                string json = File.ReadAllText(path);
                var saved = Decode<Snapshot>(json);
                if (saved == null || saved.schema != Schema || saved.match == null ||
                    saved.profiles == null || saved.preferences == null)
                {
                    // A newer game may own this file. Never replace it with defaults.
                    readOnly = true;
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
                backupRequired = !readOnly && !SaveJson.Equivalent(json, normalized);
                if (!backupRequired && !readOnly) lastSavedJson = normalized;
                state = saved;
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                readOnly = true;
                Debug.LogError("Cannot load game data: " + ex.Message);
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

        public void Save(MatchOptions opt, MatchOptions beforeSimulation, MatchOptions localCopy, Preferences pref, Store data)
        {
            Load();
            if (readOnly || writer == null) return;
            SaveSimulation(opt, beforeSimulation);
            state.match = beforeSimulation ?? localCopy ?? opt;
            state.preferences = pref;
            state.profiles = data;
            // These objects are edited in place. Compare their contents, not their references.
            string json = JsonUtility.ToJson(state);
            if (!WriteFailed && !backupRequired && json == lastSavedJson && File.Exists(path)) return;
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
                if (backupRequired)
                {
                    // Atomic replacement retains the exact input, including unrecognized fields.
                    File.Replace(temp, path, path + "." + Guid.NewGuid().ToString("N") + ".bak");
                    backupRequired = false;
                }
                else if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                lastSavedJson = json;
                WriteFailed = false;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                bool firstFailure = !WriteFailed;
                WriteFailed = true;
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
