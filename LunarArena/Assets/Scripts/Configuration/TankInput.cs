namespace Lunar.Settings
{
    using UnityEngine;

    internal sealed class TankInput
    {
        private readonly bool[] waitForRelease = new bool[2];

        private bool FireHeld(int slot, KeyCode key)
        {
            bool held = Input.GetKey(key);
            if (!held)
                waitForRelease[slot] = false;
            return held && !waitForRelease[slot];
        }

        public static KeyCode[] Defaults() => new[] {
            KeyCode.W, KeyCode.S, KeyCode.A, KeyCode.D, KeyCode.Space,
            KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.RightControl
        };

        internal static bool ValidBindings(KeyCode[] keys)
        {
            if (keys?.Length != 10) return false;
            for (int i = 0; i < keys.Length; i++)
                if (keys[i] == KeyCode.None || !System.Enum.IsDefined(typeof(KeyCode), keys[i]) ||
                    System.Array.IndexOf(keys, keys[i], 0, i) >= 0)
                    return false;
            return true;
        }

        public static void Bind(KeyCode[] keys, int index, KeyCode key)
        {
            int other = System.Array.IndexOf(keys, key);
            if (other >= 0)
                keys[other] = keys[index];
            keys[index] = key;
        }

        public static int Offset(int slot) => 5 * slot;
        private static int Axis(KeyCode neg, KeyCode pos) => (Input.GetKey(pos) ? 1 : 0) - (Input.GetKey(neg) ? 1 : 0);

        public void Reset(int seats, int round, KeyCode[] keys)
        {
            for (int i = 0; i < seats; i++)
                waitForRelease[i] = round > 0 && Input.GetKey(keys[Offset(i) + 4]);
        }

        public void Read(KeyCode[] keys, int slot, out int move, out int turn, out bool fire)
        {
            int i = Offset(slot);
            move = Axis(keys[i + 1], keys[i]);
            turn = Axis(keys[i + 2], keys[i + 3]);
            fire = FireHeld(slot, keys[i + 4]);
        }
    }
}
