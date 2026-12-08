using System.Collections.Generic;
using UnityEngine;
using HorseFarm.Core;
using HorseFarm.Player;
using HorseFarm.Horse;
using HorseFarm.World;
using HorseFarm.Economy;
using HorseFarm.Events;
using HorseFarm.Audio;

namespace HorseFarm.UI
{
    public enum ActiveModalMenu
    {
        None,
        Inventory,
        Merchant,
        Market,
        Barn,
        Quests,
        Regions,
        HorseCare
    }

    public class GameHUDAndMenus : MonoBehaviour
    {
        private class FloatingPopup
        {
            public Vector3 worldPos;
            public string text;
            public Color color;
            public float life;
            public float maxLife;
        }

        private ActiveModalMenu _currentMenu = ActiveModalMenu.None;
        private int _merchantTab = 0; // 0 = Malzemeler/Yemler/İlaç, 1 = At Kataloğu
        private HorseData _inspectedHorse;
        private Vector2 _scrollPos;

        private string _toastMessage = string.Empty;
        private float _toastTimer = 0f;

        private bool _dangerActive;
        private string _dangerType = "wolf";
        private string _dangerName = string.Empty;
        private float _dangerDist;
        private int _dangerScreams;
        private int _dangerReqScreams = 3;

        private readonly List<FloatingPopup> _popups = new List<FloatingPopup>();

        private Texture2D _texDarkBg;
        private Texture2D _texHudBorder;
        private Texture2D _texHudCardBg;
        private Texture2D _texPanelBg;
        private Texture2D _texCardBg;
        private Texture2D _texGreen;
        private Texture2D _texBlue;
        private Texture2D _texGold;
        private Texture2D _texRed;
        private Texture2D _texPurple;
        private Texture2D _texAmber;
        private Texture2D _texBarBg;

        private GUIStyle _styleHeader;
        private GUIStyle _styleGoldBig;
        private GUIStyle _styleTitle;
        private GUIStyle _styleBody;
        private GUIStyle _styleSmall;
        private GUIStyle _styleButton;
        private GUIStyle _styleToast;
        private GUIStyle _styleTag;
        private GUIStyle _stylePopup;
        private bool _stylesInitialized;

        private void OnEnable()
        {
            GameEvents.OnNotification += ShowToast;
            GameEvents.OnDangerEventUpdate += OnDangerUpdate;
            GameEvents.OnOpenStationMenu += OnOpenStation;
            GameEvents.OnInspectHorse += OnInspectHorse;
            GameEvents.OnWorldFeedback += OnWorldFeedback;
        }

        private void OnDisable()
        {
            GameEvents.OnNotification -= ShowToast;
            GameEvents.OnDangerEventUpdate -= OnDangerUpdate;
            GameEvents.OnOpenStationMenu -= OnOpenStation;
            GameEvents.OnInspectHorse -= OnInspectHorse;
            GameEvents.OnWorldFeedback -= OnWorldFeedback;
        }

        private void Update()
        {
            if (_toastTimer > 0f)
                _toastTimer -= Time.deltaTime;

            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                _popups[i].life -= Time.deltaTime;
                _popups[i].worldPos += Vector3.up * (0.75f * Time.deltaTime);
                if (_popups[i].life <= 0f)
                    _popups.RemoveAt(i);
            }

            if (GameInput.IsEscapePressed() && _currentMenu != ActiveModalMenu.None)
            {
                SetMenu(ActiveModalMenu.None);
                return;
            }

            if (GameInput.IsInventoryPressed())
                ToggleMenu(ActiveModalMenu.Inventory);
            else if (GameInput.IsQuestsPressed())
                ToggleMenu(ActiveModalMenu.Quests);
            else if (GameInput.IsBarnPressed())
                ToggleMenu(ActiveModalMenu.Barn);
            else if (GameInput.IsRegionsPressed())
                ToggleMenu(ActiveModalMenu.Regions);
        }

        private void ToggleMenu(ActiveModalMenu target)
        {
            AudioManager.Instance?.PlayClick();
            SetMenu(_currentMenu == target ? ActiveModalMenu.None : target);
        }

        private void SetMenu(ActiveModalMenu menu)
        {
            _currentMenu = menu;
            _scrollPos = Vector2.zero;
            if (GameManager.Instance != null)
                GameManager.Instance.IsAnyModalOpen = (_currentMenu != ActiveModalMenu.None);
        }

        private void ShowToast(string msg)
        {
            _toastMessage = msg;
            _toastTimer = 4.2f;
        }

        private void OnWorldFeedback(Vector3 worldPos, string text, Color color)
        {
            _popups.Add(new FloatingPopup
            {
                worldPos = worldPos,
                text = text,
                color = color,
                life = 2.2f,
                maxLife = 2.2f
            });
        }

        private void OnDangerUpdate(bool active, string eventType, string eventName, float dist, int screams, int reqScreams)
        {
            _dangerActive = active;
            _dangerType = eventType;
            _dangerName = eventName;
            _dangerDist = dist;
            _dangerScreams = screams;
            _dangerReqScreams = reqScreams;
        }

        private void OnOpenStation(StationType station)
        {
            AudioManager.Instance?.PlayClick();
            switch (station)
            {
                case StationType.Merchant: SetMenu(ActiveModalMenu.Merchant); break;
                case StationType.Market: SetMenu(ActiveModalMenu.Market); break;
                case StationType.BarnUpgrade: SetMenu(ActiveModalMenu.Barn); break;
                case StationType.RegionGate: SetMenu(ActiveModalMenu.Regions); break;
                case StationType.QuestBoard: SetMenu(ActiveModalMenu.Quests); break;
            }
        }

        private void OnInspectHorse(HorseData horse)
        {
            if (horse == null) return;
            AudioManager.Instance?.PlayClick();
            _inspectedHorse = horse;
            SetMenu(ActiveModalMenu.HorseCare);
        }

        private void InitStyles()
        {
            if (_stylesInitialized) return;
            _stylesInitialized = true;
            HudIconFactory.EnsureCreated();

            _texDarkBg = MakeTex(new Color(0.07f, 0.10f, 0.15f, 0.94f));
            _texHudBorder = MakeTex(new Color(0.94f, 0.76f, 0.28f, 0.95f));
            _texHudCardBg = MakeTex(new Color(0.11f, 0.16f, 0.23f, 0.96f));
            _texPanelBg = MakeTex(new Color(0.10f, 0.14f, 0.20f, 0.97f));
            _texCardBg = MakeTex(new Color(0.16f, 0.22f, 0.29f, 0.96f));
            _texGreen = MakeTex(new Color(0.22f, 0.80f, 0.40f, 1f));
            _texBlue = MakeTex(new Color(0.20f, 0.66f, 0.98f, 1f));
            _texGold = MakeTex(new Color(0.96f, 0.76f, 0.20f, 1f));
            _texRed = MakeTex(new Color(0.90f, 0.22f, 0.22f, 1f));
            _texPurple = MakeTex(new Color(0.68f, 0.26f, 0.88f, 1f));
            _texAmber = MakeTex(new Color(0.92f, 0.45f, 0.12f, 1f));
            _texBarBg = MakeTex(new Color(0.04f, 0.06f, 0.09f, 0.95f));

            _styleHeader = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _styleHeader.normal.textColor = new Color(1.0f, 0.92f, 0.65f);

            _styleGoldBig = new GUIStyle(GUI.skin.label)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _styleGoldBig.normal.textColor = new Color(1.0f, 0.88f, 0.30f);

            _styleTitle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _styleTitle.normal.textColor = Color.white;

            _styleBody = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                wordWrap = true,
                alignment = TextAnchor.MiddleLeft
            };
            _styleBody.normal.textColor = new Color(0.93f, 0.96f, 1.0f);

