using System.Collections.Generic;
using UnityEngine;
using HorseFarm.Core;
using HorseFarm.Economy;
using HorseFarm.Audio;

namespace HorseFarm.World
{
    public class FruitTreeInteractable : MonoBehaviour
    {
        public int yieldMin = 2;
        public int yieldMax = 3;
        public float regrowDurationSec = 45f;
        public List<GameObject> fruitVisuals = new List<GameObject>();

        public bool IsReady => _regrowTimer <= 0f;
        public int RegrowSecondsRemaining => Mathf.CeilToInt(Mathf.Max(0f, _regrowTimer));

        private float _regrowTimer = 0f;

        private void Update()
        {
            if (_regrowTimer > 0f)
            {
                _regrowTimer -= Time.deltaTime;
                if (_regrowTimer <= 0f)
                {
                    _regrowTimer = 0f;
                    SetFruitsVisible(true);
                }
            }
        }

        public string GetPromptText()
        {
            if (DataManager.Instance == null) return "[E] Elma Topla";
            if (IsReady)
                return DataManager.Instance.Tr("prompt_apple_tree", yieldMax);
            return DataManager.Instance.Tr("prompt_apple_tree_empty", RegrowSecondsRemaining);
        }

        public bool Harvest()
        {
            if (!IsReady || GameManager.Instance == null || DataManager.Instance == null)
                return false;

            int count = Random.Range(yieldMin, yieldMax + 1);
            int maxStack = DataManager.Instance.Balance.inventory.maxStackSize;

            if (!InventorySystem.CanAddItem(GameManager.Instance.State, "item_apple", count, maxStack))
            {
                GameEvents.RaiseNotification(DataManager.Instance.Tr("notify_inventory_full"));
                return false;
            }

            InventorySystem.AddItem(GameManager.Instance.State, "item_apple", count, maxStack);
            GameManager.Instance.AddXp(3);
            AudioManager.Instance?.PlayApplePick();

            _regrowTimer = regrowDurationSec;
            SetFruitsVisible(false);

            GameEvents.RaiseNotification(DataManager.Instance.Tr("notify_apple_harvested", count));
            GameEvents.RaiseWorldFeedback(transform.position + Vector3.up * 2.4f, $"+{count} Taze Elma!", new Color(1f, 0.35f, 0.3f));
            SaveManager.Save(GameManager.Instance.State);
            return true;
        }

        private void SetFruitsVisible(bool visible)
        {
            for (int i = 0; i < fruitVisuals.Count; i++)
            {
                if (fruitVisuals[i] != null)
                    fruitVisuals[i].SetActive(visible);
            }
        }
    }
}
