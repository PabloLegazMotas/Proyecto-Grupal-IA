using UnityEngine;

public class GroundAOE : MonoBehaviour
{
    [Header("Config")]
    public float radius = 3f;
    public float delayBeforeHit = 0.7f;   // Tiempo de aviso antes del daño
    public float damage = 40f;
    public float fireDuration = 1.0f;     // Cuánto dura el fuego visible después del impacto
    public LayerMask enemyLayerMask;

    [Header("References")]
    public GameObject indicatorObject;    // El quad del círculo
    public ParticleSystem fireVFX;        // Partículas de fuego

    private float timer = 0f;
    private bool hasHit = false;

    private void Start()
    {
        timer = 0f;

        if (indicatorObject != null)
        {
            indicatorObject.SetActive(true);

            // Ajustar tamaño del quad al radio (asume quad 1x1)
            indicatorObject.transform.localScale = new Vector3(radius * 2f, radius * 2f, 1f);
        }

        if (fireVFX != null)
        {
            fireVFX.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private void Update()
    {
        timer += Time.deltaTime;

        // Momento del impacto
        if (!hasHit && timer >= delayBeforeHit)
        {
            hasHit = true;
            DoDamage();
            StartFireVFX();
        }

        // Destruir el AOE después de un tiempo
        if (hasHit && timer >= delayBeforeHit + fireDuration)
        {
            Destroy(gameObject);
        }
    }

    private void DoDamage()
    {
        // Buscar enemigos en radio
        Collider[] hits = Physics.OverlapSphere(transform.position, radius, enemyLayerMask, QueryTriggerInteraction.Ignore);

        foreach (Collider c in hits)
        {
            EnemyHealth enemyHealth = c.GetComponentInParent<EnemyHealth>();
            if (enemyHealth != null)
            {
                enemyHealth.TakeDamage(damage);
            }
        }
    }

    private void StartFireVFX()
    {
        // Apagar el círculo si quieres
        if (indicatorObject != null)
            indicatorObject.SetActive(false);

        // Encender fuego
        if (fireVFX != null)
            fireVFX.Play();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.4f, 0f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
