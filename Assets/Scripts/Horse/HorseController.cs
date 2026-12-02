using UnityEngine;
using HorseFarm.Core;
using HorseFarm.Player;
using HorseFarm.Audio;

namespace HorseFarm.Horse
{
    public enum HorseAIState
    {
        Wander,
        Follow,
        Interact,
        Flee,
        Panic,
        Led,
        Ridden,
        Stolen
    }

    public class HorseController : MonoBehaviour
    {
        public HorseData Data;
        public HorseAIState CurrentState = HorseAIState.Wander;

        public Vector3 PastureCenter = new Vector3(0f, 0f, 2f);
        public Vector2 PastureExtents = new Vector2(11.5f, 7.2f);

        public bool IsRidden { get; private set; }
        public bool IsLed => _leaderTransform != null;
        public bool IsBeingStolen => _thiefTransform != null;

        private Animator _animator;
        private Transform _rootMotionBone;
        private Transform _seatAnchor;
        private Transform _saddleBackBone;
        private Transform _headAnchor;
        private Collider _myCollider;
        private bool _ignoredPlayerCollision;

        private Transform _leaderTransform;
        private Transform _thiefTransform;

        private Vector3 _targetPosition;
        private float _stateTimer;
        private bool _isGrazing;
        private float _grazeDurationTimer;
        private float _idlePauseBeforeWalkTimer;
        private float _interactTimer;
        private float _lastInteractionRealtime;

        // Riding physics
        private float _rideVerticalVelocity;
        private bool _rideGrounded = true;
        private float _rideTrustTimer;
        private float _leadTrustTimer;
        private float _hoofstepTimer;

        // Fence-jump arc when led/stolen across a fence
        private bool _isStolenJumpingFence;
        private float _stolenJumpElapsed;
        private float _stolenJumpCooldown;
        private float _stolenJumpArcY;

        private static readonly int HashSpeed = Animator.StringToHash("Speed");
        private static readonly int HashIsGrazing = Animator.StringToHash("IsGrazing");
        private static readonly int HashRearUp = Animator.StringToHash("RearUp");

        private const float SingleGrazeTotalDuration = (1.6333f + 3.3333f) / 0.9f;

