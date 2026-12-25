using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HommClone.Creatures
{
    /// <summary>
    /// Universal combat animation driver for CreatureStack visuals.
    /// Drives an Animator when a valid RuntimeAnimatorController and matching parameter exist,
    /// and cleanly returns false otherwise so unrigged/procedural units keep their classic animations
    /// with zero console warnings and zero Inspector setup required.
    /// </summary>
    public class UnitAnimationDriver : MonoBehaviour
    {
        public const string ParamIsMoving = "IsMoving";
        public const string ParamAttack = "Attack";
        public const string ParamCast = "Cast";
        public const string ParamHit = "Hit";
        public const string ParamDie = "Die";

        private static readonly int HashIsMoving = Animator.StringToHash(ParamIsMoving);
        private static readonly int HashAttack = Animator.StringToHash(ParamAttack);
        private static readonly int HashCast = Animator.StringToHash(ParamCast);
        private static readonly int HashHit = Animator.StringToHash(ParamHit);
        private static readonly int HashDie = Animator.StringToHash(ParamDie);

        private Transform _searchRoot;
        private Animator _animator;
        private RuntimeAnimatorController _cachedController;
        private readonly Dictionary<int, AnimatorControllerParameterType> _validParams =
            new Dictionary<int, AnimatorControllerParameterType>();
        private bool _paramsCached;
        private TroopAnimator _troopAnimator; // For troops built in code

        public Animator Animator => _animator;
        public float LastAttackHitDelay { get; private set; } = 0.35f;
        public float LastCastDelay { get; private set; } = 0.4f;

        /// <summary>
        /// True only when an Animator with an assigned RuntimeAnimatorController is present.
        /// </summary>
        public bool HasValidAnimator => _animator != null && _animator.runtimeAnimatorController != null;

        public bool HasMovingParam => HasParameter(HashIsMoving, AnimatorControllerParameterType.Bool);
        public bool HasAttackParam => HasParameter(HashAttack, AnimatorControllerParameterType.Trigger);
        public bool HasCastParam => HasParameter(HashCast, AnimatorControllerParameterType.Trigger);
        public bool HasHitParam => HasParameter(HashHit, AnimatorControllerParameterType.Trigger);
        public bool HasDieParam => HasParameter(HashDie, AnimatorControllerParameterType.Trigger);

        private void Awake()
        {
            RefreshAnimator(_searchRoot);
        }

        private void Start()
        {
            RefreshAnimator(_searchRoot);
        }

        /// <summary>
        /// Re-scans all child Animators under the visual hierarchy and picks the first active
        /// Animator with an assigned RuntimeAnimatorController.
        /// Safe to call immediately after CreatureStack dynamically builds or swaps VisualModel.
        /// </summary>
        public void RefreshAnimator(Transform searchRoot = null)
        {
            if (searchRoot != null)
            {
                _searchRoot = searchRoot;
            }

            Transform root = _searchRoot != null ? _searchRoot : transform;
            _animator = FindBestAnimator(root);
            _troopAnimator = root.GetComponentInChildren<TroopAnimator>(true);
            _cachedController = null;
            _validParams.Clear();
            _paramsCached = false;

            if (_animator != null)
            {
                // Grid combat owns unit world placement; prevent root motion drift.
                _animator.applyRootMotion = false;
                TryCacheParameters();
            }
        }

        private static Animator FindBestAnimator(Transform root)
        {
            if (root == null) return null;

            Animator[] animators = root.GetComponentsInChildren<Animator>(true);
            if (animators == null || animators.Length == 0) return null;

            Animator inactiveFallback = null;
            for (int i = 0; i < animators.Length; i++)
            {
                Animator a = animators[i];
                if (a == null || a.runtimeAnimatorController == null) continue;
                if (a.gameObject.activeInHierarchy)
                {
                    return a;
                }
                if (inactiveFallback == null)
                {
                    inactiveFallback = a;
                }
            }

            return inactiveFallback;
        }

        private bool TryCacheParameters()
        {
            if (_animator == null || _animator.runtimeAnimatorController == null)
            {
                Transform root = _searchRoot != null ? _searchRoot : transform;
                _animator = FindBestAnimator(root);
                if (_animator != null)
                {
                    _animator.applyRootMotion = false;
                }
            }

            if (!HasValidAnimator)
            {
                _validParams.Clear();
                _cachedController = null;
                _paramsCached = false;
                return false;
            }

            if (_paramsCached &&
                _validParams.Count > 0 &&
                _cachedController == _animator.runtimeAnimatorController)
            {
                return true;
            }

            if (!_animator.gameObject.activeInHierarchy || !_animator.isActiveAndEnabled || !_animator.isInitialized)
            {
                return false;
            }

            _validParams.Clear();
            AnimatorControllerParameter[] parameters = _animator.parameters;
            if (parameters != null && parameters.Length > 0)
            {
                for (int i = 0; i < parameters.Length; i++)
                {
                    _validParams[parameters[i].nameHash] = parameters[i].type;
                }
            }

            // Never lock in an empty parameter cache; retry lazily if Animator wasn't ready yet.
            if (_validParams.Count == 0)
            {
                _cachedController = null;
                _paramsCached = false;
                return false;
            }

            _cachedController = _animator.runtimeAnimatorController;
            _paramsCached = true;
            return true;
        }

        private bool HasParameter(int nameHash, AnimatorControllerParameterType expectedType)
        {
            if (!TryCacheParameters()) return false;
            return _validParams.TryGetValue(nameHash, out AnimatorControllerParameterType actualType) &&
                   actualType == expectedType;
        }

        /// <summary>
        /// Updates the "IsMoving" bool when the unit uses an AnimatorController with that parameter, or else lets a troop built in code move.
        /// Returns true if that brings its own sounds.
        /// </summary>
        public bool SetMoving(bool isMoving)
        {
            if (_troopAnimator != null && _troopAnimator.TryMove(isMoving)) return true;
            if (!HasParameter(HashIsMoving, AnimatorControllerParameterType.Bool)) return false;
            _animator.SetBool(HashIsMoving, isMoving);
            return false;
        }

        /// <summary>
        /// Whether the troop is dying and still falls.
        /// </summary>
        public bool IsFalling => _troopAnimator != null && _troopAnimator.IsFalling;

        /// <summary>
        /// Whether an attack, a cast or a reaction to a hit is still playing.
        /// </summary>
        public bool IsBusy
        {
            get
            {
                if (_troopAnimator != null && _troopAnimator.IsPlaying) return true;
                if (_triggeredAt < 0f) return false;
                if (HasValidAnimator && _animator.isActiveAndEnabled)
                {
                    if (Time.time - _triggeredAt < 0.15f || _animator.IsInTransition(0)) return true; // The clip is about to start or to end
                    AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
                    if (!state.loop && state.normalizedTime < 1f) return true;
                }
                _triggeredAt = -1f;
                return false;
            }
        }

        private const float ClipHitShare = 0.39f; // Measured on the Strigoi, whose claw is furthest forward at this point of its attack

        /// <summary>
        /// When the blow of the attack that the Animator was just told to play lands.
        /// </summary>
        private float GetClipHitDelay(float fallback)
        {
            _animator.Update(0f); // Starts the transition now, so that the next state is known
            AnimatorStateInfo attack = _animator.GetNextAnimatorStateInfo(0);
            return _animator.IsInTransition(0) && !attack.loop && attack.length > 0f ? attack.length * ClipHitShare : Mathf.Max(0f, fallback);
        }

        private float _triggeredAt = -1f; // When the Animator was last told to play something, negative once it has finished

        private void Trigger(int hash)
        {
            _animator.ResetTrigger(hash);
            _animator.SetTrigger(hash);
            _triggeredAt = Time.time;
        }

        public float LastDeathDuration { get; private set; }

        /// <summary>
        /// Whether the last hit or death brought its own sounds.
        /// </summary>
        public bool HasBodySound { get; private set; }

        /// <summary>
        /// Whether the attack that is playing brings its own sounds.
        /// </summary>
        public bool HasAttackSound { get; private set; }

        /// <summary>
        /// Triggers "Attack" when supported by the Animator, or else the attack of a troop built in code, and records the impact
        /// delay so callers can sync damage/VFX with the strike. Returns false if the unit has neither, so CreatureStack falls
        /// back to its classic directional lunge.
        /// </summary>
        /// <param name="shotAim">Where a shot is aimed at in the world, null for a melee attack.</param>
        public bool PlayAttack(float hitDelayFallback = 0.35f, Vector3? shotAim = null)
        {
            HasAttackSound = false;
            if (HasParameter(HashAttack, AnimatorControllerParameterType.Trigger))
            {
                Trigger(HashAttack);
                LastAttackHitDelay = GetClipHitDelay(hitDelayFallback);
                return true;
            }

            if (_troopAnimator == null || !_troopAnimator.TryAttack(shotAim.HasValue, shotAim ?? Vector3.zero, out float hitDelay)) return false;
            LastAttackHitDelay = hitDelay;
            HasAttackSound = true;
            return true;
        }

        /// <summary>
        /// Ties a rope to the next spear that this troop throws, which gets stuck in `target`.
        /// </summary>
        public void TieRope(Transform target)
        {
            if (_troopAnimator != null) _troopAnimator.RopeTarget = target;
        }

        /// <summary>
        /// Coroutine helper that triggers "Attack" and waits for the strike impact timing.
        /// Invokes onResult(true) when animated, or onResult(false) immediately for classic fallback.
        /// </summary>
        public IEnumerator PlayAttackCoroutine(float hitDelayFallback, System.Action<bool> onResult = null)
        {
            if (!PlayAttack(hitDelayFallback))
            {
                onResult?.Invoke(false);
                yield break;
            }

            if (LastAttackHitDelay > 0f)
            {
                yield return new WaitForSeconds(LastAttackHitDelay);
            }
            onResult?.Invoke(true);
        }

        /// <summary>
        /// Triggers "Cast" when supported by the Animator, or else the gesture of a caster built in code, and records the cast timing.
        /// Returns false when unsupported so CreatureStack uses its existing cast behavior.
        /// </summary>
        public bool PlayCast(float castDelayFallback = 0.4f)
        {
            if (!HasParameter(HashCast, AnimatorControllerParameterType.Trigger))
            {
                if (_troopAnimator == null || !_troopAnimator.TryCast(out float delay)) return false;
                LastCastDelay = delay;
                return true;
            }

            LastCastDelay = Mathf.Max(0f, castDelayFallback);
            Trigger(HashCast);
            return true;
        }

        /// <summary>
        /// Triggers "Hit" when supported by the Animator, or else lets a troop built in code flinch. Returns true if triggered, false otherwise.
        /// </summary>
        public bool PlayHit()
        {
            HasBodySound = _troopAnimator != null && _troopAnimator.TryFlinch();
            if (HasBodySound) return true;
            if (!HasParameter(HashHit, AnimatorControllerParameterType.Trigger)) return false;

            Trigger(HashHit);
            return true;
        }

        /// <summary>
        /// Triggers "Die" (and clears "IsMoving") when supported by the Animator, or else lets a troop built in code die.
        /// Returns true if an animated death was started, which takes LastDeathDuration.
        /// </summary>
        public bool PlayDeath(bool isPhantom)
        {
            LastDeathDuration = 1.45f;
            float duration = 0f;
            HasBodySound = _troopAnimator != null && _troopAnimator.TryDie(isPhantom, out duration);
            if (HasBodySound)
            {
                LastDeathDuration = duration;
                return true;
            }
            if (!HasParameter(HashDie, AnimatorControllerParameterType.Trigger)) return false;

            if (HasParameter(HashIsMoving, AnimatorControllerParameterType.Bool))
            {
                _animator.SetBool(HashIsMoving, false);
            }
            _animator.ResetTrigger(HashAttack);
            _animator.ResetTrigger(HashCast);
            _animator.ResetTrigger(HashHit);
            _animator.SetTrigger(HashDie);
            return true;
        }
    }
}
