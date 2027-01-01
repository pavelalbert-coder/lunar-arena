using Lunar.Bots;
using Lunar.Graphics;
using Lunar.Interface;
using Lunar.Matches;
using Lunar.Network;
using Lunar.Profiles;
using Lunar.Settings;
using Lunar.Simulation;
using Lunar.Storage;
using Lunar.Transport;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using UnityEngine;
using System.Net;
using System.Collections;

namespace Lunar.Diagnostics
{
    internal sealed partial class ArenaDiagnostics
    {
        private bool CheckContracts()
        {
            var original = new MatchOptions();
            original.Format(2, 1);
            for (int i = 0; i < MatchOptions.BonusCount; i++)
                original.Bonuses[i] = new BonusSetting(i % 2 == 0, i % 3);
            original[2].Model = 1;
            var clone = JsonUtility.FromJson<MatchOptions>(JsonUtility.ToJson(original));
            var tracker = new RoomChangeTracker();
            var baseline = tracker.Before(original, 123);
            clone.Bots.Receive(0, original.NameOf(2));
            bool valid = clone[2].Model == 1 && clone.keys.Length == 10 && !tracker.Changed(baseline, clone, 123) && tracker.Changed(baseline, clone, 124);
            var room = new LanRoom { coop = true, cap = 8 };
            room.people.Add(new LanRoom.Seat());
            room.people.Add(new LanRoom.Seat());
            foreach (PhysicsLevel level in System.Enum.GetValues(typeof(PhysicsLevel)))
            {
                clone.Physics = level;
                valid &= JsonUtility.FromJson<MatchOptions>(JsonUtility.ToJson(clone)).Physics == level;
                valid &= tracker.Changed(baseline, clone, 123) == (level != PhysicsLevel.Standard);
                using (var buffer = new System.IO.MemoryStream())
                {
                    RoomCodec.Write(new System.IO.BinaryWriter(buffer), clone, 123);
                    buffer.Position = 0;
                    var remote = new MatchOptions();
                    valid &= RoomCodec.Read(new System.IO.BinaryReader(buffer), remote, room) == 123 &&
                             remote[2].Skill == (int)Difficulty.Private &&
                             remote.NameOf(2) == clone.NameOf(2) && remote.Physics == level && new MatchController().CreateDuel(remote, battleView.Specs, 2, false).field.physics == level;
                    for (int i = 0; i < MatchOptions.BonusCount; i++)
                        valid &= remote.Bonuses[i].enabled == original.Bonuses[i].enabled &&
                                 remote.Bonuses[i].rate == original.Bonuses[i].rate;
                }
            }
            // Older hosts can send retired IDs interleaved with Collector and Random.
            var legacy = original.Copy();
            legacy.bots = 6;
            legacy.style = new[] {13, 13, 6, 10, 11, 12, 13, 3};
            using (var buffer = new System.IO.MemoryStream())
            {
                RoomCodec.Write(new System.IO.BinaryWriter(buffer), legacy, 123);
                buffer.Position = 0;
                var remote = new MatchOptions();
                RoomCodec.Read(new System.IO.BinaryReader(buffer), remote, room);
                valid &= System.Linq.Enumerable.SequenceEqual(remote.style, new[] {13, 13, 5, 5, 11, 5, 13, 3});
            }
            var simulation = new MatchOptions { local = 0, bots = 8 };
            var used = new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < simulation.Count; i++) valid &= used.Add(simulation.NameOf(i));
            var stable = simulation.NameOf(1);
            simulation.names[0] = simulation.NameOf(0).ToUpperInvariant();
            simulation.local = 1;
            simulation.bots = 7;
            valid &= used.Add(simulation.NameOf(1)) && stable == simulation.NameOf(2);
            clone.Physics = PhysicsLevel.Standard;
            clone[2].Style = 2;
            valid &= tracker.Changed(baseline, clone, 123) && original[2].Style == GameRules.RandomStyle;
            valid &= GameText.Random.Get(false) != GameText.Random.Get(true) && MenuNavigation.Settings.Length == 7;
            valid &= CheckTankProfiles();
            valid &= CheckLocalizedChoices();
            valid &= CheckPersonalitySelection();
            var bindings = TankInput.Defaults();
            TankInput.Bind(bindings, 4, KeyCode.LeftShift);
            TankInput.Bind(bindings, 9, KeyCode.Keypad0);
            TankInput.Bind(bindings, 4, KeyCode.Keypad0);
            valid &= TankInput.ValidBindings(bindings) && bindings[4] == KeyCode.Keypad0 &&
                     bindings[9] == KeyCode.LeftShift && TankInput.Defaults()[4] == KeyCode.Space;
            valid &= CheckTeamStrip();
            var options = new Preferences { volumes = null };
            options.NormalizeAudio();
            valid &= options.audioProfile == 0 && options.volumes.Length == 9;
            bool scoring = CheckScoring(), codec = CheckRoundCodec(), storage = CheckSavedData();
            if (!scoring || !codec || !storage)
                Debug.LogError($"Scoring={scoring}, round codec={codec}, save round trip={storage}");
            valid &= scoring && codec && storage;
            if (valid)
                Debug.Log("CONTRACT CHECK OK");
            else
                Debug.LogError("CONTRACT CHECK FAILED");
            return valid;
        }

        private bool CheckTankProfiles()
        {
            // TankProfile belongs to Assembly-CSharp. Inspect it only here and reject a silent fallback.
            var fields = typeof(Spec).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
            for (int i = 0; i < GameRules.ModelCount; i++)
            {
                string path = $"{(TankModel)i}Config";
                var asset = Resources.Load<ScriptableObject>(path);
                var actual = battleView.Specs[i];
                if (!asset || actual == null || !Equals(asset.GetType().GetField("model")?.GetValue(asset), i) ||
                    !ReferenceEquals(asset.GetType().GetField("settings")?.GetValue(asset), actual))
                {
                    Debug.LogError($"Missing or mismatched tank profile: {path}");
                    return false;
                }
                var expected = Spec.Default(i);
                // Include the effective value of pattern, omitted in the original assets.
                foreach (var field in fields)
                {
                    object a = field.GetValue(actual), b = field.GetValue(expected);
                    if (a is float x && b is float y ? Mathf.Abs(x - y) <= .00001f : Equals(a, b)) continue;
                    Debug.LogError($"{path}.{field.Name} is {a}, expected {b}");
                    return false;
                }
            }
            Debug.Log($"TANK PROFILES CHECK OK models={GameRules.ModelCount} fields={fields.Length}");
            return true;
        }