        private void Awake()
        {
            _animator = GetComponentInChildren<Animator>();
            if (_animator != null)
            {
                _animator.applyRootMotion = false;
                _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            _myCollider = GetComponent<Collider>();
            CacheRigAnchors();
        }

        private void CacheRigAnchors()
        {
            Transform[] all = GetComponentsInChildren<Transform>(true);
            foreach (Transform t in all)
            {
                if (t.name == "Root_Motion") _rootMotionBone = t;
                else if (t.name == "Chest_Pull") _seatAnchor = t;
                else if (t.name == "Saddle_MCH_Back_end") _saddleBackBone = t;
                else if (t.name == "Head") _headAnchor = t;
            }
        }

        private void Start()
        {
            _lastInteractionRealtime = Time.time;
            EnsureIgnorePlayerCollision();
            PickNewWanderTarget();
            _stateTimer = Random.Range(5f, 9f);
        }

        private void LateUpdate()
        {
            if (_rootMotionBone != null)
            {
                _rootMotionBone.localPosition = Vector3.zero;
            }
        }

        public void Initialize(HorseData data, Vector3 pastureCenter, Vector2 pastureExtents)
        {
            Data = data;
            PastureCenter = pastureCenter;
            PastureExtents = new Vector2(Mathf.Min(pastureExtents.x, 11.5f), Mathf.Min(pastureExtents.y, 7.2f));
            _lastInteractionRealtime = Time.time;
            CacheRigAnchors();
            EnsureIgnorePlayerCollision();
            PickNewWanderTarget();
            _stateTimer = Random.Range(5f, 9f);
        }

        public Vector3 GetRideSeatWorldPosition()
        {
            // Sit cleanly ON TOP of the horse's back (saddle top surface is at ~1.79m above horse root)
            if (_seatAnchor != null && _saddleBackBone != null)
            {
                Vector3 saddleMid = Vector3.Lerp(_seatAnchor.position, _saddleBackBone.position, 0.45f);
                float seatY = Mathf.Max(saddleMid.y + 0.28f, transform.position.y + 1.80f);
                return new Vector3(saddleMid.x, seatY, saddleMid.z);
            }
            if (_seatAnchor != null)
            {
                Vector3 p = _seatAnchor.position - transform.forward * 0.16f;
                p.y = Mathf.Max(p.y + 0.28f, transform.position.y + 1.80f);
                return p;
            }
            return transform.position + Vector3.up * 1.80f + transform.forward * 0.08f;
        }

        public Vector3 GetHeadLeadWorldPosition()
        {
            if (_headAnchor != null)
                return _headAnchor.position;
            return transform.position + Vector3.up * 1.45f + transform.forward * 0.95f;
        }

        public void SetRidden(bool ridden)
        {
            IsRidden = ridden;
            if (ridden)
            {
                _leaderTransform = null;
                _thiefTransform = null;
                _isGrazing = false;
                _interactTimer = 0f;
                _rideTrustTimer = 0f;
                CurrentState = HorseAIState.Ridden;
                _lastInteractionRealtime = Time.time;
            }
            else
            {
                CurrentState = HorseAIState.Wander;
                Vector3 p = transform.position;
                p.y = 0f;
                transform.position = p;
                _rideVerticalVelocity = 0f;
                _rideGrounded = true;
                UpdateAnimator(0f, false);
            }
        }

        public void SetLedBy(Transform leader)
        {
            _leaderTransform = leader;
            _leadTrustTimer = 0f;
            if (leader != null)
            {
                _isGrazing = false;
                _interactTimer = 0f;
                CurrentState = HorseAIState.Led;
                _lastInteractionRealtime = Time.time;
            }
            else if (!IsRidden && !IsBeingStolen)
            {
                CurrentState = HorseAIState.Wander;
            }
        }

        public void SetStolenBy(Transform thief)
        {
            _thiefTransform = thief;
            if (thief != null)
            {
                _leaderTransform = null;
                _isGrazing = false;
                _interactTimer = 0f;
                CurrentState = HorseAIState.Stolen;
            }
            else if (!IsRidden && !IsLed)
            {
                _isStolenJumpingFence = false;
                _stolenJumpArcY = 0f;
                Vector3 p = transform.position;
                p.y = 0f;
                transform.position = p;
                CurrentState = HorseAIState.Wander;
            }
        }

        public void DriveWhileRidden(Vector3 moveDir, bool isSprint, bool jumpPressed, float deltaTime)
        {
            if (Data == null) return;
            CurrentState = HorseAIState.Ridden;
            _lastInteractionRealtime = Time.time;

            float sickMult = Data.isSick ? 0.6f : 1.0f;
            float speedBonus = 1f + (Data.genes.speed - 10) * 0.025f;
            float walkSpd = 4.6f * speedBonus * sickMult;
            float gallopSpd = 9.4f * speedBonus * sickMult;
            float targetSpeed = isSprint ? gallopSpd : walkSpd;

            if (moveDir.sqrMagnitude > 0.02f)
            {
                Vector3 dir = moveDir.normalized;
                Quaternion targetRot = Quaternion.LookRotation(dir);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, deltaTime * 7.5f);

                Vector3 step = dir * (targetSpeed * deltaTime);
                Vector3 nextPos = transform.position + step;
                nextPos.x = Mathf.Clamp(nextPos.x, -58f, 58f);
                nextPos.z = Mathf.Clamp(nextPos.z, -58f, 58f);

                if (!IsDirectionBlocked(transform.position, dir, 1.35f))
                {
                    transform.position = new Vector3(nextPos.x, transform.position.y, nextPos.z);
                }

                UpdateAnimator(isSprint ? 3.0f : 1.75f, false);

                // Hoofsteps
                _hoofstepTimer -= deltaTime;
                if (_rideGrounded && _hoofstepTimer <= 0f)
                {
                    AudioManager.Instance?.PlayFootstep();
                    _hoofstepTimer = isSprint ? 0.22f : 0.36f;
                }

                // Riding together builds trust over time!
                _rideTrustTimer += deltaTime;
                if (_rideTrustTimer >= 5.0f)
                {
                    _rideTrustTimer = 0f;
                    GainBondTrust(2f, "♥ +2 Sevgi (Binicilik)");
                }
            }
            else
            {
                UpdateAnimator(0f, false);
            }

            // Horse Jump
            if (_rideGrounded)
            {
                if (jumpPressed)
                {
                    _rideVerticalVelocity = 7.2f;
                    _rideGrounded = false;
                    AudioManager.Instance?.PlaySnort();
                }
            }
            else
            {
                _rideVerticalVelocity -= 18f * deltaTime;
                Vector3 pos = transform.position;
                pos.y += _rideVerticalVelocity * deltaTime;
                if (pos.y <= 0f)
                {
                    pos.y = 0f;
                    _rideVerticalVelocity = 0f;
                    _rideGrounded = true;
                }
                transform.position = pos;
            }
        }

