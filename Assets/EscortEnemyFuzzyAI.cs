using UnityEngine;

public class EscortEnemyFuzzyAI : MonoBehaviour
{
    public enum FuzzyState { Patrol, Attack, Flee }

    [Header("References")]
    public SteeringAgent agent;
    public EnemyHealth enemyHealth;           // lee salud real
    public Transform target;                 // EscortNPC
    public Transform player ;                 // Player 
    public Transform patrolCenter;
    public Transform[] patrolWaypoints;

    [Header("Perception")]
    public float viewDistance = 18f;
    [Range(1f, 180f)] public float viewAngle = 110f;
    public LayerMask occlusionMask;

    [Header("Combat")]
    public float attackRange = 2.2f;
    public float attackDamage = 10f;
    public float attackCooldown = 1.2f;

    [Header("Steering Blend")]
    public float patrolArriveSlowRadius = 4f;
    public float obstacleLookAhead = 2.5f;
    public float obstacleRadius = 0.35f;
    public LayerMask obstacleMask;

    [Header("Fuzzy Tuning (Distance in meters)")]
    public float distClose = 3f;
    public float distMid = 8f;
    public float distFar = 15f;

    [Header("Decision Stability")]
    [Tooltip("Para evitar que el estado cambie cada frame por pequeñas diferencias.")]
    public float hysteresisMargin = 0.08f;
    [Tooltip("Tiempo mínimo (s) antes de permitir otro cambio de estado mostrado.")]
    public float stateLockTime = 0.25f;

    [Header("Debug UI")]
    public bool showDebugUI = true;
    public Vector3 uiWorldOffset = new Vector3(0, 2.2f, 0);

    // Debug outputs (para mostrar en pantalla)
    private float outPatrol, outAttack, outFlee;
    private float inHealth01, inDist, inVis01;

    private float attackTimer;
    private int patrolIndex;
    private FuzzyState shownState;
    private float shownStateLockTimer;

    private void Reset()
    {
        agent = GetComponent<SteeringAgent>();
        enemyHealth = GetComponent<EnemyHealth>();
    }

    private void Awake()
    {
        if (agent == null) agent = GetComponent<SteeringAgent>();
        if (enemyHealth == null) enemyHealth = GetComponent<EnemyHealth>();
        shownState = FuzzyState.Patrol;
    }

