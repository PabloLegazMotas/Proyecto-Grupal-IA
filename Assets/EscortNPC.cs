using UnityEngine;

public class EscortNPC : MonoBehaviour
{
    public enum EscortState
    {
        WaitingForPlayer,
        MovingToGoal,
        GoingForFood,
        Escaping
    }

    [Header("References")]
    public SteeringAgent agent;
    public Transform player;
    public Transform[] pathWaypoints;
    public Transform[] foodSpawns;
    [Header("Enemies")]
    public LayerMask enemyLayerMask;
    public Transform goal; // aldea final

    [Header("Grounding")]
    [Tooltip("Capas consideradas suelo para pegar al NPC y enemigos.")]
    public LayerMask groundLayer = 6;
    [Tooltip("Altura desde la que lanzamos el raycast hacia abajo.")]
    public float groundRayHeight = 3f;
    [Tooltip("Separacion vertical minima para evitar que el modelo atraviese el suelo.")]
    public float groundOffset = 0.05f;
    [Tooltip("Distancia maxima para encontrar el suelo bajo los personajes.")]
    public float groundCheckDistance = 6f;

    [Header("Player circle")]
    public float playerFollowRadius = 8f;

    [Header("Stats")]
    public float maxHealth = 100f;
    public float health = 100f;
    public float maxFood = 100f;
    public float food = 100f;
    [Range(0f, 1f)] public float foodLossHealthThreshold = 0.3f; // cuando baja de 30% pierde comida

    [Header("Escape")]
    public float dangerRadius = 6f;

    [Header("UI Bars")]
    public bool showBars = true;
    public Vector2 barSize = new Vector2(80f, 8f);
    public Vector3 barWorldOffset = new Vector3(0f, 2f, 0f);
    public Color barBgColor = new Color(0f, 0f, 0f, 0.6f);
    public Color foodColor = new Color(0.15f, 0.75f, 0.2f, 0.9f);
    public float foodGatherPerSecond = 40f;
    public float barVisibleDistance = 25f;

    [Header("Arrive")]
    public float arriveRadius = 2f;
    public float slowRadius = 5f;

    private EscortState currentState = EscortState.WaitingForPlayer;
    private int currentWaypointIndex = 0;
    private Transform currentFoodTarget = null;
    private EscortState previousStateBeforeEscape;
    private Transform lastDangerEnemy = null;
    private float lastLoggedFood;
    private Texture2D barBgTex;
    private Texture2D barFoodTex;

    private void Reset()
    {
        agent = GetComponent<SteeringAgent>();
    }

    private void Start()
    {
        lastLoggedFood = food;
        LogNeeds();
        CreateBarTextures();
    }

    private void Update()
    {
        if (agent == null || player == null)
            return;

        // Cambios de estado automaticos
        HandleStateTransitions();

        // Calcular steering segun estado
        Vector3 steering = Vector3.zero;

        switch (currentState)
        {
            case EscortState.WaitingForPlayer:
                agent.StopImmediate();
                break;

            case EscortState.MovingToGoal:
                steering = DoMovingToGoal();
                break;

            case EscortState.GoingForFood:
                steering = DoGoingForFood();
                break;

            case EscortState.Escaping:
                steering = DoEscape();
                break;
        }

        agent.ApplySteering(steering);
        StickToGround(transform);
        LogNeeds();
    }

