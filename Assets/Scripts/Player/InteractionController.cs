using UnityEngine;
using HorseFarm.Core;
using HorseFarm.Horse;
using HorseFarm.World;

namespace HorseFarm.Player
{
    public class InteractionController : MonoBehaviour
    {
        public static InteractionController Instance { get; private set; }

        public HorseController NearestHorse { get; private set; }
        public InteractableStation NearestStation { get; private set; }
        public FruitTreeInteractable NearestFruitTree { get; private set; }
        public ManurePile NearestManure { get; private set; }
        public DoorInteractable NearestDoor { get; private set; }

        public string ActivePromptText { get; private set; }
        public Vector3 HighlightWorldPosition { get; private set; }
        public bool HasInteractable { get; private set; }

        private Transform _highlightRing;

        private void Awake()
        {
            Instance = this;
            CreateHighlightRing();
        }

        private void CreateHighlightRing()
        {
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "InteractHighlightRing";
            Destroy(ring.GetComponent<Collider>());
            ring.transform.localScale = new Vector3(1.8f, 0.02f, 1.8f);
            var rend = ring.GetComponent<Renderer>();
            if (rend != null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                Material mat = new Material(sh);
                Color col = new Color(0.25f, 0.92f, 0.45f, 1f);
                mat.color = col;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
                rend.material = mat;
            }
            ring.SetActive(false);
            _highlightRing = ring.transform;
        }

        private void Update()
        {
            if (GameManager.Instance == null) return;
            var player = PlayerController.Instance;
            if (player == null) return;

            bool menuOpen = GameManager.Instance.IsAnyModalOpen;
            if (player.IsSleeping)
            {
                HasInteractable = false;
                if (_highlightRing != null) _highlightRing.gameObject.SetActive(false);
                return;
            }

            // [R] Mount / Dismount shortcut
            if (!menuOpen && GameInput.IsMountPressed())
            {
                if (player.IsMounted)
                {
                    player.DismountHorse();
                    return;
                }
                else if (NearestHorse != null && Vector3.Distance(transform.position, NearestHorse.transform.position) <= 4.8f)
                {
                    player.MountHorse(NearestHorse);
                    return;
                }
            }

            // [G] Lead / Stop Leading shortcut
            if (!menuOpen && !player.IsMounted && GameInput.IsLeadPressed())
            {
                if (player.LedHorse != null)
                {
                    player.ToggleLeadHorse(null);
                    return;
                }
                else if (NearestHorse != null && Vector3.Distance(transform.position, NearestHorse.transform.position) <= 4.8f)
                {
                    player.ToggleLeadHorse(NearestHorse);
                    return;
                }
            }

            if (player.IsMounted)
            {
                HasInteractable = false;
                if (_highlightRing != null) _highlightRing.gameObject.SetActive(false);
                NearestHorse = player.MountedHorse;
                return;
            }

            float range = DataManager.Instance?.Balance?.player != null
                ? DataManager.Instance.Balance.player.interactRange
                : 4.5f;

            FindNearestTargets(range);

            if (_highlightRing != null)
            {
                _highlightRing.gameObject.SetActive(HasInteractable);
                if (HasInteractable)
                {
                    float pulse = 1.65f + Mathf.Sin(Time.time * 4.5f) * 0.15f;
                    _highlightRing.position = new Vector3(HighlightWorldPosition.x, 0.03f, HighlightWorldPosition.z);
                    _highlightRing.localScale = new Vector3(pulse, 0.02f, pulse);
                }
            }

            if (!menuOpen && HasInteractable && GameInput.IsInteractPressed())
            {
                player.TriggerInteractAnimation();

                if (NearestDoor != null)
                {
                    NearestDoor.ToggleDoor();
                }
                else if (NearestManure != null)
                {
                    NearestManure.Clean();
                }
                else if (NearestFruitTree != null)
                {
                    NearestFruitTree.Harvest();
                }
                else if (NearestStation != null)
                {
                    NearestStation.Interact();
                }
                else if (NearestHorse != null)
                {
                    GameEvents.RaiseInspectHorse(NearestHorse.Data);
                }
            }
        }

