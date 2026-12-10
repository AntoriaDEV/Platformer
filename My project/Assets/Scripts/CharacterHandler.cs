using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class CharacterHandler : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private Transform characterModel;
    [SerializeField] private Animator animator;
    [SerializeField] private Animator swordAnimator;

    [Header("Input Actions")]
    [SerializeField] private InputActionReference moveAction;
    [SerializeField] private InputActionReference jumpAction;
    [SerializeField] private InputActionReference attackAction;

    [Header("Movement")]
    [SerializeField, Min(0.1f)] private float moveSpeed = 6f;
    [SerializeField, Min(0.1f)] private float acceleration = 25f;
    [SerializeField, Min(0.1f)] private float turnSpeed = 720f;
    [SerializeField, Range(0f, 1f)] private float airControl = 0.6f;

    [Header("Jump")]
    [SerializeField, Min(0.1f)] private float jumpHeight = 2f;
    [SerializeField, Min(0.1f)] private float gravity = 25f;
    [SerializeField, Min(0f)] private float coyoteTime = 0.15f;
    [SerializeField, Min(0f)] private float jumpBufferTime = 0.15f;
    [SerializeField, Min(1f)] private float terminalFallSpeed = 40f;

    [Header("Animation Durations - Seconds")]
    [SerializeField, Min(0.01f)] private float jumpStartDuration = 0.15f;
    [SerializeField, Min(0.01f)] private float jumpToFallDuration = 0.12f;
    [SerializeField, Min(0.01f)] private float landingDuration = 0.2f;
    [SerializeField, Min(0.01f)] private float playerHitDuration = 0.45f;
    [SerializeField, Min(0f)] private float animationBlendTime = 0.08f;

    [Header("Attack")]
    [SerializeField, Min(0.1f)] private float attack1Duration = 0.65f;
    [SerializeField, Min(0.1f)] private float attack2Duration = 0.8f;
    [SerializeField, Range(0f, 1f)] private float comboWindowStart = 0.25f;

    private CharacterController controller;
    private InputAction moveInput;
    private InputAction jumpInput;
    private InputAction attackInput;

    private Vector3 horizontalVelocity;
    private float verticalVelocity;

    private float lastGroundedTime = float.NegativeInfinity;
    private float lastJumpPressedTime = float.NegativeInfinity;

    private bool jumpConsumed;
    private bool grounded;
    private bool dead;

    private float hitTimer;
    private float landingTimer;
    private int attackStep;
    private float attackTimer;
    private bool comboQueued;

    private enum AirPhase
    {
        None,
        Jump,
        JumpLoop,
        JumpToFall,
        FallLoop
    }

    private AirPhase airPhase;
    private float airPhaseTimer;
    private string currentAnimation;

    public bool IsDead => dead;
    public bool IsHit => hitTimer > 0f;
    public bool IsAttacking => attackStep != 0;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();

        if (characterModel == null)
            characterModel = transform;

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;

        if (moveAction == null || moveAction.action == null ||
            jumpAction == null || jumpAction.action == null ||
            attackAction == null || attackAction.action == null)
        {
            Debug.LogError("Assign Move, Jump, and Attack actions.", this);
            enabled = false;
            return;
        }

        moveInput = moveAction.action.Clone();
        jumpInput = jumpAction.action.Clone();
        attackInput = attackAction.action.Clone();

        if (animator != null)
            animator.applyRootMotion = false;

        if (swordAnimator != null)
            swordAnimator.applyRootMotion = false;
    }

    private void OnEnable()
    {
        moveInput?.Enable();
        jumpInput?.Enable();
        attackInput?.Enable();
    }

    private void OnDisable()
    {
        moveInput?.Disable();
        jumpInput?.Disable();
        attackInput?.Disable();

        horizontalVelocity = Vector3.zero;
        lastGroundedTime = float.NegativeInfinity;
        lastJumpPressedTime = float.NegativeInfinity;

        hitTimer = 0f;
        landingTimer = 0f;
        CancelAttack();
        airPhase = AirPhase.None;
        currentAnimation = null;
    }

    private void OnDestroy()
    {
        moveInput?.Dispose();
        jumpInput?.Dispose();
        attackInput?.Dispose();
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f)
            return;

        hitTimer = Mathf.Max(0f, hitTimer - dt);
        landingTimer = Mathf.Max(0f, landingTimer - dt);

        // isGrounded describes the previous CharacterController.Move.
        grounded = controller.isGrounded && verticalVelocity <= 0f;
        bool groundedBeforeMove = grounded;

        if (grounded)
        {
            lastGroundedTime = Time.time;
            jumpConsumed = false;
            verticalVelocity = -2f;
        }

        bool jumpedThisFrame = false;

        if (!dead && !IsHit)
        {
            if (jumpInput.WasPressedThisFrame())
                lastJumpPressedTime = Time.time;

            UpdateAttack(dt);

            bool bufferedJump =
                Time.time - lastJumpPressedTime <= jumpBufferTime;

            bool canJump =
                !jumpConsumed &&
                Time.time - lastGroundedTime <= coyoteTime;

            if (bufferedJump && canJump && !IsAttacking)
            {
                verticalVelocity = Mathf.Sqrt(2f * gravity * jumpHeight);
                jumpConsumed = true;
                jumpedThisFrame = true;
                grounded = false;
                landingTimer = 0f;

                lastGroundedTime = float.NegativeInfinity;
                lastJumpPressedTime = float.NegativeInfinity;

                SetAirPhase(AirPhase.Jump);
            }
        }

        bool controlLocked = dead || IsHit || IsAttacking;

        Vector2 input = controlLocked
            ? Vector2.zero
            : Vector2.ClampMagnitude(moveInput.ReadValue<Vector2>(), 1f);

        Vector3 direction = GetMovementDirection(input);

        if (controlLocked)
        {
            horizontalVelocity = Vector3.zero;
        }
        else
        {
            float control = grounded ? 1f : airControl;

            horizontalVelocity = Vector3.MoveTowards(
                horizontalVelocity,
                direction * moveSpeed,
                acceleration * control * dt);
        }

        if (direction.sqrMagnitude > 0.001f)
        {
            characterModel.rotation = Quaternion.RotateTowards(
                characterModel.rotation,
                Quaternion.LookRotation(direction, Vector3.up),
                turnSpeed * dt);
        }

        verticalVelocity = Mathf.Max(
            verticalVelocity - gravity * dt,
            -terminalFallSpeed);

        CollisionFlags collisions = controller.Move(
            (horizontalVelocity + Vector3.up * verticalVelocity) * dt);

        if ((collisions & CollisionFlags.Above) != 0 &&
            verticalVelocity > 0f)
        {
            verticalVelocity = 0f;
        }

        grounded =
            (collisions & CollisionFlags.Below) != 0 &&
            verticalVelocity <= 0f;

        if (grounded)
        {
            // Detect touchdown, including a jump into a low ceiling.
            if (!groundedBeforeMove || jumpedThisFrame)
                landingTimer = landingDuration;

            lastGroundedTime = Time.time;
            jumpConsumed = false;
            verticalVelocity = -2f;
            airPhase = AirPhase.None;
        }
        else
        {
            landingTimer = 0f;

            // Falling off a platform cancels grounded attacks.
            CancelAttack();
            UpdateAirPhase(dt);
        }

        UpdateAnimation();
    }

    private Vector3 GetMovementDirection(Vector2 input)
    {
        Vector3 forward = cameraTransform != null
            ? Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up)
            : Vector3.forward;

        if (forward.sqrMagnitude < 0.001f && cameraTransform != null)
        {
            forward = Vector3.ProjectOnPlane(
                cameraTransform.up, Vector3.up);
        }

        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward);

        return forward * input.y + right * input.x;
    }

    private void SetAirPhase(AirPhase phase)
    {
        airPhase = phase;
        airPhaseTimer = 0f;
    }

    private void UpdateAirPhase(float dt)
    {
        airPhaseTimer += dt;

        switch (airPhase)
        {
            case AirPhase.None:
                // Walked off a ledge without jumping.
                SetAirPhase(AirPhase.FallLoop);
                break;

            case AirPhase.Jump:
                if (verticalVelocity <= 0f)
                    SetAirPhase(AirPhase.JumpToFall);
                else if (airPhaseTimer >= jumpStartDuration)
                    SetAirPhase(AirPhase.JumpLoop);
                break;

            case AirPhase.JumpLoop:
                if (verticalVelocity <= 0f)
                    SetAirPhase(AirPhase.JumpToFall);
                break;

            case AirPhase.JumpToFall:
                if (airPhaseTimer >= jumpToFallDuration)
                    SetAirPhase(AirPhase.FallLoop);
                break;
        }
    }

    private void UpdateAttack(float dt)
    {
        bool pressed = attackInput.WasPressedThisFrame();

        if (!grounded)
        {
            CancelAttack();
            return;
        }

        if (!IsAttacking)
        {
            if (pressed)
                StartAttack(1);

            return;
        }

        attackTimer += dt;

        if (attackStep == 1 && pressed &&
            attackTimer >= attack1Duration * comboWindowStart &&
            attackTimer < attack1Duration)
        {
            comboQueued = true;
        }

        float duration = attackStep == 1
            ? attack1Duration
            : attack2Duration;

        if (attackTimer >= duration)
        {
            if (attackStep == 1 && comboQueued)
                StartAttack(2);
            else
                CancelAttack();
        }
    }

    private void StartAttack(int step)
    {
        attackStep = step;
        attackTimer = 0f;
        comboQueued = false;
        landingTimer = 0f;
        lastJumpPressedTime = float.NegativeInfinity;
    }

    private void CancelAttack()
    {
        attackStep = 0;
        attackTimer = 0f;
        comboQueued = false;
    }

    private void UpdateAnimation()
    {
        if (dead)
        {
            PlayAnimation("Death");
            return;
        }

        if (IsHit)
        {
            PlayAnimation("PlayerHit");
            return;
        }

        if (IsAttacking)
        {
            PlayAnimation(attackStep == 1 ? "Attack1" : "Attack2");
            return;
        }

        if (!grounded)
        {
            switch (airPhase)
            {
                case AirPhase.Jump:
                    PlayAnimation("Jump");
                    break;
                case AirPhase.JumpLoop:
                    PlayAnimation("JumpLoop");
                    break;
                case AirPhase.JumpToFall:
                    PlayAnimation("JumpToFallTransition");
                    break;
                default:
                    PlayAnimation("FallLoop");
                    break;
            }

            return;
        }

        if (landingTimer > 0f)
        {
            PlayAnimation("Landing");
            return;
        }

        PlayAnimation(
            horizontalVelocity.sqrMagnitude > 0.01f ? "Run" : "Idle");
    }

    private void PlayAnimation(string stateName, bool restart = false)
    {
        if (animator == null)
            return;

        if (!restart && currentAnimation == stateName)
            return;

        string fullStateName = "Base Layer." + stateName;

        animator.CrossFadeInFixedTime(
            fullStateName, animationBlendTime, 0, 0f);

        if (swordAnimator != null)
        {
            swordAnimator.CrossFadeInFixedTime(
                fullStateName, animationBlendTime, 0, 0f);
        }

        currentAnimation = stateName;
    }

    // Call from your damage/health script after a nonfatal hit.
    public void TakeHit()
    {
        if (dead)
            return;

        CancelAttack();
        landingTimer = 0f;
        hitTimer = playerHitDuration;
        horizontalVelocity = Vector3.zero;
        lastJumpPressedTime = float.NegativeInfinity;

        PlayAnimation("PlayerHit", true);
    }

    // Call from your damage/health script when health reaches zero.
    public void Die()
    {
        if (dead)
            return;

        dead = true;
        CancelAttack();
        hitTimer = 0f;
        landingTimer = 0f;
        horizontalVelocity = Vector3.zero;
        lastJumpPressedTime = float.NegativeInfinity;

        PlayAnimation("Death", true);
    }
}