using System;
using System.Globalization;
using System.IO;
using GTA;
using GTA.Chrono;
using GTA.Input;
using GTA.Native;
using GTA.UI;
using Keys = System.Windows.Forms.Keys;
using KeyEventArgs = System.Windows.Forms.KeyEventArgs;

namespace RealityEngineV
{
    // Reality Engine V: the world-scale realism layer that the other mods do not cover.
    // Time flow, population by hour, Southern California climate, injuries, wet roads,
    // handheld camera, immersive radar and police that must SEE you speeding.
    // Every system restores the game state when it is switched off or the script stops.
    public sealed class RealityEngine : Script
    {
        private const string IniPath = @"scripts\RealityEngineV.ini";
        private const string LogPath = @"scripts\RealityEngineV.log";
        private const int VanillaMsPerMinute = 2000;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private readonly Random rng = new Random();
        private bool enabled = true, notify = true;

        // ---- config
        private bool timeOn = true; private float timeScale = 4f;
        private bool popOn = true; private float trafficFloor = .15f, pedFloor = .06f;
        private bool weatherOn = true, marineLayer = true, santaAna = true, forecast = true;
        private int weatherStepMs = 14 * 60000, transitionSec = 90;
        private bool bodyOn = true, injuredVision = true, limpBlocksSprint = true;
        private float regenMult = 0f, limpBelow = .45f, bleedBelow = .30f, bleedPerMin = 6f, bleedFloor = .05f;
        private bool wetGripOn = true; private float minWetGrip = .82f;
        private bool camOn = true; private float handShake = .12f, roadShakeMax = .35f;
        private bool hudOn = true; private int hudPeekMs = 7000;
        private bool policeOn = true; private float witnessKmh = 125f, witnessRadius = 60f; private int witnessMs = 1200;
        private Keys toggleKey = Keys.Control | Keys.J, bulletinKey = Keys.J;

        // ---- state
        private int nextSlow, lastSlow, nextRegen, nextStats;
        private float hour, rain, trafficMul = 1f, pedMul = 1f;
        private bool weekend;
        private int lastSetMs = -1; private bool timeExternal;
        private bool weatherInit; private Sky sky = Sky.Clear;
        private int nextStepAt, transitionEndAt, weatherBackoffUntil, weatherHoldUntil, decisionDay = -1;
        private bool marineToday, santaToday, forecastDone, weatherOwned; private float wind; private int lastWindKey = -1;
        private int pedHandle; private Injury injury = Injury.Healthy;
        private bool limpApplied, tcApplied; private int bleedMs; private string limpSet;
        private float wetness; private Vehicle gripVeh; private HandlingData gripData;
        private float baseMax, baseMin, appliedGrip = 1f;
        private int camMode, camLockUntil; private float lastAmp, lastKmh;
        private bool radarShown = true; private int peekUntil, nextRadarCheck;
        private int seenSince = -1, policeCooldownUntil, nextPoliceAt;
        private int statSky, statFog, statSanta, statTickets, statBleed;

        public RealityEngine()
        {
            LoadConfig();
            Tick += OnTick;
            KeyDown += OnKeyDown;
            Aborted += (s, e) => RestoreAll();
            Log("INIT RealityEngineV 1.0 timeScale=" + timeScale.ToString(Inv) + " pop=" + popOn + " weather=" + weatherOn +
                " body=" + bodyOn + " wetGrip=" + wetGripOn + " cam=" + camOn + " hud=" + hudOn + " police=" + policeOn);
        }

