using UnityEngine;
using HorseFarm.Core;
using HorseFarm.Player;

namespace HorseFarm.World
{
    public class InteractableStation : MonoBehaviour
    {
        public StationType stationType = StationType.Merchant;
        public string promptKey = "prompt_merchant_interact";

        public string GetPromptText()
        {
            if (DataManager.Instance == null) return promptKey;
            return DataManager.Instance.Tr(promptKey);
        }

        public void Interact()
        {
            switch (stationType)
            {
                case StationType.WaterWell:
                    GameManager.Instance?.DrinkFromWaterWell();
                    break;
                case StationType.HouseEntrance:
                    PlayerController.Instance?.EnterFarmhouse();
                    break;
                case StationType.HouseExit:
                    PlayerController.Instance?.ExitFarmhouse();
                    break;
                case StationType.Bed:
                    PlayerController.Instance?.StartSleepingAtBed(transform);
                    break;
                default:
                    GameEvents.RaiseOpenStationMenu(stationType);
                    break;
            }
        }
    }
}
