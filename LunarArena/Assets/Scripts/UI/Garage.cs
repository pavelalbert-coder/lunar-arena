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

    private string[] Patterns => GameText.StandardStripesDigital.Get(matchOptions.en);

    private string Class(int n) => GameText.ScoutGeneralPurposeHeavy.Get(matchOptions.en)[n];

    private sealed class TankGauge
    {
        internal string Label, ShortLabel;
        internal Color Ink;
        internal readonly string[] Values = new string[GameRules.ModelCount];
        internal readonly float[] Bars = new float[GameRules.ModelCount];
    }

    private TankGauge[] tankGauges;
    private bool gaugesEnglish;
    private GUIStyle cardDescription;

    // The five loaded models share one scale per stat, including when viewed individually.
    private void PrepareGauges()
    {
        bool en = matchOptions.en;
        if (tankGauges != null && gaugesEnglish == en) return;
        var names = GameText.HealthDamageSpeedReload.Get(en);
        var culture = System.Globalization.CultureInfo.GetCultureInfo(en ? "en-US" : "cs-CZ");
        string speedUnit = en ? " units/s" : " jedn./s";

        TankGauge Gauge(string label, System.Func<Spec,float> read, string unit, string shortLabel = null,
            float minimumScale = 0, bool duration = false)
        {
            var gauge = new TankGauge { Label = label, ShortLabel = shortLabel ?? label, Ink = duration ? gold : cyan };
            float maximum = minimumScale;
            foreach (var spec in specs) maximum = Max(maximum, read(spec));
            for (int id = 0; id < specs.Length; id++)
            {
                float value = read(specs[id]);
                gauge.Values[id] = value.ToString("0.####", culture) + unit;
                gauge.Bars[id] = maximum > 0 ? value / maximum : 0;
            }
            return gauge;
        }

        // Forward and reverse speeds use the same world units and the same visual scale.
        float speedScale = 0;
        foreach (var spec in specs) speedScale = Max(speedScale, Max(spec.forward, spec.reverse));
        tankGauges = new[]
        {
            Gauge(names[0], t => t.hp, " HP"),
            Gauge(LocalText("Snížení čelního poškození", "Front damage reduction"), t => t.front * 100, " %",
                LocalText("Čelní pancíř", "Front armour")),
            Gauge(names[1], t => t.power, " HP"),
            Gauge(LocalText("Doba přebíjení ↓", "Reload time ↓"), t => t.reload, " s", names[3] + " ↓", duration: true),
            Gauge(LocalText("Rychlost vpřed", "Forward speed"), t => t.forward, speedUnit, LocalText("Vpřed", "Forward"), speedScale),
            Gauge(LocalText("Rychlost couvání", "Reverse speed"), t => t.reverse, speedUnit, LocalText("Vzad", "Reverse"), speedScale),
            Gauge(LocalText("Otáčení na místě", "Stationary turn rate"), t => t.turn, "°/s", LocalText("Otáčení", "Turn rate"))
        };
        gaugesEnglish = en;
    }

    private void StatsAt(int model, int x, int y, int width, bool compact = false)
    {
        int step = compact ? 39 : 58;
        int line = compact ? 28 : 36;
        int valueWidth = compact ? 130 : 200;
        foreach (var gauge in tankGauges)
        {
            FitLeft(x, y, width-valueWidth-4, compact ? gauge.ShortLabel : gauge.Label, compact ? 16 : 18, dim, line);
            FitText(x+width-valueWidth, y, valueWidth, line, gauge.Values[model], compact ? 16 : 20,
                paper, true, TextAnchor.MiddleRight);
            Bar(x, y+line, width, compact ? 5 : 8, gauge.Bars[model], gauge.Ink);
            y += step;
        }
    }

    private void Garage()
    {
        Page p = page;
        Title(p == Page.Compare ? GameText.CompareTanks.Get(matchOptions.en) : GameText.Hangar.Get(matchOptions.en));
        PrepareGauges();
        string[] desc = GameText.FastFlankingAndEscapesLightArmourBalancedSpeed.Get(matchOptions.en);
        if (p == Page.Compare)
        {
            cardDescription ??= new GUIStyle(GUI.skin.label)
            {
                wordWrap = true, alignment = TextAnchor.MiddleCenter, fontSize = 16,
                padding = new RectOffset(), normal = { textColor = dim }
            };
            for (int i = 0; i < GameRules.ModelCount; i++)
            {
                int x = 56 + i * 300, id = ModelOrder[i];
                Panel(x, 130, 288, 666);
                Text(x, 138, 288, 40, Duel.Names[id].ToUpperInvariant(), 26, gold);
                Text(x, 178, 288, 28, Class(id), 16, cyan);
                VehicleBay(new Rect(x+24, 211, 240, 160), id, compare: true);
                StatsAt(id, x+18, 377, 252, true);
                GUI.Label(new Rect(x+18, 648, 252, 48), desc[id], cardDescription);
                if (widgets.Button(x+18, 701, 252, 55, GameText.View.Get(matchOptions.en)))
                {
                    selected = id;
                    Open(Page.Hangar);
                    return;
                }
            }

            return;
        }

        Panel(56, 130, 843, 666);
        Panel(915, 130, 629, 666);
        VehicleBay(new Rect(78, 159, 799, 490), selected);
        for (int i = 0; i < GameRules.ModelCount; i++)
            if (widgets.Button(78 + i * 161, 679, 155, 68, ProfileModels[i].ToUpperInvariant(), ModelOrder[i] == selected))
                selected = ModelOrder[i];
        Left(943, 146, 312, Class(selected) + "   /   0" + (ModelIndex(selected) + 1), 17, cyan);
        Text(1255, 146, 261, 44, LocalText("1 pole = 2 jedn.", "1 tile = 2 units"), 16, dim, false, TextAnchor.MiddleRight);
        Left(943, 192, 573, Duel.Names[selected].ToUpperInvariant(), 35, gold);
        StatsAt(selected, 943, 252, 573);
        RectFill(943, 669, 573, 1, slate);
        Left(943, 681, 573, LocalText("Využití", "Tactical role"), 18, cyan);
        FitLeft(943, 724, 573, desc[selected], 19, paper);
        if (widgets.Button(1168, 828, 376, 48, GameText.CompareTanks2.Get(matchOptions.en), true))
            Open(Page.Compare);
    }
}