        // =================================================================== config
        private void LoadConfig()
        {
            try
            {
                ScriptSettings c = ScriptSettings.Load(IniPath);
                enabled = c.GetValue("General", "Enabled", true);
                notify = c.GetValue("General", "Notifications", true);
                timeOn = c.GetValue("Time", "Enabled", true);
                timeScale = RealityRules.Clamp(F(c, "Time", "SlowerThanVanilla", 4f), 1f, 30f);
                popOn = c.GetValue("Population", "Enabled", true);
                trafficFloor = RealityRules.Clamp(F(c, "Population", "MinTraffic", .15f), 0f, 1f);
                pedFloor = RealityRules.Clamp(F(c, "Population", "MinPedestrians", .06f), 0f, 1f);
                weatherOn = c.GetValue("Weather", "Enabled", true);
                weatherStepMs = RealityRules.Clamp(c.GetValue("Weather", "MinutesBetweenChanges", 14), 3, 120) * 60000;
                transitionSec = RealityRules.Clamp(c.GetValue("Weather", "TransitionSeconds", 90), 10, 600);
                marineLayer = c.GetValue("Weather", "MorningMarineLayer", true);
                santaAna = c.GetValue("Weather", "SantaAnaWinds", true);
                forecast = c.GetValue("Weather", "MorningForecast", true);
                bodyOn = c.GetValue("Body", "Enabled", true);
                regenMult = RealityRules.Clamp(F(c, "Body", "HealthRegenMultiplier", 0f), 0f, 1f);
                limpBelow = RealityRules.Clamp(F(c, "Body", "LimpBelowHealth", .45f), 0f, 1f);
                bleedBelow = RealityRules.Clamp(F(c, "Body", "BleedBelowHealth", .30f), 0f, 1f);
                bleedPerMin = RealityRules.Clamp(F(c, "Body", "BleedHpPerMinute", 6f), 0f, 60f);
                bleedFloor = RealityRules.Clamp(F(c, "Body", "BleedStopsAtHealth", .05f), 0f, 1f);
                limpBlocksSprint = c.GetValue("Body", "NoSprintWhenLimping", true);
                injuredVision = c.GetValue("Body", "InjuredVision", true);
                wetGripOn = c.GetValue("Driving", "WetRoads", true);
                minWetGrip = RealityRules.Clamp(F(c, "Driving", "GripOnSoakedRoad", .82f), .5f, 1f);
                camOn = c.GetValue("Camera", "Enabled", true);
                handShake = RealityRules.Clamp(F(c, "Camera", "HandheldOnFoot", .12f), 0f, 1f);
                roadShakeMax = RealityRules.Clamp(F(c, "Camera", "RoadVibrationMax", .35f), 0f, 1.5f);
                hudOn = c.GetValue("Hud", "ImmersiveRadar", true);
                hudPeekMs = RealityRules.Clamp(c.GetValue("Hud", "PeekSeconds", 7), 1, 60) * 1000;
                policeOn = c.GetValue("Police", "WitnessedSpeeding", true);
                witnessKmh = RealityRules.Clamp(F(c, "Police", "SpeedKmh", 125f), 40f, 400f);
                witnessRadius = RealityRules.Clamp(F(c, "Police", "WitnessRadiusMeters", 60f), 10f, 150f);
                witnessMs = RealityRules.Clamp(c.GetValue("Police", "WitnessMs", 1200), 200, 10000);
                toggleKey = ParseCombo(c.GetValue("Keys", "Toggle", "Control+J"), toggleKey);
                bulletinKey = ParseCombo(c.GetValue("Keys", "Bulletin", "J"), bulletinKey);
            }
            catch (Exception ex) { Log("CONFIG_ERROR " + ex.Message); }
        }

        private static float F(ScriptSettings c, string s, string k, float d)
        {
            return c.GetValue<float>(s, k, d, Inv);
        }

        private static Keys ParseCombo(string text, Keys fallback)
        {
            if (string.IsNullOrEmpty(text)) return fallback;
            Keys r = Keys.None;
            foreach (string raw in text.Split('+'))
            {
                string t = raw.Trim();
                Keys k;
                if (t.Length == 0) continue;
                if (t.Equals("Control", StringComparison.OrdinalIgnoreCase) || t.Equals("Ctrl", StringComparison.OrdinalIgnoreCase)) r |= Keys.Control;
                else if (t.Equals("Shift", StringComparison.OrdinalIgnoreCase)) r |= Keys.Shift;
                else if (t.Equals("Alt", StringComparison.OrdinalIgnoreCase)) r |= Keys.Alt;
                else if (Enum.TryParse(t, true, out k)) r |= k;
                else return fallback;
            }
            return r == Keys.None ? fallback : r;
        }

