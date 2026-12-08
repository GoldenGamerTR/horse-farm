using UnityEngine;
using HorseFarm.Core;
using HorseFarm.Audio;

namespace HorseFarm.World
{
    /// <summary>
    /// Hinged swinging door that opens and closes smoothly on [E] interaction so the player can walk into the farmhouse and its rooms.
    /// </summary>
    public class DoorInteractable : MonoBehaviour
    {
        public Transform doorPivot;
        public float openAngleY = 95f;
        public float openSpeed = 6.5f;
        public string openPromptKey = "prompt_door_open";
        public string closePromptKey = "prompt_door_close";
        public bool isOpen = false;

        private Quaternion _closedRot;
        private Quaternion _openRot;
        private bool _initialized;

        private void Awake()
        {
            InitializePivot();
        }

        private void InitializePivot()
        {
            if (_initialized) return;
            if (doorPivot == null) doorPivot = transform;
            _closedRot = doorPivot.localRotation;
            _openRot = _closedRot * Quaternion.Euler(0f, openAngleY, 0f);
            _initialized = true;
        }

        private void Update()
        {
            if (!_initialized) InitializePivot();
            if (doorPivot == null) return;

            Quaternion target = isOpen ? _openRot : _closedRot;
            if (Quaternion.Angle(doorPivot.localRotation, target) > 0.1f)
            {
                doorPivot.localRotation = Quaternion.Slerp(doorPivot.localRotation, target, Time.deltaTime * openSpeed);
            }
            else
            {
                doorPivot.localRotation = target;
            }
        }

        public string GetPromptText()
        {
            string key = isOpen ? closePromptKey : openPromptKey;
            if (DataManager.Instance == null) return isOpen ? "[E] Kapıyı Kapat" : "[E] Kapıyı Aç";
            return DataManager.Instance.Tr(key);
        }

        public void ToggleDoor()
        {
            InitializePivot();
            isOpen = !isOpen;
            AudioManager.Instance?.PlayClick();
        }

        public void ForceOpen()
        {
            InitializePivot();
            isOpen = true;
        }
    }
}