        private void GainBondTrust(float amount, string feedbackLabel)
        {
            if (Data == null || DataManager.Instance == null) return;
            float prev = Data.trust;
            var rarityCfg = DataManager.Instance.GetRaritySetting(Data.rarity);
            Data.trust = Mathf.Clamp(Data.trust + amount * rarityCfg.trustMultiplier, 0f, 100f);
            if (Data.trust > prev + 0.1f)
            {
                AudioManager.Instance?.PlayNeigh();
                GameEvents.RaiseWorldFeedback(transform.position + Vector3.up * 2.4f, feedbackLabel, new Color(1f, 0.45f, 0.65f));
                GameEvents.RaiseHorsesChanged();
                HorseFarm.Economy.QuestSystem.RecordAction(GameManager.Instance.State, DataManager.Instance, "trust", 0);
            }
        }

        private void EnsureIgnorePlayerCollision()
        {
            if (_ignoredPlayerCollision) return;
            if (_myCollider == null) _myCollider = GetComponent<Collider>();
            if (_myCollider != null && PlayerController.Instance != null && PlayerController.Instance.CharacterCtrl != null)
            {
                Physics.IgnoreCollision(_myCollider, PlayerController.Instance.CharacterCtrl, true);
                _ignoredPlayerCollision = true;
            }
        }

