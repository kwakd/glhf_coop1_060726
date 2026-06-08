using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 2D Platformer Player Controller — uses the New Input System
/// - Move left/right: A/D or Left/Right Arrow
/// - Jump:           Space, W, or Up Arrow
/// - Double Jump:    Press jump again while airborne
///
/// Setup:
///   1. Attach this script to your player GameObject.
///   2. The script uses UnityEngine.InputSystem directly (no Input Actions asset needed).
///   3. Assign a GroundCheck child transform + set the Ground layer in the Inspector.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class playerScript : MonoBehaviour
{
    [Header("Movement")]
    [Tooltip("Horizontal movement speed in units per second.")]
    public float moveSpeed = 8f;

    [Header("Jumping")]
    [Tooltip("Velocity applied on the first jump.")]
    public float jumpForce = 16f;

    [Tooltip("Velocity applied on the double jump.")]
    public float doubleJumpForce = 14f;

    [Tooltip("Extra downward gravity multiplier while falling.")]
    public float fallMultiplier = 2.5f;

    [Tooltip("Downward gravity multiplier when jump is released early (low jump).")]
    public float lowJumpMultiplier = 2f;

    [Header("Ground Detection")]
    [Tooltip("Transform placed at the bottom-centre of the player sprite.")]
    public Transform groundCheck;

    [Tooltip("Radius of the ground-check circle.")]
    public float groundCheckRadius = 0.15f;

    [Tooltip("Layer(s) that count as ground.")]
    public LayerMask groundLayer;

    // ── private state ────────────────────────────────────────────────────────
    private Rigidbody2D _rb;
    private bool _isGrounded;
    private bool _canDoubleJump;

    // Coyote time — lets the player jump just after walking off a ledge.
    private float _coyoteTime = 0.12f;
    private float _coyoteTimeCounter;

    // Jump buffer — lets pressing jump just before landing still register.
    private float _jumpBufferTime = 0.12f;
    private float _jumpBufferCounter;

    // Input state tracked via callbacks.
    private float _moveInput;
    private bool  _jumpPressedThisFrame;
    private bool  _jumpHeld;

    // ── Unity lifecycle ───────────────────────────────────────────────────────
    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();

        if (groundCheck == null)
        {
            GameObject gc = new GameObject("GroundCheck");
            gc.transform.SetParent(transform);
            Collider2D col = GetComponent<Collider2D>();
            float bottomOffset = col != null ? col.bounds.extents.y : 0.5f;
            gc.transform.localPosition = new Vector3(0f, -bottomOffset, 0f);
            groundCheck = gc.transform;
            Debug.LogWarning("[PlayerController] No GroundCheck assigned — one was auto-created. " +
                             "Assign it in the Inspector for precise positioning.");
        }
    }

    private void Update()
    {
        ReadInput();
        CheckGrounded();
        HandleCoyoteTime();
        HandleJumpBuffer();
        TryJump();

        // Reset per-frame flag after it's been consumed.
        _jumpPressedThisFrame = false;
    }

    private void FixedUpdate()
    {
        Move();
        ApplyBetterGravity();
    }

    // ── input reading (New Input System) ─────────────────────────────────────
    private void ReadInput()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        // Horizontal: A/D + Arrow keys.
        float horizontal = 0f;
        if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed)  horizontal -= 1f;
        if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) horizontal += 1f;
        _moveInput = horizontal;

        // Jump keys: Space, W, Up Arrow.
        bool jumpDown = keyboard.spaceKey.wasPressedThisFrame
                     || keyboard.wKey.wasPressedThisFrame
                     || keyboard.upArrowKey.wasPressedThisFrame;

        if (jumpDown) _jumpPressedThisFrame = true;

        _jumpHeld = keyboard.spaceKey.isPressed
                 || keyboard.wKey.isPressed
                 || keyboard.upArrowKey.isPressed;
    }

    // ── ground detection ─────────────────────────────────────────────────────
    private void CheckGrounded()
    {
        bool wasGrounded = _isGrounded;
        _isGrounded = Physics2D.OverlapCircle(groundCheck.position,
                                              groundCheckRadius,
                                              groundLayer);
        if (_isGrounded)
        {
            _canDoubleJump = true;
            _coyoteTimeCounter = _coyoteTime;
        }
        else if (wasGrounded)
        {
            // Just walked off a ledge — start coyote countdown.
            _coyoteTimeCounter = _coyoteTime;
        }
    }

    // ── coyote time ──────────────────────────────────────────────────────────
    private void HandleCoyoteTime()
    {
        if (!_isGrounded)
            _coyoteTimeCounter -= Time.deltaTime;
    }

    // ── jump buffering ───────────────────────────────────────────────────────
    private void HandleJumpBuffer()
    {
        if (_jumpPressedThisFrame)
            _jumpBufferCounter = _jumpBufferTime;
        else
            _jumpBufferCounter -= Time.deltaTime;
    }

    // ── jump logic ───────────────────────────────────────────────────────────
    private void TryJump()
    {
        if (_jumpBufferCounter <= 0f) return;

        if (_coyoteTimeCounter > 0f)
        {
            // First jump (grounded or within coyote window).
            PerformJump(jumpForce);
            _coyoteTimeCounter = 0f;
            _jumpBufferCounter = 0f;
        }
        else if (_canDoubleJump && _jumpPressedThisFrame)
        {
            // Double jump — only on a fresh press.
            PerformJump(doubleJumpForce);
            _canDoubleJump = false;
            _jumpBufferCounter = 0f;
        }
    }

    private void PerformJump(float force)
    {
        _rb.linearVelocity = new Vector2(_rb.linearVelocity.x, 0f);
        _rb.AddForce(Vector2.up * force, ForceMode2D.Impulse);
    }

    // ── horizontal movement ──────────────────────────────────────────────────
    private void Move()
    {
        _rb.linearVelocity = new Vector2(_moveInput * moveSpeed, _rb.linearVelocity.y);
    }

    // ── gravity tuning ───────────────────────────────────────────────────────
    private void ApplyBetterGravity()
    {
        if (_rb.linearVelocity.y < 0f)
        {
            _rb.linearVelocity += Vector2.up
                                * Physics2D.gravity.y
                                * (fallMultiplier - 1f)
                                * Time.fixedDeltaTime;
        }
        else if (_rb.linearVelocity.y > 0f && !_jumpHeld)
        {
            _rb.linearVelocity += Vector2.up
                                * Physics2D.gravity.y
                                * (lowJumpMultiplier - 1f)
                                * Time.fixedDeltaTime;
        }
    }

    // ── editor gizmos ────────────────────────────────────────────────────────
    private void OnDrawGizmosSelected()
    {
        if (groundCheck == null) return;
        Gizmos.color = _isGrounded ? Color.green : Color.red;
        Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);
    }
}