    private void HandleStateTransitions()
    {
        float distToPlayer = Vector3.Distance(transform.position, player.position);

        Transform dangerEnemy = GetClosestEnemyInRange(dangerRadius);
        if (dangerEnemy != null && currentState != EscortState.Escaping)
        {
            previousStateBeforeEscape = currentState;
            currentState = EscortState.Escaping;
            lastDangerEnemy = dangerEnemy;
            return;
        }

        // Si ya estabamos escapando y el enemigo se aleja, retomamos
        if (currentState == EscortState.Escaping)
        {
            Transform stillDanger = GetClosestEnemyInRange(dangerRadius * 1.2f);
            if (stillDanger == null)
            {
                currentState = previousStateBeforeEscape == EscortState.Escaping ? EscortState.MovingToGoal : previousStateBeforeEscape;
            }
            else
            {
                lastDangerEnemy = stillDanger;
            }
            return;
        }

        // Si el jugador se aleja demasiado, siempre volvemos a esperar
        if (distToPlayer > playerFollowRadius && currentState != EscortState.WaitingForPlayer)
        {
            currentState = EscortState.WaitingForPlayer;
            return;
        }

        // Si estamos esperando y el jugador entra en el circulo, empezamos a avanzar
        if (currentState == EscortState.WaitingForPlayer && distToPlayer <= playerFollowRadius)
        {
            currentState = EscortState.MovingToGoal;
        }

        // Comprobar si necesitamos comida
        bool lowFood = food <= maxFood * 0.5f; // menos de 50%
        if (lowFood && currentState == EscortState.MovingToGoal)
        {
            currentFoodTarget = GetClosestTransform(foodSpawns);
            if (currentFoodTarget != null)
                currentState = EscortState.GoingForFood;
        }

        // Comprobar si hemos llegado al goal
        if (currentState == EscortState.MovingToGoal && goal != null)
        {
            float distToGoal = Vector3.Distance(transform.position, goal.position);
            if (distToGoal <= arriveRadius)
            {
                agent.StopImmediate();
            }
        }

    }

    private Vector3 DoMovingToGoal()
    {
        if (pathWaypoints == null || pathWaypoints.Length == 0)
            return Vector3.zero;

        Transform target = pathWaypoints[currentWaypointIndex];

        // Pasar al siguiente waypoint si estamos cerca (solo plano)
        float dist = PlanarDistance(transform.position, target.position);
        if (dist <= arriveRadius && currentWaypointIndex < pathWaypoints.Length - 1)
        {
            currentWaypointIndex++;
            target = pathWaypoints[currentWaypointIndex];
        }

        return Seek(target.position);
    }

    private Vector3 DoGoingForFood()
    {
        if (currentFoodTarget == null)
        {
            currentState = EscortState.MovingToGoal;
            return Vector3.zero;
        }

        float dist = Vector3.Distance(transform.position, currentFoodTarget.position);

        if (dist <= arriveRadius)
        {
            // Recoger comida progresivamente
            float prevFood = food;
            food = Mathf.Min(maxFood, food + foodGatherPerSecond * Time.deltaTime);
            if (!Mathf.Approximately(prevFood, food))
                LogNeeds();

            if (Mathf.Approximately(food, maxFood))
            {
                currentFoodTarget = null;
                currentState = EscortState.MovingToGoal;
            }
            return Vector3.zero;
        }

        return Arrive(currentFoodTarget.position);
    }

    private Vector3 DoEscape()
    {
        Transform enemy = lastDangerEnemy != null ? lastDangerEnemy : GetClosestEnemyInRange(dangerRadius * 1.5f);
        if (enemy == null)
        {
            currentState = previousStateBeforeEscape;
            return Vector3.zero;
        }

        Vector3 fleeDir = (transform.position - enemy.position);
        fleeDir.y = 0f;
        if (fleeDir.sqrMagnitude < 0.0001f)
            return Vector3.zero;

        fleeDir.Normalize();
        Vector3 desiredVelocity = fleeDir * agent.maxSpeed;
        return desiredVelocity - agent.Velocity;
    }

    // --- Steering basicos ---

    private Vector3 Seek(Vector3 targetPos)
    {
        Vector3 desired = (targetPos - transform.position);
        desired.y = 0f; // solo movimiento horizontal

        desired = desired.normalized * agent.maxSpeed;
        return desired - agent.Velocity;
    }

    private Vector3 Arrive(Vector3 targetPos)
    {
        Vector3 toTarget = targetPos - transform.position;
        toTarget.y = 0f;

        float dist = toTarget.magnitude;
        if (dist < 0.01f)
            return -agent.Velocity; // frenar

        float targetSpeed = agent.maxSpeed;

        if (dist < slowRadius)
            targetSpeed = agent.maxSpeed * (dist / slowRadius);

        Vector3 desired = toTarget.normalized * targetSpeed;
        return desired - agent.Velocity;
    }

    // --- Utilidades ---

    private float PlanarDistance(Vector3 a, Vector3 b)
    {
        Vector3 delta = a - b;
        delta.y = 0f;
        return delta.magnitude;
    }