        public void TickNeeds(float deltaTime, NeedsBalanceConfig needsCfg, RaritySettingConfig rarityCfg)
        {
            if (Data == null || needsCfg == null) return;

            float dtMin = deltaTime / 60f;
            Data.hunger = Mathf.Clamp(Data.hunger + needsCfg.hungerIncreasePerMin * dtMin, 0f, 100f);
            Data.thirst = Mathf.Clamp(Data.thirst + needsCfg.thirstIncreasePerMin * dtMin, 0f, 100f);

            if (Data.hunger >= needsCfg.criticalThreshold || Data.thirst >= needsCfg.criticalThreshold)
            {
                float lossRate = (Data.hunger >= 99f || Data.thirst >= 99f)
                    ? needsCfg.trustLossHighNeedsPerMin * 2.5f
                    : needsCfg.trustLossHighNeedsPerMin;
                Data.trust = Mathf.Clamp(Data.trust - lossRate * dtMin, 0f, 100f);
            }
            else if (Time.time - _lastInteractionRealtime > 45f && !IsRidden && !IsLed)
            {
                Data.trust = Mathf.Clamp(Data.trust - needsCfg.trustLossNoInteractionPerMin * dtMin, 0f, 100f);
            }

            // Sickness trust drain & periodic sickness roll
            if (Data.isSick)
            {
                Data.trust = Mathf.Clamp(Data.trust - 2.5f * dtMin, 0f, 100f);
            }
            else
            {
                Data.sickCheckTimer -= deltaTime;
                if (Data.sickCheckTimer <= 0f)
                {
                    Data.sickCheckTimer = Random.Range(70f, 120f);
                    float chance = 0.08f;
                    if (Data.hunger >= needsCfg.criticalThreshold || Data.thirst >= needsCfg.criticalThreshold)
                        chance += 0.22f;
                    if (GameManager.Instance != null && GameManager.Instance.ActiveManurePiles.Count >= 2)
                        chance += 0.18f;

                    if (Random.value < chance)
                    {
                        Data.isSick = true;
                        AudioManager.Instance?.PlaySnort();
                        if (DataManager.Instance != null)
                        {
                            GameEvents.RaiseNotification(DataManager.Instance.Tr("notify_horse_got_sick", Data.name));
                            GameEvents.RaiseWorldFeedback(transform.position + Vector3.up * 2.4f, "✚ HASTALANDI!", new Color(0.75f, 0.3f, 0.95f));
                        }
                        GameEvents.RaiseHorsesChanged();
                    }
                }
            }

            // Post-feeding manure drop countdown
            if (Data.hasPendingManure && !IsRidden)
            {
                Data.pendingManureTimer -= deltaTime;
                if (Data.pendingManureTimer <= 0f)
                {
                    Data.hasPendingManure = false;
                    GameManager.Instance?.SpawnManureBehindHorse(this);
                }
            }

            if (Data.isPanicking)
            {
                Data.panicRemainingSec -= deltaTime;
                float panicLoss = DataManager.Instance?.Balance?.ai != null
                    ? DataManager.Instance.Balance.ai.panicTrustLossPerSec
                    : 5f;
                Data.trust = Mathf.Clamp(Data.trust - panicLoss * deltaTime, 0f, 100f);
                if (Data.panicRemainingSec <= 0f)
                {
                    Data.isPanicking = false;
                    Data.panicRemainingSec = 0f;
                }
            }
        }

        public void TickAI(float deltaTime, Transform playerTransform, bool playerIsRunning, bool isDangerActive, Vector3 dangerPosition)
        {
            if (Data == null) return;
            EnsureIgnorePlayerCollision();

            // When ridden, PlayerController drives the horse directly via DriveWhileRidden
            if (IsRidden)
            {
                CurrentState = HorseAIState.Ridden;
                return;
            }

            // When being stolen by a Thief — exit cleanly through the open south gate OR jump over any fence (never clip!)
            if (_thiefTransform != null)
            {
                CurrentState = HorseAIState.Stolen;
                if (_stolenJumpCooldown > 0f) _stolenJumpCooldown -= deltaTime;

                if (_isStolenJumpingFence)
                {
                    _stolenJumpElapsed += deltaTime;
                    float jt = Mathf.Clamp01(_stolenJumpElapsed / 0.68f);
                    _stolenJumpArcY = 4f * 1.75f * jt * (1f - jt);
                    if (jt >= 1f)
                    {
                        _isStolenJumpingFence = false;
                        _stolenJumpArcY = 0f;
                    }
                }
                else
                {
                    _stolenJumpArcY = 0f;
                }

                // If horse is still inside pasture while thief is heading out or outside the south gate, steer through gate center (0, 0, -10.4) first!
                bool horseInside = transform.position.x >= -15.6f && transform.position.x <= 15.6f
                                   && transform.position.z >= -9.8f && transform.position.z <= 13.8f;
                bool thiefPastGate = _thiefTransform.position.z < -9.2f;

                Vector3 followGoal;
                if (horseInside && thiefPastGate && Mathf.Abs(transform.position.x) > 2.2f)
                {
                    followGoal = new Vector3(0f, 0f, -8.0f);
                }
                else if (horseInside && thiefPastGate)
                {
                    followGoal = new Vector3(0f, 0f, -11.2f);
                }
                else
                {
                    followGoal = _thiefTransform.position - _thiefTransform.forward * 2.2f;
                    followGoal.y = 0f;
                }

                Vector3 flatCur = new Vector3(transform.position.x, 0f, transform.position.z);
                float d = Vector3.Distance(flatCur, followGoal);
                if (d > 0.35f)
                {
                    Vector3 dir = followGoal - flatCur;
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 0.01f)
                    {
                        Vector3 normDir = dir.normalized;
                        if (!_isStolenJumpingFence && _stolenJumpCooldown <= 0f && IsFenceDirectlyAhead(flatCur, normDir, 1.55f))
                        {
                            _isStolenJumpingFence = true;
                            _stolenJumpElapsed = 0f;
                            _stolenJumpCooldown = 1.25f;
                            AudioManager.Instance?.PlaySnort();
                        }

                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(normDir), deltaTime * 7f);
                    }

                    float stealSpeed = _isStolenJumpingFence ? 4.4f : (d > 3.5f ? 3.9f : 3.2f);
                    Vector3 nextFlat = Vector3.MoveTowards(flatCur, followGoal, stealSpeed * deltaTime);
                    transform.position = new Vector3(nextFlat.x, _stolenJumpArcY, nextFlat.z);
                    UpdateAnimator(_isStolenJumpingFence ? 2.6f : 1.7f, false);
                }
                else
                {
                    transform.position = new Vector3(transform.position.x, _stolenJumpArcY, transform.position.z);
                    UpdateAnimator(0f, false);
                }
                return;
            }

