using System;

namespace RealityEngineV
{
    // Weather kinds handled by the climate model. Names match the GTA weather type names.
    public enum Sky { ExtraSunny, Clear, Clouds, Smog, Foggy, Overcast, Raining, ThunderStorm, Clearing }

    public enum Injury { Healthy, Hurt, Limping, Bleeding, Critical }

    // Pure rules (no GTA types) so they can be unit tested outside the game.
    public static class RealityRules
    {
        public static float Clamp(float v, float lo, float hi) { return v < lo ? lo : (v > hi ? hi : v); }
        public static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }

        // ------------------------------------------------------------------ population
        // Keypoints (hour, multiplier) built from typical Los Angeles traffic counts:
        // two rush hours on weekdays, a late and slow start on weekends, empty streets at 3 am.
        private static readonly float[] WeekdayTraffic = { 0, .32f, 2, .16f, 4, .22f, 5.5f, .55f, 7, .95f, 8, 1f, 9.5f, .78f, 12, .8f, 15, .82f, 17, 1f, 18.5f, 1f, 20, .7f, 22, .5f, 24, .32f };
        private static readonly float[] WeekendTraffic = { 0, .45f, 3, .2f, 6, .25f, 9, .55f, 11, .8f, 14, .9f, 18, .85f, 21, .7f, 24, .45f };
        private static readonly float[] WeekdayPeds = { 0, .25f, 2, .08f, 5, .08f, 6.5f, .35f, 8, .75f, 12, 1f, 14, .9f, 17.5f, 1f, 20, .65f, 22, .4f, 24, .25f };
        private static readonly float[] WeekendPeds = { 0, .4f, 3, .12f, 7, .15f, 10, .7f, 13, 1f, 18, 1f, 21, .75f, 24, .4f };

        public static float Curve(float[] k, float hour)
        {
            hour = ((hour % 24f) + 24f) % 24f;
            for (int i = 2; i < k.Length; i += 2)
            {
                if (hour <= k[i])
                {
                    float t = (hour - k[i - 2]) / (k[i] - k[i - 2]);
                    return k[i - 1] + (k[i + 1] - k[i - 1]) * t;
                }
            }
            return k[k.Length - 1];
        }

        public static float TrafficDensity(float hour, bool weekend, float floor)
        {
            return Clamp(Curve(weekend ? WeekendTraffic : WeekdayTraffic, hour), floor, 1f);
        }

        // People stay indoors when it rains: up to -60 % of pedestrians in a downpour.
        public static float PedDensity(float hour, bool weekend, float rain, float floor)
        {
            float d = Curve(weekend ? WeekendPeds : WeekdayPeds, hour) * (1f - .6f * Clamp(rain, 0f, 1f));
            return Clamp(d, floor, 1f);
        }

        public static string DayPart(float hour, bool weekend)
        {
            if (!weekend && ((hour >= 7f && hour < 9.5f) || (hour >= 16.5f && hour < 19f))) return "rush hour";
            if (hour >= 1.5f && hour < 5f) return "deep night";
            if (hour >= 22f || hour < 1.5f) return "late evening";
            if (hour < 7f) return "early morning";
            return weekend ? "weekend" : "daytime";
        }

        // ------------------------------------------------------------------ climate
        // Rain season of Southern California: November-March wet, May-September almost dry.
        public static float WetSeason(int month)
        {
            switch (month)
            {
                case 11: case 12: case 1: case 2: case 3: return 1f;
                case 4: case 10: return .4f;
                default: return .07f;
            }
        }

        // Next sky state (Markov chain). roll in [0,1). Rain transitions scale with the season.
        public static Sky NextSky(Sky cur, int month, double roll)
        {
            float w = WetSeason(month);
            float[] p = new float[9];
            switch (cur)
            {
                case Sky.ExtraSunny: Set(p, Sky.ExtraSunny, .45f, Sky.Clear, .35f, Sky.Clouds, .12f, Sky.Smog, .08f); break;
                case Sky.Clear: Set(p, Sky.ExtraSunny, .3f, Sky.Clear, .33f, Sky.Clouds, .22f, Sky.Smog, .1f); p[(int)Sky.Overcast] = .05f; break;
                case Sky.Clouds: Set(p, Sky.Clear, .3f, Sky.Clouds, .3f, Sky.Overcast, .25f, Sky.ExtraSunny, .15f); break;
                case Sky.Smog: Set(p, Sky.Smog, .4f, Sky.Clear, .35f, Sky.Clouds, .25f, Sky.Smog, 0f); break;
                case Sky.Foggy: Set(p, Sky.Clouds, .4f, Sky.Clear, .4f, Sky.Foggy, .2f, Sky.Foggy, 0f); break;
                case Sky.Overcast: Set(p, Sky.Overcast, .3f, Sky.Raining, .3f * w, Sky.Clouds, .3f, Sky.Clear, .1f); break;
                case Sky.Raining: Set(p, Sky.Raining, .35f, Sky.ThunderStorm, .15f * w, Sky.Clearing, .5f, Sky.Clearing, 0f); break;
                case Sky.ThunderStorm: Set(p, Sky.Raining, .6f, Sky.ThunderStorm, .2f, Sky.Clearing, .2f, Sky.Clearing, 0f); break;
                default: Set(p, Sky.Clear, .5f, Sky.Clouds, .4f, Sky.Clearing, .1f, Sky.Clearing, 0f); break;
            }
            float sum = 0f;
            for (int i = 0; i < p.Length; i++) sum += p[i];
            if (sum <= 0f) return Sky.Clear;
            double acc = 0, r = Clamp((float)roll, 0f, .999999f) * sum;
            for (int i = 0; i < p.Length; i++)
            {
                acc += p[i];
                if (r < acc) return (Sky)i;
            }
            return cur;
        }