        private static bool CheckLocalizedChoices()
        {
            static bool Tab(Page[] pages, string[] titles, Page page, string label)
            {
                int slot = System.Array.IndexOf(pages, page);
                return slot >= 0 && titles.Length == pages.Length &&
                       string.Equals(titles[slot], label, System.StringComparison.OrdinalIgnoreCase);
            }

            foreach (var field in typeof(GameText).GetFields(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic))
            {
                if (field.FieldType != typeof(Translation<string[]>)) continue;
                var labels = (Translation<string[]>)field.GetValue(null);
                var cs = labels.Get(false);
                var en = labels.Get(true);
                if (cs == null || en == null || cs.Length == 0 || cs.Length != en.Length || ReferenceEquals(cs, en) ||
                    System.Array.Exists(cs, string.IsNullOrWhiteSpace) || System.Array.Exists(en, string.IsNullOrWhiteSpace))
                {
                    Debug.LogError($"Incomplete localized choices: {field.Name}");
                    return false;
                }
            }
            foreach (bool en in new[] { false, true })
            {
                var home = GameText.HomeTitles.Get(en);
                var settings = GameText.GraphicsAudioControlsGameNetworkLanguageReset.Get(en);
                var actions = GameText.ForwardReverseLeftRightFire.Get(en);
                var levels = GameText.BotDifficulties.Get(en);
                var roles = GameText.BotPersonalities.Get(en);
                var physics = GameText.PhysicsLevels.Get(en);
                if (!Tab(MenuNavigation.Home, home, Page.LAN, GameText.NetworkPlay.Get(en)) ||
                    !Tab(MenuNavigation.Home, home, Page.Profiles, en ? "Profiles" : GameText.PlayerProfiles.Get(false)) ||
                    !Tab(MenuNavigation.Settings, settings, Page.Language, GameText.Language.Get(en)) ||
                    GameText.PlayersRulesMapNpc.Get(en).Length != MenuNavigation.Lobby.Length ||
                    GameText.PlayerTanksHistory.Get(en).Length != MenuNavigation.Stats.Length ||
                    GameText.PlayerTeamTankKillsDamageAccuracyDeaths.Get(en).Length != 7 ||
                    GameText.TankTeamModelLevelPersonalityOrderBanksBreache.Get(en).Length != 8 ||
                    actions.Length != TankInput.Offset(1) || actions[4] != (en ? "Fire" : "Střelba") ||
                    levels.Length != GameRules.RandomSkill + 1 || roles.Length != GameRules.PersonalityCount + 1 ||
                    levels[GameRules.RandomSkill] != (en ? "Random" : "Náhodná") ||
                    roles[GameRules.PersonalityCount] != levels[GameRules.RandomSkill] ||
                    physics.Length != System.Enum.GetNames(typeof(PhysicsLevel)).Length ||
                    physics[(int)PhysicsLevel.Standard] != (en ? "Standard" : "Standardní"))
                {
                    Debug.LogError($"Wrong choice count or order: {(en ? "EN" : "CS")}");
                    return false;
                }
            }
            Debug.Log("LOCALIZED CHOICES CHECK OK");
            return true;
        }

        private static bool CheckTeamStrip()
        {
            // Both teams keep their original slots, with the score as close to centre as possible.
            const float pitch = 185;
            for (int count = 2; count <= GameRules.MaxTanks; count++)
                for (int left = 1; left < count; left++)
                {
                    int right = count - left;
                    float center = BattleHud.ScoreCenter(left, right);
                    if (center != Mathf.Clamp(800f, 60 + left*pitch, 1540 - right*pitch)) return false;
                    for (int slot = -left; slot < right; slot++)
                    {
                        float x = BattleHud.CardLeft(center, slot);
                        float end = x + BattleHud.CardPitch - 8;
                        if (x < 10 || end > 1590 || end - x != 177) return false;
                        if (slot < 0 ? end > center - 58 : x < center + 58) return false;
                        if (slot != -left && slot != 0 && x - BattleHud.CardLeft(center, slot - 1) != pitch) return false;
                    }
                }
            Debug.Log("TEAM STRIP CHECK OK");
            return true;
        }

        private static bool CheckLanDisplay(string directory)
        {
            for (int slot = 1; slot <= 2; slot++)
            {
                using var seed = new SaveRepository(directory, slot);
                var first = new DisplaySelection(seed.LoadPreferences());
                if (first.Width != 1280 || first.Height != 720 || first.Mode != 1) return false;
                seed.Save(seed.LoadMatch(), null, null, new Preferences(), seed.LoadProfiles());
                if (seed.WriteFailed) return false;
            }

            using (var first = new SaveRepository(directory, 1))
            using (var second = new SaveRepository(directory, 2))
            {
                var primary = first.LoadPreferences();
                var secondary = second.LoadPreferences();
                var a = new DisplaySelection(primary, true);
                var b = new DisplaySelection(secondary, true);
                if (a.Width != 1280 || b.Width != 1280 || a.Mode != 1 || b.Mode != 1) return false;
                primary.quality = 3;
                a.Select(a.Resolution, a.Mode);
                b.Select(2, b.Mode);
                first.Save(first.LoadMatch(), null, null, primary, first.LoadProfiles());
                second.Save(second.LoadMatch(), null, null, secondary, second.LoadProfiles());
                if (first.WriteFailed || second.WriteFailed) return false;
            }

            using var one = new SaveRepository(directory, 1);
            using var two = new SaveRepository(directory, 2);
            var saved = one.LoadPreferences();
            var normal = new DisplaySelection(saved);
            var changed = new DisplaySelection(two.LoadPreferences());
            if (saved.quality != 3 || normal.Width != 1920 || normal.Height != 1080 || normal.Mode != 0 ||
                changed.Width != 2560 || changed.Mode != 0) return false;
            var window = new DisplaySelection(saved, true);
            window.Select(window.Resolution, 0);
            window.Select(window.Resolution, 1);
            if (saved.res != 1 || saved.display != 1) return false;
            Debug.Log("LAN DISPLAY CHECK OK");
            return true;
        }

        private static bool CheckSettingsDefaults(out Preferences settings)
        {
            settings = null;
            if (SaveRepository.Decode<Store>("{broken") != null ||
                SaveRepository.Decode<Preferences>("") != null) return false;
            settings = SaveRepository.Decode<Preferences>("{\"quality\":55,\"display\":-1,\"fps\":7,\"res\":42,\"shadows\":false}");
            if (settings == null) return false;
            settings.Normalize();
            if (settings.quality != 2 || settings.fps != 1 || settings.res != 1 ||
                settings.display != 0 || settings.shadows || settings.volumes.Length != 9) return false;
            var roster = SaveRepository.Decode<MatchOptions>("{\"local\":2}");
            var old = SaveRepository.Decode<MatchOptions>("{\"mines\":0,\"gates\":true,\"drops\":false,\"rate\":2,\"pits\":false}");
            if (old.Bonuses[0].enabled || old.Bonuses[2].rate != 2 || !old.Bonuses[3].enabled || !old.Bonuses[4].enabled)
                return false;
            if (!MatchOptions.ValidRoster(roster) || roster.hideTankNames) return false;
            if (!TankInput.ValidBindings(roster.keys)) return false;
            roster.keys[0] = roster.keys[1];
            if (TankInput.ValidBindings(roster.keys)) return false;
            roster.keys = TankInput.Defaults();
            roster.model[1] = -1;
            if (MatchOptions.ValidRoster(roster)) return false;
            return true;
        }

