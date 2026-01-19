using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("Movimiento")]
    public float moveSpeed = 6f;
    public float sprintMultiplier = 1.5f;
    public float jumpHeight = 1.5f;
    public float gravity = -9.81f;

    [Header("Rotacion camara / raton")]
    public Transform cameraPivot;  // Punto que rota con el raton (normalmente el propio jugador o un empty)
    public float mouseSensitivity = 2f;
    public float mouseSensitivityYMultiplier = 0.6f; // menor sensibilidad en Y
    public float verticalLookLimit = 80f;
    [Header("Colision de camara")]
    public float cameraCollisionRadius = 0.2f;
    public float cameraCollisionSmoothing = 10f;
    public float cameraCollisionPadding = 0.1f;

    private CharacterController controller;
    private Transform mainCameraTransform;

    private Vector3 playerVelocity;
    private bool isGrounded;
    private float xRotation;
    private Vector3 cameraDefaultLocalPos;

    private InputAction moveAction;
    private InputAction lookAction;
    private InputAction jumpAction;
    private InputAction sprintAction;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();

        if (Camera.main != null)
        {
            mainCameraTransform = Camera.main.transform;
            cameraDefaultLocalPos = mainCameraTransform.localPosition;
        }
        else
        {
            Debug.LogWarning("PlayerController: No se encontro Main Camera. El movimiento sera relativo al mundo, no a la camara.");
        }

        if (cameraPivot == null)
        {
            cameraPivot = transform;
        }

        SetupInputActions();
    }

    private void OnEnable()
    {
        moveAction?.Enable();
        lookAction?.Enable();
        jumpAction?.Enable();
        sprintAction?.Enable();

        // Bloquear el cursor en el centro
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Update()
    {
        HandleMouseLook();
        HandleCameraCollision();
        HandleMovement();
    }

    private void HandleMovement()
    {
        // Comprobar si esta en suelo
        isGrounded = controller.isGrounded;

        // Si esta en suelo y tiene velocidad vertical negativa, la reseteamos
        if (isGrounded && playerVelocity.y < 0f)
        {
            playerVelocity.y = -2f; // pequeno valor hacia abajo para mantenerlo pegado al suelo
        }

        // Input movimiento (Input System)
        Vector2 moveInput = moveAction.ReadValue<Vector2>();
        Vector3 inputDir = new Vector3(moveInput.x, 0f, moveInput.y).normalized;

        // Direccion relativa a la camara
        Vector3 moveDir = Vector3.zero;

        if (inputDir.magnitude >= 0.1f)
        {
            if (mainCameraTransform != null)
            {
                // Proyectar forward y right de la camara en el plano XZ
                Vector3 camForward = mainCameraTransform.forward;
                camForward.y = 0f;
                camForward.Normalize();

                Vector3 camRight = mainCameraTransform.right;
                camRight.y = 0f;
                camRight.Normalize();

                moveDir = camForward * inputDir.z + camRight * inputDir.x;
                moveDir.Normalize();
            }
            else
            {
                // Movimiento relativo al mundo si no hay camara
                moveDir = inputDir;
            }
        }

        // Sprint
        float currentSpeed = moveSpeed;
        if (sprintAction.IsPressed())
        {
            currentSpeed *= sprintMultiplier;
        }

        // Aplicar movimiento horizontal
        Vector3 horizontalVelocity = moveDir * currentSpeed;
        controller.Move(horizontalVelocity * Time.deltaTime);

        // Salto
        if (jumpAction.WasPerformedThisFrame() && isGrounded)
        {
            // Formula del salto: v = sqrt(h * -2 * g)
            playerVelocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }

        // Gravedad
        playerVelocity.y += gravity * Time.deltaTime;

        // Aplicar movimiento vertical (gravedad + salto)
        controller.Move(playerVelocity * Time.deltaTime);
    }

    private void HandleMouseLook()
    {
        Vector2 lookInput = lookAction.ReadValue<Vector2>();
        Vector2 lookDelta = new Vector2(
            lookInput.x * mouseSensitivity,
            lookInput.y * mouseSensitivity * mouseSensitivityYMultiplier
        );

        // Yaw sobre el cuerpo (transform)
        transform.Rotate(Vector3.up * lookDelta.x);

        // Seleccionar a quien se aplica el pitch: si el pivot es el jugador, usa la camara para no inclinar el cuerpo
        Transform pitchTarget = (cameraPivot == transform && mainCameraTransform != null) ? mainCameraTransform : cameraPivot;

        // Rotacion vertical de la camara (pitch)
        xRotation -= lookDelta.y;
        xRotation = Mathf.Clamp(xRotation, -verticalLookLimit, verticalLookLimit);

        // Aplicar rotacion al pivot de la camara
        Vector3 currentAngles = pitchTarget.localEulerAngles;
        pitchTarget.localRotation = Quaternion.Euler(xRotation, currentAngles.y, currentAngles.z);
    }

    private void HandleCameraCollision()
    {
        if (mainCameraTransform == null || cameraPivot == null || mainCameraTransform == cameraPivot)
        {
            return; // nada que ajustar si la camara es el mismo objeto
        }

        Vector3 pivotPos = cameraPivot.position;
        Vector3 desiredWorldPos = cameraPivot.TransformPoint(cameraDefaultLocalPos);
        Vector3 direction = desiredWorldPos - pivotPos;
        float distance = direction.magnitude;

        if (distance <= Mathf.Epsilon)
        {
            return;
        }

        direction.Normalize();

        Vector3 targetPos = desiredWorldPos;
        if (Physics.SphereCast(pivotPos, cameraCollisionRadius, direction, out RaycastHit hit, distance, ~0, QueryTriggerInteraction.Ignore))
        {
            targetPos = hit.point - direction * cameraCollisionPadding;
        }

        // Suavizar el movimiento de la camara al punto objetivo
        mainCameraTransform.position = Vector3.Lerp(mainCameraTransform.position, targetPos, Time.deltaTime * cameraCollisionSmoothing);
    }

    private void OnDisable()
    {
        moveAction?.Disable();
        lookAction?.Disable();
        jumpAction?.Disable();
        sprintAction?.Disable();

        // Restaurar cursor por si sales de la escena
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void SetupInputActions()
    {
        // Movimiento 2D (WASD + flechas)
        moveAction = new InputAction("Move", InputActionType.Value);
        var moveComposite = moveAction.AddCompositeBinding("2DVector");
        moveComposite.With("Up", "<Keyboard>/w");
        moveComposite.With("Down", "<Keyboard>/s");
        moveComposite.With("Left", "<Keyboard>/a");
        moveComposite.With("Right", "<Keyboard>/d");
        moveComposite.With("Up", "<Keyboard>/upArrow");
        moveComposite.With("Down", "<Keyboard>/downArrow");
        moveComposite.With("Left", "<Keyboard>/leftArrow");
        moveComposite.With("Right", "<Keyboard>/rightArrow");

        // Mirar con raton
        lookAction = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");

        // Saltar, sprint y ataque
        jumpAction = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
        sprintAction = new InputAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");
    }
}