            // When being led on a walk by the player ("At Gezdirme")
            if (_leaderTransform != null)
            {
                CurrentState = HorseAIState.Led;
                _lastInteractionRealtime = Time.time;
                Vector3 leadTarget = _leaderTransform.position - _leaderTransform.forward * 2.3f + _leaderTransform.right * 0.65f;
                leadTarget.y = transform.position.y;
                float dist = Vector3.Distance(transform.position, leadTarget);

                if (dist > 0.65f)
                {
                    float spd = (dist > 5.0f ? 5.2f : (dist > 2.2f ? 3.6f : 2.3f)) * (Data.isSick ? 0.65f : 1f);
                    Vector3 dir = (leadTarget - transform.position);
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 0.01f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir.normalized), deltaTime * 6f);
                    transform.position = Vector3.MoveTowards(transform.position, leadTarget, spd * deltaTime);
                    UpdateAnimator(spd > 4.2f ? 2.1f : 1.1f, false);

                    // Walking the horse increases its love/trust every 4.5 seconds!
                    _leadTrustTimer += deltaTime;
                    if (_leadTrustTimer >= 4.5f)
                    {
                        _leadTrustTimer = 0f;
                        GainBondTrust(2.5f, "♥ +2 Sevgi (Gezdirme)");
                        if (DataManager.Instance != null)
                            GameEvents.RaiseNotification(DataManager.Instance.Tr("notify_lead_trust_gain", Data.name));
                    }
                }
                else
                {
                    UpdateAnimator(0f, false);
                }
                return;
            }

            var aiCfg = DataManager.Instance?.Balance?.ai ?? new AIBalanceConfig();
            float sickSpeedMult = Data.isSick ? 0.55f : 1.0f;

            // Priority Order (GDD 5.4): Interact > Panic > Flee > Follow > Wander
            if (_interactTimer > 0f)
            {
                _interactTimer -= deltaTime;
                _isGrazing = false;
                CurrentState = HorseAIState.Interact;
                if (playerTransform != null)
                {
                    Vector3 lookDir = playerTransform.position - transform.position;
                    lookDir.y = 0f;
                    if (lookDir.sqrMagnitude > 0.05f)
                    {
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookDir), deltaTime * 5f);
                    }
                }
                UpdateAnimator(0f, false);
                return;
            }

            if (Data.isPanicking)
            {
                _isGrazing = false;
                CurrentState = HorseAIState.Panic;
                _stateTimer -= deltaTime;
                if (_stateTimer <= 0f || Vector3.Distance(transform.position, _targetPosition) < 1.8f)
                {
                    PickNewWanderTarget();
                    _stateTimer = Random.Range(2.0f, 3.8f);
                }
                if (!MoveTowardsTargetSafe(_targetPosition, 5.5f * sickSpeedMult, deltaTime, playerTransform))
                {
                    PickNewWanderTarget();
                }
                UpdateAnimator(3f, false);
                return;
            }

            float distToPlayer = playerTransform != null ? Vector3.Distance(transform.position, playerTransform.position) : 999f;
            bool fleeFromPlayer = Data.trust < aiCfg.fleeTrustThreshold && playerIsRunning && distToPlayer < aiCfg.fleeRunDistance;
            bool fleeFromDanger = isDangerActive && Vector3.Distance(transform.position, dangerPosition) < 22f;

            if (fleeFromPlayer || fleeFromDanger)
            {
                _isGrazing = false;
                CurrentState = HorseAIState.Flee;
                Vector3 threatPos = fleeFromDanger ? dangerPosition : (playerTransform != null ? playerTransform.position : PastureCenter);
                Vector3 awayDir = (transform.position - threatPos);
                awayDir.y = 0f;
                if (awayDir.sqrMagnitude < 0.01f) awayDir = transform.forward;
                Vector3 fleeTarget = ClampToPasture(transform.position + awayDir.normalized * 7f);
                MoveTowardsTargetSafe(fleeTarget, 4.5f * sickSpeedMult, deltaTime, playerTransform);
                UpdateAnimator(2.5f, false);
                return;
            }

            if (Data.trust >= aiCfg.followTrustThreshold && distToPlayer <= aiCfg.followMaxDistance && Data.hunger < 99f && Data.thirst < 99f)
            {
                _isGrazing = false;
                CurrentState = HorseAIState.Follow;
                float stopDist = Mathf.Max(aiCfg.followStopDistance, 3.0f);
                if (distToPlayer > stopDist && playerTransform != null)
                {
                    Vector3 toHorse = (transform.position - playerTransform.position);
                    toHorse.y = 0f;
                    if (toHorse.sqrMagnitude < 0.01f) toHorse = -playerTransform.forward;
                    Vector3 followPoint = playerTransform.position + toHorse.normalized * (stopDist - 0.2f);
                    followPoint.y = 0f;
                    float spd = (distToPlayer > 6.5f ? 4.0f : 2.2f) * sickSpeedMult;
                    MoveTowardsTargetSafe(followPoint, spd, deltaTime, playerTransform);
                    UpdateAnimator(distToPlayer > 6.5f ? 2f : 1f, false);
                }
                else
                {
                    UpdateAnimator(0f, false);
                }
                return;
            }

            // Default: Wander & Single-Shot Grazing
            CurrentState = HorseAIState.Wander;

            if (distToPlayer < 2.3f && !_isGrazing)
            {
                UpdateAnimator(0f, false);
                return;
            }

            if (_isGrazing)
            {
                _grazeDurationTimer -= deltaTime;

                bool animFinished = _grazeDurationTimer <= 0f;
                if (_animator != null && _animator.runtimeAnimatorController != null)
                {
                    AnimatorStateInfo stInfo = _animator.GetCurrentAnimatorStateInfo(0);
                    if (stInfo.IsName("Graze") && stInfo.normalizedTime >= 0.97f && !_animator.IsInTransition(0))
                    {
                        animFinished = true;
                    }
                }

                if (animFinished)
                {
                    _isGrazing = false;
                    _idlePauseBeforeWalkTimer = Random.Range(1.2f, 2.4f);
                    UpdateAnimator(0f, false);
                    PickNewWanderTarget();
                    _stateTimer = Random.Range(6f, 10f);
                }
                else
                {
                    UpdateAnimator(0f, true);
                }
            }
            else if (_idlePauseBeforeWalkTimer > 0f)
            {
                _idlePauseBeforeWalkTimer -= deltaTime;
                UpdateAnimator(0f, false);
            }
            else
            {
                _stateTimer -= deltaTime;
                float dist = Vector3.Distance(transform.position, _targetPosition);
                if (dist < 1.25f || _stateTimer <= 0f)
                {
                    _isGrazing = true;
                    _grazeDurationTimer = SingleGrazeTotalDuration;
                    UpdateAnimator(0f, true);
                }
                else
                {
                    if (!MoveTowardsTargetSafe(_targetPosition, 1.75f * sickSpeedMult, deltaTime, playerTransform))
                    {
                        PickNewWanderTarget();
                        _stateTimer = Random.Range(5f, 8f);
                    }
                    else
                    {
                        UpdateAnimator(1f, false);
                    }
                }
            }
        }

        public void TriggerInteractReaction(bool rearUp = false, string feedbackText = null, Color? feedbackColor = null)
        {
            _lastInteractionRealtime = Time.time;
            _interactTimer = 2.0f;
            _isGrazing = false;
            CurrentState = HorseAIState.Interact;
            if (_animator != null && rearUp)
            {
                _animator.SetTrigger(HashRearUp);
            }
            AudioManager.Instance?.PlayNeigh();
            string label = string.IsNullOrEmpty(feedbackText) ? "♪ Kişneme!" : feedbackText;
            Color col = feedbackColor ?? new Color(1f, 0.88f, 0.35f);
            GameEvents.RaiseWorldFeedback(transform.position + Vector3.up * 2.4f, label, col);
        }

        public void TriggerPanic(float durationSec)
        {
            if (Data == null) return;
            Data.isPanicking = true;
            Data.panicRemainingSec = durationSec;
            _isGrazing = false;
            CurrentState = HorseAIState.Panic;
            if (_animator != null)
            {
                _animator.SetTrigger(HashRearUp);
            }
            AudioManager.Instance?.PlayNeigh();
            GameEvents.RaiseWorldFeedback(transform.position + Vector3.up * 2.4f, "⚠ PANİK!", new Color(1f, 0.3f, 0.25f));
        }

        private bool MoveTowardsTargetSafe(Vector3 target, float speed, float deltaTime, Transform playerTransform)
        {
            Vector3 current = transform.position;
            target.y = current.y;
            Vector3 desiredDir = target - current;
            desiredDir.y = 0f;
            if (desiredDir.sqrMagnitude < 0.02f) return true;
            desiredDir.Normalize();

            if (GameManager.Instance != null)
            {
                var allHorses = GameManager.Instance.SpawnedHorses;
                for (int i = 0; i < allHorses.Count; i++)
                {
                    var other = allHorses[i];
                    if (other == null || other == this) continue;
                    Vector3 diff = current - other.transform.position;
                    diff.y = 0f;
                    float dist = diff.magnitude;
                    if (dist < 2.4f && dist > 0.001f)
                    {
                        desiredDir = (desiredDir + diff.normalized * ((2.4f - dist) * 1.2f)).normalized;
                    }
                }
            }

            if (playerTransform != null)
            {
                Vector3 fromPlayer = current - playerTransform.position;
                fromPlayer.y = 0f;
                float pDist = fromPlayer.magnitude;
                if (pDist < 2.2f && pDist > 0.001f)
                {
                    if (Vector3.Dot(desiredDir, -fromPlayer.normalized) > 0.1f)
                    {
                        return false;
                    }
                }
            }

            float[] candidateAngles = { 0f, 35f, -35f, 70f, -70f, 110f, -110f };
            Vector3 chosenDir = Vector3.zero;
            bool foundClear = false;
            float checkDist = Mathf.Max(1.45f, speed * deltaTime * 2.5f);

            for (int i = 0; i < candidateAngles.Length; i++)
            {
                Vector3 testDir = Quaternion.Euler(0f, candidateAngles[i], 0f) * desiredDir;
                Vector3 nextPos = current + testDir * (speed * deltaTime);
                if (!IsDirectionBlocked(current, testDir, checkDist) && !IsPositionOverlappingObstacle(nextPos))
                {
                    chosenDir = testDir;
                    foundClear = true;
                    break;
                }
            }

            if (!foundClear)
            {
                return false;
            }

            Quaternion targetRot = Quaternion.LookRotation(chosenDir);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, deltaTime * 5.0f);
            transform.position = current + chosenDir * (speed * deltaTime);
            return true;
        }

        private bool IsFenceDirectlyAhead(Vector3 flatPos, Vector3 flatDir, float checkDist)
        {
            Vector3 origin = new Vector3(flatPos.x, 0.85f, flatPos.z);
            RaycastHit[] hits = Physics.RaycastAll(origin, flatDir, checkDist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;
                if (col.gameObject.name.Contains("Fence") ||
                    (col.transform.parent != null && col.transform.parent.name.Contains("Fence")))
                {
                    return true;
                }
            }
            return false;
        }

        private bool IsDirectionBlocked(Vector3 originPos, Vector3 dir, float checkDist)
        {
            Vector3 rayOrigin = originPos + Vector3.up * 0.85f;
            RaycastHit[] hits = Physics.SphereCastAll(rayOrigin, 0.55f, dir, checkDist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (IsObstacleCollider(col))
                    return true;
            }
            return false;
        }

        private bool IsPositionOverlappingObstacle(Vector3 testPos)
        {
            Vector3 center = testPos + Vector3.up * 0.9f;
            Collider[] overlaps = Physics.OverlapSphere(center, 0.65f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < overlaps.Length; i++)
            {
                if (IsObstacleCollider(overlaps[i]))
                    return true;
            }
            return false;
        }

        private bool IsObstacleCollider(Collider col)
        {
            if (col == null) return false;
            if (col == _myCollider || col.transform.IsChildOf(transform)) return false;
            if (col.gameObject.name == "FarmGround") return false;
            if (col.GetComponent<HorseFarm.World.ManurePile>() != null) return false;
            if (PlayerController.Instance != null && col.transform.IsChildOf(PlayerController.Instance.transform)) return false;
            return true;
        }

        private void PickNewWanderTarget()
        {
            for (int attempt = 0; attempt < 12; attempt++)
            {
                float rx = Random.Range(-PastureExtents.x, PastureExtents.x);
                float rz = Random.Range(-PastureExtents.y, PastureExtents.y);
                Vector3 candidate = new Vector3(PastureCenter.x + rx, transform.position.y, PastureCenter.z + rz);
                if (Vector3.Distance(candidate, transform.position) > 3.5f && !IsPositionOverlappingObstacle(candidate))
                {
                    _targetPosition = candidate;
                    return;
                }
            }
            _targetPosition = PastureCenter;
        }

        private Vector3 ClampToPasture(Vector3 pos)
        {
            pos.x = Mathf.Clamp(pos.x, PastureCenter.x - PastureExtents.x, PastureCenter.x + PastureExtents.x);
            pos.z = Mathf.Clamp(pos.z, PastureCenter.z - PastureExtents.y, PastureCenter.z + PastureExtents.y);
            return pos;
        }

        private void UpdateAnimator(float speedParam, bool grazing)
        {
            if (_animator == null || _animator.runtimeAnimatorController == null) return;
            _animator.speed = grazing ? 0.9f : (Data != null && Data.isSick ? 0.72f : 1.0f);
            _animator.SetFloat(HashSpeed, speedParam);
            _animator.SetBool(HashIsGrazing, grazing);
        }

        public string GetStateDisplayKey()
        {
            switch (CurrentState)
            {
                case HorseAIState.Follow: return "horse_state_follow";
                case HorseAIState.Interact: return "horse_state_interact";
                case HorseAIState.Flee: return "horse_state_flee";
                case HorseAIState.Panic: return "horse_state_panic";
                case HorseAIState.Led: return "horse_state_led";
                case HorseAIState.Ridden: return "horse_state_ridden";
                case HorseAIState.Stolen: return "horse_state_stolen";
                default: return "horse_state_wander";
            }
        }
    }
}
