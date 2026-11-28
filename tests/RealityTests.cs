using System;
using RealityEngineV;

internal static class RealityTests
{
    private static int passed, failed;

    private static void Check(bool ok, string name)
    {
        if (ok) passed++;
        else { failed++; Console.WriteLine("FAIL " + name); }
    }

    private static int Main()
    {
        // population
        Check(RealityRules.TrafficDensity(8f, false, .1f) > .95f, "weekday 8h rush hour");
        Check(RealityRules.TrafficDensity(17.5f, false, .1f) > .95f, "weekday 17h30 rush hour");
        Check(RealityRules.TrafficDensity(3f, false, .1f) < .25f, "3h empty roads");
        Check(RealityRules.TrafficDensity(3f, false, .3f) >= .3f, "traffic floor respected");
        Check(RealityRules.TrafficDensity(8f, true, .1f) < RealityRules.TrafficDensity(8f, false, .1f), "weekend morning calmer");
        Check(RealityRules.PedDensity(13f, false, 1f, 0f) < RealityRules.PedDensity(13f, false, 0f, 0f) * .5f, "rain empties sidewalks");
        Check(RealityRules.PedDensity(3f, false, 0f, 0f) < .15f, "nobody out at 3 am");
        Check(Math.Abs(RealityRules.Curve(new float[] { 0, 0f, 10, 1f }, 5f) - .5f) < .001f, "linear interpolation");
        Check(Math.Abs(RealityRules.Curve(new float[] { 0, .2f, 24, .2f }, 24f) - .2f) < .001f, "24h wraps to 0h");
        Check(RealityRules.DayPart(8f, false) == "rush hour", "label rush hour");
        Check(RealityRules.DayPart(3f, false) == "deep night", "label night");
        for (float h = 0f; h < 24f; h += .25f)
        {
            float a = RealityRules.TrafficDensity(h, false, 0f), b = RealityRules.PedDensity(h, true, .3f, 0f);
            if (a < 0f || a > 1f || b < 0f || b > 1f) { Check(false, "density in [0,1] at " + h); break; }
        }

        // climate
        Random r = new Random(7);
        int summerRain = 0, winterRain = 0, fog = 0;
        foreach (Sky start in Enum.GetValues(typeof(Sky)))
        {
            for (int i = 0; i < 4000; i++)
            {
                Sky s7 = RealityRules.NextSky(start, 7, r.NextDouble());
                Sky s1 = RealityRules.NextSky(start, 1, r.NextDouble());
                if (s7 == Sky.Raining && start != Sky.Raining && start != Sky.ThunderStorm) summerRain++;
                if (s1 == Sky.Raining && start != Sky.Raining && start != Sky.ThunderStorm) winterRain++;
                if (s1 == Sky.Foggy && start != Sky.Foggy) fog++;
            }
        }
        Check(winterRain > summerRain * 3, "rain mostly in winter (" + winterRain + " vs " + summerRain + ")");
        Check(fog == 0, "fog only comes from the morning marine layer");
        Check(RealityRules.NextSky(Sky.Clear, 6, 0d) == Sky.ExtraSunny, "roll 0 picks first state");
        Check(RealityRules.NextSky(Sky.Clear, 6, .9999999d) == Sky.Overcast, "roll ~1 picks last state");
        Check(RealityRules.NextSky(Sky.Raining, 1, 1.5d) != Sky.Foggy, "roll clamped");
        Check(RealityRules.MarineLayerChance(6) > RealityRules.MarineLayerChance(12), "June gloom");
        Check(RealityRules.SantaAnaSeason(11) && !RealityRules.SantaAnaSeason(6), "Santa Ana in autumn/winter");
        Check(RealityRules.WindFor(Sky.ExtraSunny, 1d, true) <= 12f, "wind never above GTA clamp");
        Check(RealityRules.WindFor(Sky.ThunderStorm, 0d, false) > RealityRules.WindFor(Sky.ExtraSunny, 1d, false), "storm windier than sun");

        // body
        Check(Math.Abs(RealityRules.HealthFraction(200, 200) - 1f) < .001f, "full health");
        Check(RealityRules.HealthFraction(100, 200) == 0f, "100 hp = dead threshold");
        Check(RealityRules.HealthFraction(50, 200) == 0f, "fraction never negative");
        Check(RealityRules.InjuryFor(.9f, .45f, .3f) == Injury.Healthy, "healthy");
        Check(RealityRules.InjuryFor(.4f, .45f, .3f) == Injury.Limping, "limp");
        Check(RealityRules.InjuryFor(.2f, .45f, .3f) == Injury.Bleeding, "bleed");
        Check(RealityRules.InjuryFor(.05f, .45f, .3f) == Injury.Critical, "critical");
        Check(RealityRules.BleedLoss(150, 200, 6f, 10000, .05f) == 1, "6 hp/min = 1 hp per 10 s");
        Check(RealityRules.BleedLoss(106, 200, 60f, 60000, .05f) == 1, "bleeding stops at floor");
        Check(RealityRules.BleedLoss(104, 200, 60f, 60000, .05f) == 0, "never pushes under floor");
        Check(RealityRules.BleedLoss(150, 200, 0f, 60000, .05f) == 0, "bleed disabled");

        // driving
        float w = 0f;
        for (int i = 0; i < 120; i++) w = RealityRules.Wetness(w, 1f, .25f);
        Check(w > .999f, "soaked after 30 s of heavy rain");
        for (int i = 0; i < 4 * 60 * 2; i++) w = RealityRules.Wetness(w, 0f, .5f);
        Check(w == 0f, "dry 4 min after rain");
        Check(Math.Abs(RealityRules.WetGrip(1f, .82f) - .82f) < .001f, "soaked grip");
        Check(RealityRules.WetGrip(0f, .82f) == 1f, "dry grip");
        Check(RealityRules.WetGrip(1f, .1f) >= .5f, "grip never below 50%");
        Check(RealityRules.RoadShake(20f, .35f) == 0f, "no vibration in town");
        Check(Math.Abs(RealityRules.RoadShake(300f, .35f) - .35f) < .001f, "vibration capped");

        // police
        Check(!RealityRules.WitnessedLongEnough(-1, 5000, 1000), "never seen");
        Check(!RealityRules.WitnessedLongEnough(4500, 5000, 1000), "seen too briefly");
        Check(RealityRules.WitnessedLongEnough(3000, 5000, 1000), "witnessed");

        Console.WriteLine("passed=" + passed + " failed=" + failed);
        return failed == 0 ? 0 : 1;
    }
}
