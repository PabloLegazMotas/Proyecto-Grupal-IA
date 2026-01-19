using UnityEngine;

public static class SteeringBehaviors
{
    public static Vector3 Seek(SteeringAgent agent, Vector3 agentPos, Vector3 targetPos)
    {
        Vector3 desired = targetPos - agentPos;
        desired.y = 0f;

        if (desired.sqrMagnitude < 0.0001f)
            return Vector3.zero;

        desired = desired.normalized * agent.maxSpeed;
        return desired - agent.Velocity;
    }

    public static Vector3 Arrive(SteeringAgent agent, Vector3 agentPos, Vector3 targetPos, float slowRadius)
    {
        Vector3 toTarget = targetPos - agentPos;
        toTarget.y = 0f;

        float dist = toTarget.magnitude;
        if (dist < 0.01f)
            return -agent.Velocity;

        float targetSpeed = agent.maxSpeed;
        if (dist < slowRadius)
            targetSpeed = agent.maxSpeed * (dist / Mathf.Max(0.01f, slowRadius));

        Vector3 desired = toTarget.normalized * targetSpeed;
        return desired - agent.Velocity;
    }

    public static Vector3 Flee(SteeringAgent agent, Vector3 agentPos, Vector3 threatPos)
    {
        Vector3 desired = agentPos - threatPos;
        desired.y = 0f;

        if (desired.sqrMagnitude < 0.0001f)
            return Vector3.zero;

        desired = desired.normalized * agent.maxSpeed;
        return desired - agent.Velocity;
    }

    public static Vector3 ObstacleAvoidance(
        SteeringAgent agent,
        Transform agentTr,
        float lookAhead,
        float radius,
        LayerMask obstacleMask)
    {
        Vector3 origin = agentTr.position + Vector3.up * 0.5f;
        Vector3 dir = agent.Velocity.sqrMagnitude > 0.01f ? agent.Velocity.normalized : agentTr.forward;

        if (Physics.SphereCast(origin, radius, dir, out RaycastHit hit, lookAhead, obstacleMask, QueryTriggerInteraction.Ignore))
        {
            Vector3 away = Vector3.ProjectOnPlane(origin - hit.point, Vector3.up).normalized;
            Vector3 desired = away * agent.maxSpeed;
            return desired - agent.Velocity;
        }

        return Vector3.zero;
    }
}
