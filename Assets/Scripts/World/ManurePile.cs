using UnityEngine;
using HorseFarm.Core;
using HorseFarm.Audio;

namespace HorseFarm.World
{
    public class ManurePile : MonoBehaviour
    {
        public float SpawnTime { get; private set; }

        private void Awake()
        {
            SpawnTime = Time.time;
        }

        public string GetPromptText()
        {
            if (DataManager.Instance == null) return "[E] At Dışkısını Temizle";
            return DataManager.Instance.Tr("prompt_manure_clean");
        }

        public void Clean()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.ActiveManurePiles.Remove(this);
                GameManager.Instance.AddXp(5);
            }

            AudioManager.Instance?.PlayClean();

            if (DataManager.Instance != null)
                GameEvents.RaiseNotification(DataManager.Instance.Tr("notify_manure_cleaned"));

            GameEvents.RaiseWorldFeedback(transform.position + Vector3.up * 0.9f, "Temizlendi! +5 XP", new Color(0.4f, 0.95f, 0.55f));
            Destroy(gameObject);
        }
    }
}