            _styleSmall = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                wordWrap = true,
                alignment = TextAnchor.MiddleLeft
            };
            _styleSmall.normal.textColor = new Color(0.80f, 0.86f, 0.94f);

            _styleButton = new GUIStyle(GUI.skin.button)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _styleButton.normal.textColor = Color.white;

            _styleToast = new GUIStyle(GUI.skin.box)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            _styleToast.normal.textColor = new Color(1f, 0.96f, 0.78f);
            _styleToast.normal.background = _texDarkBg;

            _styleTag = new GUIStyle(GUI.skin.box)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _styleTag.normal.textColor = Color.white;
            _styleTag.normal.background = _texDarkBg;

            _stylePopup = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
        }

        private Texture2D MakeTex(Color col)
        {
            Texture2D tex = new Texture2D(2, 2);
            Color[] pix = { col, col, col, col };
            tex.SetPixels(pix);
            tex.Apply();
            return tex;
        }

        private void DrawFramedBox(Rect rect, Texture2D bgTex, Texture2D borderTex, float borderThickness = 2f)
        {
            GUI.DrawTexture(rect, borderTex);
            Rect inner = new Rect(rect.x + borderThickness, rect.y + borderThickness,
                rect.width - borderThickness * 2f, rect.height - borderThickness * 2f);
            GUI.DrawTexture(inner, bgTex);
        }

        private void OnGUI()
        {
            if (DataManager.Instance == null || GameManager.Instance == null) return;
            InitStyles();

            DrawWorldSpaceMarkers();
            DrawTopRightPlayerHUD();
            DrawTopLeftActiveQuestsHUD();
            DrawBottomLeftNearbyHorseHUD();
            DrawBottomControlsBar();

            if (PlayerController.Instance != null && PlayerController.Instance.IsSleeping)
            {
                DrawSleepOverlay();
            }

            if (_dangerActive)
            {
                DrawDangerBanner();
            }

            if (_toastTimer > 0f && !string.IsNullOrEmpty(_toastMessage))
            {
                Rect toastRect = new Rect(Screen.width * 0.5f - 280f, _dangerActive ? 80f : 18f, 560f, 44f);
                DrawFramedBox(toastRect, _texDarkBg, _texHudBorder, 2f);
                GUI.Label(toastRect, _toastMessage, _styleToast);
            }

            if (_currentMenu != ActiveModalMenu.None)
            {
                DrawActiveModalWindow();
            }
        }

        // --- World-Space Overhead Markers & Floating Popups ---
        private void DrawWorldSpaceMarkers()
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            float crit = DataManager.Instance.Balance.needs.criticalThreshold;
            var horses = GameManager.Instance.SpawnedHorses;
            for (int i = 0; i < horses.Count; i++)
            {
                var h = horses[i];
                if (h == null || h.Data == null) continue;

                Vector3 worldPos = h.transform.position + Vector3.up * 2.35f;
                Vector3 screenPos = cam.WorldToScreenPoint(worldPos);
                if (screenPos.z <= 0f || screenPos.z > 48f) continue;

                float guiX = screenPos.x;
                float guiY = Screen.height - screenPos.y;

                bool hungry = h.Data.hunger >= crit;
                bool thirsty = h.Data.thirst >= crit;
                bool panic = h.Data.isPanicking;
                bool sick = h.Data.isSick;

                Rect nameRect = new Rect(guiX - 74f, guiY - 24f, 148f, 24f);
                DrawFramedBox(nameRect, _texDarkBg, h.IsRidden || h.IsLed ? _texGreen : _texHudBorder, 1.5f);
                GUI.DrawTexture(new Rect(nameRect.x + 5f, nameRect.y + 4f, 16f, 16f), HudIconFactory.Heart);
                GUI.Label(new Rect(nameRect.x + 22f, nameRect.y, nameRect.width - 24f, nameRect.height),
                    $"{h.Data.name} ({Mathf.RoundToInt(h.Data.trust)})", _styleBody);

                float badgeY = guiY - 50f;
                if (sick)
                {
                    Rect sickRect = new Rect(guiX - 66f, badgeY, 132f, 24f);
                    GUI.DrawTexture(sickRect, _texPurple);
                    GUI.DrawTexture(new Rect(sickRect.x + 4f, sickRect.y + 4f, 16f, 16f), HudIconFactory.Medicine);
                    GUI.Label(new Rect(sickRect.x + 22f, sickRect.y, sickRect.width - 24f, 24f), "HASTA! İlaç Ver", _styleTag);
                    badgeY -= 26f;
                }

                if (panic || hungry || thirsty)
                {
                    string warn = panic
                        ? DataManager.Instance.Tr("horse_state_panic")
                        : (hungry && thirsty ? "AÇ & SUSUZ!" : (hungry ? DataManager.Instance.Tr("horse_need_hungry") : DataManager.Instance.Tr("horse_need_thirsty")));

                    Rect warnRect = new Rect(guiX - 64f, badgeY, 128f, 24f);
                    GUI.DrawTexture(warnRect, _texRed);
                    GUI.DrawTexture(new Rect(warnRect.x + 4f, warnRect.y + 4f, 16f, 16f), HudIconFactory.Warning);
                    GUI.Label(new Rect(warnRect.x + 22f, warnRect.y, warnRect.width - 24f, 24f), warn, _styleTag);
                }
            }

            // Wolf or Thief Overhead Marker
            if (_dangerActive && DangerEventManager.Instance != null)
            {
                Vector3 threatPos = DangerEventManager.Instance.ActiveThreatWorldPosition;
                if (threatPos != Vector3.zero)
                {
                    Vector3 sp = cam.WorldToScreenPoint(threatPos + Vector3.up * 2.1f);
                    if (sp.z > 0f)
                    {
                        Rect wRect = new Rect(sp.x - 95f, Screen.height - sp.y - 28f, 190f, 28f);
                        GUI.DrawTexture(wRect, _dangerType == "thief" ? _texAmber : _texRed);
                        GUI.DrawTexture(new Rect(wRect.x + 6f, wRect.y + 5f, 18f, 18f), HudIconFactory.Warning);
                        GUI.Label(new Rect(wRect.x + 26f, wRect.y, wRect.width - 28f, 28f),
                            $"{_dangerName} ({Mathf.RoundToInt(_dangerDist)}m) [F]", _styleTitle);
                    }
                }
            }

            // Floating Interaction Prompt
            if (_currentMenu == ActiveModalMenu.None && InteractionController.Instance != null && InteractionController.Instance.HasInteractable)
            {
                Vector3 iPos = InteractionController.Instance.HighlightWorldPosition + Vector3.up * 1.95f;
                Vector3 sp = cam.WorldToScreenPoint(iPos);
                if (sp.z > 0f)
                {
                    Rect pRect = new Rect(sp.x - 175f, Screen.height - sp.y - 34f, 350f, 34f);
                    DrawFramedBox(pRect, _texDarkBg, _texGreen, 2f);
                    GUI.Label(pRect, InteractionController.Instance.ActivePromptText, _styleToast);
                }
            }

            // Floating World Feedback Popups (Neigh, Apple, Heart, Heal, Clean)
            for (int i = 0; i < _popups.Count; i++)
            {
                var p = _popups[i];
                Vector3 sp = cam.WorldToScreenPoint(p.worldPos);
                if (sp.z <= 0f) continue;

                float alpha = Mathf.Clamp01(p.life / (p.maxLife * 0.45f));
                Color c = p.color;
                c.a = alpha;
                _stylePopup.normal.textColor = c;

                Rect pr = new Rect(sp.x - 130f, Screen.height - sp.y - 16f, 260f, 30f);
                GUI.Label(pr, p.text, _stylePopup);
            }
        }

        // --- High-Visibility Top-Right Player HUD with Crisp Icons ---
        private void DrawTopRightPlayerHUD()
        {
            var st = GameManager.Instance.State;
            var dm = DataManager.Instance;

            float w = 396f;
            float h = 266f;
            Rect r = new Rect(Screen.width - w - 16f, 16f, w, h);
            DrawFramedBox(r, _texHudCardBg, _texHudBorder, 2.5f);

            float pad = 14f;
            float x = r.x + pad;
            float y = r.y + 12f;
            float innerW = w - pad * 2f;

            // Row 1: Gold (left) & Level + Title (right)
            GUI.DrawTexture(new Rect(x, y, 26f, 26f), HudIconFactory.Coin);
            string goldText = GameManager.Instance.infiniteGoldDemoMode
                ? "∞ Altın"
                : dm.Tr("hud_gold", st.gold);
            GUI.Label(new Rect(x + 32f, y - 1f, 140f, 28f), goldText, _styleGoldBig);

            string title = dm.GetPlayerTitle(st.level);
            string levelText = GameManager.Instance.infiniteLevelDemoMode
                ? $"Sv. ∞ {title}"
                : dm.Tr("hud_level", st.level, title);
            GUI.DrawTexture(new Rect(x + 174f, y + 1f, 24f, 24f), HudIconFactory.Star);
            GUI.Label(new Rect(x + 202f, y, 170f, 26f), levelText, _styleTitle);

            y += 32f;

            // Row 2: XP Progress Bar
            if (GameManager.Instance.infiniteLevelDemoMode)
            {
                DrawProgressBar(new Rect(x, y, innerW, 20f), 1f, _texBlue, "XP: ∞ (Tüm Bölgeler & Irklar Açık)");
            }
            else
            {
                int reqXp = EconomySystem.GetRequiredXpForLevel(st.level);
                DrawProgressBar(new Rect(x, y, innerW, 20f), st.xp / (float)reqXp, _texBlue, dm.Tr("hud_xp", st.xp, reqXp));
            }

            y += 26f;

            // Row 2B: Player Personal Hunger & Thirst Bars (highlights when sprinting!)
            bool sprintDrain = PlayerController.Instance != null && PlayerController.Instance.IsRunning && !PlayerController.Instance.IsMounted;
            string sprintTag = sprintDrain ? " ⚡Koşuyor!" : " ([H] Ye)";
            string sprintWaterTag = sprintDrain ? " ⚡Hızlı Artıyor!" : " (Kuyudan İç)";

            GUI.DrawTexture(new Rect(x, y, 20f, 20f), HudIconFactory.Apple);
            DrawProgressBar(new Rect(x + 26f, y, innerW - 26f, 20f), st.playerHunger / 100f,
                st.playerHunger >= 75f ? _texRed : _texGold,
                $"Karakter Açlık: {Mathf.RoundToInt(st.playerHunger)} / 100{sprintTag}");

            y += 24f;

            GUI.DrawTexture(new Rect(x, y, 20f, 20f), HudIconFactory.Water);
            DrawProgressBar(new Rect(x + 26f, y, innerW - 26f, 20f), st.playerThirst / 100f,
                st.playerThirst >= 75f ? _texRed : _texBlue,
                $"Karakter Susuzluk: {Mathf.RoundToInt(st.playerThirst)} / 100{sprintWaterTag}");

            y += 28f;

            // Row 3: Clock + Day/Night Icon (left) & Horse Capacity (right)
            bool isNight = DayNightCycleManager.Instance != null && DayNightCycleManager.Instance.IsNight;
            string clockStr = DayNightCycleManager.Instance != null
                ? $"{DayNightCycleManager.Instance.GetFormattedTime()} {dm.Tr(DayNightCycleManager.Instance.GetPeriodKey())}"
                : "09:00 Gündüz";

            GUI.DrawTexture(new Rect(x, y, 22f, 22f), isNight ? HudIconFactory.Moon : HudIconFactory.Sun);
            GUI.Label(new Rect(x + 28f, y, 165f, 22f), clockStr, _styleTitle);

            GUI.DrawTexture(new Rect(x + 200f, y, 22f, 22f), HudIconFactory.Horse);
            GUI.Label(new Rect(x + 228f, y, 136f, 22f), dm.Tr("hud_capacity", st.horses.Count, st.horseCapacity), _styleTitle);

            y += 26f;

            // Row 4: Current Region + Apple/Medicine Quick Count
            var reg = dm.GetRegion(st.currentRegionId);
            string regName = (PlayerController.Instance != null && PlayerController.Instance.IsInsideHouse)
                ? "Çiftlik Evi (İçeri)"
                : (reg != null ? dm.Tr(reg.nameKey) : st.currentRegionId);
            GUI.DrawTexture(new Rect(x, y, 20f, 20f), HudIconFactory.Region);
            GUI.Label(new Rect(x + 26f, y, 175f, 22f), regName, _styleBody);

            int appleCount = InventorySystem.GetItemCount(st, "item_apple");
            int medCount = InventorySystem.GetItemCount(st, "item_medicine");
            GUI.DrawTexture(new Rect(x + 202f, y, 20f, 20f), HudIconFactory.Apple);
            GUI.Label(new Rect(x + 226f, y, 52f, 22f), $"x{appleCount}", _styleTitle);
            GUI.DrawTexture(new Rect(x + 282f, y, 20f, 20f), HudIconFactory.Medicine);
            GUI.Label(new Rect(x + 306f, y, 56f, 22f), $"x{medCount}", _styleTitle);

            y += 30f;

            // Row 5: 4 Icon Buttons (Inventory, Quests, Barn, Regions)
            float btnW = (innerW - 18f) / 4f;
            float btnH = 44f;

            if (DrawIconButton(new Rect(x, y, btnW, btnH), HudIconFactory.Bag, "Çanta [I]"))
                ToggleMenu(ActiveModalMenu.Inventory);
            if (DrawIconButton(new Rect(x + (btnW + 6f) * 1f, y, btnW, btnH), HudIconFactory.Quest, "Görev [J]"))
                ToggleMenu(ActiveModalMenu.Quests);
            if (DrawIconButton(new Rect(x + (btnW + 6f) * 2f, y, btnW, btnH), HudIconFactory.Barn, "Ahır [B]"))
                ToggleMenu(ActiveModalMenu.Barn);
            if (DrawIconButton(new Rect(x + (btnW + 6f) * 3f, y, btnW, btnH), HudIconFactory.Region, "Bölge [M]"))
                ToggleMenu(ActiveModalMenu.Regions);
        }

        private bool DrawIconButton(Rect rect, Texture2D icon, string label)
        {
            bool clicked = GUI.Button(rect, "", _styleButton);
            if (icon != null)
                GUI.DrawTexture(new Rect(rect.x + rect.width * 0.5f - 10f, rect.y + 4f, 20f, 20f), icon);
            GUI.Label(new Rect(rect.x + 2f, rect.y + 24f, rect.width - 4f, 18f), label, _styleSmall);
            return clicked;
        }

        // --- Top-Left HUD: Active Quests Card with Icon ---
        private void DrawTopLeftActiveQuestsHUD()
        {
            var st = GameManager.Instance.State;
            var dm = DataManager.Instance;
            int maxQ = dm.Balance.xp.maxActiveQuests;

            float w = 325f;
            float h = 50f + Mathf.Max(1, st.activeQuests.Count) * 54f;
            Rect r = new Rect(16f, 16f, w, h);
            DrawFramedBox(r, _texHudCardBg, _texHudBorder, 2f);

            GUILayout.BeginArea(new Rect(r.x + 12f, r.y + 10f, r.width - 24f, r.height - 16f));
            GUILayout.BeginHorizontal();
            GUILayout.Box(HudIconFactory.Quest, GUIStyle.none, GUILayout.Width(22f), GUILayout.Height(22f));
            GUILayout.Space(6f);
            GUILayout.Label(dm.Tr("hud_quests_header", st.activeQuests.Count, maxQ), _styleHeader);
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);

            for (int i = 0; i < st.activeQuests.Count; i++)
            {
                var q = dm.GetQuest(st.activeQuests[i]);
                if (q == null) continue;
                int prog = st.GetQuestProgress(q.id);
                GUILayout.Label($"• {dm.Tr(q.titleKey)} (+{q.goldReward} Altın)", _styleBody);
                Rect barR = GUILayoutUtility.GetRect(r.width - 24f, 17f);
                DrawProgressBar(barR, Mathf.Clamp01(prog / (float)q.targetValue), _texGold, $"{dm.Tr(q.descKey)} ({prog}/{q.targetValue})");
                GUILayout.Space(4f);
            }
            GUILayout.EndArea();
        }

        // --- Bottom-Left HUD: Nearby / Ridden Horse Panel with Icons & Quick Controls ---
        private void DrawBottomLeftNearbyHorseHUD()
        {
            HorseController nearest = InteractionController.Instance != null ? InteractionController.Instance.NearestHorse : null;
            if (PlayerController.Instance != null && PlayerController.Instance.IsMounted)
                nearest = PlayerController.Instance.MountedHorse;
            if (nearest == null && GameManager.Instance.SpawnedHorses.Count > 0)
                nearest = GameManager.Instance.SpawnedHorses[0];

            if (nearest == null || nearest.Data == null) return;

            var h = nearest.Data;
            var dm = DataManager.Instance;
            var breed = dm.GetBreed(h.breedId);
            string breedName = breed != null ? dm.Tr(breed.nameKey) : h.breedId;
            string rarityName = dm.Tr(dm.GetRaritySetting(h.rarity).nameKey);
            string stateName = dm.Tr(nearest.GetStateDisplayKey());

            float w = 395f;
            float height = 228f;
            Rect r = new Rect(16f, Screen.height - height - 38f, w, height);
            DrawFramedBox(r, _texHudCardBg, h.isSick ? _texPurple : _texHudBorder, 2f);

            GUILayout.BeginArea(new Rect(r.x + 12f, r.y + 10f, r.width - 24f, r.height - 16f));

            GUILayout.BeginHorizontal();
            GUILayout.Box(HudIconFactory.Horse, GUIStyle.none, GUILayout.Width(24f), GUILayout.Height(24f));
            GUILayout.Space(6f);
            string sickTag = h.isSick ? " [HASTA!]" : "";
            GUILayout.Label($"{h.name} — {breedName} ({rarityName}){sickTag}", _styleTitle);
            GUILayout.EndHorizontal();

            GUILayout.Label($"Durum: {stateName} | Hız: {h.genes.speed} | Dayanıklılık: {h.genes.stamina}", _styleSmall);
            GUILayout.Space(4f);

            float crit = dm.Balance.needs.criticalThreshold;

            DrawIconBarRow(HudIconFactory.Feed, h.hunger / 100f, h.hunger >= crit ? _texRed : _texGold,
                $"{dm.Tr("horse_hunger")}: {Mathf.RoundToInt(h.hunger)}/100");
            GUILayout.Space(4f);

            DrawIconBarRow(HudIconFactory.Water, h.thirst / 100f, h.thirst >= crit ? _texRed : _texBlue,
                $"{dm.Tr("horse_thirst")}: {Mathf.RoundToInt(h.thirst)}/100");
            GUILayout.Space(4f);

            DrawIconBarRow(HudIconFactory.Heart, h.trust / 100f, _texGreen,
                $"{dm.Tr("horse_trust")}: {Mathf.RoundToInt(h.trust)}/100");

            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Besle", _styleButton, GUILayout.Height(28f)))
                GameManager.Instance.FeedHorse(h);
            if (GUILayout.Button("Su Ver", _styleButton, GUILayout.Height(28f)))
                GameManager.Instance.WaterHorse(h);
            if (GUILayout.Button("Tımarla", _styleButton, GUILayout.Height(28f)))
                GameManager.Instance.GroomHorse(h);
            if (h.isSick && GUILayout.Button("İyileştir", _styleButton, GUILayout.Height(28f)))
                GameManager.Instance.HealHorse(h);
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            bool isLeadingThis = PlayerController.Instance != null && PlayerController.Instance.LedHorse == nearest;
            if (GUILayout.Button(isLeadingThis ? dm.Tr("btn_stop_lead") : dm.Tr("btn_lead"), _styleButton, GUILayout.Height(26f)))
                PlayerController.Instance?.ToggleLeadHorse(nearest);

            bool isMountedThis = PlayerController.Instance != null && PlayerController.Instance.MountedHorse == nearest;
            if (GUILayout.Button(isMountedThis ? dm.Tr("btn_dismount") : dm.Tr("btn_mount"), _styleButton, GUILayout.Height(26f)))
            {
                if (isMountedThis) PlayerController.Instance?.DismountHorse();
                else PlayerController.Instance?.MountHorse(nearest);
            }
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        private void DrawIconBarRow(Texture2D icon, float value, Texture2D fillTex, string label)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Box(icon, GUIStyle.none, GUILayout.Width(20f), GUILayout.Height(20f));
            GUILayout.Space(6f);
            Rect barRect = GUILayoutUtility.GetRect(330f, 20f);
            DrawProgressBar(barRect, value, fillTex, label);
            GUILayout.EndHorizontal();
        }

        private void DrawSleepOverlay()
        {
            Color prev = GUI.color;
            GUI.color = new Color(0.02f, 0.04f, 0.10f, 0.52f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = prev;

            string clockStr = DayNightCycleManager.Instance != null
                ? $"{DayNightCycleManager.Instance.GetFormattedTime()} ({DataManager.Instance.Tr(DayNightCycleManager.Instance.GetPeriodKey())})"
                : "Gece";

            Rect box = new Rect(Screen.width * 0.5f - 240f, Screen.height * 0.5f - 65f, 480f, 120f);
            DrawFramedBox(box, _texHudCardBg, _texHudBorder, 2.5f);
            GUI.Label(new Rect(box.x + 16f, box.y + 14f, box.width - 32f, 34f),
                $"💤 Yatağında Uyuyorsun...  Saat: {clockStr}", _styleToast);
            GUI.Label(new Rect(box.x + 16f, box.y + 52f, box.width - 32f, 26f),
                "Gece kurt veya hırsız saldırırsa uykundan uyanırsın!", _stylePopup);
            GUI.Label(new Rect(box.x + 16f, box.y + 84f, box.width - 32f, 24f),
                "[E] veya [ESC] tuşuna basarak uyanabilirsin", _styleSmall);
        }

        private void DrawDangerBanner()
        {
            Rect r = new Rect(Screen.width * 0.5f - 330f, 16f, 660f, 54f);
            GUI.DrawTexture(r, _dangerType == "thief" ? _texAmber : _texRed);
            GUI.DrawTexture(new Rect(r.x + 12f, r.y + 11f, 32f, 32f), HudIconFactory.Warning);
            string key = _dangerType == "thief" ? "danger_thief_banner" : "danger_alert_banner";
            string txt = DataManager.Instance.Tr(key, _dangerName, Mathf.RoundToInt(_dangerDist), _dangerScreams, _dangerReqScreams);
            GUI.Label(new Rect(r.x + 48f, r.y + 4f, r.width - 56f, 46f), txt, _styleToast);

            if (PlayerController.Instance != null && PlayerController.Instance.IsInsideHouse)
            {
                Rect sub = new Rect(Screen.width * 0.5f - 250f, 76f, 500f, 34f);
                DrawFramedBox(sub, _texRed, _texHudBorder, 2f);
                GUI.Label(sub, "🚪 ÇİFTLİKTE SALDIRI VAR! Kapıyı [E] ile açıp hemen dışarı çık!", _styleToast);
            }
        }

        private void DrawBottomControlsBar()
        {
            Rect r = new Rect(16f, Screen.height - 28f, Screen.width - 32f, 22f);
            GUI.DrawTexture(r, _texDarkBg);
            string screamCd = PlayerController.Instance != null && PlayerController.Instance.ScreamCooldownRemaining > 0f
                ? $" (Bağırma Bekleme: {PlayerController.Instance.ScreamCooldownRemaining:0.0}sn)"
                : "";
            GUI.Label(new Rect(r.x + 10f, r.y + 2f, r.width - 20f, 18f),
                DataManager.Instance.Tr("hud_controls_hint") + screamCd, _styleSmall);
        }

        // --- Modal Menus ---
        private void DrawActiveModalWindow()
        {
            float w = 740f;
            float h = 530f;
            Rect winRect = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            DrawFramedBox(winRect, _texPanelBg, _texHudBorder, 2.5f);

            GUILayout.BeginArea(new Rect(winRect.x + 18f, winRect.y + 16f, winRect.width - 36f, winRect.height - 32f));

            switch (_currentMenu)
            {
                case ActiveModalMenu.Inventory: DrawInventoryModal(); break;
                case ActiveModalMenu.Merchant: DrawMerchantModal(); break;
                case ActiveModalMenu.Market: DrawMarketModal(); break;
                case ActiveModalMenu.Barn: DrawBarnModal(); break;
                case ActiveModalMenu.Quests: DrawQuestsModal(); break;
                case ActiveModalMenu.Regions: DrawRegionsModal(); break;
                case ActiveModalMenu.HorseCare: DrawHorseCareModal(); break;
            }

            GUILayout.FlexibleSpace();
            if (GUILayout.Button(DataManager.Instance.Tr("btn_close"), _styleButton, GUILayout.Height(34f)))
            {
                AudioManager.Instance?.PlayClick();
                SetMenu(ActiveModalMenu.None);
            }

            GUILayout.EndArea();
        }

        private void DrawInventoryModal()
        {
            var st = GameManager.Instance.State;
            var dm = DataManager.Instance;
            int used = InventorySystem.GetUsedSlots(st);

            GUILayout.Label(dm.Tr("menu_inventory_title", used, st.inventory.slots), _styleHeader);
            GUILayout.Space(8f);

            bool playerFull = st.playerHunger <= 0.5f;
            _scrollPos = GUILayout.BeginScrollView(_scrollPos, GUILayout.Height(400f));
            for (int i = 0; i < st.inventory.items.Count; i++)
            {
                var stack = st.inventory.items[i];
                var cfg = dm.GetItem(stack.itemId);
                string iName = cfg != null ? dm.Tr(cfg.nameKey) : stack.itemId;
                string iDesc = cfg != null ? dm.Tr(cfg.descKey) : "";
                bool edibleByPlayer = cfg != null && (cfg.category == "player_food" || cfg.id == "item_apple");

                GUILayout.BeginVertical(_styleTag);
                GUILayout.BeginHorizontal();
                GUILayout.Box(GetIconForItem(cfg), GUIStyle.none, GUILayout.Width(26f), GUILayout.Height(26f));
                GUILayout.Space(8f);
                GUILayout.BeginVertical();
                GUILayout.Label($"{iName}  x{stack.count} / {dm.Balance.inventory.maxStackSize}", _styleTitle);
                GUILayout.Label(iDesc, _styleSmall);
                GUILayout.EndVertical();
                GUILayout.FlexibleSpace();
                if (edibleByPlayer)
                {
                    GUI.enabled = !playerFull;
                    if (GUILayout.Button(playerFull ? "Tok ✓" : "Ye", _styleButton, GUILayout.Width(90f), GUILayout.Height(28f)))
                    {
                        GameManager.Instance.EatPlayerFood(stack.itemId);
                        break;
                    }
                    GUI.enabled = true;
                }
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
                GUILayout.Space(4f);
            }
            GUILayout.EndScrollView();
        }

        private Texture2D GetIconForItem(ItemConfig cfg)
        {
            if (cfg == null) return HudIconFactory.Bag;
            if (cfg.category == "player_food") return HudIconFactory.Apple;
            if (cfg.id == "item_apple" || cfg.id == "item_fruits") return HudIconFactory.Apple;
            if (cfg.category == "water") return HudIconFactory.Water;
            if (cfg.category == "groom") return HudIconFactory.Heart;
            if (cfg.category == "medicine") return HudIconFactory.Medicine;
            return HudIconFactory.Feed;
        }

        private void DrawMerchantModal()
        {
            var st = GameManager.Instance.State;
            var dm = DataManager.Instance;

            GUILayout.Label(dm.Tr("menu_merchant_title"), _styleHeader);
            GUILayout.Space(6f);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(dm.Tr("menu_merchant_items_tab"), _styleButton, GUILayout.Height(32f)))
                _merchantTab = 0;
            if (GUILayout.Button(dm.Tr("menu_merchant_player_food_tab"), _styleButton, GUILayout.Height(32f)))
                _merchantTab = 1;
            if (GUILayout.Button(dm.Tr("menu_merchant_horses_tab"), _styleButton, GUILayout.Height(32f)))
                _merchantTab = 2;
            GUILayout.EndHorizontal();
            GUILayout.Space(8f);

            _scrollPos = GUILayout.BeginScrollView(_scrollPos, GUILayout.Height(365f));

            if (_merchantTab == 0 || _merchantTab == 1)
            {
                bool showPlayerFoodOnly = (_merchantTab == 1);
                foreach (var item in dm.Items.items)
                {
                    bool isPlayerFood = item.category == "player_food";
                    if (showPlayerFoodOnly != isPlayerFood) continue;

                    bool regionUnlocked = GameManager.Instance.infiniteLevelDemoMode
                        || string.IsNullOrEmpty(item.requiredRegionId)
                        || st.unlockedRegions.Contains(item.requiredRegionId)
                        || st.currentRegionId == "region_legend_summit";

                    int owned = InventorySystem.GetItemCount(st, item.id);
                    GUILayout.BeginVertical(_styleTag);
                    GUILayout.BeginHorizontal();
                    GUILayout.Box(GetIconForItem(item), GUIStyle.none, GUILayout.Width(28f), GUILayout.Height(28f));
                    GUILayout.Space(8f);
                    GUILayout.BeginVertical();
                    GUILayout.Label($"{dm.Tr(item.nameKey)}  (Çantada: {owned})", _styleTitle);
                    GUILayout.Label(dm.Tr(item.descKey), _styleSmall);
                    GUILayout.EndVertical();
                    GUILayout.FlexibleSpace();

                    if (regionUnlocked)
                    {
                        if (GUILayout.Button(dm.Tr("btn_buy", item.price), _styleButton, GUILayout.Width(120f), GUILayout.Height(30f)))
                            GameManager.Instance.BuyItemFromMerchant(item.id, 1);
                        if (GUILayout.Button(dm.Tr("btn_buy_5", item.price * 5), _styleButton, GUILayout.Width(110f), GUILayout.Height(30f)))
                            GameManager.Instance.BuyItemFromMerchant(item.id, 5);
                    }
                    else
                    {
                        var reqReg = dm.GetRegion(item.requiredRegionId);
                        string reqRegName = reqReg != null ? dm.Tr(reqReg.nameKey) : item.requiredRegionId;
                        GUILayout.Label($"Kilitli ({reqRegName})", _styleSmall, GUILayout.Width(160f));
                    }

                    GUILayout.EndHorizontal();
                    GUILayout.EndVertical();
                    GUILayout.Space(4f);
                }
            }
            else
            {
                foreach (var breed in dm.Breeds.breeds)
                {
                    bool unlocked = EconomySystem.IsBreedUnlocked(st, breed);
                    string rarityName = dm.Tr(dm.GetRaritySetting(breed.rarity).nameKey);

                    GUILayout.BeginVertical(_styleTag);
                    GUILayout.BeginHorizontal();
                    GUILayout.Box(HudIconFactory.Horse, GUIStyle.none, GUILayout.Width(28f), GUILayout.Height(28f));
                    GUILayout.Space(8f);
                    GUILayout.BeginVertical();
                    GUILayout.Label($"{dm.Tr(breed.nameKey)} — [{rarityName}]", _styleTitle);
                    GUILayout.Label($"{dm.Tr(breed.descKey)} | Hız: {breed.minSpeed}-{breed.maxSpeed}", _styleSmall);
                    GUILayout.EndVertical();
                    GUILayout.FlexibleSpace();

                    if (unlocked)
                    {
                        if (GUILayout.Button(dm.Tr("btn_buy", breed.price), _styleButton, GUILayout.Width(150f), GUILayout.Height(32f)))
                            GameManager.Instance.BuyHorseFromMerchant(breed.id);
                    }
                    else
                    {
                        var q = dm.GetQuest(breed.requiredQuestId);
                        string qTitle = q != null ? dm.Tr(q.titleKey) : "";
                        string lockReason = string.IsNullOrEmpty(qTitle)
                            ? $"Kilitli (Sv. {breed.requiredLevel})"
                            : $"Kilitli (Sv. {breed.requiredLevel} / {qTitle})";
                        GUILayout.Label(lockReason, _styleSmall, GUILayout.Width(190f));
                    }

                    GUILayout.EndHorizontal();
                    GUILayout.EndVertical();
                    GUILayout.Space(4f);
                }
            }

            GUILayout.EndScrollView();
        }

        private void DrawMarketModal()
        {
            var st = GameManager.Instance.State;
            var dm = DataManager.Instance;

            GUILayout.Label(dm.Tr("menu_market_title"), _styleHeader);
            GUILayout.Space(8f);

            _scrollPos = GUILayout.BeginScrollView(_scrollPos, GUILayout.Height(400f));
            for (int i = 0; i < st.horses.Count; i++)
            {
                var h = st.horses[i];
                var breed = dm.GetBreed(h.breedId);
                string bName = breed != null ? dm.Tr(breed.nameKey) : h.breedId;
                int sellPrice = EconomySystem.CalculateHorseSellPrice(h, dm);

                GUILayout.BeginVertical(_styleTag);
                GUILayout.BeginHorizontal();
                GUILayout.BeginVertical();
                GUILayout.Label($"{h.name} ({bName})", _styleTitle);
                GUILayout.Label($"Sevgi: {Mathf.RoundToInt(h.trust)}/100 | Hız: {h.genes.speed} | Dayanıklılık: {h.genes.stamina}", _styleSmall);
                GUILayout.EndVertical();
                GUILayout.FlexibleSpace();

                if (GUILayout.Button(dm.Tr("btn_sell", sellPrice), _styleButton, GUILayout.Width(155f), GUILayout.Height(32f)))
                {
                    GameManager.Instance.SellHorseAtMarket(h);
                    break;
                }
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
                GUILayout.Space(4f);
            }
            GUILayout.EndScrollView();
        }

        private void DrawBarnModal()
        {
            var st = GameManager.Instance.State;
            var dm = DataManager.Instance;

            GUILayout.Label(dm.Tr("menu_barn_title"), _styleHeader);
            GUILayout.Space(8f);

            int nextBarnLv = st.upgrades.barn + 1;
            BarnUpgradeConfig nextBarn = null;
            foreach (var b in dm.Balance.barnUpgrades)
                if (b.level == nextBarnLv) { nextBarn = b; break; }

            GUILayout.BeginVertical(_styleTag);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Ahır Seviyesi: {st.upgrades.barn} (At Kotası: {st.horseCapacity})", _styleTitle);
            GUILayout.FlexibleSpace();
            if (nextBarn != null)
            {
                if (GUILayout.Button($"Kota {nextBarn.capacity} → " + dm.Tr("btn_upgrade", nextBarn.cost), _styleButton, GUILayout.Width(220f), GUILayout.Height(30f)))
                    GameManager.Instance.UpgradeBarn();
            }
            else GUILayout.Label("Maksimum Seviye", _styleSmall);
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            GUILayout.Space(6f);

            int nextStorLv = st.upgrades.storage + 1;
            StorageUpgradeConfig nextStor = null;
            foreach (var s in dm.Balance.storageUpgrades)
                if (s.level == nextStorLv) { nextStor = s; break; }

            GUILayout.BeginVertical(_styleTag);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Depo Seviyesi: {st.upgrades.storage} (Envanter: {st.inventory.slots} Slot)", _styleTitle);
            GUILayout.FlexibleSpace();
            if (nextStor != null)
            {
                if (GUILayout.Button($"{nextStor.slots} Slot → " + dm.Tr("btn_upgrade", nextStor.cost), _styleButton, GUILayout.Width(220f), GUILayout.Height(30f)))
                    GameManager.Instance.UpgradeStorage();
            }
            else GUILayout.Label("Maksimum Seviye", _styleSmall);
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            GUILayout.Space(8f);

            if (AudioManager.Instance != null)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Müzik Sesi:", _styleBody, GUILayout.Width(90f));
                AudioManager.Instance.musicVolume = GUILayout.HorizontalSlider(AudioManager.Instance.musicVolume, 0f, 1f, GUILayout.Width(160f));
                GUILayout.Space(20f);
                GUILayout.Label("Efekt Sesi:", _styleBody, GUILayout.Width(90f));
                AudioManager.Instance.sfxVolume = GUILayout.HorizontalSlider(AudioManager.Instance.sfxVolume, 0f, 1f, GUILayout.Width(160f));
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(8f);
            _scrollPos = GUILayout.BeginScrollView(_scrollPos, GUILayout.Height(245f));
            for (int i = 0; i < st.horses.Count; i++)
            {
                var h = st.horses[i];
                var breed = dm.GetBreed(h.breedId);
                string bName = breed != null ? dm.Tr(breed.nameKey) : h.breedId;
                string sickTxt = h.isSick ? " [HASTA!]" : "";
                GUILayout.BeginVertical(_styleTag);
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{h.name} ({bName}){sickTxt} — Açlık: {Mathf.RoundToInt(h.hunger)} | Susuzluk: {Mathf.RoundToInt(h.thirst)} | Sevgi: {Mathf.RoundToInt(h.trust)}", _styleBody);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Bakım", _styleButton, GUILayout.Width(80f)))
                {
                    _inspectedHorse = h;
                    SetMenu(ActiveModalMenu.HorseCare);
                }
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
                GUILayout.Space(3f);
            }
            GUILayout.EndScrollView();
        }

        private void DrawQuestsModal()
        {
            var st = GameManager.Instance.State;
            var dm = DataManager.Instance;

            GUILayout.Label(dm.Tr("menu_quests_title"), _styleHeader);
            GUILayout.Space(8f);

            _scrollPos = GUILayout.BeginScrollView(_scrollPos, GUILayout.Height(400f));
            foreach (var q in dm.Quests.quests)
            {
                bool active = st.activeQuests.Contains(q.id);
                bool completed = st.completedQuests.Contains(q.id);
                bool regionOk = st.unlockedRegions.Contains(q.regionId);
                bool prereqOk = string.IsNullOrEmpty(q.prerequisiteQuestId) || st.completedQuests.Contains(q.prerequisiteQuestId);

                int prog = st.GetQuestProgress(q.id);
                GUILayout.BeginVertical(_styleTag);
                GUILayout.BeginHorizontal();
                GUILayout.BeginVertical();
                string statusTag = completed ? "[TAMAMLANDI]" : (active ? "[AKTİF]" : (regionOk && prereqOk ? "[MÜSAİT]" : "[KİLİTLİ]"));
                GUILayout.Label($"{statusTag} {dm.Tr(q.titleKey)} — Ödül: {q.goldReward} Altın, {q.xpReward} XP", _styleTitle);
                GUILayout.Label($"{dm.Tr(q.descKey)} ({prog}/{q.targetValue})", _styleSmall);
                GUILayout.EndVertical();
                GUILayout.FlexibleSpace();

                if (!active && !completed && regionOk && prereqOk)
                {
                    if (GUILayout.Button(dm.Tr("btn_accept_quest"), _styleButton, GUILayout.Width(120f), GUILayout.Height(30f)))
                        QuestSystem.AcceptQuest(st, dm, q.id);
                }
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
                GUILayout.Space(4f);
            }
            GUILayout.EndScrollView();
        }

        private void DrawRegionsModal()
        {
            var st = GameManager.Instance.State;
            var dm = DataManager.Instance;

            GUILayout.Label(dm.Tr("menu_regions_title"), _styleHeader);
            GUILayout.Space(8f);

            _scrollPos = GUILayout.BeginScrollView(_scrollPos, GUILayout.Height(400f));
            foreach (var r in dm.Regions.regions)
            {
                bool unlocked = st.level >= r.unlockLevel || st.unlockedRegions.Contains(r.id);
                bool current = st.currentRegionId == r.id;

                GUILayout.BeginVertical(_styleTag);
                GUILayout.BeginHorizontal();
                GUILayout.BeginVertical();
                GUILayout.Label($"{dm.Tr(r.nameKey)} (Açılış Seviyesi: {r.unlockLevel})", _styleTitle);
                GUILayout.Label(dm.Tr(r.descKey), _styleSmall);
                GUILayout.EndVertical();
                GUILayout.FlexibleSpace();

                if (current)
                    GUILayout.Label("Şu An Buradasın", _styleTitle, GUILayout.Width(140f));
                else if (unlocked)
                {
                    if (GUILayout.Button(dm.Tr("btn_travel"), _styleButton, GUILayout.Width(130f), GUILayout.Height(30f)))
                    {
                        GameManager.Instance.TravelToRegion(r.id);
                        SetMenu(ActiveModalMenu.None);
                    }
                }
                else
                    GUILayout.Label($"Seviye {r.unlockLevel} Gerekli", _styleSmall, GUILayout.Width(140f));

                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
                GUILayout.Space(4f);
            }
            GUILayout.EndScrollView();
        }

        private void DrawHorseCareModal()
        {
            if (_inspectedHorse == null)
            {
                SetMenu(ActiveModalMenu.None);
                return;
            }

            var h = _inspectedHorse;
            var dm = DataManager.Instance;
            var breed = dm.GetBreed(h.breedId);
            string bName = breed != null ? dm.Tr(breed.nameKey) : h.breedId;
            string sexName = h.sex == "mare" ? dm.Tr("sex_mare") : dm.Tr("sex_stallion");
            string rarityName = dm.Tr(dm.GetRaritySetting(h.rarity).nameKey);
            HorseController ctrl = GameManager.Instance.FindHorseController(h.id);

            int waterCount = InventorySystem.GetItemCount(GameManager.Instance.State, "item_water");
            int groomCount = InventorySystem.GetItemCount(GameManager.Instance.State, "item_grooming_kit");
            int medCount = InventorySystem.GetItemCount(GameManager.Instance.State, "item_medicine");

            GUILayout.Label($"{h.name} — {bName} ({rarityName})" + (h.isSick ? "  [✚ HASTA!]" : ""), _styleHeader);
            GUILayout.Label($"Cinsiyet: {sexName} | Hız: {h.genes.speed} | Dayanıklılık: {h.genes.stamina}", _styleBody);
            GUILayout.Space(8f);

            float crit = dm.Balance.needs.criticalThreshold;
            DrawProgressBar(GUILayoutUtility.GetRect(660f, 22f), h.hunger / 100f, h.hunger >= crit ? _texRed : _texGold,
                $"{dm.Tr("horse_hunger")}: {Mathf.RoundToInt(h.hunger)} / 100");
            GUILayout.Space(5f);
            DrawProgressBar(GUILayoutUtility.GetRect(660f, 22f), h.thirst / 100f, h.thirst >= crit ? _texRed : _texBlue,
                $"{dm.Tr("horse_thirst")}: {Mathf.RoundToInt(h.thirst)} / 100");
            GUILayout.Space(5f);
            DrawProgressBar(GUILayoutUtility.GetRect(660f, 22f), h.trust / 100f, _texGreen,
                $"{dm.Tr("horse_trust")}: {Mathf.RoundToInt(h.trust)} / 100 (≥60 olunca takip eder)");
            GUILayout.Space(10f);

            // Quick Actions Row (Water, Groom, Heal, Lead, Mount)
            bool isAlreadyFull = h.hunger <= 0.5f;
            bool isNotThirsty = h.thirst <= 0.5f;

            GUILayout.BeginHorizontal();
            GUI.enabled = !isNotThirsty;
            if (GUILayout.Button(isNotThirsty ? "Susuz Değil ✓" : $"Su Ver ({waterCount})", _styleButton, GUILayout.Height(34f)))
                GameManager.Instance.WaterHorse(h);
            GUI.enabled = true;

            if (GUILayout.Button($"Tımarla ({groomCount})", _styleButton, GUILayout.Height(34f)))
                GameManager.Instance.GroomHorse(h);
            if (GUILayout.Button($"İyileştir ({medCount})", _styleButton, GUILayout.Height(34f)))
                GameManager.Instance.HealHorse(h);
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            bool isLeading = PlayerController.Instance != null && PlayerController.Instance.LedHorse == ctrl;
            if (GUILayout.Button(isLeading ? dm.Tr("btn_stop_lead") : dm.Tr("btn_lead"), _styleButton, GUILayout.Height(34f)))
            {
                PlayerController.Instance?.ToggleLeadHorse(ctrl);
                SetMenu(ActiveModalMenu.None);
            }
            if (GUILayout.Button(dm.Tr("btn_mount"), _styleButton, GUILayout.Height(34f)))
            {
                PlayerController.Instance?.MountHorse(ctrl);
                SetMenu(ActiveModalMenu.None);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(10f);
            GUILayout.Label(isAlreadyFull
                ? "Besleme — ✓ Bu at tamamen tok (Açlık: 0). Acıkınca tekrar besleyebilirsin:"
                : "Besleme — Çantandaki Yemleri Seç (Elma en çok açlık doldurur!):", _styleTitle);

            _scrollPos = GUILayout.BeginScrollView(_scrollPos, GUILayout.Height(165f));
            var feeds = GameManager.Instance.GetAvailableFeedsInInventory();
            if (feeds.Count == 0)
            {
                GUILayout.Label("Çantanda yem yok! Tüccardan Arpa, Buğday, Darı, Sebze, Meyve al veya ağaçlardan Elma topla.", _styleSmall);
            }
            else
            {
                for (int i = 0; i < feeds.Count; i++)
                {
                    var f = feeds[i];
                    int cnt = InventorySystem.GetItemCount(GameManager.Instance.State, f.id);
                    GUILayout.BeginHorizontal(_styleTag);
                    GUILayout.Box(GetIconForItem(f), GUIStyle.none, GUILayout.Width(24f), GUILayout.Height(24f));
                    GUILayout.Space(6f);
                    GUILayout.Label($"{dm.Tr(f.nameKey)} (x{cnt}) — Açlık -{Mathf.RoundToInt(f.hungerReduction)}, Sevgi +{Mathf.RoundToInt(f.trustGain)}", _styleBody);
                    GUILayout.FlexibleSpace();
                    GUI.enabled = !isAlreadyFull;
                    if (GUILayout.Button(isAlreadyFull ? "Tok ✓" : "Yedir", _styleButton, GUILayout.Width(100f), GUILayout.Height(26f)))
                        GameManager.Instance.FeedHorse(h, f.id);
                    GUI.enabled = true;
                    GUILayout.EndHorizontal();
                    GUILayout.Space(3f);
                }
            }
            GUILayout.EndScrollView();
        }

        private void DrawProgressBar(Rect rect, float normalizedValue, Texture2D fillTex, string label)
        {
            normalizedValue = Mathf.Clamp01(normalizedValue);
            GUI.DrawTexture(rect, _texBarBg);
            if (normalizedValue > 0.005f)
            {
                Rect fillRect = new Rect(rect.x + 2f, rect.y + 2f, (rect.width - 4f) * normalizedValue, rect.height - 4f);
                GUI.DrawTexture(fillRect, fillTex);
            }
            GUI.Label(rect, label, _styleTag);
        }
    }
}