        // =================================================================== loop
        private void OnTick(object sender, EventArgs e)
        {
            if (!enabled) return;
            Ped p = Game.Player.Character;
            if (p == null || !p.Exists()) return;
            int now = Game.GameTime;
            bool cut = Game.IsCutsceneActive;

            // Density natives only last one frame.
            if (popOn && !cut && !Flag("LS_POPULATION_OVERRIDE"))
            {
                Function.Call(Hash.SET_PED_DENSITY_MULTIPLIER_THIS_FRAME, pedMul);
                Function.Call(Hash.SET_SCENARIO_PED_DENSITY_MULTIPLIER_THIS_FRAME, pedMul, pedMul);
                Function.Call(Hash.SET_VEHICLE_DENSITY_MULTIPLIER_THIS_FRAME, trafficMul);
                Function.Call(Hash.SET_RANDOM_VEHICLE_DENSITY_MULTIPLIER_THIS_FRAME, trafficMul);
            }

            if (limpApplied && limpBlocksSprint && p.IsOnFoot)
            {
                Controls.DisableControlActionThisFrame(ControlType.PlayerControl, ControlAction.Sprint, true);
                Controls.DisableControlActionThisFrame(ControlType.PlayerControl, ControlAction.Jump, true);
            }
            if (hudOn && !cut) Radar(p, now);

            if (now < nextSlow || Game.IsPaused) return;
            int dt = lastSlow == 0 ? 250 : Math.Min(2000, now - lastSlow);
            lastSlow = now;
            nextSlow = now + 250;
            try { Slow(p, now, dt, cut); }
            catch (Exception ex) { Log("TICK_ERROR " + ex.GetType().Name + " " + ex.Message); nextSlow = now + 3000; }
        }

        private void Slow(Ped p, int now, int dt, bool cut)
        {
            GameClockDate d = GameClock.Today;
            hour = GameClock.Hour + GameClock.Minute / 60f;
            weekend = d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday;
            rain = RealityRules.Clamp(World.RainLevel, 0f, 1f);
            trafficMul = RealityRules.TrafficDensity(hour, weekend, trafficFloor);
            pedMul = RealityRules.PedDensity(hour, weekend, rain, pedFloor);

            Vehicle v = p.IsInVehicle() ? p.CurrentVehicle : null;
            bool ground = v != null && v.Exists() && IsGround(v);

            if (timeOn) TimeFlow();
            // Extreme Weather (hurricanes, tornadoes) owns the sky while a storm runs.
            if (weatherOn && Flag("LS_WEATHER_OVERRIDE")) { weatherInit = false; weatherOwned = false; lastWindKey = -1; }
            else if (weatherOn) Weather(now, d, cut);
            if (bodyOn) Body(p, now, dt);
            wetness = RealityRules.Wetness(wetness, rain, dt / 1000f);
            if (wetGripOn) Grip(ground ? v : null);
            if (camOn) Camera(p, v, ground, now, cut);
            if (policeOn) Police(p, v, now);

            if (now >= nextStats)
            {
                if (nextStats != 0) Log("STATS " + Status());
                nextStats = now + 300000;
            }
        }

        // Flags other scripts in the same SHVDN domain set to take over a system for a while.
        private static bool Flag(string key)
        {
            try { object o = AppDomain.CurrentDomain.GetData(key); return o is bool && (bool)o; }
            catch { return false; }
        }

        private static bool IsGround(Vehicle v)
        {
            VehicleClass c = v.ClassType;
            return c != VehicleClass.Boats && c != VehicleClass.Helicopters && c != VehicleClass.Planes && c != VehicleClass.Trains;
        }

