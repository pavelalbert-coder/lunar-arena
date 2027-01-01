using Lunar.Interface;
using Lunar.Settings;
using Lunar.Storage;
using UnityEngine;
using static Lunar.Interface.ArenaUi;

public partial class LunarArena
{
    private string SaveLabel => LocalText("ULOŽIT", "SAVE");
    private string BackLabel => LocalText("ESC   ZPĚT", "ESC   BACK");

    // Disabled actions are painted only. They are never registered for input or focus.
    private static void InactiveAction(float x, float y, float width, float height, string label)
    {
        RectFill(x, y, width, height, HudStyle.OutPanel);
        Frame(x, y, width, height, HudStyle.OutLine);
        FitText(x + 6, y, width - 12, height, label, 18, HudStyle.OutText);
    }

    private void SaveButton()
    {
        if (ReadOnly)
            FitText(660, 828, 376, 48, LocalText("JEN PRO ČTENÍ", "READ ONLY"), 16, gold, true, TextAnchor.MiddleRight);
        if (!CanSaveEdit) InactiveAction(1294, 828, 250, 48, SaveLabel);
        else if (widgets.Button(1294, 828, 250, 48, SaveLabel, true)) SaveChanges();
    }

    private const int DialogLeft = 420, DialogWidth = 760, ActionHeight = 56;

    // A compact question uses one line. Warnings have room for the reason and the recovery action.
    private int DialogPanel(string title, string message, bool warning = false, int retries = 0)
    {
        int height = warning ? 284 : 256;
        int top = (900 - height) / 2;
        int actionsY = top + height - 90;
        RectFill(0, 0, 1600, 900, new Color(.004f, .013f, .03f, .76f));
        Panel(384, top, 832, height);
        var accent = warning ? gold : cyan;
        Frame(384, top, 832, height, accent, 2);
        RectFill(DialogLeft, top + 32, 5, 36, accent);
        FitLeft(DialogLeft + 21, top + 24, retries > 0 ? 530 : 739, title, 30, paper, 52);
        if (retries > 0)
            FitText(972, top + 24, 208, 52, LocalText("Opakování   ", "Retries   ") + retries, 17, gold, true, TextAnchor.MiddleRight);
        RectFill(DialogLeft, top + 87, DialogWidth, 1, slate);
        HelpParagraph(new Rect(DialogLeft, top + 105, DialogWidth, actionsY - top - 115), message);
        return actionsY;
    }

    private bool DialogAction(int y, int index, int count, string label, bool primary = false, bool enabled = true)
    {
        // One right-aligned action, two equal actions, or a narrower Back beside two choices.
        (int x, int width) = (count, index) switch
        {
            (1, 0) => (860, 320),
            (2, 0) => (DialogLeft, 373),
            (2, 1) => (807, 373),
            (3, 0) => (DialogLeft, 198),
            (3, 1) => (632, 267),
            (3, 2) => (913, 267),
            _ => throw new System.ArgumentOutOfRangeException(nameof(index))
        };
        if (enabled) return widgets.Button(x, y, width, ActionHeight, label, primary, 17);
        InactiveAction(x, y, width, ActionHeight, label);
        return false;
    }

    private void ChangesDialog()
    {
        string title = closingEdit ? GameText.QuitGame.Get(matchOptions.en) :
            ReadOnly ? LocalText("ZAHODIT DOČASNÉ ZMĚNY?", "DISCARD TEMPORARY CHANGES?") :
            LocalText("NEULOŽENÉ ZMĚNY", "UNSAVED CHANGES");
        string message = ReadOnly
            ? LocalText("Hra běží jen pro čtení. Pokud odejdeš, změny se ztratí.", "The game is read-only. Leaving will discard your changes.")
            : closingEdit ? LocalText("Uložit změny před ukončením hry?", "Save changes before quitting?")
            : page == Page.Profiles ? LocalText("Uložit změny profilu před odchodem?", "Save profile changes before leaving?")
            : LocalText("Uložit změny nastavení před odchodem?", "Save settings before leaving?");
        int y = DialogPanel(title, message, ReadOnly);
        int count = ReadOnly ? 2 : 3;
        if (DialogAction(y, 0, count, BackLabel)) CancelPrompt();
        else if (DialogAction(y, 1, count, closingEdit
            ? LocalText("ZAHODIT A UKONČIT", "DISCARD AND QUIT")
            : LocalText("ZAHODIT ZMĚNY", "DISCARD CHANGES"), ReadOnly)) DiscardChanges();
        else if (!ReadOnly && DialogAction(y, 2, count, closingEdit
            ? LocalText("ULOŽIT A UKONČIT", "SAVE AND QUIT") : SaveLabel, true, CanSaveEdit)) SaveChanges();
    }

