using Lunar.Interface;
using Lunar.Settings;
using static Lunar.Interface.ArenaUi;
using UnityEngine;

public partial class LunarArena
{
    private static readonly string[] LocalTitles = {"DUEL", "PROTI POČÍTAČI", "SPOLUPRÁCE"};
    private static readonly string[] LocalTitlesEn = {"DUEL", "VS COMPUTER", "CO-OP"};
    private static readonly string[] LocalHints = {"Hráč proti hráči", "1 hráč proti NPC", "2 hráči proti NPC"};
    private static readonly string[] LocalHintsEn = {"Two players", "One player vs NPCs", "Two players vs NPCs"};
    private static readonly string[] LanHints = {"Založ vlastní místnost", "Vyhledej místnosti v síti", "Připoj se pomocí IP adresy"};
    private static readonly string[] LanHintsEn = {"Host a room", "Browse rooms on the LAN", "Join by IP address"};

    private FleetPreview fleet;
    private static readonly int[] DisplayColors = {5,7,0,6,3};
    private static readonly int[] DisplayEmblems = {1,0,7,6,4};

    private void VehicleBay(Rect area, int model, int color = -1, int pattern = 0, int emblem = -1, bool compare = false)
    {
        if (Event.current.type != EventType.Repaint) return;
        GUI.DrawTexture(area, orbitalBay, ScaleMode.ScaleAndCrop);
        fleet ??= new FleetPreview();
        fleet.Draw(area,model,paints[color < 0 ? DisplayColors[model] : color],pattern,
            shop.emblems.Texture(emblem < 0 ? DisplayEmblems[model] : emblem),compare);
        Frame(area.x, area.y, area.width, area.height, slate, 2);
    }

    private void NetworkImage(int index, Rect area)
    {
        // Centre-crop within a single square, including portrait panels.
        float aspect = area.width / area.height;
        float width = Mathf.Min(1, aspect), height = Mathf.Min(1, 1 / aspect);
        float tile = index == 0 ? 1f : 1f / 3;
        var crop = new Rect((index + (1-width)*.5f)*tile, (1-height)*.5f, width*tile, height);
        GUI.DrawTextureWithTexCoords(area, index == 0 ? lanIslands : lanArt, crop);
        Frame(area.x, area.y, area.width, area.height, slate, 2);
    }

    private int selectedMode;
    private Texture2D grayLocalArt;

    private static void DisabledButton(float x,float y,float w,float h,string label)
    {
        RectFill(x,y,w,h,HudStyle.OutPanel);
        Frame(x,y,w,h,HudStyle.OutLine);
        if (w >= 80) DisabledLock(x+13,y+h/2-12);
        Text(x+12,y,w-12,h,label,17,HudStyle.OutText);
    }

    private bool ModeAvailable(bool network, int i) => CanStart(network || i == 1 ? 1 : 2);
    private string NeedTwo => LocalText("Vyžaduje dva profily", "Requires two profiles");

    private int ChooseMode(bool network)
    {
        selectedMode = widgets.CardSelection(selectedMode);
        for (int i = 0; i < 3; i++)
            if (ModeCard(i, network)) return i;
        BackButton();
        if (!ModeAvailable(network,selectedMode))
        {
            DisabledButton(1188,828,356,48,NeedTwo);
            return -1;
        }
        return widgets.Button(1188, 828, 356, 48, GameText.EnterSelect.Get(matchOptions.en))
            ? selectedMode : -1;
    }

    private bool ModeCard(int i, bool network)
    {
        bool en = matchOptions.en;
        var titles = network ? GameText.CreateGameFindGameDirectConnection.Get(en) : en ? LocalTitlesEn : LocalTitles;
        var hints = network ? (en ? LanHintsEn : LanHints) : (en ? LocalHintsEn : LocalHints);
        float x = 56+504*i;
        var card = new Rect(x, 142, 478, 602);
        bool enabled = ModeAvailable(network,i);
        bool hot = enabled && selectedMode == i;
        HudStyle.NeonFrame(card, enabled ? hot ? gold : dim : HudStyle.OutLine, 20, enabled ? HudStyle.HudPanel : HudStyle.OutPanel);
        var picture = new Rect(x+10, 161, 458, 435);
        if (network) NetworkImage(i, picture);
        else
        {
            if (!enabled && !grayLocalArt) grayLocalArt = TankPortraits.Grayscale(localArt);
            GUI.DrawTextureWithTexCoords(picture, enabled ? localArt : grayLocalArt, new Rect(.044f+i*.319f, .336f, .275f, .456f));
        }
        if (!enabled)
        {
            RectFill(picture.x,picture.y,picture.width,picture.height,new Color(0,0,0,.4f));
            RectFill(x+10,596,458,3,HudStyle.OutDivider);
            Text(x+12,600,454,72,titles[i].ToUpperInvariant(),31,HudStyle.OutDim);
            DisabledLock(x+107,690);
            Text(x+42,674,424,58,NeedTwo,20,HudStyle.OutText);
            widgets.SkipCard();
            return false;
        }
        RectFill(x+10, 596, 458, 4, hot ? gold : slate);
        if (hot) RectFill(x+10, 600, 458, 72, gold);
        Text(x+12, 600, 454, 72, titles[i].ToUpperInvariant(), 31, hot ? navy : paper);
        Text(x+12, 674, 454, 58, hints[i], 21, dim, false);
        return widgets.Button(x, card.y, card.width, card.height, "", false, 18, true);
    }
}
