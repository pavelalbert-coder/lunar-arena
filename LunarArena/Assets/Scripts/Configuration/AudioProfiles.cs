namespace Lunar.Settings
{
    internal enum Bus { Master, Motors, Guns, Explosions, Environment, Menu, Music, Tracks, Effects }

    internal static class AudioProfiles
    {
        internal static readonly int[][] Presets =
        {
            new[] {80,55,85,80,40,35,35,45,65},
            new[] {80,62,88,95,58,32,63,55,78},
            new[] {80,76,88,63,32,26,16,71,77},
            new[] {55,42,45,34,32,28,30,31,42}
        };
        internal static readonly int[] Order = {0,6,1,7,2,3,4,8,5};
        internal static readonly string[] NamesCs = {"Vyvážený","Filmový","Taktický","Noční","Vlastní"};
        internal static readonly string[] NamesEn = {"Balanced","Cinematic","Tactical","Night","Custom"};
        internal static readonly string[] Czech = {"Celková hlasitost","Motory","Střelba","Výbuchy","Prostředí","Zvuky menu","Hudba","Pásy a mechanika","Speciální efekty"};
        internal static readonly string[] English = {"Master","Engines","Gunfire","Explosions","Environment","Menu sounds","Music","Tracks and mechanics","Special effects"};
    }
}