        private static bool WriteLegacyProfile(string dir, Preferences settings, out MatchOptions match, out Store store)
        {
            match = null;
            using var writer = new SaveRepository(dir, 1);
            store = writer.LoadProfiles();
            if (store.users.Count != 0 || writer.ReadOnly) return false;
            match = writer.LoadMatch();
            var defaults = writer.LoadPreferences();
            if (Application.companyName != "Lunar Arena Project" || Application.productName != "Lunar Arena" ||
                !match.en || !System.Linq.Enumerable.SequenceEqual(match.keys, TankInput.Defaults()) ||
                !System.Linq.Enumerable.SequenceEqual(defaults.volumes, AudioProfiles.Presets[0]) ||
                defaults.audioProfile != 0 || !defaults.stereo || !defaults.adaptiveMusic ||
                defaults.res != 0 || defaults.display != 1 || defaults.quality != 2 || defaults.fps != 1 ||
                !defaults.shadows || !defaults.effects) return false;
            settings.volumes[0] = 37;
            match.Format(1, 3);
            for (int i = match.local; i < GameRules.MaxTanks; i++)
                if (match[i].Skill != (int)Difficulty.Private) return false;
            match[1].Skill = GameRules.RandomSkill;
            match[2].Skill = (int)Difficulty.Captain;
            // Simulate older local and simulation saves, including both sides of the gap in IDs.
            match[1].Style = 6;
            match[2].Style = 11;
            var sim = match.Copy();
            sim.Format(0, 6);
            if (!System.Array.TrueForAll(sim.level, skill => skill == GameRules.RandomSkill)) return false;
            sim[0].Skill = (int)Difficulty.Recruit;
            sim.style = new[] {7, 8, 9, 10, 11, 12, 13, 0};
            match.roundCount = 8;
            match.Bonuses[1] = new BonusSetting(false, 2);
            match.Bonuses[3] = new BonusSetting(true, 0);
            match.mines = 0;
            match.Physics = PhysicsLevel.Chaos;
            match.model[0] = (int)TankModel.Swift;
            store.users.Add(new Profile { name = "Player", model = (int)TankModel.Titan });
            match.names[0] = "Player";
            store.Record("Player", new MatchLog
            {
                names = new[]{"Player", "NPC-test"}, humans = 1, models = new[]{1, 2}, sides = new[]{0, 1},
                kills = new int[2], hits = new int[2], shots = new int[2],
                damage = new int[2], deaths = new int[2]
            }, 0, false);
            // Leaving simulation transfers its language, bindings and HUD choices to the local match.
            sim.en = false;
            sim.keys[0] = KeyCode.I;
            sim.hideTankNames = true;
            sim.Bonuses[4] = new BonusSetting(false, 0);
            settings.room = "ArenaTest";
            writer.Save(sim, match, null, settings, store);
            if (writer.WriteFailed || match.en || match.keys[0] != KeyCode.I || !match.hideTankNames)
            {
                Debug.LogError("Simulation settings did not carry over to the local match.");
                return false;
            }
            match.roundCount = 9;
            writer.Save(match, null, null, settings, store);
            return !writer.WriteFailed;
        }

        private static bool CheckMigratedProfile(string dir, string file)
        {
            using var reader = new SaveRepository(dir, 1);
            using var other = new SaveRepository(dir, 2);
            var loaded = reader.LoadMatch();
            var copy = reader.LoadProfiles();
            var restored = new MatchOptions { local = 0, bots = 2 };
            reader.LoadSimulation(restored);
            loaded.Format(1, 3);
            if (loaded[1].Skill != GameRules.RandomSkill || loaded[2].Skill != (int)Difficulty.Captain ||
                loaded[3].Skill != (int)Difficulty.Private || restored[0].Skill != (int)Difficulty.Recruit ||
                restored[1].Skill != GameRules.RandomSkill) return false;
            if (loaded[1].Style != (int)Personality.Balanced || loaded[2].Style != (int)Personality.Collector ||
                loaded[3].Style != GameRules.RandomStyle ||
                !System.Linq.Enumerable.SequenceEqual(restored.style, new[] {5, 5, 5, 5, 11, 5, 13, 0})) return false;
            if (loaded.en || loaded.keys[0] != KeyCode.I || reader.LoadPreferences().volumes[0] != 37 ||
                reader.LoadPreferences().shadows || !other.LoadMatch().en) return false;
            if (reader.ReadOnly || !loaded.hideTankNames || loaded.roundCount != 9 || loaded.Physics != PhysicsLevel.Chaos ||
                loaded.Bonuses[1].enabled || loaded.Bonuses[1].rate != 2 || loaded.mines != 0 ||
                !loaded.Bonuses[3].enabled || loaded.Bonuses[3].rate != 0 ||
                restored.Bonuses[4].enabled || restored.Bonuses[4].rate != 0 || !loaded.Bonuses[4].enabled ||
                loaded.model[0] != (int)TankModel.Swift || loaded.names[0] != "Player" ||
                restored.bots != 6 || reader.LoadPreferences().room != "ArenaTest" ||
                copy.users.Count != 1 || copy.users[0].model != (int)TankModel.Titan ||
                copy.users[0].stats.Totals(2, 1).matches != 1 || copy.users[0].stats.recent.Count != 1 ||
                other.LoadProfiles().users.Count != 0) return false;
            Debug.Log("PUBLIC PROFILE ROUND TRIP OK");
            // The first save migrates retired IDs. CheckRepair needs the resulting clean snapshot.
            string previous = System.IO.File.ReadAllText(file);
            reader.Save(loaded, null, null, reader.LoadPreferences(), copy);
            if (reader.WriteFailed || !System.Array.Exists(System.IO.Directory.GetFiles(dir, "*.bak"),
                backup => System.IO.File.ReadAllText(backup) == previous)) return false;
            return System.IO.File.ReadAllText(file) != previous;
        }

        private static bool CheckInvalidSave(string dir, string file, string json, MatchOptions match,
            Preferences settings, Store store)
        {
            foreach (var invalid in new[]{ "{broken", json.Replace("\"schema\":1", "\"schema\":999") })
            {
                System.IO.File.WriteAllText(file, invalid);
                using var guarded = new SaveRepository(dir, 1);
                if (guarded.Save(match, null, null, settings, store) || !guarded.ReadOnly || guarded.HasSavedProfile ||
                    guarded.Issue != SaveIssue.InvalidData || guarded.RetryLoad() ||
                    guarded.Save(match, null, null, settings, store, retry: true) ||
                    guarded.Warning(false) != GameText.ReadOnlySave.Get(false) ||
                    guarded.Warning(true) != GameText.ReadOnlySave.Get(true) || System.IO.File.ReadAllText(file) != invalid) return false;
                // Simulate the owner restoring a readable snapshot outside the game.
                System.IO.File.WriteAllText(file, json);
                if (!guarded.RetryLoad() || guarded.ReadOnly || !guarded.HasSavedProfile ||
                    guarded.LoadProfiles().Find("Player") != 0 || System.IO.File.ReadAllText(file) != json) return false;
            }
            return true;
        }

