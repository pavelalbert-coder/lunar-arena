using Lunar.Graphics;
using Lunar.Interface;
using Lunar.Profiles;
using Lunar.Settings;
using Lunar.Simulation;
using static Lunar.Interface.ArenaUi;
using UnityEngine;

public partial class LunarArena
{
    private bool profileFromRoom;
    private string[] ProfileNames => (localCopy ?? matchOptions).names;
    private void EditSeat(int slot)
    {
        int id = data.Find(ProfileNames[slot]);
        if (id < 0) return;
        // A guest editing a profile cannot be counted as ready to launch.
        if (Online && !Server) net.Ready(false);
        profileFromRoom = true;
        Open(Page.Profiles);
        SelectProfile(id);
    }

    private void LeaveEditor()
    {
        if (profileFromRoom) Lobby();
        else MainMenu();
    }

    private int profileID;
    private Profile draft, originalProfile;
    private enum ProfilePrompt { None, Delete, Discard }
    private ProfilePrompt profilePrompt;
    private const int LeaveProfiles = -2;
    private int nextProfile;
    private bool ProfileChanged => !draft.Matches(originalProfile);
    private string LocalText(string cz, string en) => matchOptions.en || string.IsNullOrEmpty(cz) ? en : cz;
    private static Color SeatColor(int i) => i == 0 ? cyan : Workshop.Hex("C392FF");

    private void BeginProfiles()
    {
        int first = data.Find(ProfileNames[0]);
        SelectProfile(first >= 0 ? first : data.users.Count == 0 ? -1 : 0);
    }

    private void SelectProfile(int id)
    {
        profilePrompt = ProfilePrompt.None;
        profileID = id;
        draft = id < 0 ? Store.NewProfile(new System.Random()) : data.users[id].Copy();
        originalProfile = draft.Copy();
        widgets.ResetFocus();
    }

    private void SwitchProfile(int id)
    {
        if (profileID == id) return;
        if (ProfileChanged)
        {
            nextProfile = id;
            profilePrompt = ProfilePrompt.Discard;
            widgets.ResetFocus();
        }
        else SelectProfile(id);
    }

    private bool ProfileBack()
    {
        if (profilePrompt != ProfilePrompt.None)
        {
            profilePrompt = ProfilePrompt.None;
            widgets.ResetFocus();
            return true;
        }
        if (data.users.Count == 0) return true;
        if (!ProfileChanged) return false;
        SwitchProfile(LeaveProfiles);
        return true;
    }

    private void CommitProfiles()
    {
        if (data.users.Count < 2) seats = 1;
        ApplyProfiles();
        if (Online) net.UpdateProfiles(LanProfiles());
        Save();
    }

    private void SaveDraft()
    {
        if (!data.SaveProfile(ProfileNames, profileID, draft))
        {
            Toast(GameText.ChooseAnotherName.Get(matchOptions.en));
            return;
        }
        SelectProfile(profileID < 0 ? data.users.Count-1 : profileID);
        CommitProfiles();
        Toast(LocalText("Profil uložen", "Profile saved"));
    }

    private void ConfirmProfileAction()
    {
        bool delete = profilePrompt == ProfilePrompt.Delete;
        Panel(370, 286, 860, 310);
        Text(390, 320, 820, 60, delete
            ? LocalText("Smazat profil ", "Delete profile ") + originalProfile.name + "?"
            : LocalText("Zahodit neuložené změny?", "Discard unsaved changes?"), 30, paper);
        Text(390, 389, 820, 45, delete
            ? LocalText("Smažou se i statistiky a historie tohoto profilu.", "This profile’s statistics and history will also be deleted.")
            : LocalText("Úpravy profilu se neuloží.", "Your edits will be lost."), 19, dim);
        if (widgets.Button(450, 484, 330, 56, GameText.Cancel.Get(matchOptions.en)))
        {
            ProfileBack();
            return;
        }
        if (!widgets.Button(820, 484, 330, 56, delete ? LocalText("Smazat", "Delete")
            : LocalText("Zahodit", "Discard"), true)) return;
        if (delete)
        {
            data.DeleteProfile(ProfileNames, profileID);
            CommitProfiles();
            BeginProfiles();
        }
        else if (nextProfile == LeaveProfiles) LeaveEditor();
        else SelectProfile(nextProfile);
    }

