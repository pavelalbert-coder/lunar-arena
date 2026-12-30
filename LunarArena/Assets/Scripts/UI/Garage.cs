using Lunar.Interface;
using Lunar.Settings;
using Lunar.Simulation;
using static Lunar.Interface.ArenaUi;
using UnityEngine;
using static UnityEngine.Mathf;

public partial class LunarArena
{
    // Display from light to heavy without changing serialized profile and LAN IDs.
    private static readonly int[] ModelOrder = {(int)TankModel.Swift, (int)TankModel.Kestrel,
        (int)TankModel.Orion, (int)TankModel.Bastion, (int)TankModel.Titan, GameRules.RandomModel};
    private static readonly string[] ProfileModels = System.Array.ConvertAll(
        ModelOrder[..GameRules.ModelCount], id => Duel.Names[id]);
    private static int ModelIndex(int id) => System.Array.IndexOf(ModelOrder, id);
    private static readonly float[] StatMaximum = {150, 55, 8.2f, 3.4f};

    private string[] Patterns => GameText.StandardStripesDigital.Get(matchOptions.en);

    private string Class(int n) => GameText.ScoutGeneralPurposeHeavy.Get(matchOptions.en)[n];

    private void StatsAt(int m, float x, float y, float w)
    {
        Spec t = specs[m];
        float[] vals = {t.hp, t.power, t.forward, t.reload};
        string[] names = GameText.HealthDamageSpeedReload.Get(matchOptions.en);
        for (int i = 0; i < 4; i++)
        {
            float yy = y + i * 57;
            Left(x, yy, w - 100, names[i], 18, dim);
            Text(x + w - 120, yy, 120, 44, vals[i].ToString("0.##") + (i == 3 ? " s" : ""), 19, paper, true, TextAnchor.MiddleRight);
            Bar(x, yy + 40, w, 5, vals[i] / StatMaximum[i], cyan);
        }
    }

    private static void Detail(int y, string caption, string value)
    {
        Left(952, y, 410, caption, 18, dim);
        Text(1370, y, 140, 44, value, 20, cyan, true, TextAnchor.MiddleRight);
    }

    private void Garage()
    {
        Page p = page;
        Title(p == Page.Compare ? GameText.CompareTanks.Get(matchOptions.en) : GameText.Hangar.Get(matchOptions.en));
        if (p == Page.Compare)
        {
            for (int i = 0; i < GameRules.ModelCount; i++)
            {
                int x = 56 + i * 300, id = ModelOrder[i];
                Panel(x, 142, 288, 640);
                Text(x, 161, 288, 46, Duel.Names[id].ToUpperInvariant(), 27, gold);
                Text(x, 207, 288, 32, Class(id), 16, cyan);
                VehicleBay(new Rect(x+8, 240, 272, 192), id, compare: true);
                StatsAt(id, x+18, 445, 252);
                if (widgets.Button(x+18, 701, 252, 55, GameText.View.Get(matchOptions.en)))
                {
                    selected = id;
                    Open(Page.Hangar);
                    return;
                }
            }

            return;
        }

        Panel(56, 140, 843, 644);
        Panel(922, 140, 622, 644);
        VehicleBay(new Rect(78, 159, 799, 490), selected);
        for (int i = 0; i < GameRules.ModelCount; i++)
            if (widgets.Button(78 + i * 161, 679, 155, 68, ProfileModels[i].ToUpperInvariant(), ModelOrder[i] == selected))
                selected = ModelOrder[i];
        Left(952, 158, 537, Class(selected) + "   /   0" + (ModelIndex(selected) + 1), 17, cyan);
        Left(952, 211, 539, Duel.Names[selected].ToUpper(), 35, gold);
        StatsAt(selected, 952, 271, 558);
        string[] desc = GameText.FastFlankingAndEscapesLightArmourBalancedSpeed.Get(matchOptions.en);
        Left(952, 507, 560, desc[selected], 18, dim);
        Spec spec = specs[selected];
        bool en = matchOptions.en;
        RectFill(952, 566, 558, 1, slate);
        Detail(583, en ? "Reverse speed" : "Rychlost couvání", spec.reverse.ToString("0.##"));
        Detail(634, en ? "Turn speed" : "Rychlost otáčení", spec.turn.ToString("0") + "°/s");
        Detail(685, en ? "Front damage reduction" : "Odolnost čelního pancíře", spec.front.ToString("0%"));
        if (widgets.Button(1160, 827, 384, 57, GameText.CompareTanks2.Get(matchOptions.en), true))
            Open(Page.Compare);
    }
}