        private static bool CheckBlockedSave(string dir, MatchOptions match, Preferences settings, Store store)
        {
            var blocked = System.IO.Path.Combine(dir, "blocked");
            using var retry = new SaveRepository(blocked, 1);
            retry.LoadMatch();
            var obstacle = System.IO.Path.Combine(blocked, "player-1.json");
            System.IO.Directory.CreateDirectory(obstacle);
            for (int attempt = 0; attempt < 2; attempt++)
            {
                if (retry.Save(match, null, null, settings, store, retry: attempt > 0) ||
                    !retry.WriteFailed || !retry.ReadOnly || System.IO.Directory.GetFiles(blocked, "*.tmp").Length != 0 ||
                    retry.Warning(false) != GameText.SaveFailed.Get(false) ||
                    retry.Warning(true) != GameText.SaveFailed.Get(true)) return false;
            }
            System.IO.Directory.Delete(obstacle);
            if (!retry.Save(match, null, null, settings, store, retry: true) ||
                retry.WriteFailed || retry.Warning(false) != null || retry.Warning(true) != null ||
                !System.IO.File.Exists(obstacle))
                return false;
            return true;
        }

        private static bool CheckSavedData()
        {
            if (!CheckSettingsDefaults(out var settings)) return false;
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Arena-" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(dir);
            try
            {
                if (!CheckMemoryOnly() || !CheckLanDisplay(System.IO.Path.Combine(dir, "display"))) return false;
                if (!WriteLegacyProfile(dir, settings, out var match, out var store)) return false;
                var file = System.IO.Path.Combine(dir, "player-1.json");
                if (!CheckMigratedProfile(dir, file)) return false;
                string json = System.IO.File.ReadAllText(file);
                if (json.Contains("NPC-test")) return false;
                Debug.Log("NPC SAVE MIGRATION CHECK OK");
                if (!CheckInvalidSave(dir, file, json, match, settings, store)) return false;
                if (!CheckRepair(dir, file, json) || !CheckLockedSave(dir, file) || !CheckRepeatedSave(dir) ||
                    !CheckLockedStart(dir) || !CheckFirstWrite(dir) || !CheckUnreadableStart(dir, json)) return false;
                if (!CheckBlockedSave(dir, match, settings, store)) return false;
                Debug.Log("SAVE CHECK OK");
                return true;
            }
            finally
            {
                System.IO.Directory.Delete(dir, true);
            }
        }

        private static bool CheckPersonalitySelection()
        {
            var state = Random.state;
            try
            {
                Random.InitState(602);
                var match = new MatchController();
                var options = new MatchOptions { local = 0, bots = GameRules.MaxTanks };
                var drawn = new System.Collections.Generic.HashSet<int>();
                for (int index = 0; index < GameRules.PersonalityCount; index++)
                {
                    int style = GameRules.PersonalityAt(index);
                    options[0].Style = style;
                    match.Begin(options);
                    if (match.Personalities[0] != style) return false;
                    for (int i = 1; i < options.Count; i++)
                    {
                        if (options[i].Style != GameRules.RandomStyle) return false;
                        drawn.Add(match.Personalities[i]);
                    }
                }
                if (drawn.Count != GameRules.PersonalityCount) return false;
                for (int i = 0; i < GameRules.PersonalityCount; i++)
                    if (!drawn.Contains(GameRules.PersonalityAt(i))) return false;
                Debug.Log("NPC PERSONALITY CHECK OK");
                return true;
            }
            finally { Random.state = state; }
        }

        private static bool CheckRoundCodec()
        {
            var sender = new MatchController { MapSeed = 8102, Round = 3 };
            var settings = new MatchOptions { planet = 4 };
            sender.Score[0] = 2;
            sender.Score[1] = 1;
            sender.Models[1] = 2;
            sender.Skills[0] = 5;
            sender.Personalities[1] = 12; // Older host, retired personality.
            var guest = new MatchController();
            var copy = new MatchOptions();
            guest.Points[0] = 170;
            foreach (int round in new[] {3, 0})
            {
                sender.Round = round;
                byte[] packet = RoundCodec.PacketFor(sender, settings);
                using (var stream = new System.IO.MemoryStream(packet))
                using (var reader = new System.IO.BinaryReader(stream))
                {
                    if (reader.ReadInt32() != packet.Length || reader.ReadInt32() != LanWire.Version ||
                        reader.ReadByte() != (byte)LanWire.Msg.Load) return false;
                    // Read the map, surface, round and team scores before the individual seats.
                    foreach (int expected in new[] {8102, 4, round, 2, 1, 0, 5, 0, 2, 0, 12})
                        if (reader.ReadInt32() != expected) return false;
                    if (stream.Position != stream.Length) return false;
                    stream.Position = 9;
                    RoundCodec.Read(reader, guest, copy);
                    if (stream.Position != stream.Length || guest.MapSeed != 8102 || copy.planet != 4 ||
                        guest.Round != round || guest.Score[0] != 2 || guest.Score[1] != 1 ||
                        guest.Models[1] != 2 || guest.Skills[0] != 5 || guest.Personalities[1] != (int)Personality.Balanced ||
                        guest.Points[0] != (round == 0 ? 0 : 170)) return false;
                }
            }
            return true;
        }

        private bool CheckRoundCounts()
        {
            var old = SaveRepository.Decode<MatchOptions>(@"{""wins"":3,""fixedFive"":false}");
            if (old == null || old.roundCount != 5 || !MatchOptions.ValidRoster(old)) return false;
            var drivers = new BotPilot[2];
            for (int length = 1; length <= GameRules.MaxRounds; length++)
            {
                var rules = new MatchOptions { roundCount = length };
                var saved = SaveRepository.Decode<MatchOptions>(JsonUtility.ToJson(rules));
                if (saved.roundCount != length || !MatchOptions.ValidRoster(saved)) return false;
                var test = new MatchController();
                for (int i = 0; i < length; i++)
                {
                    if (test.Finished(saved)) return false;
                    var game = new Duel(1,1,new Field(),battleView.Specs,i+1);
                    // Four rounds split evenly, ten are a sweep, other lengths include drawn rounds.
                    game.winner = length == 4 ? i/2 : length == 10 ? 0 : i%3;
                    test.Collect(game,drivers);
                }
                if (!test.Finished(saved) || test.Round != length || test.Winners.Count != length) return false;
                if (length == 4 && (test.Score[0] != 2 || test.Score[1] != 2 || test.Winner != 2)) return false;
            }
            Debug.Log("ROUND COUNT CHECK OK 1-10, 4 rounds 2:2, 10 rounds 10:0");
            return !MatchOptions.ValidRoster(new MatchOptions { roundCount = 0 }) &&
                   !MatchOptions.ValidRoster(new MatchOptions { roundCount = 11 });
        }