        private static void Set(float[] p, Sky a, float pa, Sky b, float pb, Sky c, float pc, Sky d, float pd)
        {
            p[(int)a] += pa; p[(int)b] += pb; p[(int)c] += pc; p[(int)d] += pd;
        }

        // "June gloom": the marine layer covers the coast at dawn, mostly from May to September.
        public static float MarineLayerChance(int month)
        {
            return (month >= 5 && month <= 9) ? .45f : .15f;
        }

        public static bool IsWet(Sky s) { return s == Sky.Raining || s == Sky.ThunderStorm; }

        // Wind in m/s for each sky, picked inside the range with roll. GTA clamps wind at 12 m/s.
        public static float WindFor(Sky s, double roll, bool santaAna)
        {
            if (santaAna) return 10.5f + 1.5f * (float)roll;
            float lo, hi;
            switch (s)
            {
                case Sky.ExtraSunny: lo = 1f; hi = 3f; break;
                case Sky.Clear: case Sky.Smog: case Sky.Foggy: lo = 1.5f; hi = 4f; break;
                case Sky.Clouds: case Sky.Clearing: lo = 3f; hi = 6f; break;
                case Sky.Overcast: lo = 4f; hi = 7f; break;
                case Sky.Raining: lo = 6f; hi = 9.5f; break;
                default: lo = 9f; hi = 12f; break;
            }
            return lo + (hi - lo) * (float)roll;
        }

        // Santa Ana winds: hot dry offshore wind, October to February, only under a clear sky.
        public static bool SantaAnaSeason(int month) { return month >= 10 || month <= 2; }

        public static string SkyLabel(Sky s)
        {
            switch (s)
            {
                case Sky.ExtraSunny: return "bright sun";
                case Sky.Clear: return "clear sky";
                case Sky.Clouds: return "cloudy";
                case Sky.Smog: return "smog over the city";
                case Sky.Foggy: return "marine fog";
                case Sky.Overcast: return "overcast";
                case Sky.Raining: return "rain";
                case Sky.ThunderStorm: return "thunderstorm";
                default: return "clearing";
            }
        }

        // ------------------------------------------------------------------ body
        // fraction = (health - 100) / (maxHealth - 100): 100 is the death threshold of GTA peds.
        public static float HealthFraction(int health, int maxHealth)
        {
            if (maxHealth <= 100) return health > 0 ? 1f : 0f;
            return Clamp((health - 100f) / (maxHealth - 100f), 0f, 1f);
        }

        public static Injury InjuryFor(float fraction, float limpBelow, float bleedBelow)
        {
            if (fraction <= .12f) return Injury.Critical;
            if (fraction < bleedBelow) return Injury.Bleeding;
            if (fraction < limpBelow) return Injury.Limping;
            if (fraction < .75f) return Injury.Hurt;
            return Injury.Healthy;
        }

        // Health points to remove after elapsedMs of bleeding. Never goes under the floor fraction.
        public static int BleedLoss(int health, int maxHealth, float hpPerMinute, int elapsedMs, float floorFraction)
        {
            if (hpPerMinute <= 0f || elapsedMs <= 0) return 0;
            int floorHp = 100 + (int)Math.Ceiling((maxHealth - 100) * Clamp(floorFraction, 0f, 1f));
            int loss = (int)(hpPerMinute * elapsedMs / 60000f);
            if (health - loss < floorHp) loss = Math.Max(0, health - floorHp);
            return loss;
        }

        // ------------------------------------------------------------------ driving
        // Wetness rises with rain intensity in ~30 s and dries in ~4 min after the rain stops.
        public static float Wetness(float wet, float rain, float dtSec)
        {
            if (rain > .05f) wet += rain * dtSec / 30f;
            else wet -= dtSec / 240f;
            return Clamp(wet, 0f, 1f);
        }

        public static float WetGrip(float wetness, float minGrip)
        {
            return 1f - (1f - Clamp(minGrip, .5f, 1f)) * Clamp(wetness, 0f, 1f);
        }

        // Road vibration amplitude grows with speed, nothing under 35 km/h.
        public static float RoadShake(float kmh, float maxAmp)
        {
            if (kmh < 35f) return 0f;
            return Clamp((kmh - 35f) / 165f, 0f, 1f) * maxAmp;
        }

        // ------------------------------------------------------------------ police
        public static bool WitnessedLongEnough(int seenSinceMs, int nowMs, int needMs)
        {
            return seenSinceMs >= 0 && nowMs - seenSinceMs >= needMs;
        }
    }
}
