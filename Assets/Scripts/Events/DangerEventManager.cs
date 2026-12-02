using UnityEngine;
using HorseFarm.Core;
using HorseFarm.Player;
using HorseFarm.Horse;
using HorseFarm.World;
using HorseFarm.Audio;

namespace HorseFarm.Events
{
    public class DangerEventManager : MonoBehaviour
    {
        public static DangerEventManager Instance { get; private set; }

        public GameObject wolfPrefab;
        public GameObject thiefPrefab;
        public Vector3 barnTargetPosition = new Vector3(0f, 0f, 15f);

        public bool IsEventActive { get; private set; }
        public WolfController ActiveWolf { get; private set; }
        public ThiefController ActiveThief { get; private set; }
        public DangerEventConfig ActiveConfig { get; private set; }
        public int CurrentScreams { get; private set; }
        public float DistanceToTarget { get; private set; }

        public Vector3 ActiveThreatWorldPosition
        {
            get
            {
                if (ActiveWolf != null) return ActiveWolf.transform.position;
                if (ActiveThief != null) return ActiveThief.transform.position;
                return Vector3.zero;
            }
        }

        private float _nextEventTimer;

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            ScheduleNextEvent(false);
            GameEvents.OnPlayerScream += HandlePlayerScream;
        }

        private void OnDestroy()
        {
            GameEvents.OnPlayerScream -= HandlePlayerScream;
        }

        private void ScheduleNextEvent(bool afterEvent)
        {
            var events = DataManager.Instance?.Events?.events;
            if (events != null && events.Count > 0)
            {
                var cfg = events[0];
                _nextEventTimer = afterEvent
                    ? Random.Range(cfg.intervalMinSec, cfg.intervalMaxSec)
                    : Random.Range(90f, 160f);
            }
            else
            {
                _nextEventTimer = 180f;
            }
        }

        private void Update()
        {
            if (GameInput.IsWolfTestPressed() && !IsEventActive)
            {
                TriggerDangerEvent("wolf");
            }
            else if (GameInput.IsThiefTestPressed() && !IsEventActive)
            {
                TriggerDangerEvent("thief");
            }

            if (!IsEventActive)
            {
                // Wolves attack much more frequently at night! (3x faster countdown at night)
                bool isNight = DayNightCycleManager.Instance != null && DayNightCycleManager.Instance.IsNight;
                float rate = isNight ? 3.0f : 1.0f;
                _nextEventTimer -= Time.deltaTime * rate;

                if (_nextEventTimer <= 0f)
                {
                    // At night: 72% Wolf, 28% Thief; during Thief window (afternoon/dusk): 60% Thief, 40% Wolf; daytime: mostly Wolf/Thief
                    bool thiefWindow = DayNightCycleManager.Instance != null && DayNightCycleManager.Instance.IsThiefWindow;
                    string chosenType;
                    if (isNight)
                        chosenType = Random.value < 0.72f ? "wolf" : "thief";
                    else if (thiefWindow)
                        chosenType = Random.value < 0.60f ? "thief" : "wolf";
                    else
                        chosenType = Random.value < 0.55f ? "wolf" : "thief";

                    TriggerDangerEvent(chosenType);
                }
                return;
            }

            if (ActiveConfig != null && ActiveConfig.type == "thief")
            {
                TickActiveThief();
            }
            else
            {
                TickActiveWolf();
            }
        }

        private void TickActiveWolf()
        {
            if (ActiveWolf == null)
            {
                EndDangerEvent();
                return;
            }

            ActiveWolf.TickWolf(Time.deltaTime);
            Vector3 refPos = ActiveWolf.GetCurrentHuntPoint();
            DistanceToTarget = Vector3.Distance(
                new Vector3(ActiveWolf.transform.position.x, 0f, ActiveWolf.transform.position.z),
                new Vector3(refPos.x, 0f, refPos.z)
            );

            string eventName = DataManager.Instance != null ? DataManager.Instance.Tr(ActiveConfig.nameKey) : "Kurt";
            GameEvents.RaiseDangerEventUpdate(true, "wolf", eventName, DistanceToTarget, CurrentScreams, ActiveConfig.requiredScreams);

            // If wolf has finished assaulting horses (player didn't repel it), or no horses exist and it reached the barn
            bool noHorsesReachedBarn = ActiveWolf.TargetHorse == null && DistanceToTarget <= ActiveConfig.barnReachDistance;
            if (ActiveWolf.HasFinishedAssault || noHorsesReachedBarn)
            {
                HandleWolfFinishedAssault(noHorsesReachedBarn);
            }
        }

