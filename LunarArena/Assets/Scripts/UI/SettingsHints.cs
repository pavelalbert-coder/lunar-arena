using Lunar.Interface;
public partial class LunarArena
{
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
        (Page.Keys, 0) => LocalText("Vyber klávesu a stiskni novou. Esc změnu zruší. Stisknuté klávesy se rozsvítí.", "Select a binding and press a new key. Esc cancels. Pressed keys light up."),
        (Page.Keys, 1) => LocalText("Couvat a zatáčet můžeš současně. Vyzkoušej obě klávesy najednou.", "Try holding reverse and turn together."),
        (Page.Keys, 2) => LocalText("Otáčí celý tank doleva, i při jízdě.", "Turns the whole tank left, even while driving."),
        (Page.Keys, 3) => LocalText("Otáčí celý tank doprava, i při jízdě.", "Turns the whole tank right, even while driving."),
        (Page.Keys, 4) => LocalText("Podržením nastavíš dolet. Po uvolnění tank vystřelí. Při maximálním doletu vystřelí automaticky.", "Hold to set range and release to fire. At maximum range the tank fires automatically."),
        (Page.Game, 0) => LocalText("Jméno se pohybuje s tankem. Když vypneš životy, přesune se na jejich místo.", "The name follows the tank. Hide health to show the name in its place."),
        (Page.Game, 1) => LocalText("Počet vyplněných políček ukazuje, kolik života tanku zbývá. Zkus ukazatel vypnout a znovu zapnout.", "Filled segments show remaining health. Try toggling the indicator."),
        (Page.Game, 2) => LocalText("Oranžová lišta pod tankem ukazuje dolet při držení střelby. Bílá ukazuje přebíjení. Až zmizí, můžeš znovu vystřelit.", "The amber bar below the tank shows shot range while charging. White shows reload progress. When it disappears you can fire again."),
        (Page.Game, 3) => LocalText("V pauze zobrazí přehled ovládání.", "Show control hints while paused."),
        (Page.Game, 4) => LocalText("Před ukončením hry se zobrazí žádost o potvrzení.", "Ask for confirmation before quitting."),
        (Page.Network, 0) => LocalText("Pod tímto názvem uvidí ostatní hráči tvou místnost v síti.", "Other players see this room name in the LAN browser."),
        (Page.Network, 1) => LocalText("Pro hru zvol TCP port od 1 do 65535. Vyhledávání používá UDP 39771.", "Choose a TCP port from 1 to 65535. Discovery uses UDP 39771."),
        (Page.Network, 2) => LocalText("Vyber síť, ke které jsou připojeni ostatní hráči. Při automatické volbě vidíš první dostupnou adresu.", "Choose the network shared with other players. Automatic mode displays the first available address."),
        (Page.Network, 3) => LocalText("Viditelná místnost se nabízí při vyhledávání. Ke skryté se připojíš zadáním IP adresy.", "Visible rooms appear in the LAN browser. Enter the IP address to join a hidden room."),
        (Page.Language, 0) => LocalText("Podívej se, jak budou položky hlavní nabídky vypadat ve vybraném jazyce.", "See how the main menu looks in the selected language."),
        (Page.Defaults, 0) => LocalText("Uložené profily, jejich vzhled, historie zápasů a celkové statistiky.", "Saved profiles, their appearance, match history and lifetime statistics."),
        _ => ""
    };
}