        // =================================================================== time
        private void TimeFlow()
        {
            int want = Game.IsMissionActive ? VanillaMsPerMinute : (int)(VanillaMsPerMinute * timeScale);
            int cur = GameClock.MillisecondsPerGameMinute;
            if (cur == want) return;
            // Another mod (Menyoo, a trainer) changed the clock speed: leave it alone.
            if (cur != VanillaMsPerMinute && cur != lastSetMs)
            {
                if (!timeExternal) Log("TIME_EXTERNAL ms=" + cur);
                timeExternal = true;
                return;
            }
            timeExternal = false;
            GameClock.MillisecondsPerGameMinute = want;
            lastSetMs = want;
        }

        // =================================================================== weather
        private void Weather(int now, GameClockDate d, bool cut)
        {
            if (Game.IsMissionActive || cut) { weatherHoldUntil = now + 60000; weatherInit = false; return; }
            if (now < weatherBackoffUntil || now < weatherHoldUntil) return;

            if (!weatherInit)
            {
                Sky s;
                if (!TryFromGta(World.Weather, out s)) { Backoff(now, "unsupported " + World.Weather); return; }
                sky = s; weatherInit = true; weatherOwned = false;
                transitionEndAt = now; nextStepAt = now + weatherStepMs / 2;
            }
            else if (weatherOwned && now > transitionEndAt + 8000)
            {
                GTA.Weather target = ToGta(sky);
                if (World.Weather != target && World.NextWeather != target) { Backoff(now, "changed to " + World.Weather); return; }
            }

            int month = d.Month;
            if (d.DayOfYear != decisionDay)
            {
                decisionDay = d.DayOfYear;
                marineToday = marineLayer && rng.NextDouble() < RealityRules.MarineLayerChance(month);
                santaToday = santaAna && RealityRules.SantaAnaSeason(month) && rng.NextDouble() < .12;
                forecastDone = false;
            }

            bool fogWindow = hour >= 4.5f && hour < 9.5f;
            if (marineToday && fogWindow)
            {
                if (sky != Sky.Foggy && !RealityRules.IsWet(sky))
                {
                    GoTo(Sky.Foggy, 150, now, "~b~Marine layer~s~: coastal fog over Los Santos this morning.");
                    statFog++;
                }
            }
            else if (sky == Sky.Foggy)
            {
                GoTo(rng.NextDouble() < .5 ? Sky.Clouds : Sky.Clear, 240, now, "The fog is lifting over the bay.");
            }
            else if (now >= nextStepAt)
            {
                Sky n = RealityRules.NextSky(sky, month, rng.NextDouble());
                nextStepAt = now + weatherStepMs;
                if (n != sky) GoTo(n, transitionSec, now, WeatherNews(n));
            }

            bool santaNow = santaToday && (sky == Sky.Clear || sky == Sky.ExtraSunny) && hour >= 9f && hour < 21f;
            int windKey = (int)sky * 2 + (santaNow ? 1 : 0);
            if (windKey != lastWindKey)
            {
                if (santaNow)
                {
                    statSanta++;
                    Say("~o~Santa Ana winds~s~: dry air and gusts, extreme fire risk.");
                }
                lastWindKey = windKey;
                wind = RealityRules.WindFor(sky, rng.NextDouble(), santaNow);
                World.WindSpeedOverride = wind;
            }

            if (forecast && !forecastDone && hour >= 7f && hour < 8f)
            {
                forecastDone = true;
                Say("~b~LOS SANTOS WEATHER~s~ " + RealityRules.SkyLabel(sky) + ", wind " + (int)(wind * 3.6f) + " km/h" +
                    (santaToday ? ", ~o~Santa Ana alert~s~" : "") + (marineToday ? ", coastal fog until 9:30" : "") + ".");
            }
        }

        private void GoTo(Sky s, int seconds, int now, string news)
        {
            Function.Call(Hash.SET_WEATHER_TYPE_OVERTIME_PERSIST, WeatherName(s), (float)seconds);
            Log("SKY " + sky + " -> " + s + " in " + seconds + "s hour=" + hour.ToString("0.0", Inv));
            sky = s; weatherOwned = true; statSky++;
            transitionEndAt = now + seconds * 1000;
            nextStepAt = now + weatherStepMs;
            if (news != null) Say(news);
        }

