using Lunar.Matches;
using Lunar.Graphics;
using Lunar.Simulation;
using UnityEngine;
using static UnityEngine.Mathf;

public partial class LunarArena
{
    private readonly float[] nextPuff = new float[GameRules.MaxTanks];

    private void SetupFX()
    {
        for (int i = 0; i < GameRules.MaxTanks; i++)
        {
            for (int n = 0; n < 4; n++)
            {
                var s = shop.Box("Scorch", transform, Vector3.zero, new Vector3(.225f, .021f, .076f), shop.dark);
                scars[i, n] = s;
                s.gameObject.SetActive(false);
            }
        }
    }

    private readonly int[] damageStage = new int[GameRules.MaxTanks];

    private void DamageFX(int i, Duel.Tank t, Workshop.Rig r)
    {
        float life = (float)t.hp / t.spec.hp;
        if (damageStage[i] != t.hp || scars[i, 0].parent != r.groups[1])
        {
            damageStage[i] = t.hp;
            for (int n = 0; n < 4; n++)
            {
                Transform scar = scars[i, n];
                if (scar.parent != r.groups[1])
                    scar.SetParent(r.groups[1], false);
                bool swift = t.spec.turret == (int)TankModel.Swift;
                scar.localScale = swift ? new Vector3(.105f, .016f, .043f) : new Vector3(.225f, .021f, .076f);
                scar.localPosition = swift
                    ? new Vector3(n%2 == 0 ? -.145f : .145f, .566f, n < 2 ? -.21f : .13f)
                    : new Vector3(n % 2 == 0 ? -.24f : .24f, .926f, n < 2 ? -.21f : .13f);
                scar.localRotation = Quaternion.Euler(0, 20 + n * 46, 0);
                scar.gameObject.SetActive(life <= .75f - .125f * n);
            }
        }

        if (life > .5f || mode != State.Fight || Time.time < nextPuff[i] || t.spec.smoke <= 0)
            return;
        bool critical = life <= .25f;
        nextPuff[i] = Time.time + (critical ? .055f : .16f) / t.spec.smoke;
        var p = r.root.position + Vector3.up * .92f - r.root.forward * .57f;
        Spawn(p, new Vector3(.37f, 1, .46f) + Random.insideUnitSphere * .25f, critical ? shop.dark : shop.ash, .86f, critical ? .39f : .24f);
        if (critical)
            Spawn(p, Random.insideUnitSphere * 2, shop.signal, .32f, .11f);
    }

    private void Wreck(int i, Duel.Tank t)
    {
        var r = shop.rigs[i, t.type];
        r.root.gameObject.SetActive(false);
        for (int j = 0; j < 20; j++)
        {
            var p = Random.insideUnitCircle * .86f;
            Spawn(new Vector3(t.x + p.x, ground.Y(t.x + p.x, t.z + p.y) + .11f, t.z + p.y), Vector3.zero, j % 4 == 0 ? shop.steel : shop.dark, 120, .34f);
        }
    }
}
