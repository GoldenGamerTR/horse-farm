using System;
using UnityEngine;

namespace HorseFarm.Core
{
    public enum StationType
    {
        None,
        Merchant,
        Market,
        BarnUpgrade,
        RegionGate,
        QuestBoard,
        WaterWell,
        HouseEntrance,
        HouseExit,
        Bed
    }

    public static class GameEvents
    {
        public static event Action<int> OnGoldChanged;
        public static event Action<int, int, int> OnXpOrLevelChanged; // level, xp, nextLevelXp
        public static event Action OnInventoryChanged;
        public static event Action OnHorsesChanged;
        public static event Action OnQuestsChanged;
        public static event Action<string> OnRegionChanged;
        public static event Action<string> OnNotification;
        public static event Action<bool, string, string, float, int, int> OnDangerEventUpdate; // active, eventType, eventName, distance, screams, reqScreams
        public static event Action OnPlayerScream;
        public static event Action<StationType> OnOpenStationMenu;
        public static event Action<HorseData> OnInspectHorse;
        public static event Action<Vector3, string, Color> OnWorldFeedback;

        public static void RaiseGoldChanged(int gold) => OnGoldChanged?.Invoke(gold);
        public static void RaiseXpOrLevelChanged(int level, int xp, int nextXp) => OnXpOrLevelChanged?.Invoke(level, xp, nextXp);
        public static void RaiseInventoryChanged() => OnInventoryChanged?.Invoke();
        public static void RaiseHorsesChanged() => OnHorsesChanged?.Invoke();
        public static void RaiseQuestsChanged() => OnQuestsChanged?.Invoke();
        public static void RaiseRegionChanged(string regionId) => OnRegionChanged?.Invoke(regionId);
        public static void RaiseNotification(string msg) => OnNotification?.Invoke(msg);
        public static void RaiseDangerEventUpdate(bool active, string eventType, string name, float dist, int screams, int reqScreams)
            => OnDangerEventUpdate?.Invoke(active, eventType, name, dist, screams, reqScreams);
        public static void RaisePlayerScream() => OnPlayerScream?.Invoke();
        public static void RaiseOpenStationMenu(StationType type) => OnOpenStationMenu?.Invoke(type);
        public static void RaiseInspectHorse(HorseData horse) => OnInspectHorse?.Invoke(horse);
        public static void RaiseWorldFeedback(Vector3 worldPos, string text, Color color)
            => OnWorldFeedback?.Invoke(worldPos, text, color);
    }
}