    private Transform GetClosestTransform(Transform[] list)
    {
        if (list == null || list.Length == 0)
            return null;

        Transform best = null;
        float bestDist = Mathf.Infinity;

        foreach (var t in list)
        {
            if (t == null) continue;
            float d = Vector3.Distance(transform.position, t.position);
            if (d < bestDist)
            {
                bestDist = d;
                best = t;
            }
        }

        return best;
    }

    private Transform GetClosestEnemyInRange(float range)
    {
        Transform best = null;
        float bestDist = range;

        if (enemyLayerMask != 0)
        {
            Collider[] hits = Physics.OverlapSphere(transform.position, range, enemyLayerMask, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
            {
                Transform t = hit.transform;
                float d = Vector3.Distance(transform.position, t.position);
                if (d <= bestDist)
                {
                    bestDist = d;
                    best = t;
                }
            }
        }

        return best;
    }

    // --- Dano y comida ---

    public void TakeDamage(float amount)
    {
        // El dano reduce comida directamente
        food -= amount;
        food = Mathf.Clamp(food, 0f, maxFood);
        LogNeeds();
    }

    // --- Pegado al suelo ---

    private void StickToGround(Transform t)
    {
        if (t == null) return;

        Vector3 origin = t.position + Vector3.up * groundRayHeight;
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, groundCheckDistance, groundLayer, QueryTriggerInteraction.Ignore))
        {
            Vector3 pos = t.position;
            pos.y = hit.point.y + groundOffset;
            t.position = pos;
            t.up = hit.normal;
        }
    }

    

    // --- Logging ---

    private void LogNeeds()
    {
        if (Mathf.Approximately(food, lastLoggedFood))
            return;

        float missingFood = Mathf.Max(0f, maxFood - food);
        Debug.Log($"Escort NPC - Comida faltante: {missingFood:0.0}/{maxFood:0.0}");

        lastLoggedFood = food;
    }

    // --- UI ---

    private void OnGUI()
    {
        if (!showBars)
            return;

        if (Camera.main == null)
            return;

        if (barBgTex == null || barFoodTex == null)
            CreateBarTextures();

        Vector3 worldPos = transform.position + barWorldOffset;
        Vector3 screenPos = Camera.main.WorldToScreenPoint(worldPos);
        float distToCam = Vector3.Distance(Camera.main.transform.position, worldPos);

        // Si esta detras de la camara o muy lejos no dibujamos
        if (screenPos.z < 0f || distToCam > barVisibleDistance)
            return;

        float clampedFood = Mathf.Clamp01(maxFood <= 0f ? 0f : food / maxFood);

        float w = barSize.x;
        float h = barSize.y;
        float x = screenPos.x - w * 0.5f;
        float y = Screen.height - screenPos.y; 
        Rect foodBg = new Rect(x, y, w, h);
        GUI.DrawTexture(foodBg, barBgTex);
        if (clampedFood > 0f && barFoodTex != null)
        {
            GUI.DrawTexture(new Rect(x, y, w * clampedFood, h), barFoodTex);
        }
    }

    private void CreateBarTextures()
    {
        barBgTex = MakeTex(barBgColor);
        barFoodTex = MakeTex(foodColor);
    }

    private Texture2D MakeTex(Color color)
    {
        Texture2D tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, color);
        tex.Apply();
        return tex;
    }

    // --- Gizmos para el informe ---

    private void OnDrawGizmosSelected()
    {
        // Circulo del jugador
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, playerFollowRadius);

        // Waypoints y camino
        if (pathWaypoints != null && pathWaypoints.Length > 0)
        {
            Gizmos.color = Color.yellow;
            for (int i = 0; i < pathWaypoints.Length; i++)
            {
                if (pathWaypoints[i] == null) continue;
                Gizmos.DrawSphere(pathWaypoints[i].position, 0.3f);

                if (i < pathWaypoints.Length - 1 && pathWaypoints[i + 1] != null)
                {
                    Gizmos.DrawLine(pathWaypoints[i].position, pathWaypoints[i + 1].position);
                }
            }
        }

        // Spawns de comida
        if (foodSpawns != null)
        {
            Gizmos.color = Color.green;
            foreach (var f in foodSpawns)
            {
                if (f == null) continue;
                Gizmos.DrawCube(f.position, Vector3.one * 0.5f);
            }
        }
    }
}