    private void Profiles()
    {
        if (profilePrompt != ProfilePrompt.None)
        {
            ConfirmProfileAction();
            return;
        }
        bool empty = data.users.Count == 0;
        Title(GameText.PlayerProfiles.Get(matchOptions.en));
        SeatCard(56, 0);
        SeatCard(846, 1);
        if (!empty && widgets.Button(769, 146, 62, 60, "", false, 18, true))
        {
            data.Assign(ProfileNames, 1-data.Keyboard(0), ProfileNames[0]);
            CommitProfiles();
        }
        Frame(769, 146, 62, 60, empty ? HudStyle.OutDivider : dim);
        Text(769, 149, 62, 24, "→", 25, empty ? HudStyle.OutDim : cyan);
        Text(769, 174, 62, 24, "←", 25, empty ? HudStyle.OutDim : SeatColor(1));
        ProfileList();
        ProfileEditor();
        if (empty)
        {
            DisabledButton(56,828,188,48,LocalText("Zpět","Back"));
            if (widgets.Button(1068,828,210,48,GameText.Quit.Get(matchOptions.en),false,17)) Open(Page.Exit);
        }
    }

    private void SeatCard(float x, int seat)
    {
        if (data.users.Count == 0 || (data.users.Count == 1 && data.Keyboard(0) != seat))
        {
            HudStyle.NeonFrame(new Rect(x,109,698,141),HudStyle.OutLine,15,HudStyle.OutPanel);
            Left(x+30,135,360,LocalText("HRÁČ ", "PLAYER ") + (seat+1),22,HudStyle.OutText);
            Left(x+30,178,415,seat == 0 && data.users.Count == 0
                ? LocalText("Sem se přiřadí první profil.", "Your first profile will appear here.")
                : LocalText("Pro hru ve dvou přidej profil.", "Add a profile for two players."),17,HudStyle.OutText);
            if (data.users.Count > 0 && widgets.Button(x+455,155,216,49,"+ " + GameText.NewProfile.Get(matchOptions.en),false,16)) SwitchProfile(-1);
            return;
        }
        var p = ActiveProfile(data.users.Count == 1 ? 0 : seat);
        int id = data.Find(p.name);
        var accent = SeatColor(seat);
        HudStyle.NeonFrame(new Rect(x, 109, 698, 141), accent, 15);
        HudStyle.NeonFrame(new Rect(x+20, 144, 64, 70), accent, 9);
        Text(x+20, 144, 64, 70, (seat+1).ToString(), 38, accent);
        Left(x+102, 122, 224, LocalText("HRÁČ ", "PLAYER ") + (seat+1), 16, accent, 26);
        string title = p.name;
        Left(x+102, 147, 205, title, title.Length > 9 ? 22 : 29, paper, 42);
        Left(x+102, 193, 205, Duel.Names[p.model], 18, dim, 31);
        GUI.DrawTexture(new Rect(x+524, 123, 156, 108), portraits.Mini(seat,p.model,paints[p.color],p.pattern), ScaleMode.ScaleToFit);
        int k = TankInput.Offset(seat);
        var keys = matchOptions.keys;
        for (int j = 0; j < 4; j++)
        {
            float u = x+312+(j == 2 ? -40 : j == 3 ? 40 : 0);
            float v = j == 0 ? 123 : 161;
            string key = KeyLabel(keys[k+j]);
            Frame(u, v, 36, 34, accent);
            Text(u, v, 36, 34, key, key.Length > 2 ? 10 : 18, paper);
        }
        Text(x+390, 161, 24, 34, "+", 20, dim);
        Frame(x+417, 161, 108, 34, accent);
        Text(x+417, 161, 108, 34, KeyLabel(keys[k+4]), 14, paper);
        if (id >= 0 && widgets.Button(x+13, 119, 249, 118, "", false, 18, true)) SwitchProfile(id);
    }

    private static void DisabledLock(float x, float y)
    {
        Frame(x+4,y,12,14,HudStyle.OutText,2);
        RectFill(x,y+8,20,15,HudStyle.OutText);
        RectFill(x+9,y+12,3,7,navy);
    }

