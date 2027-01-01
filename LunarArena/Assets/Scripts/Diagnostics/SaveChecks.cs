using Lunar.Profiles;
using Lunar.Settings;
using Lunar.Simulation;
using Lunar.Storage;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Lunar.Diagnostics
{
    internal sealed partial class ArenaDiagnostics
    {
        private static bool CheckRepeatedSave(string dir)
        {
            int writes = 0, errors = 0;
            bool diskFull = false;
            using var repo = new SaveRepository(dir, 3, _ => errors++, () =>
            {
                writes++;
                if (diskFull) throw new IOException("Simulated disk full", unchecked((int)0x80070070));
            });
            var options = repo.LoadMatch();
            var preferences = repo.LoadPreferences();
            var profiles = repo.LoadProfiles();
            string path = Path.Combine(dir, "player-3.json");
            void Save() => repo.Save(options, null, null, preferences, profiles);

            Save();
            Save();
            if (writes != 1 || repo.WriteFailed) return false;
            string original = File.ReadAllText(path);
            preferences.room = "New room";
            diskFull = true;
            Save();
            Save();
            if (writes != 3 || errors != 1 || !repo.WriteFailed || File.ReadAllText(path) != original ||
                Directory.GetFiles(dir, "*.tmp").Length != 0) return false;
            diskFull = false;
            Save();
            Save();
            if (writes != 4 || repo.WriteFailed || !File.ReadAllText(path).Contains("New room")) return false;
            File.Delete(path);
            Save();
            if (writes != 5 || !File.Exists(path)) return false;
            Debug.Log("SAVE DEDUPLICATION AND DISK FULL CHECK OK");
            return true;
        }

        // Deny replacement of an existing save, then retry after releasing the handle.
        private static bool CheckLockedSave(string dir, string path)
        {
            int warnings = 0;
            using var repo = new SaveRepository(dir, 1, _ => warnings++);
            var options = repo.LoadMatch();
            var preferences = repo.LoadPreferences();
            var users = repo.LoadProfiles();
            string original = File.ReadAllText(path);
            preferences.room = "RetryCheck";
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    repo.Save(options, null, null, preferences, users);
                    if (!repo.WriteFailed || repo.ReadOnly || File.ReadAllText(path) != original ||
                        Directory.GetFiles(dir, "*.tmp").Length != 0 ||
                        repo.Warning(true) != GameText.SaveFailed.Get(true) ||
                        repo.Warning(false) != GameText.SaveFailed.Get(false)) return false;
                }
            }
            repo.Save(options, null, null, preferences, users);
            bool ok = warnings == 1 && !repo.WriteFailed && repo.Warning(false) == null &&
                repo.Warning(true) == null && File.ReadAllText(path).Contains("RetryCheck") &&
                Directory.GetFiles(dir, "*.tmp").Length == 0;
            if (ok) Debug.Log("SAVE REPLACE RETRY OK");
            return ok;
        }

        private static bool CheckRepair(string dir, string path, string json)
        {
            const string schema = "\"schema\":1,";
            if (!json.StartsWith("{" + schema, StringComparison.Ordinal)) return false;
            string reordered = "{\r\n " + json.Substring(1 + schema.Length, json.Length - schema.Length - 2)
                + ",\t\"schema\" : 1\n}";
            int backups = Directory.GetFiles(dir, "*.bak").Length;
            File.WriteAllText(path, reordered);
            using (var clean = new SaveRepository(dir, 1))
            {
                var match = clean.LoadMatch();
                clean.Save(match, null, null, clean.LoadPreferences(), clean.LoadProfiles());
                if (clean.ReadOnly || clean.WriteFailed || match.roundCount != 9 ||
                    Directory.GetFiles(dir, "*.bak").Length != backups) return false;
            }
            string missingRoundCount = json.Replace("\"roundCount\":9,", "");
            if (missingRoundCount == json) return false;
            File.WriteAllText(path, missingRoundCount);
            bool failMigration = true;
            using (var older = new SaveRepository(dir, 1, beforeFlush: () =>
            {
                if (failMigration) throw new IOException("Simulated migration failure");
            }))
            {
                older.Save(older.LoadMatch(), null, null, older.LoadPreferences(), older.LoadProfiles());
                if (!older.WriteFailed || File.ReadAllText(path) != missingRoundCount ||
                    Directory.GetFiles(dir, "*.bak").Length != backups) return false;
                failMigration = false;
                older.Save(older.LoadMatch(), null, null, older.LoadPreferences(), older.LoadProfiles());
                if (older.WriteFailed || !Array.Exists(Directory.GetFiles(dir, "*.bak"),
                    backup => File.ReadAllText(backup) == missingRoundCount)) return false;
            }
            Debug.Log("SAVE BACKUP POLICY OK");
            string damaged = json.Replace("\"roundCount\":9", "\"roundCount\":99")
                .Replace("\"ArenaTest\"", "\"MyRoom\"").Replace("\"roundCount\":5", "\"roundCount\":-5");
            if (damaged == json) return false;
            File.WriteAllText(path, damaged);
            using (var repo = new SaveRepository(dir, 1))
            {
                var match = repo.LoadMatch();
                var pref = repo.LoadPreferences();
                var profiles = repo.LoadProfiles();
                var sim = new MatchOptions { local = 0, bots = 2 };
                repo.LoadSimulation(sim);
                if (repo.ReadOnly || match.roundCount != GameRules.DefaultRounds || match.mines != 0 ||
                    match.Physics != PhysicsLevel.Chaos || pref.room != "MyRoom" ||
                    match.names[0] != "Player" || profiles.users.Count != 1 || sim.bots != 6 ||
                    sim.roundCount != GameRules.DefaultRounds || sim.Bonuses[4].enabled) return false;
                repo.Save(match, null, null, pref, profiles);
                repo.Save(match, null, null, pref, profiles);
                if (repo.WriteFailed || !Array.Exists(Directory.GetFiles(dir, "*.bak"),
                    backup => File.ReadAllText(backup) == damaged)) return false;
            }
            using var reopened = new SaveRepository(dir, 1);
            if (reopened.LoadMatch().roundCount != GameRules.DefaultRounds ||
                reopened.LoadProfiles().users[0].stats.recent.Count != 1) return false;
            var partial = new MatchOptions { keys = new[] { KeyCode.E, KeyCode.E }, model = new[] { 1, -3 },
                level = null, bonuses = new[] { new BonusSetting(false, -1) } };
            SaveRepair.Normalize(partial, false);
            var channels = new Preferences { volumes = new[] { 44, -3, 101 }, port = "99999" };
            channels.Normalize();
            bool valid = MatchOptions.ValidRoster(partial) && TankInput.ValidBindings(partial.keys) &&
                partial.keys[0] == KeyCode.E && partial.model[0] == 1 && !partial.Bonuses[0].enabled &&
                channels.volumes.Length == 9 && channels.volumes[0] == 44 && channels.volumes[1] == 0 &&
                channels.volumes[2] == 100 && channels.port == GameRules.DefaultPort;
            if (valid) Debug.Log("SAVE REPAIR OK");
            return valid;
        }

        // Two real players coordinate only within a disposable, test-owned directory.
        private static IEnumerator ProbeSlot(string[] args, int index)
        {
            if (index + 2 >= args.Length || !Guid.TryParseExact(args[index + 1], "N", out var id))
            {
                Application.Quit(1);
                yield break;
            }
            string role = args[index + 2];
            string dir = Path.Combine(Path.GetTempPath(), "LunarProbe-" + id.ToString("N"));
            if ((role != "owner" && role != "reader" && role != "other" && role != "next") ||
                !File.Exists(Path.Combine(dir, "test.marker")))
            {
                Application.Quit(1);
                yield break;
            }
            using var repo = new SaveRepository(dir, role == "other" ? 2 : 1);
            var match = repo.LoadMatch();
            var prefs = repo.LoadPreferences();
            var data = repo.LoadProfiles();
            bool blocked = role == "reader";
            if (repo.ReadOnly != blocked || (blocked && (repo.Warning(true) != GameText.SaveBusy.Get(true) ||
                repo.Warning(false) != GameText.SaveBusy.Get(false))) ||
                ((blocked || role == "next") && data.Find("owner") < 0))
            {
                Debug.LogError("Unexpected slot state " + role);
                Application.Quit(1);
                yield break;
            }
            data.users.Add(new Profile { name = role });
            repo.Save(match, null, null, prefs, data);
            File.WriteAllText(Path.Combine(dir, role + ".ready"), role);
            float limit = Time.realtimeSinceStartup + 120f;
            while (!File.Exists(Path.Combine(dir, role + ".stop")) && Time.realtimeSinceStartup < limit)
                yield return null;
            repo.Save(match, null, null, prefs, data);
            bool ok = !repo.WriteFailed && repo.ReadOnly == blocked && Time.realtimeSinceStartup < limit;
            if (ok) Debug.Log("SLOT CHECK OK " + role);
            repo.Dispose();
            Application.Quit(ok ? 0 : 1);
        }
    }
}
#endif
