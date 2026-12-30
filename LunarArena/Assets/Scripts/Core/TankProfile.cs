using Lunar.Simulation;
using UnityEngine;

public class TankProfile : ScriptableObject
{
    public int model;
    public Spec settings;

    public void Restore()
    {
        settings = Spec.Default(model);
    }

    public void OnValidate()
    {
        var s = settings;
        if (s == null)
            return;
        s.pattern = Mathf.Clamp(s.pattern, 0, 2);
        s.forward = Mathf.Clamp(s.forward, .1f, 30);
        s.reverse = Mathf.Clamp(s.reverse, .1f, 30);
        s.acceleration = Mathf.Max(.1f, s.acceleration);
        s.braking = Mathf.Max(.1f, s.braking);
        s.turn = Mathf.Max(1, s.turn);
        s.movingTurn = Mathf.Max(.01f, s.movingTurn);
        s.tracks = Mathf.Clamp(s.tracks, 0, 10);
        s.smoke = Mathf.Clamp(s.smoke, 0, 3);
        s.recoil = Mathf.Clamp(s.recoil, 0, 2);
        s.tilt = Mathf.Clamp(s.tilt, 0, 3);
        s.size = Mathf.Clamp(s.size, .72f, 1);
        s.mass = Mathf.Max(.1f, s.mass);
        s.mud = Mathf.Clamp01(s.mud);
        s.grip = Mathf.Max(1, s.grip);
        s.maximum = Mathf.Clamp(s.maximum, 2, 36);
        s.minimum = Mathf.Clamp(s.minimum, 1, s.maximum);
        s.spread = Mathf.Clamp(s.spread, 0, s.minimum - .1f);
        s.chargeTime = Mathf.Max(.1f, s.chargeTime);
        s.reload = Mathf.Max(.05f, s.reload);
        s.shellSpeed = Mathf.Max(1, s.shellSpeed);
        s.hp = Mathf.Max(1, s.hp);
        s.turret = Mathf.Clamp(s.turret, 0, GameRules.ModelCount-1);
        s.trackResistance = Mathf.Clamp01(s.trackResistance);
        s.front = Mathf.Clamp01(s.front);
        s.side = Mathf.Clamp01(s.side);
        s.rear = Mathf.Clamp01(s.rear);
        s.splashArmor = Mathf.Clamp01(s.splashArmor);
        s.pitRadius = Mathf.Clamp(s.pitRadius, .4f, 4);
        s.blast = Mathf.Max(.25f, s.blast);
        s.falloff = Mathf.Max(.1f, s.falloff);
        s.barrelLength = Mathf.Clamp(s.barrelLength, .8f, 1.05f);
        s.trackWidth = Mathf.Clamp(s.trackWidth, .8f, 1.1f);
        s.enginePitch = Mathf.Clamp(s.enginePitch, .3f, 2);
        s.shotPitch = Mathf.Clamp(s.shotPitch, .3f, 2);
        s.power = Mathf.Max(1, s.power);
        s.structureDamage = Mathf.Max(1, s.structureDamage);
    }
}
