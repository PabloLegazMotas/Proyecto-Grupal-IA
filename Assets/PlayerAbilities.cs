using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerAbilities : MonoBehaviour
{
    [Header("Melee")]
    public float meleeRange = 3f;
    public float meleeRadius = 0.8f;
    public float meleeDamage = 20f;
    public float meleeCooldown = 0.5f;
    public LayerMask enemyLayerMask;

    [Header("AOE Fire")]
    public GroundAOE aoePrefab;
    public float aoeMaxDistance = 25f;
    public LayerMask groundLayerMask;
    public LayerMask aoeEnemyLayerMask;

    [Header("Input bindings")]
    public string meleeBinding = "<Keyboard>/e";
    public string aoeBinding = "<Keyboard>/q";

    private Camera mainCam;
    private CharacterController controller;
    private float meleeTimer;
    private InputAction meleeAction;
    private InputAction aoeAction;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        meleeAction = new InputAction("MeleeAttack", InputActionType.Button, meleeBinding);
        aoeAction = new InputAction("CastAOE", InputActionType.Button, aoeBinding);
    }

    private void OnEnable()
    {
        meleeAction?.Enable();
        aoeAction?.Enable();
    }

    private void OnDisable()
    {
        meleeAction?.Disable();
        aoeAction?.Disable();
    }

    private void Start()
    {
        mainCam = Camera.main;
        if (mainCam == null)
        {
            Debug.LogWarning("PlayerAbilities: no se encontro Main Camera.");
        }
    }

    private void Update()
    {
        meleeTimer -= Time.deltaTime;

        if (meleeAction != null && meleeAction.WasPerformedThisFrame())
        {
            TryMelee();
        }

        if (aoeAction != null && aoeAction.WasPerformedThisFrame())
        {
            TryCastAOE();
        }
    }

    private void TryMelee()
    {
        if (meleeTimer > 0f)
            return;

        meleeTimer = meleeCooldown;

        Vector3 center = transform.position + Vector3.up * (controller != null ? controller.height * 0.5f : 1f);
        Vector3 meleeCenter = center + transform.forward * meleeRange;

        Collider[] hits = Physics.OverlapSphere(meleeCenter, meleeRadius, enemyLayerMask, QueryTriggerInteraction.Ignore);
        foreach (var col in hits)
        {
            var health = col.GetComponentInParent<EnemyHealth>();
            if (health != null)
            {
                health.TakeDamage(meleeDamage);
            }
        }
    }

    private void TryCastAOE()
    {
        if (mainCam == null)
        {
            Debug.LogWarning("PlayerAbilities: no hay camara.");
            return;
        }

        if (aoePrefab == null)
        {
            Debug.LogWarning("PlayerAbilities: aoePrefab no asignado.");
            return;
        }

        Ray ray = mainCam.ScreenPointToRay(Input.mousePosition);

        if (Physics.Raycast(ray, out RaycastHit hit, aoeMaxDistance, groundLayerMask, QueryTriggerInteraction.Ignore))
        {
            Vector3 hitPoint = hit.point;
            Vector3 hitNormal = hit.normal;

            GroundAOE aoe = Instantiate(aoePrefab, hitPoint, Quaternion.identity);

            if (aoeEnemyLayerMask != 0)
            {
                aoe.enemyLayerMask = aoeEnemyLayerMask;
            }

            aoe.transform.position = hitPoint + hitNormal * 0.02f;
            aoe.transform.rotation = Quaternion.FromToRotation(Vector3.up, hitNormal);
        }
        else
        {
            Debug.Log("Raycast NO ha golpeado nada (revisa groundLayerMask y layer del terreno).");
        }
    }
}