        private void Backoff(int now, string why)
        {
            weatherBackoffUntil = now + 20 * 60000;
            weatherInit = false;
            weatherOwned = false;
            Log("WEATHER_BACKOFF 20min " + why);
        }

        private static string WeatherNews(Sky s)
        {
            switch (s)
            {
                case Sky.Raining: return "~b~Weather~s~: rain is coming, slippery roads.";
                case Sky.ThunderStorm: return "~b~Weather~s~: thunderstorm over the county, be careful on the road.";
                case Sky.Smog: return "~b~Weather~s~: pollution peak, smog over the city.";
                case Sky.Clearing: return "~b~Weather~s~: the rain is stopping, clearing up.";
                default: return null;
            }
        }

        private static string WeatherName(Sky s)
        {
            switch (s)
            {
                case Sky.ExtraSunny: return "EXTRASUNNY";
                case Sky.Clear: return "CLEAR";
                case Sky.Clouds: return "CLOUDS";
                case Sky.Smog: return "SMOG";
                case Sky.Foggy: return "FOGGY";
                case Sky.Overcast: return "OVERCAST";
                case Sky.Raining: return "RAIN";
                case Sky.ThunderStorm: return "THUNDER";
                default: return "CLEARING";
            }
        }

        private static GTA.Weather ToGta(Sky s) { return (GTA.Weather)Enum.Parse(typeof(GTA.Weather), s.ToString()); }

        private static bool TryFromGta(GTA.Weather w, out Sky s) { return Enum.TryParse(w.ToString(), out s); }

        // =================================================================== body
        private void Body(Ped p, int now, int dt)
        {
            if (p.Handle != pedHandle) { ResetBody(); pedHandle = p.Handle; }
            if (now >= nextRegen)
            {
                Function.Call(Hash.SET_PLAYER_HEALTH_RECHARGE_MULTIPLIER, Game.Player, regenMult);
                nextRegen = now + 5000;
            }
            if (p.IsDead) { ResetBody(); injury = Injury.Healthy; return; }

            Injury before = injury;
            injury = RealityRules.InjuryFor(RealityRules.HealthFraction(p.Health, p.MaxHealth), limpBelow, bleedBelow);

            bool wantLimp = injury >= Injury.Limping;
            if (wantLimp && !limpApplied)
            {
                string set = p.Gender == Gender.Female ? "move_f@injured" : "move_m@injured";
                Function.Call(Hash.REQUEST_ANIM_SET, set);
                if (Function.Call<bool>(Hash.HAS_ANIM_SET_LOADED, set))
                {
                    Function.Call(Hash.SET_PED_MOVEMENT_CLIPSET, p, set, 1f);
                    limpApplied = true; limpSet = set;
                }
            }
            else if (!wantLimp && limpApplied) ResetLimp(p);

            if (injury >= Injury.Bleeding && bleedPerMin > 0f)
            {
                if (before < Injury.Bleeding) { statBleed++; Say("~r~Bleeding~s~: find a medkit or call the emergency services."); }
                bleedMs += dt;
                if (bleedPerMin * bleedMs / 60000f >= 1f)
                {
                    int loss = RealityRules.BleedLoss(p.Health, p.MaxHealth, bleedPerMin, bleedMs, bleedFloor);
                    if (loss > 0) p.Health -= loss;
                    bleedMs = 0;
                }
            }
            else bleedMs = 0;

            bool wantTc = injuredVision && injury >= Injury.Bleeding;
            if (wantTc && !tcApplied) { Function.Call(Hash.SET_EXTRA_TCMODIFIER, "rply_saturation_neg"); tcApplied = true; }
            else if (!wantTc && tcApplied) { Function.Call(Hash.CLEAR_EXTRA_TCMODIFIER); tcApplied = false; }
        }

        private void ResetLimp(Ped p)
        {
            if (p != null && p.Exists()) Function.Call(Hash.RESET_PED_MOVEMENT_CLIPSET, p, 1f);
            if (limpSet != null) Function.Call(Hash.REMOVE_ANIM_SET, limpSet);
            limpApplied = false; limpSet = null;
        }

