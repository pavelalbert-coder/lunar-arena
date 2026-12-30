namespace Lunar.Settings
{
    /// <summary>One seat of the 1.0 roster. No duplicate state or per-frame allocation.</summary>
    internal sealed class ParticipantSettings
    {
        private readonly MatchOptions roster;
        private readonly int slot;

        public ParticipantSettings(MatchOptions roster, int slot)
        {
            this.roster = roster;
            this.slot = slot;
        }

        public int Model
        {
            get => roster.model[slot];
            set => roster.model[slot] = value;
        }

        public int Color
        {
            get => roster.color[slot];
            set => roster.color[slot] = value;
        }

        public int Pattern
        {
            get => roster.pattern[slot];
            set => roster.pattern[slot] = value;
        }

        public int Skill
        {
            get => roster.level[slot];
            set => roster.level[slot] = value;
        }

        public int Style
        {
            get => roster.style[slot];
            set => roster.style[slot] = value;
        }

        public string Name
        {
            get => roster.names[slot];
            set => roster.names[slot] = value;
        }
    }
}