    private string StorageMessage(bool required, bool quitting)
    {
        if (simulatedBusy || saves.Issue == SaveIssue.Busy)
            return required
                ? LocalText("Tato data používá jiné okno hry. Zavři ho a zkus profil načíst znovu.",
                    "Another game window is using this data. Close it and try loading the profile again.")
                : LocalText("Tato data používá jiné okno hry. Můžeš hrát, ale změny ani výsledky se neuloží.",
                    "Another game window is using this data. You can play, but changes and results will not be saved.");
        if (saves.Issue == SaveIssue.InvalidData)
            return LocalText("Soubor je nečitelný nebo má neznámý formát. Zůstane zachovaný. Po opravě zkus načtení znovu.",
                "The save file is unreadable or has an unknown format. It will be preserved. Fix the file and try loading again.");

        bool diskFull = simulatedFailure || saves.Issue == SaveIssue.DiskFull;
        string reason = diskFull ? LocalText("Na disku není dost místa.", "There is not enough disk space.")
            : saves.Issue == SaveIssue.AccessDenied ? LocalText("Hra nemá přístup k uloženým datům.", "Access to save data was denied.")
            : WriteFailed ? LocalText("Zápis do souboru se nezdařil.", "Could not write to the save file.")
            : required ? LocalText("Uložené profily se nepodařilo načíst.", "Could not load the saved profiles.")
            : LocalText("Úložiště není dostupné pro zápis.", "Save storage is not writable.");
        string action = quitting ? LocalText("Zkus to znovu, nebo ukonči hru bez uložení.", "Try again or quit without saving.")
            : required && !WriteFailed ? LocalText("Zkontroluj přístup k souboru a zkus načtení znovu.", "Check file access and try loading again.")
            : required ? diskFull
                ? LocalText("Uvolni místo a zkus první profil znovu uložit.", "Free up space and try saving your first profile again.")
                : LocalText("Po odstranění příčiny zkus první profil znovu uložit.", "Fix the problem and try saving your first profile again.")
            : !WriteFailed ? LocalText("Můžeš hrát, ale změny ani výsledky se neuloží.", "You can play, but changes and results will not be saved.")
            : diskFull ? LocalText("Uvolni místo a zkus to znovu, nebo pokračuj bez ukládání.", "Free up space and try again or continue without saving.")
            : LocalText("Zkus to znovu, nebo pokračuj bez ukládání.", "Try again or continue without saving.");
        return reason + " " + action;
    }

    private void StorageDialog()
    {
        if (prompt == Prompt.FirstExit)
        {
            int exitY = DialogPanel(GameText.QuitGame.Get(matchOptions.en), WriteFailed
                ? LocalText("První profil se dosud neuložil. Při ukončení přijdeš o změny.", "Your first profile is unsaved. Quitting will discard your changes.")
                : LocalText("Profil se nepodařilo načíst. Původní soubor zůstane zachovaný.", "The profile could not be loaded. The original file will be preserved."));
            if (DialogAction(exitY, 0, 2, BackLabel)) CancelPrompt();
            else if (DialogAction(exitY, 1, 2, GameText.Quit.Get(matchOptions.en), true)) CloseApplication();
            return;
        }

        bool required = !SavedProfile;
        bool quitting = WriteFailed && failedWrite == WriteKind.Exit;
        string title = required ? LocalText("BEZ PROFILU NELZE HRÁT", "A SAVED PROFILE IS REQUIRED")
            : WriteFailed ? LocalText("ZMĚNY SE NEULOŽILY", "CHANGES NOT SAVED")
            : LocalText("REŽIM JEN PRO ČTENÍ", "READ-ONLY MODE");
        int y = DialogPanel(title, StorageMessage(required, quitting), true, retryCount);
        if (!required && !WriteFailed)
        {
            if (DialogAction(y, 0, 1, LocalText("POKRAČOVAT", "CONTINUE"), true)) CancelPrompt();
            return;
        }
        string leave = required ? LocalText("ESC   UKONČIT HRU", "ESC   QUIT GAME") :
            quitting ? LocalText("UKONČIT BEZ ULOŽENÍ", "QUIT WITHOUT SAVING") :
            LocalText("POKRAČOVAT BEZ UKLÁDÁNÍ", "CONTINUE WITHOUT SAVING");
        if (DialogAction(y, 0, 2, leave))
        {
            if (quitting) CloseApplication();
            else CancelPrompt();
        }
        else if (DialogAction(y, 1, 2, GameText.TryAgain.Get(matchOptions.en), true)) RetryStorage();
    }
}