        private void TickActiveThief()
        {
            if (ActiveThief == null)
            {
                EndDangerEvent();
                return;
            }

            ActiveThief.TickThief(Time.deltaTime);
            Vector3 refPos = ActiveThief.State == ThiefState.StealingHorse
                ? ActiveThief.EscapePosition
                : (ActiveThief.TargetHorse != null ? ActiveThief.TargetHorse.transform.position : barnTargetPosition);

            DistanceToTarget = Vector3.Distance(
                new Vector3(ActiveThief.transform.position.x, 0f, ActiveThief.transform.position.z),
                new Vector3(refPos.x, 0f, refPos.z)
            );

            string eventName = DataManager.Instance != null ? DataManager.Instance.Tr(ActiveConfig.nameKey) : "At Hırsızı";
            GameEvents.RaiseDangerEventUpdate(true, "thief", eventName, DistanceToTarget, CurrentScreams, ActiveConfig.requiredScreams);

            if (ActiveThief.HasEscapedWithHorse)
            {
                HandleThiefEscaped();
            }
        }

        public void TriggerDangerEvent(string forcedType = null)
        {
            if (IsEventActive) return;

            var events = DataManager.Instance?.Events?.events;
            if (events == null || events.Count == 0) return;

            ActiveConfig = null;
            if (!string.IsNullOrEmpty(forcedType))
            {
                foreach (var e in events)
                {
                    if (e.type == forcedType) { ActiveConfig = e; break; }
                }
            }
            if (ActiveConfig == null)
                ActiveConfig = events[Random.Range(0, events.Count)];

            IsEventActive = true;
            CurrentScreams = 0;

            // Spawn cleanly on flat farm ground (clear of outer hills/mountains at r > 50m)
            float angle = Random.Range(-55f, 55f) * Mathf.Deg2Rad;
            float dist = Random.Range(32f, 43f);
            Vector3 spawnCenter = new Vector3(0f, 0f, 2f);
            Vector3 spawnDir = new Vector3(Mathf.Sin(angle), 0f, -Mathf.Cos(angle)).normalized;
            Vector3 spawnPos = spawnCenter + spawnDir * dist;
            spawnPos.x = Mathf.Clamp(spawnPos.x, -36f, 36f);
            spawnPos.z = Mathf.Clamp(spawnPos.z, -42f, -22f);
            spawnPos.y = 0f;

            if (ActiveConfig.type == "thief")
            {
                SpawnThief(spawnPos);
            }
            else
            {
                SpawnWolf(spawnPos);
            }

            AudioManager.Instance?.SetDangerMusicState(true);
            AudioManager.Instance?.PlayAlarm();
            if (ActiveConfig.type == "wolf")
                AudioManager.Instance?.PlayWolfHowl();
            RegionEnvironmentController.Instance?.SetDangerLighting(true);

            string warning = DataManager.Instance != null ? DataManager.Instance.Tr(ActiveConfig.warningKey) : "Tehlike!";
            GameEvents.RaiseNotification(warning);
            string eventName = DataManager.Instance != null ? DataManager.Instance.Tr(ActiveConfig.nameKey) : "Tehlike";
            GameEvents.RaiseDangerEventUpdate(true, ActiveConfig.type, eventName, DistanceToTarget, CurrentScreams, ActiveConfig.requiredScreams);
        }

        private void SpawnWolf(Vector3 spawnPos)
        {
            spawnPos.y = 0f;
            GameObject wolfObj = wolfPrefab != null
                ? Instantiate(wolfPrefab, spawnPos, Quaternion.identity)
                : GameObject.CreatePrimitive(PrimitiveType.Capsule);
            wolfObj.transform.position = spawnPos;
            wolfObj.name = "DangerWolf_" + ActiveConfig.id;

            HorseController targetHorse = PickNearestHorse(spawnPos);
            ActiveWolf = wolfObj.GetComponent<WolfController>() ?? wolfObj.AddComponent<WolfController>();
            ActiveWolf.Setup(targetHorse, barnTargetPosition, ActiveConfig.moveSpeed, ActiveConfig.trustPenalty, ActiveConfig.panicDurationSec);

            Vector3 refPos = ActiveWolf.GetCurrentHuntPoint();
            DistanceToTarget = Vector3.Distance(spawnPos, refPos);
        }

