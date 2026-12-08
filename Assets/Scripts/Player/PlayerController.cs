using UnityEngine;
using HorseFarm.Core;
using HorseFarm.Horse;
using HorseFarm.Audio;
using HorseFarm.World;
using HorseFarm.Events;

namespace HorseFarm.Player
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController Instance { get; private set; }

        public Transform cameraTransform;
        public float cameraDistance = 5.4f;
        public float cameraHeight = 1.95f;
        public float mouseSensitivity = 0.085f;
        public float cameraRotationSmoothTime = 0.065f;
        public float cameraFollowSmoothTime = 0.045f;

        public bool IsRunning { get; private set; }
        public bool IsMoving { get; private set; }
        public bool IsMounted => MountedHorse != null;
        public bool IsInsideHouse => transform.position.x >= -29.2f && transform.position.x <= -19.8f
                                     && transform.position.z >= 7.3f && transform.position.z <= 18.7f;
        public bool IsSleeping { get; private set; }
        public HorseController MountedHorse { get; private set; }
        public HorseController LedHorse { get; private set; }
        public CharacterController CharacterCtrl => _cc;
        public float ScreamCooldownRemaining => Mathf.Max(0f, _nextScreamAllowedTime - Time.time);

        private CharacterController _cc;
        private Animator _animator;
        private LineRenderer _leadRope;
        private Transform _cowboyModelTransform;
        private Vector3 _preSleepStandPos;
        private Vector3 _activeBedWorldPos;
        private float _sleepElapsedSec;
        private float _nightSleepSec;
        private float _plannedNightRaidDelay;
        private bool _willTriggerNightRaid;
        private bool _wakeDebounce;

        private float _verticalVelocity;
        private Vector3 _smoothedMoveDir;

        // Smooth Camera State
        private float _targetCameraYaw = 0f;
        private float _targetCameraPitch = 16f;
        private float _currentCameraYaw = 0f;
        private float _currentCameraPitch = 16f;
        private float _yawVelocity;
        private float _pitchVelocity;
        private Vector3 _smoothedFocusPoint;
        private Vector3 _focusPointVelocity;

        // Character Turning State
        private float _characterTurnVelocity;

        // Action Timers
        private float _nextScreamAllowedTime;
        private float _screamAnimTimer;
        private float _footstepTimer;

        // Visual scream wave ring
        private Transform _screamRing;
        private Renderer _screamRingRenderer;

        private static readonly int HashSpeed = Animator.StringToHash("Speed");
        private static readonly int HashIsRiding = Animator.StringToHash("IsRiding");
        private static readonly int HashScream = Animator.StringToHash("Scream");

        private void Awake()
        {
            Instance = this;
            _cc = GetComponent<CharacterController>();
            _animator = GetComponentInChildren<Animator>();
            if (_animator != null)
            {
                _animator.enabled = true;
                _animator.applyRootMotion = false;
                _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                _cowboyModelTransform = _animator.transform;
            }
            HidePistolIfPresent();
            CreateScreamVisualRing();
            CreateLeadRope();
        }

        private void Start()
        {
            if (cameraTransform == null && Camera.main != null)
                cameraTransform = Camera.main.transform;

            _targetCameraYaw = transform.eulerAngles.y;
            _currentCameraYaw = _targetCameraYaw;
            _targetCameraPitch = 16f;
            _currentCameraPitch = 16f;
            _smoothedFocusPoint = transform.position + Vector3.up * cameraHeight;
        }

        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void HidePistolIfPresent()
        {
            Transform[] all = GetComponentsInChildren<Transform>(true);
            foreach (Transform t in all)
            {
                if (t.name == "CowBoys_Pisto")
                {
                    t.gameObject.SetActive(false);
                    break;
                }
            }
        }

        private void CreateScreamVisualRing()
        {
            GameObject ringObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ringObj.name = "ScreamSonicWave";
            Destroy(ringObj.GetComponent<Collider>());
            ringObj.transform.SetParent(transform, false);
            ringObj.transform.localPosition = new Vector3(0f, 1.0f, 0f);
            ringObj.transform.localScale = new Vector3(0.1f, 0.02f, 0.1f);
            _screamRingRenderer = ringObj.GetComponent<Renderer>();
            if (_screamRingRenderer != null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                Material mat = new Material(sh);
                Color col = new Color(1f, 0.72f, 0.25f, 0.65f);
                mat.color = col;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
                _screamRingRenderer.material = mat;
            }
            ringObj.SetActive(false);
            _screamRing = ringObj.transform;
        }

        private void CreateLeadRope()
        {
            _leadRope = gameObject.AddComponent<LineRenderer>();
            _leadRope.positionCount = 2;
            _leadRope.startWidth = 0.045f;
            _leadRope.endWidth = 0.045f;
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(sh);
            Color ropeCol = new Color(0.62f, 0.42f, 0.22f);
            mat.color = ropeCol;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", ropeCol);
            _leadRope.material = mat;
            _leadRope.enabled = false;
        }

        public void ToggleLeadHorse(HorseController horse)
        {
            if (IsMounted) return;

            if (LedHorse != null && (horse == null || LedHorse == horse))
            {
                string oldName = LedHorse.Data != null ? LedHorse.Data.name : "At";
                LedHorse.SetLedBy(null);
                LedHorse = null;
                if (_leadRope != null) _leadRope.enabled = false;
                if (DataManager.Instance != null)
                    GameEvents.RaiseNotification(DataManager.Instance.Tr("notify_lead_stopped", oldName));
                return;
            }

            if (horse == null || horse.Data == null) return;

            if (LedHorse != null)
                LedHorse.SetLedBy(null);

            LedHorse = horse;
            LedHorse.SetLedBy(transform);
            if (_leadRope != null) _leadRope.enabled = true;
            if (DataManager.Instance != null)
                GameEvents.RaiseNotification(DataManager.Instance.Tr("notify_lead_started", horse.Data.name));
        }

        public void MountHorse(HorseController horse)
        {
            if (horse == null || horse.Data == null) return;
            if (IsMounted)
            {
                DismountHorse();
                return;
            }

            // Stop leading if leading any horse
            if (LedHorse != null)
            {
                LedHorse.SetLedBy(null);
                LedHorse = null;
                if (_leadRope != null) _leadRope.enabled = false;
            }

            MountedHorse = horse;
            MountedHorse.SetRidden(true);
            _cc.enabled = false;
            _verticalVelocity = 0f;

            AudioManager.Instance?.PlayMount();

            if (DataManager.Instance != null)
                GameEvents.RaiseNotification(DataManager.Instance.Tr("notify_mounted_horse", horse.Data.name));
        }

        public void DismountHorse()
        {
            if (!IsMounted) return;
            HorseController h = MountedHorse;
            string hName = h.Data != null ? h.Data.name : "At";
            h.SetRidden(false);
            MountedHorse = null;

            Vector3 dismountPos = h.transform.position - h.transform.right * 1.45f;
            dismountPos.y = 0.05f;
            transform.position = dismountPos;
            _cc.enabled = true;

            AudioManager.Instance?.PlayMount();
            if (DataManager.Instance != null)
                GameEvents.RaiseNotification(DataManager.Instance.Tr("notify_dismounted_horse", hName));
        }

        // --- Region Spawn Reset & Bed Sleeping System ---

        public void ResetToFarmStartPosition()
        {
            if (IsSleeping) WakeUp(false, null);
            if (IsMounted) DismountHorse();
            if (LedHorse != null) ToggleLeadHorse(null);

            _cc.enabled = false;
            transform.position = new Vector3(0f, 0.05f, -6f);
            transform.rotation = Quaternion.identity;
            _targetCameraYaw = 0f;
            _currentCameraYaw = 0f;
            _targetCameraPitch = 16f;
            _currentCameraPitch = 16f;
            _verticalVelocity = 0f;
            _cc.enabled = true;
            _smoothedFocusPoint = transform.position + Vector3.up * cameraHeight;
        }

        public void EnterFarmhouse() { }
        public void ExitFarmhouse() { }

        public void StartSleepingAtBed(Transform bedTransform)
        {
            if (IsSleeping) return;

            if (DangerEventManager.Instance != null && DangerEventManager.Instance.IsEventActive)
            {
                if (DataManager.Instance != null)
                    GameEvents.RaiseNotification(DataManager.Instance.Tr("notify_sleep_danger_active"));
                return;
            }

            _preSleepStandPos = transform.position;
            IsSleeping = true;
            _sleepElapsedSec = 0f;
            _nightSleepSec = 0f;
            _wakeDebounce = true;

            // High chance of wolf/thief raid when sleeping during night so the player gets woken up dramatically!
            bool alreadyNight = DayNightCycleManager.Instance != null && DayNightCycleManager.Instance.IsNight;
            _willTriggerNightRaid = alreadyNight ? (Random.value < 0.90f) : (Random.value < 0.78f);
            _plannedNightRaidDelay = Random.Range(2.2f, 3.6f);

            _cc.enabled = false;
            _verticalVelocity = 0f;

            // Position Cowboy neatly lying on top of the bedroom bed mattress
            _activeBedWorldPos = bedTransform != null ? bedTransform.position : new Vector3(-27.2f, 0.16f, 16.4f);
            transform.position = new Vector3(_activeBedWorldPos.x, _activeBedWorldPos.y + 0.72f, _activeBedWorldPos.z);
            transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            if (_cowboyModelTransform != null)
            {
                _cowboyModelTransform.localRotation = Quaternion.Euler(-85f, 0f, 0f);
                _cowboyModelTransform.localPosition = new Vector3(0f, 0.12f, -0.55f);
            }

            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                _animator.SetFloat(HashSpeed, 0f);
                _animator.SetBool(HashIsRiding, false);
            }

            if (DayNightCycleManager.Instance != null)
            {
                DayNightCycleManager.Instance.timeScaleMultiplier = 18f;
            }

            AudioManager.Instance?.PlayClick();
        }

        public void WakeUp(bool interruptedByDanger, string threatName)
        {
            if (!IsSleeping) return;
            IsSleeping = false;

            if (DayNightCycleManager.Instance != null)
            {
                DayNightCycleManager.Instance.timeScaleMultiplier = 1f;
            }

            if (_cowboyModelTransform != null)
            {
                _cowboyModelTransform.localRotation = Quaternion.identity;
                _cowboyModelTransform.localPosition = Vector3.zero;
            }

            transform.position = new Vector3(_preSleepStandPos.x, Mathf.Max(0.20f, _preSleepStandPos.y), _preSleepStandPos.z);
            transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            _cc.enabled = true;

            if (interruptedByDanger)
            {
                string label = string.IsNullOrEmpty(threatName) ? "Kurt veya Hırsız" : threatName;
                if (DataManager.Instance != null)
                    GameEvents.RaiseNotification(DataManager.Instance.Tr("notify_sleep_woke_danger", label));
                GameEvents.RaiseWorldFeedback(transform.position + Vector3.up * 2.2f, "⚠ SALDIRI! HEMEN DIŞARI ÇIK!", new Color(1f, 0.25f, 0.2f));
            }
            else if (DataManager.Instance != null)
            {
                GameEvents.RaiseNotification(DataManager.Instance.Tr("notify_sleep_woke_morning"));
                GameEvents.RaiseWorldFeedback(transform.position + Vector3.up * 2.2f, "☀ Dinç Uyandın!", new Color(1f, 0.92f, 0.45f));
            }
        }

        private void TickSleepMode()
        {
            _sleepElapsedSec += Time.deltaTime;

            if (_wakeDebounce)
            {
                _wakeDebounce = false;
                return;
            }

            // Allow manual wake-up anytime via [E] or [ESC]
            if (GameInput.IsEscapePressed() || (_sleepElapsedSec > 0.45f && GameInput.IsInteractPressed()))
            {
                WakeUp(false, null);
                return;
            }

            if (DayNightCycleManager.Instance != null)
            {
                bool isNight = DayNightCycleManager.Instance.IsNight;
                float hour = DayNightCycleManager.Instance.CurrentHour;

                // Nighttime wolf or thief attack wakes the player up!
                if (isNight && _willTriggerNightRaid)
                {
                    _nightSleepSec += Time.deltaTime;
                    if (_nightSleepSec >= _plannedNightRaidDelay)
                    {
                        _willTriggerNightRaid = false;
                        if (DangerEventManager.Instance != null && !DangerEventManager.Instance.IsEventActive)
                        {
                            string chosenType = Random.value < 0.55f ? "wolf" : "thief";
                            DangerEventManager.Instance.TriggerDangerEvent(chosenType);
                            string tName = chosenType == "thief" ? "At Hırsızı" : "Kurt";
                            WakeUp(true, tName);
                            return;
                        }
                    }
                }

                // Peaceful morning wake-up around 07:00
                if (_sleepElapsedSec > 2.0f && hour >= 6.6f && hour <= 8.2f)
                {
                    WakeUp(false, null);
                    return;
                }
            }
        }

        private void Update()
        {
            var pCfg = DataManager.Instance?.Balance?.player ?? new PlayerBalanceConfig();

            bool menuOpen = GameManager.Instance != null && GameManager.Instance.IsAnyModalOpen;
            bool cursorFree = menuOpen || GameInput.IsAltHeld() || IsSleeping;

            Cursor.lockState = cursorFree ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = cursorFree;

            if (IsSleeping)
            {
                TickSleepMode();
                return;
            }

            if (!cursorFree)
            {
                Vector2 mouseDelta = GameInput.GetMouseLookDelta();
                _targetCameraYaw += mouseDelta.x * mouseSensitivity;
                _targetCameraPitch = Mathf.Clamp(_targetCameraPitch - mouseDelta.y * mouseSensitivity, 4f, 52f);

                if (GameInput.IsScreamPressed())
                {
                    TryScream(pCfg);
                }
                if (GameInput.IsQuickEatPressed())
                {
                    GameManager.Instance?.EatPlayerFood();
                }
            }

            _currentCameraYaw = Mathf.SmoothDampAngle(_currentCameraYaw, _targetCameraYaw, ref _yawVelocity, cameraRotationSmoothTime);
            _currentCameraPitch = Mathf.SmoothDampAngle(_currentCameraPitch, _targetCameraPitch, ref _pitchVelocity, cameraRotationSmoothTime);

            Vector2 input = menuOpen ? Vector2.zero : GameInput.GetMoveVector();
            IsMoving = !menuOpen && input.sqrMagnitude > 0.05f;
            IsRunning = IsMoving && GameInput.IsSprintHeld();

            Quaternion yawRot = Quaternion.Euler(0f, _currentCameraYaw, 0f);
            Vector3 camForward = yawRot * Vector3.forward;
            Vector3 camRight = yawRot * Vector3.right;
            Vector3 desiredMoveDir = (camForward * input.y + camRight * input.x);
            if (desiredMoveDir.sqrMagnitude > 1f) desiredMoveDir.Normalize();

            if (IsMounted && MountedHorse != null)
            {
                bool jump = !menuOpen && GameInput.IsJumpPressed();
                MountedHorse.DriveWhileRidden(desiredMoveDir, IsRunning, jump, Time.deltaTime);

                // Keep Cowboy seated smoothly on the horse's back
                transform.position = MountedHorse.GetRideSeatWorldPosition();
                transform.rotation = MountedHorse.transform.rotation;

                if (_animator != null && _animator.runtimeAnimatorController != null)
                {
                    _animator.SetBool(HashIsRiding, true);
                    _animator.SetFloat(HashSpeed, 0f);
                    _animator.speed = 1f;
                }
            }
            else
            {
                float targetSpeed = IsRunning ? pCfg.runSpeed : pCfg.walkSpeed;
                _smoothedMoveDir = Vector3.MoveTowards(_smoothedMoveDir, desiredMoveDir, Time.deltaTime * 8.5f);

                if (desiredMoveDir.sqrMagnitude > 0.02f)
                {
                    float targetAngle = Mathf.Atan2(desiredMoveDir.x, desiredMoveDir.z) * Mathf.Rad2Deg;
                    float smoothAngle = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetAngle, ref _characterTurnVelocity, 0.085f);
                    transform.rotation = Quaternion.Euler(0f, smoothAngle, 0f);
                }

                if (_cc.enabled)
                {
                    if (_cc.isGrounded)
                    {
                        if (_verticalVelocity < 0f)
                            _verticalVelocity = -2f;

                        if (!menuOpen && GameInput.IsJumpPressed())
                        {
                            _verticalVelocity = Mathf.Sqrt(pCfg.jumpHeight * 2f * 18f);
                        }
                    }
                    else
                    {
                        _verticalVelocity -= 18f * Time.deltaTime;
                    }

                    Vector3 velocity = _smoothedMoveDir * targetSpeed + Vector3.up * _verticalVelocity;
                    _cc.Move(velocity * Time.deltaTime);
                }

                float horizSpeed = _cc.enabled ? new Vector2(_cc.velocity.x, _cc.velocity.z).magnitude : 0f;
                if (_cc.enabled && _cc.isGrounded && horizSpeed > 0.5f)
                {
                    _footstepTimer -= Time.deltaTime;
                    if (_footstepTimer <= 0f)
                    {
                        AudioManager.Instance?.PlayFootstep();
                        _footstepTimer = IsRunning ? 0.28f : 0.42f;
                    }
                }

                UpdateAnimatorLocomotion(horizSpeed);
            }

            UpdateLeadRopeVisual();
            UpdateScreamRingVisual();
        }

        private void UpdateAnimatorLocomotion(float horizSpeed)
        {
            if (_animator == null || _animator.runtimeAnimatorController == null) return;
            _animator.SetBool(HashIsRiding, false);

            // Walk uses user's "Slow Run" animation cleanly at natural stride speed;
            // Sprint/Run drives "Slow Run" at faster, energetic pace!
            float normalizedParam = 0f;
            if (horizSpeed > 0.25f)
            {
                normalizedParam = IsRunning ? 2.0f : 1.0f;
            }
            _animator.SetFloat(HashSpeed, normalizedParam, 0.10f, Time.deltaTime);
            _animator.speed = IsRunning ? 1.38f : 1.0f;
        }

        private void UpdateLeadRopeVisual()
        {
            if (_leadRope == null) return;
            if (LedHorse != null && LedHorse.gameObject != null)
            {
                _leadRope.enabled = true;
                Vector3 handPos = transform.position + Vector3.up * 1.15f + transform.right * 0.28f + transform.forward * 0.25f;
                _leadRope.SetPosition(0, handPos);
                _leadRope.SetPosition(1, LedHorse.GetHeadLeadWorldPosition());
            }
            else
            {
                _leadRope.enabled = false;
            }
        }

        private void LateUpdate()
        {
            if (_screamAnimTimer > 0f) _screamAnimTimer -= Time.deltaTime;
            if (IsMounted && MountedHorse != null)
            {
                transform.position = MountedHorse.GetRideSeatWorldPosition();
                transform.rotation = MountedHorse.transform.rotation;
            }
            UpdateThirdPersonCamera();
        }

        public void TriggerInteractAnimation()
        {
            // Light feedback sound/motion handled cleanly without fighting Animator
        }

        private void TryScream(PlayerBalanceConfig pCfg)
        {
            if (Time.time < _nextScreamAllowedTime) return;

            _nextScreamAllowedTime = Time.time + pCfg.screamCooldownSec;
            _screamAnimTimer = 0.85f;
            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                _animator.SetTrigger(HashScream);
            }
            if (_screamRing != null)
            {
                _screamRing.gameObject.SetActive(true);
                _screamRing.localScale = new Vector3(0.5f, 0.02f, 0.5f);
            }
            AudioManager.Instance?.PlayScream();
            GameEvents.RaisePlayerScream();
        }

        private void UpdateScreamRingVisual()
        {
            if (_screamRing == null || !_screamRing.gameObject.activeSelf) return;
            if (_screamAnimTimer > 0f)
            {
                float progress = 1f - (_screamAnimTimer / 0.85f);
                float radius = Mathf.Lerp(1.2f, 14f, progress);
                _screamRing.localScale = new Vector3(radius, 0.02f, radius);
            }
            else
            {
                _screamRing.gameObject.SetActive(false);
            }
        }

        private void UpdateThirdPersonCamera()
        {
            if (cameraTransform == null) return;

            if (IsSleeping)
            {
                Vector3 bedFocus = _activeBedWorldPos + Vector3.up * 0.65f;
                Vector3 sleepCamPos = _activeBedWorldPos + new Vector3(2.15f, 2.05f, -1.55f);
                cameraTransform.position = Vector3.Lerp(cameraTransform.position, sleepCamPos, Time.deltaTime * 4f);
                cameraTransform.LookAt(bedFocus);
                return;
            }

            float targetDist = IsMounted ? cameraDistance + 1.4f : (IsInsideHouse ? 2.55f : cameraDistance);
            float targetH = IsMounted ? cameraHeight + 0.55f : (IsInsideHouse ? 1.58f : cameraHeight);
            Vector3 focusOrigin = IsMounted && MountedHorse != null ? MountedHorse.transform.position : transform.position;
            Vector3 targetFocus = focusOrigin + Vector3.up * targetH;

            _smoothedFocusPoint = Vector3.SmoothDamp(_smoothedFocusPoint, targetFocus, ref _focusPointVelocity, cameraFollowSmoothTime);

            Quaternion camRot = Quaternion.Euler(_currentCameraPitch, _currentCameraYaw, 0f);
            Vector3 camBackDir = -(camRot * Vector3.forward);
            float safeDist = targetDist;

            // Wall collision spherecast so the camera smoothly avoids clipping through farmhouse & room walls
            if (Physics.SphereCast(_smoothedFocusPoint, 0.24f, camBackDir, out RaycastHit hit, targetDist, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!hit.collider.transform.IsChildOf(transform) &&
                    (MountedHorse == null || !hit.collider.transform.IsChildOf(MountedHorse.transform)))
                {
                    safeDist = Mathf.Clamp(hit.distance - 0.15f, 0.75f, targetDist);
                }
            }

            Vector3 desiredPos = _smoothedFocusPoint + camBackDir * safeDist;
            if (desiredPos.y < 0.65f) desiredPos.y = 0.65f;
            if (IsInsideHouse && desiredPos.y > 3.45f) desiredPos.y = 3.45f;

            cameraTransform.position = desiredPos;
            cameraTransform.LookAt(_smoothedFocusPoint);
        }
    }
}