        private void ResetBody()
        {
            if (limpApplied)
            {
                Ped old = pedHandle != 0 ? (Entity.FromHandle(pedHandle) as Ped) : null;
                ResetLimp(old);
            }
            if (tcApplied) { Function.Call(Hash.CLEAR_EXTRA_TCMODIFIER); tcApplied = false; }
            bleedMs = 0;
        }

        // =================================================================== wet roads
        private void Grip(Vehicle v)
        {
            if (gripVeh != null && (v == null || v.Handle != gripVeh.Handle)) RestoreGrip();
            if (v == null) return;
            if (gripVeh == null)
            {
                HandlingData h = v.HandlingData;
                if (h == null || !h.IsValid) return;
                gripVeh = v; gripData = h;
                baseMax = h.TractionCurveMax; baseMin = h.TractionCurveMin; appliedGrip = 1f;
            }
            float g = RealityRules.WetGrip(wetness, minWetGrip);
            if (Math.Abs(g - appliedGrip) < .01f) return;
            gripData.TractionCurveMax = baseMax * g;
            gripData.TractionCurveMin = baseMin * g;
            appliedGrip = g;
        }

        private void RestoreGrip()
        {
            if (gripData != null && gripData.IsValid && appliedGrip != 1f)
            {
                gripData.TractionCurveMax = baseMax;
                gripData.TractionCurveMin = baseMin;
            }
            gripVeh = null; gripData = null; appliedGrip = 1f;
        }

        // =================================================================== camera
        private void Camera(Ped p, Vehicle v, bool ground, int now, bool cut)
        {
            float kmh = v != null && v.Exists() ? v.Speed * 3.6f : 0f;
            // Big deceleration = crash: leave the camera to RealCrashV for 3 s.
            if (lastKmh - kmh > 18f) camLockUntil = now + 3000;
            lastKmh = kmh;
            if (now < camLockUntil) return;

            int mode = 0; float amp = 0f;
            if (!cut && ground) { mode = 2; amp = RealityRules.RoadShake(kmh, roadShakeMax); }
            else if (!cut && v == null && p.IsOnFoot && (int)GameplayCamera.FollowPedCamViewMode != 4)
            {
                mode = 1; amp = handShake * (injury >= Injury.Bleeding ? 2.5f : 1f);
            }
            if (amp < .01f) mode = 0;

            if (mode != camMode) StopShake();
            if (mode == 0) return;
            if (!GameplayCamera.IsShaking)
            {
                GameplayCamera.Shake(mode == 1 ? CameraShake.Hand : CameraShake.RoadVibration, amp);
                camMode = mode; lastAmp = amp;
            }
            else if (camMode == mode && Math.Abs(amp - lastAmp) > .04f)
            {
                GameplayCamera.ShakeAmplitude = amp; lastAmp = amp;
            }
        }

        private void StopShake()
        {
            if (camMode != 0 && GameplayCamera.IsShaking) GameplayCamera.StopShaking(true);
            camMode = 0; lastAmp = 0f;
        }

        // =================================================================== radar
        private void Radar(Ped p, int now)
        {
            if (Controls.IsControlJustPressed(ControlType.PlayerControl, ControlAction.MultiplayerInfo)) peekUntil = now + hudPeekMs;
            bool show = p.IsInVehicle() || Game.Player.Wanted.WantedLevel > 0 || now < peekUntil || p.IsAiming || Game.IsWaypointActive;
            if (show == radarShown && now < nextRadarCheck) return;
            nextRadarCheck = now + 2000;
            // Re-apply when another mod flipped the radar behind our back.
            if (show == radarShown && Function.Call<bool>(Hash.IS_RADAR_HIDDEN) != show) return;
            Function.Call(Hash.DISPLAY_RADAR, show);
            radarShown = show;
        }