        private bool CheckScoring()
        {
            var seriesCheck = new MatchController();
            var rules = new MatchOptions();
            var drivers = new BotPilot[2];
            for (int i=1;i<=5;i++)
            {
                var game = new Duel(1,1,new Field(),battleView.Specs,i);
                var card = new ScoreCounter(seriesCheck.Points[0], seriesCheck.TotalKills(0));
                int previous = (battleView.Specs[1].hp + 130) * (i - 1);
                card.Update(game.tanks[0], 0);
                if (card.Score != previous.ToString() || card.Destroyed != (i - 1).ToString() || card.Delta != 0) return false;
                game.Hurt(game.tanks[1],10000,0);
                card.Update(game.tanks[0], 1);
                card.Update(game.tanks[0], 2);
                if (card.Score != (previous + battleView.Specs[1].hp + 50).ToString() || card.Destroyed != i.ToString() ||
                    card.Delta != battleView.Specs[1].hp + 50) return false;
                game.winner = 0;
                var live = seriesCheck.Snapshot(game, rules, true, "test");
                if (live.kills[0] != i || seriesCheck.TotalKills(0) != i-1) return false;
                seriesCheck.Collect(game,drivers);
                card.Update(game.tanks[0], 3);
                card.Update(game.tanks[0], 4);
                if (card.Score != seriesCheck.Points[0].ToString() || card.Destroyed != i.ToString()) return false;
                var report = seriesCheck.Snapshot(game, rules, false, "test");
                if (report.a != i || report.b != 0 || report.kills[0] != i ||
                    report.deaths[1] != i || report.rounds != i ||
                    report.points[0] != seriesCheck.Points[0]) return false;
                if (seriesCheck.Finished(rules) != (i == 5) ||
                    seriesCheck.Points[0] != (battleView.Specs[1].hp+130)*i ||
                    seriesCheck.Points[1] != 0 || seriesCheck.Winners.Count != i) return false;
            }
            rules.roundCount = 7;
            if (seriesCheck.Finished(rules)) return false;
            if (!CheckRoundCounts()) return false;
            seriesCheck.ResetStats();
            var fresh = new ScoreCounter(seriesCheck.Points[0], seriesCheck.TotalKills(0));
            if (fresh.Score != "0" || fresh.Destroyed != "0") return false;
            if (seriesCheck.Winners.Count != 0 || seriesCheck.Points[0] != 0) return false;
            var order = Standings.Rank(new[]{-10,23,23,100},4);
            return order[0].Player == 3 && order[1].Place == 2 && order[2].Place == 2 && order[3].Place == 4;
        }

        // Runtime damage markers are attached to active turrets only.
        private static MeshFilter[] TankPanels(Workshop.Rig rig) =>
            System.Array.FindAll(rig.root.GetComponentsInChildren<MeshFilter>(true), part => part.name == "Panel");

        private bool CheckPipeline()
        {
            if (!sceneView.Pipeline || UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != sceneView.Pipeline ||
                sceneView.Pipeline.msaaSampleCount != (1 << audioHost.Preferences.quality) ||
                (sceneView.Sun.shadows != LightShadows.None) != audioHost.Preferences.shadows)
                return false;
            foreach (var name in new[] { "Lunar", "Salvage", "Pulse", "Vortex" })
            {
                var shader = Resources.Load<Shader>(name);
                if (!shader || !shader.isSupported) return false;
            }
            foreach (var name in new[] { "StandardHull", "StandardGlow" })
            {
                var material = Resources.Load<Material>(name);
                if (!material || !material.shader.isSupported ||
                    material.shader.name != "Universal Render Pipeline/Lit" ||
                    material.IsKeywordEnabled("_EMISSION") != (name == "StandardGlow"))
                    return false;
            }
            return true;
        }

        private bool CheckPortraitCache()
        {
            const int slot = 0;
            Texture2D previous = null;
            for (int model = 0; model < GameRules.ModelCount; model++)
            {
                var color = sceneView.Portraits.Mini(slot, model, Color.red, model % 3);
                var gray = sceneView.Portraits.GrayMini(slot);
                if ((previous && previous != gray) || gray != sceneView.Portraits.GrayMini(slot))
                    return false;

                var source = color.GetPixels32();
                var result = gray.GetPixels32();
                if (source.Length != result.Length)
                    return false;
                for (int i = 0; i < source.Length; i++)
                {
                    var pixel = source[i];
                    var expected = (54 * pixel.r + 183 * pixel.g + 19 * pixel.b) >> 8;
                    var actual = result[i];
                    if (actual.r != expected || actual.g != expected || actual.b != expected || actual.a != pixel.a)
                        return false;
                }

                previous = gray;
            }

            return true;
        }

        private bool CheckSharedGraphics()
        {
            for (int mark = 0; mark < 8; mark++)
                if (!sceneView.Shop.emblems.Texture(mark)) return false;
            for (int type = 0; type < GameRules.ModelCount; type++)
            {
                if (JsonUtility.ToJson(battleView.Specs[type]) != JsonUtility.ToJson(Spec.Default(type)) ||
                    !sceneView.Portraits[type] || !sceneView.Portraits[type].isReadable) return false;
                var first = sceneView.Shop.rigs[0, type];
                var parts = TankPanels(first);
                if (parts.Length == 0) return false;
                for (int player = 1; player < GameRules.MaxTanks; player++)
                {
                    var other = sceneView.Shop.rigs[player, type];
                    var copy = TankPanels(other);
                    if (copy.Length != parts.Length || first.paint == other.paint) return false;
                    for (int i = 0; i < parts.Length; i++)
                        if (!parts[i].sharedMesh || parts[i].sharedMesh != copy[i].sharedMesh)
                            return false;
                }
            }

            return sceneView.Pulses.CheckOverrides(sceneView.Beacon, sceneView.Halos);
        }

        private IEnumerator MeasureRound(bool detailed, int round)
        {
            sampled = stalled = 0;
            priorTime = 0;
            matchHost.MatchOptions.local = 0;
            matchHost.MatchOptions.bots = 8;
            matchHost.MatchOptions.split = 4;
            matchHost.MatchOptions.model = new[]{3,4,0,1,2,3,4,0};
            matchHost.Begin();
            menuHost.Open(Page.Watch);
            int events = 0;
            battleView.Duel.effect = (kind,x,z,id) => { events++; matchHost.Burst(kind,x,z,id); };
            using (var counters = detailed ? new BattleCounters() : null)
            {
                float until = battleView.Now + 12;
                while (battleView.Now < until && matchHost.Mode == State.Fight)
                {
                    if (battleView.Match.Elapsed > 1) counters?.Sample();
                    yield return null;
                }
                counters?.Report();
            }
            PrintFrames();
            bool passed = events > 0 && battleView.Duel.tanks.Length == 8 && audioHost.Guard.Silent && AudioListener.volume == 0;
            Debug.Log("PERFORMANCE CHECK " + (passed ? "OK" : "FAILED") + " tanks=8 events=" + events);
            Debug.Log($"ROUND SAMPLE {round} managed={System.GC.GetTotalMemory(false)} gc0={System.GC.CollectionCount(0)}");
            if (!passed || sampled < 10)
            {
                Application.Quit(1);
                yield return null;
                throw new System.InvalidOperationException("Performance round failed");
            }
        }

