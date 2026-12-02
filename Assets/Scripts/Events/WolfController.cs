using UnityEngine;

namespace HorseFarm.Events
{
    public class WolfController : MonoBehaviour
    {
        private Animator _animator;
        private Transform _rootJoint;
        private Transform _ikRootJoint;
        private Vector3 _rootBindLocalPos;
        private Vector3 _ikRootBindLocalPos;

        private Vector3 _targetPos;
        private float _speed = 3.0f;
        private bool _isFleeing;
        private float _flinchTimer;
        private float _fleeLifetime;

        private static readonly int HashFlinch = Animator.StringToHash("Flinch");
        private static readonly int HashSpeed = Animator.StringToHash("Speed");

        private void Awake()
        {
            _animator = GetComponentInChildren<Animator>();
            if (_animator != null)
            {
                _animator.applyRootMotion = false;
                _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            CacheRootJoints();
        }

        private void CacheRootJoints()
        {
            Transform[] all = GetComponentsInChildren<Transform>(true);
            foreach (Transform t in all)
            {
                if (t.name == "root_joint")
                {
                    _rootJoint = t;
                    _rootBindLocalPos = t.localPosition;
                }
                else if (t.name == "IK_root_joint")
                {
                    _ikRootJoint = t;
                    _ikRootBindLocalPos = t.localPosition;
                }
            }
        }

        public void Setup(Vector3 targetBarnPos, float moveSpeed)
        {
            _targetPos = targetBarnPos;
            _speed = Mathf.Max(2.6f, moveSpeed);
            _isFleeing = false;

            // Face target immediately on spawn so there is zero initial turn delay
            Vector3 dir = targetBarnPos - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(dir.normalized);

            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                _animator.SetFloat(HashSpeed, _speed);
                _animator.speed = Mathf.Clamp(_speed / 3.0f, 0.9f, 1.5f);
            }
        }

        public void SetFleeing(Vector3 awayPosition)
        {
            _isFleeing = true;
            _targetPos = awayPosition;
            _speed = 8.5f;
            _flinchTimer = 0f;
            _fleeLifetime = 0f;
        }

        private void Update()
        {
            // Keep running away autonomously after DangerEventManager releases ActiveWolf
            if (_isFleeing)
            {
                _fleeLifetime += Time.deltaTime;
                TickWolf(Time.deltaTime);
                if (_fleeLifetime > 12f)
                    Destroy(gameObject);
            }
        }

        public void TriggerFlinch()
        {
            _flinchTimer = 0.55f;
            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                _animator.speed = 1.15f;
                _animator.SetTrigger(HashFlinch);
            }
        }

        public void TickWolf(float deltaTime)
        {
            if (_flinchTimer > 0f)
            {
                _flinchTimer -= deltaTime;
                // Step back slightly during flinch
                transform.position -= transform.forward * (1.2f * deltaTime);
                return;
            }

            Vector3 pos = transform.position;
            Vector3 target = new Vector3(_targetPos.x, pos.y, _targetPos.z);
            Vector3 dir = target - pos;
            dir.y = 0f;

            if (dir.sqrMagnitude > 0.02f)
            {
                Quaternion targetRot = Quaternion.LookRotation(dir.normalized);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, deltaTime * 9f);
                transform.position = Vector3.MoveTowards(pos, target, _speed * deltaTime);
            }

            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                _animator.SetFloat(HashSpeed, _speed);
                _animator.speed = Mathf.Clamp(_speed / 3.2f, 0.95f, 1.65f);
            }

            if (_isFleeing && Vector3.Distance(transform.position, target) < 2.5f)
            {
                Destroy(gameObject);
            }
        }

        private void LateUpdate()
        {
            // Lock horizontal root motion displacement on Synty dog rig so the run loop never slides forward and snaps back (fixes delayed/stuttering run)
            if (_rootJoint != null)
            {
                Vector3 lp = _rootJoint.localPosition;
                _rootJoint.localPosition = new Vector3(_rootBindLocalPos.x, lp.y, _rootBindLocalPos.z);
            }
            if (_ikRootJoint != null)
            {
                Vector3 lp = _ikRootJoint.localPosition;
                _ikRootJoint.localPosition = new Vector3(_ikRootBindLocalPos.x, lp.y, _ikRootBindLocalPos.z);
            }
        }
    }
}
