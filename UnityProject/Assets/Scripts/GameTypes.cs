using UnityEngine;

namespace BridgeStunt
{
    public enum TireType
    {
        Slick = 0,
        OffRoad = 1,
        Snow = 2,
        AllTerrain = 3,
    }

    public enum WeatherType
    {
        ClearDay = 0,
        HeavyRain = 1,
        SnowFog = 2,
        NeonNight = 3,
    }

    public enum SurfaceType
    {
        Asphalt = 0,
        Wood = 1,
        Metal = 2,
        Ice = 3,
        Glass = 4,
    }

    public enum WorldTheme
    {
        SkyBridges = 0,   // 1-10
        Industrial = 1,   // 11-20
        StormRain = 2,    // 21-30
        IcyPeaks = 3,     // 31-40
        LegendGauntlet = 4, // 41-50
    }

    public struct TireSpec
    {
        public TireType type;
        public string shortName;
        public string tag;
        public float baseFwdStiff;
        public float baseSideStiff;
        public float fwdExtVal;
        public float sideExtVal;
        public float rainMult;
        public float snowWeatherMult;
        public float iceSurfaceMult;
        public float woodSurfaceMult;
        public float springRate;
        public float damperRate;
        public float suspensionDist;
        public float maxSpeedMult;
        public float antiRollMult;
        public Color tireTint;
        public Color rimColor;

        public static TireSpec Get(TireType t)
        {
            switch (t)
            {
                case TireType.Slick:
                    return new TireSpec
                    {
                        type = TireType.Slick,
                        shortName = "SLICK",
                        tag = "DRY PRO",
                        baseFwdStiff = 2.25f,
                        baseSideStiff = 2.15f,
                        fwdExtVal = 1.65f,
                        sideExtVal = 1.55f,
                        rainMult = 0.48f,
                        snowWeatherMult = 0.36f,
                        iceSurfaceMult = 0.25f,
                        woodSurfaceMult = 0.96f,
                        springRate = 45000f,
                        damperRate = 4600f,
                        suspensionDist = 0.30f,
                        maxSpeedMult = 1.08f,
                        antiRollMult = 1.18f,
                        tireTint = new Color(0.10f, 0.10f, 0.12f),
                        rimColor = new Color(0.95f, 0.28f, 0.18f),
                    };
                case TireType.OffRoad:
                    return new TireSpec
                    {
                        type = TireType.OffRoad,
                        shortName = "OFFROAD",
                        tag = "MUD/RAIN",
                        baseFwdStiff = 1.82f,
                        baseSideStiff = 1.68f,
                        fwdExtVal = 1.50f,
                        sideExtVal = 1.38f,
                        rainMult = 0.98f, // Ignores the 30% rain penalty
                        snowWeatherMult = 0.72f,
                        iceSurfaceMult = 0.56f,
                        woodSurfaceMult = 1.08f,
                        springRate = 34000f,
                        damperRate = 5100f,
                        suspensionDist = 0.39f,
                        maxSpeedMult = 0.97f,
                        antiRollMult = 0.96f,
                        tireTint = new Color(0.20f, 0.17f, 0.13f),
                        rimColor = new Color(0.98f, 0.74f, 0.18f),
                    };
                case TireType.Snow:
                    return new TireSpec
                    {
                        type = TireType.Snow,
                        shortName = "SNOW",
                        tag = "STUD ICE",
                        baseFwdStiff = 1.72f,
                        baseSideStiff = 1.66f,
                        fwdExtVal = 1.44f,
                        sideExtVal = 1.42f,
                        rainMult = 0.82f,
                        snowWeatherMult = 0.98f,
                        iceSurfaceMult = 0.95f, // Bites through ice
                        woodSurfaceMult = 0.92f,
                        springRate = 38500f,
                        damperRate = 4500f,
                        suspensionDist = 0.35f,
                        maxSpeedMult = 0.98f,
                        antiRollMult = 1.05f,
                        tireTint = new Color(0.20f, 0.27f, 0.34f),
                        rimColor = new Color(0.32f, 0.90f, 1.0f),
                    };
                default:
                    return new TireSpec
                    {
                        type = TireType.AllTerrain,
                        shortName = "STUNT",
                        tag = "BALANCED",
                        baseFwdStiff = 1.85f,
                        baseSideStiff = 1.75f,
                        fwdExtVal = 1.48f,
                        sideExtVal = 1.40f,
                        rainMult = 0.76f,
                        snowWeatherMult = 0.68f,
                        iceSurfaceMult = 0.54f,
                        woodSurfaceMult = 1.02f,
                        springRate = 39500f,
                        damperRate = 4750f,
                        suspensionDist = 0.36f,
                        maxSpeedMult = 1.02f,
                        antiRollMult = 1.08f,
                        tireTint = new Color(0.14f, 0.15f, 0.17f),
                        rimColor = new Color(0.86f, 0.89f, 0.94f),
                    };
            }
        }
    }

    public static class WorldMeta
    {
        public static WorldTheme GetWorldForLevel(int level)
        {
            int idx = Mathf.Clamp((level - 1) / 10, 0, 4);
            return (WorldTheme)idx;
        }

        public static WeatherType GetDefaultWeather(WorldTheme w, int level)
        {
            switch (w)
            {
                case WorldTheme.SkyBridges: return WeatherType.ClearDay;
                case WorldTheme.Industrial: return (level >= 17) ? WeatherType.NeonNight : WeatherType.ClearDay;
                case WorldTheme.StormRain: return WeatherType.HeavyRain;
                case WorldTheme.IcyPeaks: return WeatherType.SnowFog;
                case WorldTheme.LegendGauntlet: return WeatherType.NeonNight;
                default: return WeatherType.ClearDay;
            }
        }

        public static string GetWorldShortName(WorldTheme w)
        {
            switch (w)
            {
                case WorldTheme.SkyBridges: return "W1 SKY";
                case WorldTheme.Industrial: return "W2 IND";
                case WorldTheme.StormRain: return "W3 RAIN";
                case WorldTheme.IcyPeaks: return "W4 ICE";
                case WorldTheme.LegendGauntlet: return "W5 NEON";
                default: return "W1";
            }
        }

        public static string GetWeatherShortName(WeatherType wt)
        {
            switch (wt)
            {
                case WeatherType.ClearDay: return "SUN";
                case WeatherType.HeavyRain: return "RAIN";
                case WeatherType.SnowFog: return "SNOW";
                case WeatherType.NeonNight: return "NEON";
                default: return "SUN";
            }
        }
    }
}