        internal IEnumerator Run()
        {
            var args = System.Environment.GetCommandLineArgs();
            Debug.Log("PUBLIC RELEASE LINE");
            Debug.Log("PLAYER VERSION " + Application.version);
            int probe = System.Array.IndexOf(args, "-saveProbe");
            if (probe >= 0 && Application.isBatchMode)
            {
                yield return ProbeSlot(args, probe);
                yield break;
            }
            bool checkUi = System.Array.IndexOf(args, "-uiCheck") >= 0;
            bool performance = System.Array.IndexOf(args, "-performanceCheck") >= 0 ||
                               System.Array.IndexOf(args, "-audioStress") >= 0;
            if (!Application.isBatchMode && !checkUi && !performance)
                yield break;
            measuring = checkUi || performance || System.Array.IndexOf(args, "-measureDrive") >= 0;
            if (measuring)
            {
                Application.targetFrameRate = 60;
                UnityEngine.Random.InitState(482);
                if (!matchHost.MatchOptions.en || !new MatchOptions().en || GameText.DefaultLanguageName != "English" ||
                    new Translation<string>(null, "Fallback").Get(false) != "Fallback")
                    throw new System.InvalidOperationException("Fresh launch must use English");
                Debug.Log("DEFAULT LANGUAGE EN");
                ConfigureFixture();
                if (checkUi)
                {
                    matchHost.MatchOptions.en = System.Array.IndexOf(args, "-uiEnglish") >= 0;
                    Debug.Log("UI LANGUAGE " + (matchHost.MatchOptions.en ? "EN" : "CS"));
                    yield return CheckUi();
                    yield break;
                }
                if (performance)
                {
                    bool detailed = System.Array.IndexOf(args, "-battleMetrics") >= 0;
                    int rounds = System.Array.IndexOf(args, "-longBattleCheck") >= 0 ? 6 : 1;
                    for (int round = 1; round <= rounds; round++)
                        yield return MeasureRound(detailed, round);
                    Application.Quit(0);
                    yield break;
                }
                if (System.Array.IndexOf(args, "-localLanCheck") < 0)
                {
                    yield return CheckLocalPlayer();
                    yield break;
                }
            }

            yield return CheckNetworkPlayer(args);
        }

        private bool CheckTerrain()
        {
            // Verify that the new incremental terrain update preserves pit geometry.
            float y = sceneView.Ground.Y(0, 0);
            battleView.Duel.holes.Add(new Duel.Pit{x = 0, z = 0, radius = 1.6f, depth = 1});
            sceneView.Ground.Sculpt(battleView.Duel);
            float low = sceneView.Ground.Y(0, 0);
            battleView.Duel.holes.Add(new Duel.Pit{x = .3f, z = 0, radius = 1.6f, depth = .6f});
            sceneView.Ground.Sculpt(battleView.Duel);
            bool ok = Mathf.Abs(y - low - .27f) < .001f && Mathf.Abs(sceneView.Ground.Y(0, 0) - low) < .001f;
            battleView.Duel.holes.RemoveAt(0);
            sceneView.Ground.Sculpt(battleView.Duel);
            ok &= sceneView.Ground.Y(0, 0) > low && sceneView.Ground.Y(0, 0) < y;
            battleView.Duel.holes.Clear();
            sceneView.Ground.Sculpt(battleView.Duel);
            ok &= Mathf.Abs(sceneView.Ground.Y(0, 0) - y) < .001f;
            sceneView.Ground.Tread(Vector3.zero, 0, 1);
            ok &= !sceneView.Ground.Sculpt(battleView.Duel, .1f);
            if (ok)
                Debug.Log("TERRAIN CHECK OK");
            else
                Debug.LogError("TERRAIN CHECK FAILED");
            return ok;
        }

        private IEnumerator CheckLocalPlayer()
        {
            matchHost.Begin();
            menuHost.Open(Page.Battle);
            yield return new WaitForSecondsRealtime(9);
            PrintFrames();
            bool ok = CheckTerrain();
            ok &= CheckContracts();
            for (int id = 0; id < PlanetDeck.Count; id++)
            {
                sceneView.Ground.SetSurface(id);
                ok &= sceneView.Ground.Surface == id;
            }
            bool audioOk = audioHost.Sound.Validate();
            Debug.Log(audioOk ? "MIXER CHECK OK" : "MIXER CHECK FAILED");
            ok &= audioOk;

            // Warm the cache before comparing identical map rebuilds. Destroy is deferred.
            bool urp = CheckPipeline();
            Debug.Log("URP CHECK " + (urp ? "OK" : "FAILED"));
            ok &= urp;
            bool cache = CheckPortraitCache();
            Debug.Log("PORTRAIT CACHE CHECK " + (cache ? "OK" : "FAILED"));
            ok &= cache;
            bool stable = CheckSharedGraphics();
            if (!stable) Debug.LogError("Shared tank meshes or pulse overrides failed");
            matchHost.Mode = State.Hangar;
            menuHost.Open(Page.Map);
            int meshes = 0, materials = 0;
            for (int i = 0; i <= 12; i++)
            {
                matchHost.MatchOptions.planet = i % PlanetDeck.Count;
                menuHost.UpdateMapPhoto();
                sceneView.Colony.Build(battleView.Duel.field);
                yield return null;
                yield return null;
                int meshCount = Resources.FindObjectsOfTypeAll<Mesh>().Length;
                int materialCount = Resources.FindObjectsOfTypeAll<Material>().Length;
                if (i == 0)
                {
                    meshes = meshCount;
                    materials = materialCount;
                }
                stable &= meshes == meshCount && materials == materialCount &&
                          sceneView.MapView.Surface == matchHost.MatchOptions.planet;
            }
            var temporary = new RuntimeGraphics();
            var testMesh = temporary.CreateMesh();
            var testPaint = temporary.Paint(Color.red);
            temporary.Release();
            temporary.Release();
            yield return null;
            stable &= !testMesh && !testPaint;
            Debug.Log("GRAPHICS CHECK " + (stable ? "OK" : "FAILED") + " rebuilds=12 meshes=" + meshes + " materials=" + materials);
            ok &= stable;
            Application.Quit(ok ? 0 : 1);
        }

        private bool PrepareProfiles(bool host, bool coop)
        {
            matchHost.Seats = coop && !host ? 2 : 1;
            menuHost.Data = new Store();
            menuHost.Data.SaveProfile(matchHost.MatchOptions.names,-1,new Profile {name = host ? "Host" : "Guest", model = host ? 3 : 4, color = 4, pattern = 2, icon = host ? 3 : 7});
            if (matchHost.Seats == 2) menuHost.Data.SaveProfile(matchHost.MatchOptions.names,-1,new Profile {name = "Guest2", model = 1, color = 4, pattern = 1, icon = 6});
            else menuHost.Data.Assign(matchHost.MatchOptions.names,1,matchHost.MatchOptions.names[0]);
            if (!menuHost.CanStart(matchHost.Seats) || menuHost.Data.Keyboard(0) != (matchHost.Seats == 1 ? 1 : 0))
            {
                Debug.LogError("LAN PROFILE CHECK FAILED");
                return false;
            }
            return true;
        }

