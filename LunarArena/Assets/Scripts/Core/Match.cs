using Lunar.Matches;
using Lunar.Graphics;
using Lunar.Interface;
using Lunar.Settings;
using Lunar.Simulation;
using UnityEngine;
using static UnityEngine.Mathf;
using static Lunar.Graphics.Workshop;

public partial class LunarArena
{
    private MatchOptions matchOptions = new MatchOptions();
    private readonly Color[] paints = {Hex("147DFF"), Hex("56DA47"), Hex("FFC12E"), Hex("FF422E"), Hex("AC69FF"), Hex("FF781C"), Hex("29E6E6"), Hex("E6F3FF")};
    private Color PaintFor(int i) => i < matchOptions.local ? paints[matchOptions[i].Color] : matchOptions.local == 0 && i < matchOptions.A ? paints[0] : paints[3];
    private string NameOf(int i) => matchOptions.NameOf(i);
    private float simSpeed = 1;
    private readonly EliminationFeed feed = new EliminationFeed();

    private void Elimination(int id)
    {
        int attacker = duel.tanks[id].killer;
        string source = ExplosionRules.FromBomb(attacker) ? LocalText("BOMBA","BOMB") :
            attacker < 0 ? GameText.Mine.Get(matchOptions.en) : NameOf(attacker);
        bool award = attacker >= 0 && attacker != id && duel.tanks[attacker].side != duel.tanks[id].side;
        feed.Add(source, NameOf(id), award, match.Elapsed);
    }

    private readonly PlanetDeck planets = new PlanetDeck(new System.Random());

    private void DrawPlanet()
    {
        matchOptions.planet = planets.Draw();
        mapView.Invalidate();
    }

    private void Roll()
    {
        match.MapSeed = Random.Range(10000, 999999);
        DrawPlanet();
    }

    private const float RoundDelay = GameRules.RoundDelay;
    private float overAt;
    private bool roundHeld;
    private float RoundLeft => Max(0, RoundDelay - (Time.unscaledTime - overAt));
    private static bool EnterPressed => Down(KeyCode.Return) || Down(KeyCode.KeypadEnter);

    private void Begin()
    {
        match.Begin(matchOptions);
        if (mode == State.Hangar)
        {
            series[0] = series[1] = 0;
            simSpeed = 1;
        }

        ResetRound();
    }

    private void RoundOver()
    {
        mode = State.End;
        int player = Here > 0 ? MyTank(0) : -1;
        int team = player >= 0 ? duel.tanks[player].side : -1;
        int second = Here > 1 ? MyTank(1) : -1;
        sound.EndRound(duel.winner, team, team < 0 || (second >= 0 && duel.tanks[second].side != team));
        match.Collect(duel, pilots);
        Open(Page.Round);
        roundHeld = false;
        overAt = Time.unscaledTime;
        if (Finished)
        {
            if (matchOptions.local == 0)
            {
                if (match.Winner < 2) series[match.Winner]++;
            }
            else
                Record();
        }
    }

    private bool Finished => match.Finished(matchOptions);

    private void NextRound()
    {
        match.AdvanceMap(matchOptions);
        DrawPlanet();
        ResetRound();
    }

    private Duel BuildDuel() => match.CreateDuel(matchOptions, specs, Online ? net.room.Split : matchOptions.A, false);
    private readonly TankInput controls = new TankInput();

    private void Control(int i, float dt)
    {
        var t = duel.tanks[i];
        if (t.hp == 0)
            return;
        if (i < matchOptions.local)
        {
            if (Online)
            {
                NetDrive(i, dt);
                return;
            }

            if (diagnostics.measuring)
            {
                duel.Drive(i, 1, 1, false, dt);
                return;
            }

            controls.Read(matchOptions.keys, data.Keyboard(i), out int move, out int turn, out bool fire);
            duel.Drive(i, move, turn, fire, dt);
            return;
        }

        pilots[i].Step(dt);
    }
}
