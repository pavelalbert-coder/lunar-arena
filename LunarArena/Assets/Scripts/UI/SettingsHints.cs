using Lunar.Interface;
using Lunar.Settings;
using UnityEngine;
using static Lunar.Interface.ArenaUi;

public partial class LunarArena
{
    private void BindingHints(string[] actions, int held, int count)
    {
        string title, body, tip;
        if (bind >= 0)
        {
            title = LocalText("Hráč ", "Player ") + (bind / actions.Length + 1) + "  /  " + actions[bind % actions.Length];
            body = reservedBinding
                ? GameText.ReservedKey.Get(matchOptions.en) + LocalText(". Zkus jinou klávesu.", ". Try another key.")
                : LocalText("Stiskni novou klávesu. Aktuální přiřazení je ", "Press a new key. The current binding is ") + KeyLabel(matchOptions.keys[bind]) + ".";
            tip = LocalText("Esc zruší změnu klávesy.", "Esc cancels the change.");
        }
        else if (count > 0)
        {
            title = count > 1 ? LocalText("Současný stisk", "Keys held together") : LocalText("Stisknutá klávesa", "Key held");
            body = HeldActions(0) + "\n" + HeldActions(1);
            tip = LocalText("Po uvolnění kláves zvýraznění zmizí.", "Release the keys to clear the highlights.");
        }
        else
        {
            title = LocalText("Změna klávesy", "Change a key");
            body = LocalText("Vyber klávesu u tanku kliknutím nebo Enterem. Pak stiskni novou klávesu.", "Click a key by a tank or select it with Enter. Then press a new key.");
            tip = GameText.HoldSeveralControlsTogetherDetectedKeysLightUp.Get(matchOptions.en);
        }
        Left(998, 600, 520, title, 23, bind >= 0 ? gold : paper);
        HelpParagraph(new Rect(996, 650, 528, 68), body);
        HelpParagraph(new Rect(996, 721, 528, 42), tip, true);

        string HeldActions(int player)
        {
            string list = "";
            for (int i = 0; i < actions.Length; i++)
                if ((held & (1 << (TankInput.Offset(player) + i))) != 0)
                    list += (list.Length == 0 ? "" : " · ") + actions[i];
            return GameText.Player.Get(matchOptions.en) + (player + 1) + "   " + (list.Length == 0 ? "—" : list);
        }
    }