    private void Update()
    {
        if (agent == null || target == null)
            return;

        attackTimer -= Time.deltaTime;
        shownStateLockTimer -= Time.deltaTime;

        // 1) Inputs crisp (percepción)
        inDist = Vector3.Distance(transform.position, target.position);
        inVis01 = ComputeVisibility01(target);
        inHealth01 = ReadHealth01(); // <- desde EnemyHealth

        // 2) Fuzzificación
        // Distancia: close / mid / far
        float dClose = FuzzyLogicCore.Trap(inDist, 0f, 0f, distClose, distMid);
        float dMid   = FuzzyLogicCore.Tri (inDist, distClose, distMid, distFar);
        float dFar   = FuzzyLogicCore.Trap(inDist, distMid, distFar, viewDistance, viewDistance + 5f);

        // Salud: low / mid / high (en 0..1)
        float hLow  = FuzzyLogicCore.Trap(inHealth01, 0f, 0f, 0.25f, 0.5f);
        float hMid  = FuzzyLogicCore.Tri (inHealth01, 0.25f, 0.55f, 0.85f);
        float hHigh = FuzzyLogicCore.Trap(inHealth01, 0.6f, 0.85f, 1f, 1f);

        // Visibilidad: none / partial / clear
        float vNone    = FuzzyLogicCore.Trap(inVis01, 0f, 0f, 0.1f, 0.35f);
        float vPartial = FuzzyLogicCore.Tri (inVis01, 0.2f, 0.5f, 0.8f);
        float vClear   = FuzzyLogicCore.Trap(inVis01, 0.65f, 0.85f, 1f, 1f);

        // 3) Reglas difusas (Mamdani: AND=min, OR=max)
        // Salidas: intensidades para Patrol / Attack / Flee (0..1)
        // Nota: aquí NO hay "if estado = X". Varias reglas activan a la vez.

        // ATTACK rules
        float rA1 = FuzzyLogicCore.AND(hHigh, FuzzyLogicCore.AND(dClose, vClear));             // saludable + cerca + ve -> atacar fuerte
        float rA2 = FuzzyLogicCore.AND(hMid,  FuzzyLogicCore.AND(dClose, vPartial));           // salud media + cerca + ve algo -> atacar medio
        float rA3 = FuzzyLogicCore.AND(hHigh, FuzzyLogicCore.AND(dMid,   vClear));             // saludable + medio + ve -> tender a atacar

        outAttack = Mathf.Max(rA1, Mathf.Max(rA2, rA3));

        // FLEE rules
        float rF1 = FuzzyLogicCore.AND(hLow,  dClose);                                         // poca vida + cerca -> huir
        float rF2 = FuzzyLogicCore.AND(hLow,  vClear);                                         // poca vida y lo ve -> huir (presión)
        float rF3 = FuzzyLogicCore.AND(hMid,  FuzzyLogicCore.AND(dClose, vClear)) * 0.6f;      // salud media pero muy amenazante -> algo de huida

        outFlee = Mathf.Max(rF1, Mathf.Max(rF2, rF3));

        // PATROL rules
        float rP1 = dFar;                                                                      // lejos -> patrullar
        float rP2 = FuzzyLogicCore.OR(vNone, vPartial) * 0.7f;                                 // no lo ve bien -> más patrulla/búsqueda
        float rP3 = FuzzyLogicCore.AND(hHigh, dFar) * 0.8f;

        outPatrol = Mathf.Max(rP1, Mathf.Max(rP2, rP3));

        // 4) "Defuzzificación" práctica: normalizar para usar como pesos
        float wPatrol = outPatrol;
        float wAttack = outAttack;
        float wFlee   = outFlee;
        FuzzyLogicCore.DefuzzifyWeightsSugeno3(ref wPatrol, ref wAttack, ref wFlee);
        // 5) Elegir estado mostrado con histéresis (para UI)
        UpdateShownState(wPatrol, wAttack, wFlee);

        // 6) Construir steering combinado por pesos
        Vector3 steer = Vector3.zero;

        // Obstacle avoidance casi siempre activo (con peso base)
        steer += SteeringBehaviors.ObstacleAvoidance(agent, transform, obstacleLookAhead, obstacleRadius, obstacleMask) * 1.2f;

        // Patrulla: ir a waypoint o a un punto alrededor del centro
        Vector3 patrolTarget = GetPatrolTarget();
        steer += SteeringBehaviors.Arrive(agent, transform.position, patrolTarget, patrolArriveSlowRadius) * wPatrol;

        // Ataque: acercarse (seek/arrive) al objetivo
        steer += SteeringBehaviors.Seek(agent, transform.position, target.position) * wAttack;

        // Huida: flee del objetivo
        steer += SteeringBehaviors.Flee(agent, transform.position, player.position) * wFlee;

        agent.ApplySteering(steer);

        // 7) Acción de ataque (si la intención de atacar es alta y está en rango y ve)
        bool wantAttack = wAttack > 0.45f;
        if (wantAttack && inDist <= attackRange && inVis01 > 0.6f)
        {
            TryAttackTarget();
        }
    }

    private float ReadHealth01()
    {
        // Si no hay EnemyHealth, asumimos 1.0 (para no romper)
        if (enemyHealth == null) return 1f;

        float max = Mathf.Max(0.0001f, enemyHealth.maxHealth);
        float h = Mathf.Clamp(enemyHealth.health, 0f, max);
        return h / max;
    }