        private HorseController PickNearestHorse(Vector3 fromPos)
        {
            if (GameManager.Instance == null || GameManager.Instance.SpawnedHorses.Count == 0)
                return null;

            HorseController best = null;
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < GameManager.Instance.SpawnedHorses.Count; i++)
            {
                var h = GameManager.Instance.SpawnedHorses[i];
                if (h == null || h.Data == null) continue;
                Vector3 diff = h.transform.position - fromPos;
                diff.y = 0f;
                float dSq = diff.sqrMagnitude + (h.IsRidden ? 400f : 0f);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = h;
                }
            }
            return best;
        }

        private void SpawnThief(Vector3 spawnPos)
        {
            HorseController targetHorse = PickTargetHorseForThief();
            if (targetHorse == null)
            {
                // Fallback to wolf if no horses are available
                ActiveConfig = DataManager.Instance.Events.events[0];
                SpawnWolf(spawnPos);
                return;
            }

            // Spawn thief south of the open paddock entrance so he approaches through the gate cleanly
            spawnPos.x = Mathf.Clamp(spawnPos.x, -18f, 18f);
            spawnPos.z = Mathf.Clamp(spawnPos.z, -34f, -24f);
            spawnPos.y = 0f;

            GameObject thiefObj = thiefPrefab != null
                ? Instantiate(thiefPrefab, spawnPos, Quaternion.identity)
                : GameObject.CreatePrimitive(PrimitiveType.Capsule);
            thiefObj.transform.position = spawnPos;
            thiefObj.name = "DangerThief";

            ActiveThief = thiefObj.GetComponent<ThiefController>() ?? thiefObj.AddComponent<ThiefController>();
            Vector3 escapePos = new Vector3(spawnPos.x >= 0f ? 14f : -14f, 0f, -40f);
            ActiveThief.Setup(targetHorse, escapePos, ActiveConfig.moveSpeed);
            DistanceToTarget = Vector3.Distance(spawnPos, targetHorse.transform.position);
        }

        private HorseController PickTargetHorseForThief()
        {
            if (GameManager.Instance == null || GameManager.Instance.SpawnedHorses.Count == 0)
                return null;

            HorseController best = null;
            for (int i = 0; i < GameManager.Instance.SpawnedHorses.Count; i++)
            {
                var h = GameManager.Instance.SpawnedHorses[i];
                if (h == null || h.Data == null || h.IsRidden) continue;
                if (best == null || h.Data.rarity > best.Data.rarity)
                    best = h;
            }
            return best;
        }

        private void HandlePlayerScream()
        {
            if (!IsEventActive || PlayerController.Instance == null)
                return;

            Transform threatTr = ActiveWolf != null ? ActiveWolf.transform : (ActiveThief != null ? ActiveThief.transform : null);
            if (threatTr == null) return;

            var pCfg = DataManager.Instance?.Balance?.player ?? new PlayerBalanceConfig();
            Vector3 pPos = PlayerController.Instance.transform.position;
            Vector3 tPos = threatTr.position;
            Vector3 toThreat = tPos - pPos;
            toThreat.y = 0f;

            float dist = toThreat.magnitude;
            float effectiveRange = Mathf.Max(pCfg.screamRange, 18.0f);
            float effectiveAngle = Mathf.Max(pCfg.screamAngleDeg, 85.0f);

            Vector3 pForward = PlayerController.Instance.transform.forward;
            pForward.y = 0f;
            float charAngle = pForward.sqrMagnitude > 0.001f ? Vector3.Angle(pForward.normalized, toThreat.normalized) : 0f;

            float camAngle = 180f;
            if (Camera.main != null)
            {
                Vector3 cForward = Camera.main.transform.forward;
                cForward.y = 0f;
                if (cForward.sqrMagnitude > 0.001f)
                    camAngle = Vector3.Angle(cForward.normalized, toThreat.normalized);
            }

            bool angleOk = (dist <= 7.5f) || (charAngle <= effectiveAngle) || (camAngle <= effectiveAngle);

            if (dist <= effectiveRange && angleOk)
            {
                bool isThief = ActiveThief != null;
                // Thief flees in 1-2 screams (close-range scream < 7m scares him off in 1 scream; medium range takes 2 screams!)
                int screamPower = (isThief && dist <= 7.0f) ? 2 : 1;
                CurrentScreams += screamPower;

                int reqScreams = isThief ? Mathf.Min(ActiveConfig.requiredScreams, 2) : ActiveConfig.requiredScreams;

                if (ActiveWolf != null)
                {
                    ActiveWolf.TriggerFlinch();
                    AudioManager.Instance?.PlayWolfHowl();
                }
                else if (ActiveThief != null)
                {
                    ActiveThief.TriggerFlinch();
                    AudioManager.Instance?.PlayAlarm();
                }

                if (CurrentScreams >= reqScreams)
                {
                    HandleThreatRepelled();
                }
                else
                {
                    string msg = DataManager.Instance.Tr("notify_scream_hit", CurrentScreams, reqScreams);
                    GameEvents.RaiseNotification(msg);
                    string eventName = DataManager.Instance.Tr(ActiveConfig.nameKey);
                    GameEvents.RaiseDangerEventUpdate(true, ActiveConfig.type, eventName, DistanceToTarget, CurrentScreams, reqScreams);
                }
            }
            else
            {
                GameEvents.RaiseNotification(DataManager.Instance.Tr("notify_scream_miss"));
            }
        }

        private void HandleThreatRepelled()
        {
            int xpGain = ActiveConfig.xpReward;
            int goldBonus = Random.Range(ActiveConfig.goldRewardMin, ActiveConfig.goldRewardMax + 1);
            bool isThief = ActiveConfig.type == "thief";

            if (GameManager.Instance != null)
            {
                GameManager.Instance.AddGold(goldBonus);
                GameManager.Instance.AddXp(xpGain);
                GameManager.Instance.ApplyMinorStartleTrustLoss(ActiveConfig.successTrustLoss);
            }

            if (ActiveWolf != null)
            {
                Vector3 away = (ActiveWolf.transform.position - barnTargetPosition).normalized * 60f;
                ActiveWolf.SetFleeing(ActiveWolf.transform.position + away);
            }
            if (ActiveThief != null)
            {
                Vector3 away = (ActiveThief.transform.position - barnTargetPosition).normalized * 60f;
                ActiveThief.SetFleeing(ActiveThief.transform.position + away);
            }

            string key = isThief ? "notify_thief_repelled" : "notify_wolf_repelled";
            GameEvents.RaiseNotification(DataManager.Instance.Tr(key, xpGain, goldBonus));
            EndDangerEvent();
        }

        private void HandleWolfFinishedAssault(bool noHorsesReachedBarn)
        {
            if (noHorsesReachedBarn && GameManager.Instance != null)
            {
                GameManager.Instance.ApplyWolfBarnFailurePenalty(ActiveConfig.trustPenalty, ActiveConfig.panicDurationSec);
            }

            if (ActiveWolf != null)
            {
                Vector3 awayDir = (ActiveWolf.transform.position - barnTargetPosition);
                awayDir.y = 0f;
                if (awayDir.sqrMagnitude < 0.01f) awayDir = Vector3.back;
                ActiveWolf.SetFleeing(ActiveWolf.transform.position + awayDir.normalized * 55f);
            }
            EndDangerEvent();
        }

        private void HandleThiefEscaped()
        {
            HorseController stolenHorse = ActiveThief != null ? ActiveThief.TargetHorse : null;
            if (GameManager.Instance != null)
            {
                GameManager.Instance.ApplyThiefHorseStolen(stolenHorse);
            }

            if (ActiveThief != null)
            {
                Destroy(ActiveThief.gameObject);
            }
            EndDangerEvent();
        }

        private void EndDangerEvent()
        {
            IsEventActive = false;
            ActiveWolf = null;
            ActiveThief = null;
            AudioManager.Instance?.SetDangerMusicState(false);
            RegionEnvironmentController.Instance?.SetDangerLighting(false);
            GameEvents.RaiseDangerEventUpdate(false, string.Empty, string.Empty, 0f, 0, 3);
            ScheduleNextEvent(true);
        }
    }
}