    private string SettingsHint() => (page, settingFocus) switch
    {
        (Page.Graphics, 0) => LocalText("Rozlišení a režim okna se změní po použití nastavení mimo editor Unity.", "Resolution and window mode take effect when applied outside the Unity editor."),
        (Page.Graphics, 1) => LocalText("V okně můžeš vedle sebe spustit více instancí hry.", "Windowed mode lets you run several instances side by side."),
        (Page.Graphics, 2) => LocalText("Vyšší kvalita vyhladí hrany tanků a překážek. Pokud se pohyb trhá, zkus nižší stupeň.", "Higher quality smooths the edges of vehicles and obstacles. Lower it if movement stutters."),
        (Page.Graphics, 3) => LocalText("Stíny zvýrazní tvar tanků a terénu. Vypnutím snížíš zátěž grafické karty.", "Shadows add depth to tanks and terrain. Turn them off to reduce GPU load."),
        (Page.Graphics, 4) => LocalText("Jiskry a další částice zvýrazní zásahy. Poškození zůstane stejné.", "Sparks and other particles highlight impacts. Damage stays the same."),
        (Page.Graphics, 5) => LocalText("Limit určuje nejvyšší počet snímků za sekundu. Skutečná rychlost závisí na výkonu počítače.", "The cap limits frames per second. Actual performance depends on your computer."),
        (Page.Audio, 0) => LocalText("Vyber profil a přehraj si motor, výstřel nebo výbuch. Klávesou M přepínáš zvuk.", "Pick a preset and try an engine, gunshot or blast. Press M to toggle sound."),
        (Page.Audio, 1) => LocalText("Ovlivňuje všechny zvuky včetně hudby a menu. Neaktivní okna jsou ztišená.", "Controls all sounds including music and menus. Inactive windows are muted."),
        (Page.Audio, 2) => LocalText("Nastaví hlasitost hudby na pozadí.", "Sets background music volume."),
        (Page.Audio, 3) => LocalText("Poslechni si ukázku motoru při jízdě.", "Play the engine sample to hear the tank moving."),
        (Page.Audio, 4) => LocalText("Uprav rachot pásů a mechaniky tanku.", "Adjust track and mechanical sounds."),
        (Page.Audio, 5) => LocalText("Vyzkoušej hlasitost děla tlačítkem Výstřel.", "Use Gunfire to test the cannon volume."),
        (Page.Audio, 6) => LocalText("Přehraj si výbuch a porovnej ho s hlasitostí děla.", "Play a blast and compare its volume with gunfire."),
        (Page.Audio, 7) => LocalText("Uprav hlasitost okolních zvuků arény.", "Adjust arena ambience."),
        (Page.Audio, 8) => LocalText("Nastaví hlasitost zvláštních herních efektů.", "Adjust special gameplay effects."),
        (Page.Audio, 9) => LocalText("Uprav hlasitost zvuků při výběru v nabídce.", "Adjust sounds when selecting menu items."),
        (Page.Audio, 10) => LocalText("Hudba reaguje na průběh souboje.", "Music responds to the action in battle."),
        (Page.Audio, 11) => LocalText("Rozložení zvuku mezi reproduktory napoví, odkud přichází.", "Stereo positioning helps locate sounds."),
        (Page.Game, 0) => LocalText("Jméno se pohybuje s tankem. Když vypneš životy, přesune se na jejich místo.", "The name follows the tank. Hide health to show the name in its place."),
        (Page.Game, 1) => LocalText("Počet vyplněných políček ukazuje, kolik života tanku zbývá. Zkus ukazatel vypnout a znovu zapnout.", "Filled segments show remaining health. Try toggling the indicator."),
        (Page.Game, 2) => LocalText("Oranžová lišta pod tankem ukazuje dolet při držení střelby. Bílá ukazuje přebíjení. Až zmizí, můžeš znovu vystřelit.", "The amber bar below the tank shows shot range while charging. White shows reload progress. When it disappears you can fire again."),
        (Page.Network, 0) => LocalText("Pod tímto názvem uvidí ostatní hráči tvou místnost v síti.", "Other players see this room name in the LAN browser."),
        (Page.Network, 1) => LocalText("Pro vlastní místnost zvol TCP port 1 až 65535. Připojení k jiné místnosti ho nezmění. Vyhledávání používá UDP 39771.", "Choose TCP port 1 to 65535 for your own room. Joining another room keeps this setting. Discovery uses UDP 39771."),
        (Page.Network, 2) => LocalText("V automatickém režimu hostitel naslouchá na všech rozhraních. První IPv4 může patřit VPN. Vyber síť společnou s ostatními hráči.", "In automatic mode the host listens on all interfaces. The first IPv4 shown may belong to a VPN. Choose the network shared with other players."),
        (Page.Network, 3) => LocalText("Viditelná místnost se nabízí při vyhledávání. Ke skryté se připojíš zadáním IP adresy.", "Visible rooms appear in the LAN browser. Enter the IP address to join a hidden room."),
        (Page.Language, 0) => LocalText("Podívej se, jak budou položky hlavní nabídky vypadat ve vybraném jazyce.", "See how the main menu looks in the selected language."),
        (Page.Defaults, 0) => LocalText(
            "Profily, vzhled tanků, historie zápasů a statistiky zůstanou beze změny. Po uložení se při spuštění opět zkontroluje nová verze na GitHubu.",
            "Profiles, tank appearance, match history and statistics stay unchanged. Saving the reset turns GitHub update checks back on at startup."),
        _ => ""
    };
}
