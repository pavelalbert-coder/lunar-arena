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
        private static bool CheckMemoryOnly()
        {
            if (!RunMode.Automated) return false;
            using var repo = new SaveRepository();
            var match = repo.LoadMatch();
            var profiles = repo.LoadProfiles();
            if (!repo.MemoryOnly || repo.ReadOnly || repo.Issue != SaveIssue.None ||
                repo.Warning(false) != null || repo.Warning(true) != null) return false;
            profiles.users.Add(new Profile { name = "Fixture" });
            profiles.NormalizeSeats(match.names);
            if (!repo.Save(match, null, null, repo.LoadPreferences(), profiles) ||
                repo.WriteFailed || repo.ReadOnly || !repo.MemoryOnly) return false;
            Debug.Log("SAVE MEMORY ONLY CHECK OK");
            return true;
        }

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
            bool Save(bool retry = false) => repo.Save(options, null, null, preferences, profiles, retry);

            if (preferences.manualUpdatesOnly || !Save() || !Save() || writes != 1 ||
                repo.WriteFailed || repo.HasSavedProfile) return false;
            string original = File.ReadAllText(path);
            preferences.room = "New room";
            preferences.manualUpdatesOnly = true;
            profiles.users.Add(new Profile { name = "Pilot" });
            profiles.NormalizeSeats(options.names);
            diskFull = true;
            // A failed first profile is not a playable profile. Only an explicit retry can write again.
            const int attempts = 12;
            for (int i = 0; i < attempts; i++)
            {
                if (Save(retry: i > 0) || Save() || writes != i + 2 || errors != 1 ||
                    !repo.WriteFailed || !repo.ReadOnly || repo.HasSavedProfile || repo.Issue != SaveIssue.DiskFull ||
                    File.ReadAllText(path) != original || Directory.GetFiles(dir, "*.tmp").Length != 0)
                    return false;
            }
            diskFull = false;
            if (Save() || !Save(retry: true) || !Save() || writes != attempts + 2 ||
                repo.WriteFailed || repo.ReadOnly || !repo.HasSavedProfile || repo.Issue != SaveIssue.None ||
                !File.ReadAllText(path).Contains("New room")) return false;
            File.Delete(path);
            if (!Save() || writes != attempts + 3 || !File.Exists(path)) return false;
            repo.Dispose();
            using (var reopened = new SaveRepository(dir, 3))
            {
                var saved = reopened.LoadPreferences();
                if (reopened.LoadProfiles().Find("Pilot") != 0 || !reopened.HasSavedProfile ||
                    saved.room != "New room" || !saved.manualUpdatesOnly) return false;
                // Changing only the update mode must survive deduplication and a restart.
                saved.manualUpdatesOnly = false;
                if (!reopened.Save(reopened.LoadMatch(), null, null, saved, reopened.LoadProfiles())) return false;
            }
            using var restored = new SaveRepository(dir, 3);
            if (restored.LoadPreferences().manualUpdatesOnly || restored.LoadProfiles().Find("Pilot") != 0 ||
                restored.ReadOnly) return false;
            Debug.Log("UPDATE PREFERENCE SAVE CHECK OK");
            Debug.Log("SAVE DEDUPLICATION AND DISK FULL CHECK OK");
            return true;
        }

        private static bool CheckLockedStart(string dir)
        {
            // Closing the first window without creating a profile must allow a fresh start.
            using (var first = new SaveRepository(dir, 7))
            using (var waiting = new SaveRepository(dir, 7))
            {
                first.LoadMatch();
                if (waiting.LoadProfiles().users.Count != 0 || waiting.Issue != SaveIssue.Busy) return false;
                first.Dispose();
                if (!waiting.RetryLoad() || waiting.ReadOnly || waiting.HasSavedProfile ||
                    waiting.LoadProfiles().users.Count != 0) return false;
            }
            using var owner = new SaveRepository(dir, 4);
            var options = owner.LoadMatch();
            var profiles = owner.LoadProfiles();
            using var second = new SaveRepository(dir, 4);
            if (second.LoadProfiles().users.Count != 0 || !second.ReadOnly ||
                second.Issue != SaveIssue.Busy || second.HasSavedProfile || second.RetryLoad()) return false;
            profiles.users.Add(new Profile { name = "Original" });
            profiles.NormalizeSeats(options.names);
            if (!owner.Save(options, null, null, owner.LoadPreferences(), profiles) ||
                !second.RetryLoad() || !second.ReadOnly || !second.HasSavedProfile ||
                second.LoadProfiles().Find("Original") != 0) return false;
            // A retry in the reader must never overwrite the owner.
            var copy = second.LoadProfiles();
            copy.users[0].name = "Reader";
            var path = Path.Combine(dir, "player-4.json");
            string original = File.ReadAllText(path);
            if (second.Save(second.LoadMatch(), null, null, second.LoadPreferences(), copy, retry: true) ||
                File.ReadAllText(path) != original) return false;
            owner.Dispose();
            // A live read-only session must not silently take over after the writer exits.
            if (second.RetryLoad() || !second.ReadOnly || copy.Find("Reader") != 0) return false;
            using var next = new SaveRepository(dir, 4);
            if (next.LoadProfiles().Find("Original") != 0 || next.ReadOnly) return false;
            Debug.Log("SAVE BUSY START AND READ RETRY OK");
            return true;
        }

        private static bool CheckUnreadableStart(string dir, string json)
        {
            string path = Path.Combine(dir, "player-6.json");
            File.WriteAllText(path, json);
            using var repo = new SaveRepository(dir, 6);
            using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                if (repo.LoadProfiles().users.Count != 0 || !repo.ReadOnly || repo.WriteFailed ||
                    repo.Issue != SaveIssue.LoadFailed || repo.HasSavedProfile || repo.RetryLoad())
                    return false;
            }
            if (!repo.RetryLoad() || repo.ReadOnly || !repo.HasSavedProfile ||
                repo.LoadProfiles().Find("Player") != 0 || File.ReadAllText(path) != json) return false;
            Debug.Log("SAVE LOAD RETRY OK");
            return true;
        }

        private static bool CheckFirstWrite(string dir)
        {
            bool denied = true;
            using var repo = new SaveRepository(dir, 5, beforeFlush: () =>
            {
                if (denied) throw new UnauthorizedAccessException("Simulated write denial");
            });
            var match = repo.LoadMatch();
            var profile = repo.LoadProfiles();
            profile.users.Add(new Profile { name = "First" });
            profile.NormalizeSeats(match.names);
            var preferences = repo.LoadPreferences();
            string file = Path.Combine(dir, "player-5.json");
            if (repo.Save(match, null, null, preferences, profile) || repo.Issue != SaveIssue.AccessDenied ||
                !repo.ReadOnly || !repo.WriteFailed || repo.HasSavedProfile || File.Exists(file) ||
                Directory.GetFiles(dir, "*.tmp").Length != 0) return false;
            denied = false;
            if (repo.Save(match, null, null, preferences, profile) || File.Exists(file) ||
                !repo.Save(match, null, null, preferences, profile, retry: true) ||
                !repo.HasSavedProfile || repo.ReadOnly || !File.ReadAllText(file).Contains("First")) return false;
            Debug.Log("SAVE FIRST PROFILE RETRY OK");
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
                    if (repo.Save(options, null, null, preferences, users, retry: attempt > 0) ||
                        !repo.WriteFailed || !repo.ReadOnly || !repo.HasSavedProfile || File.ReadAllText(path) != original ||
                        Directory.GetFiles(dir, "*.tmp").Length != 0 ||
                        repo.Warning(true) != GameText.SaveFailed.Get(true) ||
                        repo.Warning(false) != GameText.SaveFailed.Get(false)) return false;
                }
            }
            bool ok = repo.Save(options, null, null, preferences, users, retry: true) &&
                warnings == 1 && !repo.WriteFailed && !repo.ReadOnly && repo.Warning(false) == null &&
                repo.Warning(true) == null && File.ReadAllText(path).Contains("RetryCheck") &&
                Directory.GetFiles(dir, "*.tmp").Length == 0;
            if (ok) Debug.Log("SAVE REPLACE RETRY OK");
            return ok;
        }

        private static bool CheckMissingMigrationTarget(string dir, string legacy)
        {
            string path = Path.Combine(dir, "player-8.json");
            File.WriteAllText(path, legacy);
            bool conflict = true;
            using (var repo = new SaveRepository(dir, 8, beforeFlush: () =>
            {
                if (conflict) File.WriteAllText(path, "Another save");
            }))
            {
                var match = repo.LoadMatch();
                var preferences = repo.LoadPreferences();
                var profiles = repo.LoadProfiles();
                File.Delete(path);
                bool Save(bool retry) => repo.Save(match, null, null, preferences, profiles, retry);
                if (Save(false) || !repo.WriteFailed || File.ReadAllText(path) != "Another save") return false;
                conflict = false;
                if (Save(true) || File.ReadAllText(path) != "Another save") return false;
                File.Delete(path);
                if (!Save(true) || repo.ReadOnly || repo.WriteFailed ||
                    Directory.GetFiles(dir, "player-8.json.*.bak").Length != 0) return false;
            }
            using var restored = new SaveRepository(dir, 8);
            return restored.LoadProfiles().Find("Player") == 0 && !restored.ReadOnly &&
                restored.LoadMatch().roundCount == GameRules.DefaultRounds;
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
                if (!older.Save(older.LoadMatch(), null, null, older.LoadPreferences(), older.LoadProfiles(), retry: true) ||
                    older.WriteFailed || !Array.Exists(Directory.GetFiles(dir, "*.bak"),
                    backup => File.ReadAllText(backup) == missingRoundCount)) return false;
            }
            if (!CheckMissingMigrationTarget(dir, missingRoundCount)) return false;
            Debug.Log("SAVE BACKUP POLICY OK");
            // A schema-1 snapshot from before startup checks has no update preference.
            string prior = json.Replace("\"manualUpdatesOnly\":false,", "");
            if (prior == json) return false;
            File.WriteAllText(path, prior);
            using (var migrating = new SaveRepository(dir, 1))
            {
                var pref = migrating.LoadPreferences();
                if (pref.manualUpdatesOnly || !migrating.Save(migrating.LoadMatch(), null, null, pref, migrating.LoadProfiles()) ||
                    !File.ReadAllText(path).Contains("\"manualUpdatesOnly\":false") ||
                    !Array.Exists(Directory.GetFiles(dir, "*.bak"), copy => File.ReadAllText(copy) == prior)) return false;
            }
            Debug.Log("UPDATE PREFERENCE MIGRATION OK");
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
                partial[partial.local].Skill == MatchOptions.DefaultOpponentSkill &&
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