    private float ComputeVisibility01(Transform t)
    {
        Vector3 eye = transform.position + Vector3.up * 1.6f;
        Vector3 toTarget = (t.position + Vector3.up * 1.0f) - eye;

        float dist = toTarget.magnitude;
        if (dist > viewDistance) return 0f;

        Vector3 dir = toTarget.normalized;
        float angle = Vector3.Angle(transform.forward, dir);
        if (angle > viewAngle * 0.5f) return 0f;

        // Raycast: si golpea algo antes que el target => ocluido
        if (Physics.Raycast(eye, dir, out RaycastHit hit, dist, occlusionMask, QueryTriggerInteraction.Ignore))
        {
            // Ocluido (algo bloquea)
            return 0f;
        }

        // Visibilidad gradual por distancia (más lejos, menos “claro”)
        // 1 cerca, 0 al límite de viewDistance
        float visByDist = 1f - Mathf.Clamp01(dist / Mathf.Max(0.01f, viewDistance));
        return Mathf.Clamp01(0.35f + 0.65f * visByDist);
    }

    private Vector3 GetPatrolTarget()
    {
        if (patrolWaypoints != null && patrolWaypoints.Length > 0)
        {
            if (patrolWaypoints[patrolIndex] == null)
                return transform.position;

            Vector3 p = patrolWaypoints[patrolIndex].position;
            p.y = transform.position.y;

            // Cambiar de waypoint cuando está cerca
            if (Vector3.Distance(transform.position, p) < 1.2f)
                patrolIndex = (patrolIndex + 1) % patrolWaypoints.Length;

            return p;
        }

        if (patrolCenter != null)
        {
            // Pequeña órbita simple alrededor del centro
            float r = 4f;
            float a = Time.time * 0.6f;
            Vector3 p = patrolCenter.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
            p.y = transform.position.y;
            return p;
        }

        return transform.position;
    }

    private void UpdateShownState(float wPatrol, float wAttack, float wFlee)
    {
        if (shownStateLockTimer > 0f) return;

        // Encuentra el mayor
        float max = wPatrol;
        FuzzyState candidate = FuzzyState.Patrol;

        if (wAttack > max) { max = wAttack; candidate = FuzzyState.Attack; }
        if (wFlee > max)   { max = wFlee;   candidate = FuzzyState.Flee; }

        // Histeresis: si el candidato no supera por margen, no cambies
        float currentW = shownState == FuzzyState.Patrol ? wPatrol :
                         shownState == FuzzyState.Attack ? wAttack : wFlee;

        if (candidate != shownState && (max - currentW) > hysteresisMargin)
        {
            shownState = candidate;
            shownStateLockTimer = stateLockTime;
        }
    }

    void TryAttackTarget()
    {
        if (!target) return;

        float dist = Vector3.Distance(transform.position, target.position);
        if (dist > attackRange) return;

        // Cooldown con attackTimer
        if (attackTimer > 0f) return;
        attackTimer = attackCooldown;

        // Si el objetivo es la escolta:
        var escort = target.GetComponent<EscortNPC>();
        if (escort != null)
        {
            escort.TakeDamage(attackDamage);
            return;
        }

        // Si el objetivo tiene EnemyHealth:
        var eh = target.GetComponent<EnemyHealth>();
        if (eh != null)
        {
            eh.TakeDamage(attackDamage);
        }
    }



    private void OnGUI()
    {
        if (!showDebugUI) return;
        if (Camera.main == null) return;

        Vector3 worldPos = transform.position + uiWorldOffset;
        Vector3 sp = Camera.main.WorldToScreenPoint(worldPos);
        if (sp.z < 0f) return;

        float x = sp.x;
        float y = Screen.height - sp.y;

        GUIStyle st = new GUIStyle(GUI.skin.box);
        st.alignment = TextAnchor.UpperLeft;
        st.fontSize = 11;

        string txt =
            $"STATE: {shownState}\n" +
            $"IN  dist={inDist:0.0}  vis={inVis01:0.00}  hp={inHealth01:0.00}\n" +
            $"OUT patrol={outPatrol:0.00}  attack={outAttack:0.00}  flee={outFlee:0.00}";

        GUI.Box(new Rect(x - 90f, y - 10f, 180f, 62f), txt, st);
    }
}
