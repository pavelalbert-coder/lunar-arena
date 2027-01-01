using Lunar.Interface;
using Lunar.Profiles;
using Lunar.Settings;
using Lunar.Sound;
using Lunar.Storage;
using UnityEngine;

public partial class LunarArena
{
    // One edit session spans all settings tabs, including the reset preview.
    private sealed class SettingsEdit
    {
        private readonly Preferences saved;
        private readonly DisplaySelection display;
        private readonly bool english, health, bars, hideNames;
        private readonly KeyCode[] keys;

        internal SettingsEdit(LunarArena arena)
        {
            saved = arena.preferences.Copy();
            display = arena.displaySelection.CopyFor(saved);
            var options = arena.matchOptions;
            english = options.en;
            health = options.health;
            bars = options.bars;
            hideNames = options.hideTankNames;
            keys = (KeyCode[])options.keys.Clone();
        }

        internal bool Changed(LunarArena arena)
        {
            var options = arena.matchOptions;
            if (!saved.Matches(arena.preferences) || english != options.en || health != options.health ||
                bars != options.bars || hideNames != options.hideTankNames ||
                display.Mode != arena.displaySelection.Mode || display.Resolution != arena.displaySelection.Resolution)
                return true;
            for (int i = 0; i < keys.Length; i++)
                if (keys[i] != options.keys[i]) return true;
            return false;
        }

        internal void Restore(LunarArena arena)
        {
            arena.preferences = saved;
            arena.displaySelection = display;
            var options = arena.matchOptions;
            options.en = english;
            options.health = health;
            options.bars = bars;
            options.hideTankNames = hideNames;
            options.keys = keys;
            arena.ApplySettings();
        }
    }

    private SettingsEdit settingsEdit;
    private enum WriteKind { Automatic, Settings, Draft, Delete, Swap, PlayerOne, PlayerTwo, Exit }
    private WriteKind failedWrite;
    private enum Prompt { None, Changes, Storage, FirstExit }
    private Prompt prompt;
    private System.Action afterEdit;
    private bool closingEdit, simulatedBusy, simulatedFailure, simulateSaveFailure;
    private int retryCount;

    private bool HasPrompt => prompt != Prompt.None || windowExit || page == Page.Exit;
    private bool ReadOnly => simulatedBusy || simulatedFailure || saves.ReadOnly;
    private bool WriteFailed => simulatedFailure || saves.WriteFailed;
    private bool SavedProfile => saves.MemoryOnly ? data.users.Count != 0 : saves.HasSavedProfile;
    private bool EditChanged => page == Page.Profiles ? draft != null && ProfileChanged :
        settingsEdit != null && settingsEdit.Changed(this);
    private bool ValidNetwork => !string.IsNullOrWhiteSpace(preferences.room) &&
        Preferences.TryPort(preferences.port, out _);
    private bool CanSaveEdit => !ReadOnly && EditChanged &&
        (page == Page.Profiles ? !string.IsNullOrWhiteSpace(draft.name) : ValidNetwork);

    private void SimulateStorage(bool busy)
    {
        simulatedBusy = busy;
        simulateSaveFailure = simulatedFailure = false;
        retryCount = 0;
        SetPrompt(busy ? Prompt.Storage : Prompt.None);
    }

    private void SetPrompt(Prompt next)
    {
        prompt = next;
        widgets.ResetFocus();
    }

    private void AskChanges(System.Action next, bool quit = false)
    {
        closingEdit = quit;
        afterEdit = next;
        SetPrompt(Prompt.Changes);
    }

    private void FinishEdit()
    {
        var next = afterEdit;
        afterEdit = null;
        closingEdit = false;
        SetPrompt(Prompt.None);
        next?.Invoke();
    }

    private void DiscardChanges()
    {
        if (page == Page.Profiles) draft = originalProfile.Copy();
        else settingsEdit.Restore(this);
        FinishEdit();
    }

    private void SaveChanges()
    {
        if (!CanSaveEdit) return;
        SaveOperation(page == Page.Profiles ? WriteKind.Draft : WriteKind.Settings);
    }

    private void Save()
    {
        if (!ReadOnly && !EditChanged && !HasPrompt && data != null && preferences != null)
            SaveOperation(WriteKind.Automatic);
    }

    private static void CopyControls(MatchOptions from, MatchOptions to)
    {
        to.en = from.en;
        to.health = from.health;
        to.bars = from.bars;
        to.hideTankNames = from.hideTankNames;
        to.keys = (KeyCode[])from.keys.Clone();
    }

    private void SaveOperation(WriteKind kind, bool retry = false)
    {
        if (ReadOnly && !(retry && WriteFailed)) return;
        if (kind == WriteKind.Draft || kind == WriteKind.Delete || kind == WriteKind.Swap ||
            kind == WriteKind.PlayerOne || kind == WriteKind.PlayerTwo)
        {
            WriteProfiles(kind, retry);
            return;
        }

        var local = localCopy;
        if (kind == WriteKind.Settings && local != null)
        {
            local = localCopy.Copy();
            CopyControls(matchOptions, local);
        }
        if (!WriteSnapshot(kind, retry, matchOptions, local, data)) return;
        if (kind == WriteKind.Settings)
        {
            if (localCopy != null) CopyControls(matchOptions, localCopy);
            ApplySettings();
            settingsEdit = new SettingsEdit(this);
            FinishEdit();
        }
        else if (kind == WriteKind.Exit) CloseApplication();
        else if (retry) SetPrompt(Prompt.None);
    }

    private bool WriteSnapshot(WriteKind kind, bool retry, MatchOptions options, MatchOptions local, Store profiles)
    {
        // Diagnostics may exercise the UI with synthetic profiles. They never write the player's slot.
        bool isolated = GameAudio.Automated || (guard && guard.Silent) || diagnostics.measuring || diagnostics.audioTest;
        simulatedFailure = simulateSaveFailure;
        if (!simulatedFailure && (isolated || saves.Save(options, beforeSimulation, local, preferences, profiles, retry)))
            return true;
        failedWrite = kind;
        if (!retry) retryCount = 0;
        SetPrompt(Prompt.Storage);
        return false;
    }

    private void RetryStorage()
    {
        retryCount++;
        if (WriteFailed)
        {
            SaveOperation(failedWrite, true);
            return;
        }
        if (simulatedBusy || !saves.RetryLoad()) return;
        matchOptions = saves.LoadMatch();
        LoadSettings();
        data.NormalizeSeats(matchOptions.names);
        ApplyProfiles();
        Open(data.users.Count == 0 ? Page.Profiles : Page.Home);
        retryCount = 0;
        SetPrompt(ReadOnly ? Prompt.Storage : Prompt.None);
    }

    private void CancelPrompt()
    {
        if (prompt == Prompt.FirstExit) SetPrompt(Prompt.Storage);
        else if (prompt == Prompt.Storage && !SavedProfile) SetPrompt(Prompt.FirstExit);
        else
        {
            afterEdit = null;
            closingEdit = false;
            SetPrompt(Prompt.None);
        }
    }
}