        private void FindNearestTargets(float interactRange)
        {
            NearestHorse = null;
            NearestStation = null;
            NearestFruitTree = null;
            NearestManure = null;
            NearestDoor = null;
            ActivePromptText = string.Empty;
            HasInteractable = false;

            Vector3 pPos = transform.position;
            float bestHorseHudDist = 14f;
            float bestInteractDist = interactRange;
            int chosenKind = 0; // 1=horse, 2=station, 3=tree, 4=manure, 5=door

            // 1. Horses
            var horses = GameManager.Instance.SpawnedHorses;
            for (int i = 0; i < horses.Count; i++)
            {
                var h = horses[i];
                if (h == null || h.Data == null) continue;
                float d = Vector3.Distance(pPos, h.transform.position);
                if (d < bestHorseHudDist)
                {
                    bestHorseHudDist = d;
                    NearestHorse = h;
                }
            }

            if (NearestHorse != null && bestHorseHudDist <= interactRange)
            {
                bestInteractDist = bestHorseHudDist;
                chosenKind = 1;
            }

            // 2. Stations (Merchant, Market, Barn, Region Gate)
            var stations = GameManager.Instance.Stations;
            for (int i = 0; i < stations.Count; i++)
            {
                var st = stations[i];
                if (st == null) continue;
                float d = Vector3.Distance(pPos, st.transform.position);
                if (d <= interactRange && d < bestInteractDist)
                {
                    bestInteractDist = d;
                    NearestStation = st;
                    chosenKind = 2;
                }
            }

            // 3. Interactive Apple Trees
            var trees = GameManager.Instance.FruitTrees;
            for (int i = 0; i < trees.Count; i++)
            {
                var tr = trees[i];
                if (tr == null) continue;
                float d = Vector3.Distance(pPos, tr.transform.position);
                if (d <= interactRange + 0.6f && d < bestInteractDist)
                {
                    bestInteractDist = d;
                    NearestFruitTree = tr;
                    chosenKind = 3;
                }
            }

            // 4. Manure Piles (slightly prioritized when standing right next to one)
            var manures = GameManager.Instance.ActiveManurePiles;
            for (int i = 0; i < manures.Count; i++)
            {
                var m = manures[i];
                if (m == null) continue;
                float d = Vector3.Distance(pPos, m.transform.position);
                if (d <= 3.6f && d < bestInteractDist + 0.35f)
                {
                    bestInteractDist = d;
                    NearestManure = m;
                    chosenKind = 4;
                }
            }

            // 5. Swinging Doors (House Front Door & Bedroom Door — prioritized when standing right in front of them)
            var doors = GameManager.Instance.Doors;
            for (int i = 0; i < doors.Count; i++)
            {
                var dObj = doors[i];
                if (dObj == null) continue;
                float d = Vector3.Distance(pPos, dObj.transform.position);
                if (d <= 3.1f && d < bestInteractDist + 0.65f)
                {
                    bestInteractDist = d;
                    NearestDoor = dObj;
                    chosenKind = 5;
                }
            }

            switch (chosenKind)
            {
                case 1:
                    NearestStation = null; NearestFruitTree = null; NearestManure = null; NearestDoor = null;
                    HasInteractable = true;
                    HighlightWorldPosition = NearestHorse.transform.position;
                    ActivePromptText = DataManager.Instance.Tr("prompt_horse_interact", NearestHorse.Data.name);
                    break;
                case 2:
                    NearestFruitTree = null; NearestManure = null; NearestDoor = null;
                    HasInteractable = true;
                    HighlightWorldPosition = NearestStation.transform.position;
                    ActivePromptText = NearestStation.GetPromptText();
                    break;
                case 3:
                    NearestStation = null; NearestManure = null; NearestDoor = null;
                    HasInteractable = true;
                    HighlightWorldPosition = NearestFruitTree.transform.position;
                    ActivePromptText = NearestFruitTree.GetPromptText();
                    break;
                case 4:
                    NearestStation = null; NearestFruitTree = null; NearestDoor = null;
                    HasInteractable = true;
                    HighlightWorldPosition = NearestManure.transform.position;
                    ActivePromptText = NearestManure.GetPromptText();
                    break;
                case 5:
                    NearestStation = null; NearestFruitTree = null; NearestManure = null;
                    HasInteractable = true;
                    HighlightWorldPosition = NearestDoor.transform.position;
                    ActivePromptText = NearestDoor.GetPromptText();
                    break;
            }
        }
    }
}
