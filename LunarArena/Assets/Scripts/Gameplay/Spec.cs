namespace Lunar.Simulation
{
    using System;

    [Serializable]
    public class Spec
    {
        public float size = 1, mass = 1, forward = 5.5f, reverse = 4.125f, acceleration = 18, braking = 23, turn = 150, movingTurn = .86f, grip = 14, mud = .5f, suspension = 1;
        public float minimum = 3.2f, maximum = 36, chargeTime = 1.65f, reload = 1.2f, shellSpeed = 24, spread = 1, blast = 2.15f, falloff = 1, recoil = 1, pitRadius = 1.6f;
        public int power = 34, structureDamage = 1, hp = 100;
        public float front = .12f, side = .06f, rear = 0, splashArmor = .05f, trackResistance = .62f;
        public float barrelLength = 1, trackWidth = 1, smoke = 1, tracks = 3, tilt = 1, enginePitch = 1, shotPitch = 1;
        public int turret = 1, pattern = 0;
        public string blue = "147DFF", red = "FF422E", lights = "85EEFF", stripe = "DBE1DF";

        public static Spec Default(int i)
        {
            if (i == (int)TankModel.Swift)
                return new Spec
                {
                    size = 0.88f,
                    mass = 0.6f,
                    forward = 8.2f,
                    reverse = 6.15f,
                    acceleration = 26,
                    turn = 225,
                    movingTurn = 0.9f,
                    reload = 0.35f,
                    power = 18,
                    hp = 66,
                    front = 0.03f,
                    side = 0.01f,
                    trackResistance = 0.35f,
                    enginePitch = 1.42f,
                    shotPitch = 1.32f,
                    turret = 3
                };

            if (i == (int)TankModel.Titan)
                return new Spec
                {
                    size = 1,
                    mass = 1.55f,
                    forward = 3.3f,
                    reverse = 2.48f,
                    acceleration = 11,
                    turn = 90,
                    movingTurn = 0.75f,
                    reload = 3.25f,
                    power = 55,
                    hp = 150,
                    front = 0.25f,
                    side = 0.14f,
                    trackResistance = 0.9f,
                    enginePitch = 0.64f,
                    shotPitch = 0.68f,
                    turret = 4
                };

            if (i == (int)TankModel.Kestrel)
                return new Spec
                {
                    size = .92f,
                    mass = .85f,
                    forward = 6.6f * 1.05f,
                    reverse = 4.95f * 1.05f,
                    acceleration = 21.6f,
                    turn = 180,
                    hp = 80,
                    power = 28,
                    reload = .9f,
                    front = .08f,
                    side = .03f,
                    trackResistance = .5f,
                    turret = 0,
                    enginePitch = 1.2f,
                    shotPitch = 1.15f
                };

            if (i == (int)TankModel.Bastion)
                return new Spec
                {
                    size = 1,
                    mass = 1.2f,
                    forward = 4.4f * 1.05f,
                    reverse = 3.3f * 1.05f,
                    acceleration = 14.4f,
                    turn = 120,
                    hp = 120,
                    power = 39,
                    reload = 1.6f,
                    front = .18f,
                    side = .09f,
                    trackResistance = .8f,
                    turret = 2,
                    enginePitch = .8f,
                    shotPitch = .86f
                };

            return new Spec { size = .96f };
        }
    }
}
