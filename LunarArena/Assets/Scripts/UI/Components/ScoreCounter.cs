using Lunar.Simulation;
namespace Lunar.Interface
{
    using static UnityEngine.Mathf;

    /// <summary>Interpolates one player's match score independently of HUD drawing.</summary>
    internal sealed class ScoreCounter
    {
        // Freeze the baseline before Collect adds this round to the match totals.
        private readonly int previousPoints, previousKills;
        private int target, from, shown;
        private int kills;
        private const float TransitionSeconds = .32f;
        public float Changed { get; private set; } = -10;
        public string Score { get; private set; }
        public string Destroyed { get; private set; }
        public string Delta { get; private set; }

        public ScoreCounter(int pointsBeforeRound, int killsBeforeRound)
        {
            previousPoints = from = target = shown = pointsBeforeRound;
            previousKills = kills = killsBeforeRound;
            Score = shown.ToString();
            Destroyed = kills.ToString();
        }

        public void Update(Duel.Tank tank, float now)
        {
            int value = previousPoints + tank.points;
            int totalKills = previousKills + tank.kills;
            if (totalKills != kills)
            {
                kills = totalKills;
                Destroyed = kills.ToString();
            }
            if (value != target)
            {
                from = shown;
                Delta = (value - target).ToString("+0;-0;0");
                target = value;
                Changed = now;
            }
            int next = RoundToInt(Lerp(from, target, (now - Changed) / TransitionSeconds));
            if (next == shown) return;
            shown = next;
            Score = shown.ToString();
        }
    }
}
