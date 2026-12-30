using UnityEngine;

namespace BridgeStunt
{
    public static class SaveSystem
    {
        public const int TotalLevels = 50;
        private const string KeyLastLevel = "sb_last_level";
        private const string KeyTire = "sb_tire";
        private const string KeyStarsPrefix = "sb_stars_";
        private const string KeyTimePrefix = "sb_time_";

        public static int GetLastLevel()
        {
            return Mathf.Clamp(PlayerPrefs.GetInt(KeyLastLevel, 1), 1, TotalLevels);
        }

        public static void SetLastLevel(int level)
        {
            PlayerPrefs.SetInt(KeyLastLevel, Mathf.Clamp(level, 1, TotalLevels));
            PlayerPrefs.Save();
        }

        public static TireType GetSavedTire()
        {
            return (TireType)Mathf.Clamp(PlayerPrefs.GetInt(KeyTire, (int)TireType.AllTerrain), 0, 3);
        }

        public static void SetSavedTire(TireType tire)
        {
            PlayerPrefs.SetInt(KeyTire, (int)tire);
            PlayerPrefs.Save();
        }

        public static int GetLevelStars(int level)
        {
            return Mathf.Clamp(PlayerPrefs.GetInt(KeyStarsPrefix + level, 0), 0, 3);
        }

        public static float GetLevelBestTime(int level)
        {
            return PlayerPrefs.GetFloat(KeyTimePrefix + level, 0f);
        }

        public static void RecordLevelComplete(int level, int collectedPickups, int totalPickups, float timeSec)
        {
            int earned = 1;
            if (totalPickups > 0 && collectedPickups >= Mathf.CeilToInt(totalPickups * 0.8f)) earned = 3;
            else if (totalPickups > 0 && collectedPickups >= Mathf.CeilToInt(totalPickups * 0.4f)) earned = 2;

            int prevStars = GetLevelStars(level);
            if (earned > prevStars) PlayerPrefs.SetInt(KeyStarsPrefix + level, earned);

            float prevTime = GetLevelBestTime(level);
            if (prevTime <= 0.01f || timeSec < prevTime) PlayerPrefs.SetFloat(KeyTimePrefix + level, timeSec);

            PlayerPrefs.Save();
        }

        public static int GetTotalCampaignStars()
        {
            int sum = 0;
            for (int i = 1; i <= TotalLevels; i++) sum += GetLevelStars(i);
            return sum;
        }
    }
}