        // =================================================================== police
        private void Police(Ped p, Vehicle v, int now)
        {
            if (v == null || !v.Exists() || v.Driver != p || v.ClassType == VehicleClass.Emergency || Game.Player.Wanted.WantedLevel > 0 ||
                Game.IsMissionActive || now < policeCooldownUntil || v.Speed * 3.6f < witnessKmh)
            {
                seenSince = -1; return;
            }
            if (now < nextPoliceAt) return;
            nextPoliceAt = now + 450;
            bool seen = false;
            foreach (Ped c in World.GetNearbyPeds(p, witnessRadius))
            {
                if (c == null || !c.Exists() || c.IsDead || c == p) continue;
                int type = (int)c.PedType;
                if (type != 6 && type != 27) continue;
                if (Function.Call<bool>(Hash.HAS_ENTITY_CLEAR_LOS_TO_ENTITY, c, v, 17)) { seen = true; break; }
            }
            if (!seen) { seenSince = -1; return; }
            if (seenSince < 0) seenSince = now;
            if (!RealityRules.WitnessedLongEnough(seenSince, now, witnessMs)) return;
            int kmh = (int)(v.Speed * 3.6f);
            Game.Player.Wanted.SetWantedLevel(1, false);
            Game.Player.Wanted.ApplyWantedLevelChangeNow(false);
            Say("~r~Speeding~s~ witnessed by a patrol: " + kmh + " km/h.");
            Log("TICKET witnessed " + kmh + "kmh");
            statTickets++;
            policeCooldownUntil = now + 90000;
            seenSince = -1;
        }

        // =================================================================== ui / restore
        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyData == toggleKey)
            {
                enabled = !enabled;
                if (!enabled) RestoreAll();
                else { weatherInit = false; weatherBackoffUntil = 0; lastSlow = 0; }
                Notification.PostTicker("~b~REALITY ENGINE V~s~ " + (enabled ? "~g~ACTIF" : "~r~OFF (original game restored)"), false, false);
                Log(enabled ? "KEY ENABLED" : "KEY DISABLED");
            }
            else if (e.KeyData == bulletinKey)
            {
                Notification.PostTicker("~b~REALITY ENGINE V~s~~n~" + Status(), false, false);
            }
        }

        private string Status()
        {
            return GameClock.Hour.ToString("00") + ":" + GameClock.Minute.ToString("00") + " " + RealityRules.DayPart(hour, weekend) +
                " | " + RealityRules.SkyLabel(sky) + (weatherOwned ? "" : " (jeu)") + ", wind " + (int)(wind * 3.6f) + " km/h" +
                " | traffic " + (int)(trafficMul * 100) + "% pedestrians " + (int)(pedMul * 100) + "%" +
                " | wet road " + (int)(wetness * 100) + "%" +
                " | injury " + injury +
                " | sky=" + statSky + " brume=" + statFog + " santaana=" + statSanta + " pv=" + statTickets + " hemorragies=" + statBleed;
        }

        private void RestoreAll()
        {
            try
            {
                if (GameClock.MillisecondsPerGameMinute == lastSetMs) GameClock.MillisecondsPerGameMinute = VanillaMsPerMinute;
                lastSetMs = -1;
                if (weatherOwned) Function.Call(Hash.CLEAR_WEATHER_TYPE_PERSIST);
                // shortcut: -1 is assumed to give the wind back to the weather; worst case it stays calm until the next weather change.
                if (lastWindKey >= 0) World.WindSpeedOverride = -1f;
                weatherOwned = false; weatherInit = false; wind = 0f; lastWindKey = -1;
                Function.Call(Hash.SET_PLAYER_HEALTH_RECHARGE_MULTIPLIER, Game.Player, 1f);
                ResetBody();
                RestoreGrip();
                StopShake();
                if (!radarShown) { Function.Call(Hash.DISPLAY_RADAR, true); radarShown = true; }
                trafficMul = pedMul = 1f;
            }
            catch (Exception ex) { Log("RESTORE_ERROR " + ex.Message); }
        }

        private void Say(string text)
        {
            if (notify) Notification.PostTicker(text, false, false);
        }

        private static void Log(string line)
        {
            try { File.AppendAllText(LogPath, DateTime.Now.ToString("s", Inv) + " " + line + Environment.NewLine); }
            catch { }
        }
    }
}