        private void ConnectRoom(bool host, bool coop, ushort port, int total, int expectedRounds, LanRoom.Seat[] profiles)
        {
            matchHost.LocalCopy = matchHost.MatchOptions;
            matchHost.MatchOptions = matchHost.LocalCopy.Copy();
            matchHost.MatchOptions.roundCount = host ? expectedRounds : 1;
            matchHost.MatchOptions.newMap = true;
            matchHost.MatchOptions.names = new string[8];
            matchHost.MatchOptions.local = matchHost.MatchOptions.bots = 0;
            networkHost.Net = new LanSession{profiles = profiles, password = "", Changed = networkHost.RosterChanged,
                WriteRules = networkHost.WriteSettings, ReadRules = networkHost.ReadSettings, GameMessage = networkHost.ReceiveGame, Started = matchHost.Go, Returned = matchHost.ToRoom};
            if (host)
            {
                matchHost.MatchOptions.planet = 5;
                matchHost.MatchOptions.Bonuses[0] = new BonusSetting(true, 0);
                matchHost.MatchOptions.Bonuses[1] = new BonusSetting(false, 2);
                matchHost.MatchOptions.Bonuses[2] = new BonusSetting(true, 1);
                matchHost.MatchOptions.Bonuses[3] = new BonusSetting(true, 2);
                matchHost.MatchOptions.Bonuses[4] = new BonusSetting(true, 1);
                if (coop)
                {
                    matchHost.MatchOptions.bots = 3;
                    for (int i = 0; i < 3; i++)
                    {
                        matchHost.MatchOptions[i].Model = GameRules.RandomModel;
                        matchHost.MatchOptions[i].Skill = i;
                        matchHost.MatchOptions[i].Style = GameRules.PersonalityAt(GameRules.PersonalityCount - 1 - i);
                    }
                }
                networkHost.Net.Listen(IPAddress.Loopback, port, new LanRoom{cap = total, coop = coop, name = "Check"}, false, battleView.Now);
                matchHost.Lobby();
            }
            else
            {
                menuHost.Open(Page.Waiting);
                networkHost.Net.Connect(IPAddress.Loopback, port, battleView.Now);
            }
        }

        private void VerifyRoomRules()
        {
            var rules = matchHost.MatchOptions.Bonuses;
            if (matchHost.MatchOptions.mines != 0 || !rules[0].enabled || rules[0].rate != 0 ||
                rules[1].enabled || rules[1].rate != 2 || !rules[2].enabled || rules[2].rate != 1 ||
                !rules[3].enabled || rules[3].rate != 2 || !rules[4].enabled || rules[4].rate != 1)
                throw new System.Exception("LAN bonus rules mismatch");
            Debug.Log("LAN BONUS RULES OK");
        }

        private IEnumerator EditGuestProfile(float limit)
        {
            int revision = networkHost.Net.room.revision;
            menuHost.EditSeat(1);
            if (menuHost.Page != Page.Profiles || menuHost.Draft.name != "Guest2") throw new System.Exception("Wrong guest profile");
            menuHost.Draft.name = "CoPilot";
            menuHost.SaveDraft();
            menuHost.Back();
            if (!networkHost.Online || menuHost.Page != Page.Room) throw new System.Exception("Room lost after edit");
            while (networkHost.Online && networkHost.Net.room.revision == revision && battleView.Now < limit) yield return null;
            if (!networkHost.Online || networkHost.Net.room.people[networkHost.MyTank(1)].name != "CoPilot") throw new System.Exception("Profile sync failed");
            Debug.Log("LAN EDIT CHECK OK");
        }

        private IEnumerator VerifyRematch(bool host, int expectedRounds, int humans, System.Action<bool> complete)
        {
            networkHost.NetworkContinue();
            if (!host)
            {
                if (menuHost.Page != Page.Results) throw new System.Exception("Guest results missing");
                menuHost.Back();
                if (menuHost.Page != Page.Round || !networkHost.Online || !battleView.Finished)
                    throw new System.Exception("Guest lost final round");
                networkHost.NetworkContinue();
                if (menuHost.Page != Page.Results || menuHost.Data.users[0].stats.recent.Count != 1)
                    throw new System.Exception("Guest results changed on review");
                Debug.Log("GUEST RESULTS CHECK OK");
            }
            yield return new WaitForSecondsRealtime(.5f);
            if (host) networkHost.NetworkContinue();
            float until = battleView.Now + 4;
            while (battleView.Now < until && (menuHost.Page != Page.Room || networkHost.Net.room.CanStart)) yield return null;
            bool valid = menuHost.Page == Page.Room && !networkHost.Net.room.CanStart && battleView.Match.MapSeed == 8102 &&
                matchHost.MatchOptions.planet == 5 && matchHost.MatchOptions.roundCount == expectedRounds && matchHost.MatchOptions.newMap &&
                matchHost.MatchOptions.icons[1] == 7 && networkHost.Net.room.people.Count == humans;
            if (!valid) Debug.LogError($"Return page={menuHost.Page} canStart={networkHost.Net.room.CanStart} seed={battleView.Match.MapSeed} people={networkHost.Net.room.people.Count}");
            if (!host) networkHost.Net.Ready(true);
            while (battleView.Now < until && !networkHost.Net.room.CanStart) yield return null;
            if (host) matchHost.LaunchRound(true);
            while (battleView.Now < until && matchHost.Mode != State.Fight) yield return null;
            valid &= matchHost.Mode == State.Fight && battleView.Match.Round == 0 && battleView.Match.TotalKills(0) == 0 && battleView.Match.Points[0] == 0;
            complete(valid);
        }

        private bool VerifyHistory(bool coop, int expectedRounds, LanRoom.Seat[] profiles)
        {
            bool valid = battleView.Finished;
            for (int i = 0; i < matchHost.Seats; i++)
            {
                var history = menuHost.Data.users[i].stats;
                valid &= history.recent.Count == 1 && history.recent[0].online &&
                    history.recent[0].rounds == expectedRounds && history.recent[0].model == profiles[i].model &&
                    history.Totals(coop ? 2 : 1).matches == 1 && history.recent[0].points == battleView.Match.Points[networkHost.MyTank(i)];
            }
            valid &= menuHost.Data.users.Count == matchHost.Seats;
            Debug.Log("PLAYER HISTORY CHECK " + (valid ? "OK" : "FAILED") + " local profiles=" + matchHost.Seats);
            if (!coop)
            {
                valid &= battleView.Match.Winner == 2 && battleView.Match.Score[0] == 2 && battleView.Match.Score[1] == 2;
                Debug.Log("DRAW CHECK " + (valid ? "OK" : "FAILED") + " rounds=" + battleView.Match.Round + " score=" + battleView.Match.Score[0] + ":" + battleView.Match.Score[1]);
            }
            return valid;
        }

