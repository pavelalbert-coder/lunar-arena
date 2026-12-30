namespace Lunar.Simulation
{
    internal struct PlayerTotals
    {
        internal int Kills, Damage, Shots, Hits, Deaths;

        internal void Add(Duel.Tank tank)
        {
            Kills += tank.kills;
            Damage += tank.damage;
            Shots += tank.fired;
            Hits += tank.hits;
            if (tank.hp <= 0) Deaths++;
        }
    }
}