    private void ProfileList()
    {
        Panel(56, 270, 320, 524);
        Left(76, 281, 230, LocalText("Uložené profily", "Saved profiles"), 23);
        Text(303, 281, 60, 44, data.users.Count + " / " + Store.Limit, 16, dim);
        RectFill(74, 330, 284, 1, slate);
        for (int i = 0; i < data.users.Count; i++)
        {
            var p = data.users[i];
            int y = 339+i*49;
            int seat = data.SeatOf(ProfileNames,p.name);
            if (i == profileID)
            {
                RectFill(68, y, 296, 46, Workshop.Hex("153349"));
                RectFill(68, y, 3, 46, cyan);
            }
            if (seat >= 0)
            {
                Frame(82, y+8, 30, 30, SeatColor(seat));
                Text(82, y+8, 30, 30, (seat+1).ToString(), 18, SeatColor(seat));
            }
            else Text(82, y+8, 30, 30, "—", 16, dim);
            Left(124, y, 179, p.name, p.name.Length > 9 ? 15 : 19);
            GUI.DrawTexture(new Rect(310,y+6,34,34),shop.emblems.Texture(p.icon));
            RectFill(352,y+10,4,26,paints[p.color]);
            if (widgets.Button(68,y,296,46,"",false,18,true)) SwitchProfile(i);
        }
        if (data.users.Count == 0)
        {
            Left(76,347,274,LocalText("Zatím žádné profily", "No profiles yet"),18,dim);
            Left(76,397,274,LocalText("Zadej vpravo přezdívku", "Enter a nickname on the right"),16,paper,28);
            Left(76,425,274,LocalText("a ulož svůj první profil.", "and save your first profile."),16,paper,28);
        }
        else if (data.users.Count < Store.Limit && widgets.Button(72,736,288,44,
            "+  " + GameText.NewProfile.Get(matchOptions.en), profileID < 0)) SwitchProfile(-1);
    }

    private void ProfileEditor()
    {
        bool first = data.users.Count == 0;
        const float left = 392, top = 270, width = 636;
        Panel(left,top,width,794-top);
        VehicleBay(new Rect(left+1,top+1,width-2,722-top), draft.model, draft.color, draft.pattern, draft.icon);
        draft.model = ModelOrder[widgets.Choice(left+28,736,width-56,ModelIndex(draft.model),ProfileModels,22)];
        Panel(1044,270,500,524);
        Left(1068,282,443,LocalText("Editor profilu", "Profile editor"),25);
        RectFill(1068,333,452,1,slate);
        draft.name = widgets.InputBox(1068,350,452,GameText.Nickname.Get(matchOptions.en),draft.name,12);
        Left(1068,406,445,GameText.Colour.Get(matchOptions.en),18);
        for (int i = 0; i < paints.Length; i++)
        {
            int x = 1070+57*i;
            RectFill(x,449,47,30,paints[i]);
            if (widgets.Button(x,449,47,30,"",false,18,true)) draft.color = i;
            if (draft.color == i) Frame(x-4,445,55,38,paper,2);
        }
        draft.pattern = widgets.Row(1068,505,452,GameText.Camouflage.Get(matchOptions.en),draft.pattern,Patterns);
        Left(1068,556,450,GameText.Emblem.Get(matchOptions.en),18);
        for (int i = 0; i < 8; i++)
        {
            int x = 1070+57*i;
            GUI.DrawTexture(new Rect(x,601,46,46),shop.emblems.Texture(i));
            if (widgets.Button(x,601,46,46,"",false,18,true)) draft.icon = i;
            if (draft.icon == i) Frame(x-3,598,52,52,cyan,2);
        }
        RectFill(1068,671,452,1,slate);
        if (profileID < 0 || ProfileChanged)
            Text(1062,686,464,80,first ? LocalText("Pro pokračování ulož první profil.", "Save your first profile to continue.") : LocalText("Pro přiřazení nejprve ulož profil.", "Save before assigning this profile."),18,dim);
        else
        {
            int current = data.SeatOf(ProfileNames,draft.name);
            Left(1068,677,450,current < 0 ? LocalText("Čeká na přiřazení", "Unassigned") : LocalText("Přiřazení", "Assignment"),18,dim);
            for (int i = 0; i < 2; i++)
            {
                int x = 1068+232*i;
                var label = (i == 0 ? GameText.Player1 : GameText.Player2).Get(matchOptions.en);
                if (current == i)
                {
                    RectFill(x,724,220,48,SeatColor(i));
                    Text(x,724,220,48,label,19,navy);
                }
                else if (widgets.Button(x,724,220,48,label))
                {
                    data.Assign(ProfileNames,i,draft.name);
                    CommitProfiles();
                }
            }
        }
        if ((!profileFromRoom || data.users.Count > (Online ? seats : matchOptions.local)) && profileID >= 0 && widgets.Button(1068,828,210,48,LocalText("Smazat profil", "Delete profile"),false,17))
        {
            profilePrompt = ProfilePrompt.Delete;
            widgets.ResetFocus();
        }
        string save = LocalText("Uložit profil","Save profile");
        if (string.IsNullOrWhiteSpace(draft.name))
            DisabledButton(1294,828,250,48,save);
        else if (widgets.Button(1294,828,250,48,save,true)) SaveDraft();
    }
}