        private IEnumerator VerifyRounds(bool host, bool coop, int total, int expectedRounds, System.Action<bool> complete)
        {
            bool valid = battleView.Match.Models[0] == 3 && battleView.Match.Models[1] == 4 && matchHost.MatchOptions.icons[1] == 7 && matchHost.MatchOptions[0].Color == matchHost.MatchOptions[1].Color &&
                matchHost.MatchOptions[1].Pattern == 2 && sceneView.Shop.rigs[1,4].badge.enabled &&
                sceneView.Shop.rigs[1,4].badge.sharedMaterial == sceneView.Shop.emblems.MaterialFor(7);
            for (int round = 1; round <= expectedRounds; round++)
            {
                if (host)
                {
                    // Let the client present the first live frame before ending the round.
                    if (round > 1) yield return new WaitForSecondsRealtime(.65f);
                    if (round <= 2)
                    {
                        battleView.Duel.tanks[0].kills = 1;
                        battleView.Duel.tanks[0].points = 150;
                        for (int i = coop ? 3 : 1; i < total; i++) battleView.Duel.tanks[i].hp = 0;
                    }
                    else battleView.Duel.tanks[0].hp = 0;
                }
                float deadline = battleView.Now + 4;
                while (battleView.Now < deadline && menuHost.Page != Page.Round)
                    yield return null;
                int winsA = Mathf.Min(round, 2);
                valid &= menuHost.Page == Page.Round && matchHost.MatchOptions.roundCount == expectedRounds &&
                         battleView.Match.Round == round && battleView.Finished == (round == expectedRounds) &&
                         battleView.Match.TotalKills(0) == winsA && battleView.Match.Points[0] == winsA * 230;
                if (!valid) Debug.LogError($"Round {round} page={menuHost.Page} points={battleView.Duel.tanks[0].points}, total={battleView.Match.Points[0]}");
                if (!valid || round == expectedRounds) break;
                // Cover host confirmation, guest confirmation and the full automatic countdown.
                bool automatic = round == 3;
                float began = battleView.Now;
                // The final frame and hold message may reach a guest in the same network tick.
                if (host || round > 1) valid &= !networkHost.RoundHeld;
                if (round == 1)
                {
                    if (host) networkHost.HoldNetworkRound();
                    while (!networkHost.RoundHeld && battleView.Now - began < 2) yield return null;
                    valid &= networkHost.RoundHeld;
                    Debug.Log("ROUND HOLD CHECK " + (networkHost.RoundHeld ? "OK" : "FAILED"));
                }
                if ((round == 1 && host) || (round == 2 && !host))
                {
                    yield return new WaitForSecondsRealtime(.4f);
                    networkHost.NetworkContinue();
                }
                deadline = began + (automatic ? GameRules.RoundDelay + 2 : 4);
                while (battleView.Now < deadline && matchHost.Mode != State.Fight)
                    yield return null;
                if (automatic && host)
                {
                    valid &= battleView.Now - began >= GameRules.RoundDelay - .15f;
                    Debug.Log($"COUNTDOWN CHECK elapsed={battleView.Now-began:0.00}");
                }
                valid &= !networkHost.RoundHeld && matchHost.Mode == State.Fight && battleView.Duel.tanks[0].kills == 0 &&
                         battleView.Duel.tanks[0].points == 0 && battleView.Match.TotalKills(0) == winsA && battleView.Match.Points[0] == winsA * 230;
                if (!valid) Debug.LogError($"Next round state={matchHost.Mode} page={menuHost.Page} total={battleView.Match.Points[0]}");
                if (!valid) break;
            }
            Debug.Log("SCORE CHECK " + (valid ? "OK" : "FAILED") + " kills=" + battleView.Match.TotalKills(0) + " points=" + battleView.Match.Points[0]);
            complete(valid);
        }

        private IEnumerator CheckNetworkPlayer(string[] args)
        {
            int index = System.Array.IndexOf(args, "-localLanCheck");
            if (index < 0 || index + 1 >= args.Length || !ushort.TryParse(args[index + 1], out var port) || port < 1024)
                yield break;
            bool host = System.Array.IndexOf(args, "-guestProfile") < 0;
            matchHost.OldRun = Application.runInBackground;
            bool coop = System.Array.IndexOf(args, "-coopCheck") >= 0;
            int humans = coop ? 3 : 2, total = coop ? 6 : 2;
            if (!PrepareProfiles(host, coop))
            {
                Application.Quit(1);
                yield break;
            }
            var profiles = networkHost.LanProfiles();
            Debug.Log("LAN PROFILE CHECK OK keyboard=" + (menuHost.Data.Keyboard(0)+1));
            int expectedRounds = coop ? 2 : 4;
            ConnectRoom(host, coop, port, total, expectedRounds, profiles);
            float limit = battleView.Now + 22;
            bool ready = false;
            while (battleView.Now < limit && networkHost.Net != null)
            {
                if (networkHost.Online && networkHost.Net.room.people.Count == humans && !networkHost.Net.playing && sceneView.MapView.VisibleTankCount == total)
                {
                    if (!host && !ready)
                    {
                        VerifyRoomRules();
                        ready = true;
                        if (coop)
                        {
                            yield return EditGuestProfile(limit);
                        }
                        networkHost.Net.Ready(true);
                    }

                    if (host && networkHost.Net.room.CanStart)
                    {
                        if (coop && networkHost.Net.room.people[2].name != "CoPilot") throw new System.Exception("Missing updated guest");
                        matchHost.LaunchRound(true);
                    }
                }

                if (matchHost.Mode == State.Fight && battleView.Duel != null && battleView.Duel.tanks.Length == total && battleView.Match.Elapsed > .5f)
                {
                    if (sceneView.Ground.Surface != 5 || sceneView.MapView.Surface != 5)
                    {
                        Debug.LogError("LAN CHECK FAILED surface mismatch");
                        Application.Quit(1);
                        yield break;
                    }
                    Debug.Log("LAN CHECK OK " + (host ? "host" : "guest") + " map " + battleView.Match.MapSeed + " planet " + matchHost.MatchOptions.PlanetName);
                    var initialNames = new string[total];
                    for (int i = 0; i < total; i++) initialNames[i] = sceneView.Hud.PlayerName(i);
                    if (coop) Debug.Log("BOT ROSTER " + string.Join(",", initialNames, 3, 3));
                    yield return new WaitForSecondsRealtime(coop ? 1.5f : measuring ? 8.5f : 1.2f);
                    if (measuring)
                        PrintFrames();
                    // A duel ends 2:2, co-op ends 2:0. Clients learn the length from the host.
                    bool valid = false;
                    yield return VerifyRounds(host, coop, total, expectedRounds, passed => valid = passed);
                    valid &= VerifyHistory(coop, expectedRounds, profiles);
                    if (valid)
                    {
                        yield return VerifyRematch(host, expectedRounds, humans, passed => valid = passed);
                    }
                    if (coop)
                    {
                        valid &= matchHost.MatchOptions.bots == 3 && matchHost.MatchOptions.local == 3 && matchHost.MatchOptions.icons[2] == 6;
                        for (int i = 0; i < 3; i++)
                            valid &= initialNames[3+i] == sceneView.Hud.PlayerName(3+i) && battleView.Match.Skills[3+i] == i &&
                                battleView.Match.Personalities[3+i] == GameRules.PersonalityAt(GameRules.PersonalityCount - 1 - i) &&
                                matchHost.MatchOptions[3+i].Model == GameRules.RandomModel;
                        Debug.Log("COOP CHECK " + (valid ? "OK" : "FAILED"));
                    }
                    Debug.Log("REMATCH CHECK " + (valid ? "OK" : "FAILED"));
                    yield return new WaitForSecondsRealtime(.4f);
                    Application.Quit(valid ? 0 : 1);
                    yield break;
                }

                yield return null;
            }

            Debug.LogError("LAN CHECK FAILED " + networkHost.Failure);
            Application.Quit(1);
        }
    }
}
#endif
