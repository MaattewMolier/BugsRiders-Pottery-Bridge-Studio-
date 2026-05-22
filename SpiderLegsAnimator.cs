using UnityEngine;

public class SpiderLegsAnimator : MonoBehaviour
{
    [System.Serializable]
    public class LegData
    {
        public SpiderLegStepper stepper;
        [Tooltip("Pozycja w lokalnej przestrzeni cia³a gdzie noga chce staæ")]
        public Vector3 bodyOffset = new Vector3(0.4f, -0.1f, 0f);
    }

    [Header("6 nóg")]
    public LegData[] legs = new LegData[6];

    [Header("Teren")]
    public LayerMask groundMask;
    public float groundRayLength = 3f;

    [Header("Predykcja")]
    [Tooltip("Nogi trafiaj¹ PRZED cia³o o tyle sekund ruchu")]
    public float predictionTime = 0.1f;

    private Vector3 prevPos;
    private Vector3 vel;
    private bool grounded;

    void Start()
    {
        prevPos = transform.position;
        InitializeStepTargets(); 
    }

    void InitializeStepTargets()
    {
        foreach (var leg in legs)
        {
            if (leg.stepper == null || leg.stepper.stepTarget == null) continue;
            Vector3 ideal = transform.TransformPoint(leg.bodyOffset);
            leg.stepper.stepTarget.position = ideal;

            leg.stepper.footTarget.position = ideal;
        }
    }

    private Vector3 smoothedVel;

    void Update()
    {
        // Prêdkoœæ cia³a
        Vector3 rawVel = (transform.position - prevPos) / Mathf.Max(Time.deltaTime, 0.0001f);
        // V3.Lerp wyg³adzi nag³e skoki prêdkoœci
        Vector3 velocity = (transform.position - prevPos) / Time.deltaTime;
        prevPos = transform.position;

        if (velocity.magnitude < 0.1f)
        {
            velocity = Vector3.zero;
        }

        Vector3 flatVel = new Vector3(smoothedVel.x, 0f, smoothedVel.z);

        // SprawdŸ pod³o¿e
        grounded = Physics.Raycast(
            transform.position + Vector3.up * 0.5f,
            Vector3.down, groundRayLength, groundMask);

        // Aktualizuj StepTargety
        foreach (var leg in legs)
        {
            if (leg.stepper == null || leg.stepper.stepTarget == null) continue;

            // Przelicz offset na world space
            Vector3 ideal = transform.TransformPoint(leg.bodyOffset);

            // Dodaj predykcjê ruchu (tylko na ziemi)
            if (grounded)
                ideal += flatVel * predictionTime;

            leg.stepper.stepTarget.position = ideal;
        }
    }

    void OnDrawGizmos()
    {
        foreach (var leg in legs)
        {
            if (leg.stepper == null) continue;
            // Poka¿ idealn¹ pozycjê nogi (bez predykcji)
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(
                transform.TransformPoint(leg.bodyOffset), 0.06f);
        }
    }
}