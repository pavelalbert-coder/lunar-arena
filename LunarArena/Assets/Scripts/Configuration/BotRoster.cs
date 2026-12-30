using Lunar.Simulation;
namespace Lunar.Settings
{
    using System;
    using System.IO;

    // Slots follow the bot order even when new human seats move the team down the list.
    internal sealed class BotRoster
    {
        private static readonly string[] Pool = (
            "John Amanda Jack Emily James Grace Mason Ashley Logan Ava " +
            "Noah Sarah Ryan Chloe Owen Mia Dylan Katie Ethan Brooke " +
            "Luke Emma Nathan Madison Blake Amy Henry Olivia Chris Megan " +
            "Cole Hannah Alex Zoey Adam Riley Tyler Leah Jason Amber " +
            "Aaron Nora Kyle Julia Frank April Nick Ella Grant Kate " +
            "Ben Molly Wyatt Alice Oliver Hailey Jake Lily Will Rose " +
            "Eric Dana Connor Paige Sam Claire Matt Beth David Lisa " +
            "Lucas Holly Ian Lucy Mark Jessica Scott Jane Caleb Erin " +
            "Max Avery Dale Morgan Kevin Jade Sean Anna Josh Diana " +
            "Dean Sophie Zack Taylor Paul Ruby Miles Audrey Brett Hazel").Split(' ');

        private readonly string[] assigned = new string[GameRules.MaxTanks];
        private readonly Random random = new Random(Guid.NewGuid().GetHashCode());

        private static bool Taken(string name, string[] list, int count)
        {
            for (int i = 0; i < Math.Min(count, list.Length); i++)
                if (string.Equals(name, list[i]?.Trim(), StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        internal string Get(int slot, string[] humans, int count)
        {
            if (assigned[slot] != null && !Taken(assigned[slot], humans, count)) return assigned[slot];
            int start = random.Next(Pool.Length);
            for (int i = 0; i < Pool.Length; i++)
            {
                string name = Pool[(start+i)%Pool.Length];
                if (!Taken(name, humans, count) && !Taken(name, assigned, assigned.Length))
                    return assigned[slot] = name;
            }
            throw new InvalidOperationException("Bot name pool exhausted");
        }

        internal void Receive(int slot, string name)
        {
            if (Array.IndexOf(Pool, name) < 0 || Taken(name, assigned, slot))
                throw new InvalidDataException("Invalid bot name");
            assigned[slot] = name;
        }
    }
}
