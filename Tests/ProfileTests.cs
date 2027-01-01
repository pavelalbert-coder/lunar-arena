using Lunar.Profiles;
using System;

internal static class ProfileTests
{
    static void Check(bool ok, string detail)
    {
        if (!ok) throw new Exception(detail);
        Console.WriteLine(detail);
    }

    private static void CheckDuplicateProfiles()
    {
        var store = new Store();
        store.users.Add(new Profile { name = "Nova" });
        store.users.Add(new Profile { name = "Nova" });
        store.users[0].stats.Add(new ProfileResult { kills = 2 });
        store.users[1].stats.Add(new ProfileResult { kills = 7 });
        var seats = new[]{"Nova", "Nova"};
        Check(store.Repair(), "duplicate profile names need repair");
        store.NormalizeSeats(seats);
        Check(store.CanPlay(seats, 2) && seats[0] == "Nova" && seats[1] == "Nova 2" &&
            store.users[store.Find(seats[0])].stats.Totals(0).kills == 2 &&
            store.users[store.Find(seats[1])].stats.Totals(0).kills == 7,
            "duplicate profiles keep independent histories and playable seats");

        const string longName = "123456789\U0001F680X";
        store.users.Add(new Profile { name = "Nova" });
        store.users.Add(new Profile { name = "Nova 3" });
        store.users.Add(new Profile { name = "nova" });
        store.users.Add(new Profile { name = longName });
        store.users.Add(new Profile { name = longName });
        Check(store.Repair() && store.users[2].name == "Nova 4" && store.users[3].name == "Nova 3" &&
            store.users[4].name == "nova" && store.users[5].name == longName &&
            store.users[6].name == "123456789 2" && !store.Repair(),
            "repair reserves valid names, respects case and keeps complete Unicode characters");
    }

    static void Main()
    {
        CheckDuplicateProfiles();
        var data = new Store();
        var seats = new[]{"Host", "Host 2"};
        data.NormalizeSeats(seats);
        Check(data.users.Count == 0 && !data.CanPlay(seats,1) && !data.CanPlay(seats,2),"no implicit guests");
        var first = Store.NewProfile(new Random(5));
        Check(first.name == "" && !data.SaveProfile(seats,-1,first),"nickname required");
        first.name = " Pilot ";
        Check(data.SaveProfile(seats,-1,first) && seats[0] == "Pilot" && seats[1] == "", "first seat");
        Check(data.CanPlay(seats,1) && !data.CanPlay(seats,2) && data.CanPlay(seats,0), "single modes");
        data.Assign(seats,1,"Pilot");
        data.NormalizeSeats(seats);
        Check(data.Keyboard(0) == 1 && data.SeatOf(seats,"Pilot") == 1 && data.CanPlay(seats,1),"solo keyboard 2");
        var game = new MatchLog {
            names = new[]{"Pilot","Enemy"}, humans = 1, sides = new[]{1,0}, models = new[]{3,4},
            rounds = 4, a = 1, b = 3, kills = new[]{6,2}, deaths = new[]{1,3}, hits = new[]{10,4},
            shots = new[]{15,6}, damage = new[]{726,140}, points = new[]{1010,540}, rebounds = new[]{2,0}
        };
        data.Record("Pilot", game, 0, false);
        data.Repair();
        data.Repair();
        Check(data.users[0].stats.recent.Count == 1, "repair preserves profile history");
        var history = data.users[0].stats;
        Check(history.Totals(2,3).wins == 1 && history.Totals(1).matches == 0, "profile side determines result");
        data.Record("Pilot",game,1,false);
        Check(history.Totals(0).matches == 1,"do not store NPC rows");
        for (int i=0;i<35;i++)
        {
            game.date = i.ToString();
            data.Record("Pilot",game,0,false);
        }
        Check(history.Totals(0).matches == 36 && history.Totals(0).points == 36360 &&
            history.recent.Count == 30 && history.recent[0].date == "34" && history.recent[29].date == "5", "lifetime totals independent of paging");
        first.name = "David";
        Check(data.SaveProfile(seats,0,first) && seats[0] == "David" && data.users[0].stats.Totals(0).matches == 36,
            "rename preserves active seat and history");
        var other = new Profile { name = "Eva" };
        Check(data.SaveProfile(seats,-1,other) && seats[0] == "Eva" && seats[1] == "David" &&
            data.Keyboard(0) == 0 && data.CanPlay(seats,2), "second takes remaining seat");
        Check(!data.SaveProfile(seats,-1,other),"duplicate rejected");
        other.name = "Adam";
        Check(data.SaveProfile(seats,-1,other) && data.SeatOf(seats,"Adam") < 0, "third waits");
        game.humans = 2;
        game.a = game.b = 2;
        game.names = new[]{"Eva","David"};
        data.Record("Eva",game,1,true);
        Check(data.users[1].stats.Totals(1,4).draws == 1 && data.users[1].stats.recent[0].online &&
            data.users[1].stats.Totals(0).points == 540, "LAN ownership by slot despite nickname collision");
        data.Assign(seats,0,"David");
        Check(seats[0] == "David" && seats[1] == "Eva", "swap seats");
        data.Assign(seats,1,"Adam");
        Check(seats[0] == "David" && seats[1] == "Adam", "substitution");
        Check(data.DeleteProfile(seats,0) && seats[0] == "Eva" && seats[1] == "Adam" &&
            data.users[0].stats.Totals(0).matches == 1, "other profile history unaffected");
        Check(data.DeleteProfile(seats,0) && data.Keyboard(0) == 1 && seats[0] == "Adam", "keep second keyboard");
        Check(data.DeleteProfile(seats,0) && !data.CanPlay(seats,1) && !data.soloSecond,"last deletion");
        Check(data.SaveProfile(seats,-1,first) && data.users[0].stats.Totals(0).matches == 0,"reused nickname starts fresh");
        data.DeleteProfile(seats,0);
        Check(data.SaveProfile(seats,-1,new Profile {name="Host"}) && data.Keyboard(0)==0,"recreate player 1");
        Check(data.SaveProfile(seats,-1,new Profile {name="Martin"}) && seats[1]=="Martin","second joins player 2");
        seats = new[]{"Host","Host"};
        Check(!data.CanPlay(seats,2),"one user cannot play both seats");
        data.NormalizeSeats(seats);
        Check(seats[1] == "Martin" && data.CanPlay(seats,2),"repair duplicate seats");
        seats = new[]{"Missing","Host"};
        data.NormalizeSeats(seats);
        Check(seats[0] == "Martin" && seats[1] == "Host","repair missing first seat");
        Check(data.DeleteProfile(seats,data.Find(seats[1])) && data.Keyboard(0) == 0 &&
            seats[0] == "Martin", "delete seat 2 keeps keyboard 1");
        Check(data.SaveProfile(seats,-1,new Profile {name="New"}), "refill seat 2");
        for (int i = 2; i < Store.Limit; i++)
            Check(data.SaveProfile(seats,-1,new Profile { name = "User"+i }), "fill profile "+i);
        Check(!data.SaveProfile(seats,-1,new Profile { name = "Extra" }), "eight profile limit");
    }
}
