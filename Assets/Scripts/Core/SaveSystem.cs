using System;
using System.IO;
using UnityEngine;

namespace ApexRider.Core
{
    [Serializable]
    public sealed class SaveData
    {
        public int credits = 0;
        public int bestScore = 0;
        public float bestDistanceMeters = 0f;
        public int bestCombo = 1;
        public int engineUpgradeLevel = 0;
        public int brakeUpgradeLevel = 0;
        public int handlingUpgradeLevel = 0;
        public int nitroUpgradeLevel = 0;
        public bool twoWayModePreferred = true;
    }

    public static class SaveSystem
    {
        private const string FileName = "apex_rider_save.json";

        private static string SavePath => Path.Combine(Application.persistentDataPath, FileName);

        public static SaveData Load()
        {
            try
            {
                if (File.Exists(SavePath))
                {
                    string json = File.ReadAllText(SavePath);
                    SaveData data = JsonUtility.FromJson<SaveData>(json);
                    if (data != null) return data;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ApexRider] Save load failed, starting fresh: {ex.Message}");
            }

            return new SaveData();
        }

        public static void Save(SaveData data)
        {
            try
            {
                string json = JsonUtility.ToJson(data, prettyPrint: true);
                File.WriteAllText(SavePath, json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ApexRider] Save write failed: {ex.Message}");
            }
        }
    }
}
