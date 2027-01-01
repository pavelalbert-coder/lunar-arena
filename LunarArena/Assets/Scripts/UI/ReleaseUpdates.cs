using Lunar.Settings;
using UnityEngine;
using static Lunar.Interface.ArenaUi;

public partial class LunarArena
{
    private void InternetSettings()
    {
        Left(78, 572, 840, LocalText("Připojení k internetu", "Internet connection"), 23);
        RectFill(78, 625, 848, 1, slate);
        preferences.manualUpdatesOnly = SettingChoice(4, 646, LocalText("Kontrola nové verze", "Check for updates"),
            preferences.manualUpdatesOnly ? 1 : 0, LocalText("Při spuštění", "At startup"),
            LocalText("Pouze ručně", "Manually only")) == 1;

        if (updateStatus == UpdateStatus.Checking)
        {
            DisabledButton(461, 718, 454, 44, LocalText("KONTROLUJI…", "CHECKING…"));
            return;
        }
        if (widgets.Highlights(new Rect(461, 718, 454, 44), 1)) settingFocus = 4;
        string label = updateStatus == UpdateStatus.Offline ? GameText.TryAgain.Get(matchOptions.en) :
            LocalText("ZKONTROLOVAT NYNÍ", "CHECK NOW");
        if (widgets.Button(461, 718, 454, 44, label))
        {
            settingFocus = 4;
            CheckRelease();
        }
    }

    private void UpdateDetails()
    {
        Left(998, 572, 310, LocalText("Aktualizace hry", "Game updates"), 23);
        Text(1280, 572, 240, 44, "GitHub", 16, gold, true, TextAnchor.MiddleRight);
        RectFill(998, 625, 522, 1, slate);
        string hint = preferences.manualUpdatesOnly
            ? LocalText("Hra zkontroluje GitHub pouze po stisknutí tlačítka Zkontrolovat nyní. Stažení a instalaci spouštíš sám.",
                "The game checks GitHub only when you select Check now. You download and install updates yourself.")
            : LocalText("Při spuštění hra zkontroluje GitHub nejvýše jednou za 24 hodin. Stažení a instalaci spouštíš sám.",
                "The game checks GitHub at startup at most once every 24 hours. You download and install updates yourself.");
        HelpParagraph(new Rect(996, 642, 528, 68), hint);
        RectFill(998, 712, 522, 1, slate);
        FitLeft(998, 721, 124, LocalText("Verze hry", "Game version"), 17, dim);
        FitLeft(1135, 721, 98, Application.version, 17);
        if (UpdateAvailable)
        {
            ReleaseBadge(1324, 722);
            return;
        }
        string status = updateStatus switch
        {
            UpdateStatus.Checking => LocalText("Kontroluji…", "Checking…"),
            UpdateStatus.Current => LocalText("Hra je aktuální", "Game is up to date"),
            UpdateStatus.Offline => LocalText("GitHub není dostupný", "GitHub unavailable"),
            _ => preferences.manualUpdatesOnly
                ? LocalText("Automatická kontrola vypnuta", "Automatic checks off")
                : LocalText("Zatím neověřeno", "Not checked yet")
        };
        FitText(1235, 721, 285, 44, status, 17, updateStatus == UpdateStatus.Offline ? gold : dim,
            true, TextAnchor.MiddleRight);
    }

    private void ReleaseBadge(float x, float y)
    {
        if (widgets.CustomButton(new Rect(x, y, 196, 41), out bool hover)) OpenRelease();
        if (Event.current.type != EventType.Repaint) return;
        Color ink = hover ? navy : gold;
        RectFill(x, y, 196, 41, hover ? gold : new Color(.15f, .11f, .05f));
        Frame(x, y, 196, 41, gold);
        FitText(x + 5, y, 158, 41, LocalText("NOVÁ VERZE ", "NEW VERSION ") + latestRelease, 17, ink);
        Frame(x + 173, y + 16, 11, 11, ink, 1.6f);
        Line(new Vector2(x + 177, y + 23), new Vector2(x + 186, y + 14), 2, ink);
        RectFill(x + 180, y + 13, 7, 2, ink);
        RectFill(x + 185, y + 13, 2, 7, ink);
    }
}
