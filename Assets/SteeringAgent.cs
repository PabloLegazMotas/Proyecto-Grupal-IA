using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class SteeringAgent : MonoBehaviour
{
    public float maxSpeed = 5f;
    public float maxForce = 10f;
    public float mass = 1f;

    [Header("Suavizado")]
    [Tooltip("Fricción/arrastre para que el agente se estabilice cuando no hay steering.")]
    public float linearDamping = 0.15f;

    public Vector3 Velocity { get; private set; }

    private float verticalVel;

    private CharacterController controller;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
    }

    public void ApplySteering(Vector3 steering)
    {
        if (steering.magnitude > maxForce)
            steering = steering.normalized * maxForce;

        Vector3 acceleration = steering / Mathf.Max(0.0001f, mass);
        Velocity += acceleration * Time.deltaTime;

        float damp = Mathf.Clamp01(1f - linearDamping * Time.deltaTime);
        Velocity *= damp;

        if (Velocity.magnitude > maxSpeed)
            Velocity = Velocity.normalized * maxSpeed;

        // GRAVEDAD / PEGADO AL SUELO
        if (controller.isGrounded)
        {
            // mantenerlo pegado al suelo
            if (verticalVel < 0f) verticalVel = -2f;
        }
        else
        {
            verticalVel += Physics.gravity.y * Time.deltaTime; // gravity.y es negativo
        }

        // mover con componente vertical
        Vector3 move = Velocity;
        move.y = verticalVel;

        controller.Move(move * Time.deltaTime);

        if (Velocity.sqrMagnitude > 0.001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(Velocity);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 10f * Time.deltaTime);
        }
    }

    public void StopImmediate()
    {
        Velocity = Vector3.zero;
    }

    public void Brake(float brakeStrength01)
    {
        brakeStrength01 = Mathf.Clamp01(brakeStrength01);
        Velocity = Vector3.Lerp(Velocity, Vector3.zero, brakeStrength01);
    }
}
