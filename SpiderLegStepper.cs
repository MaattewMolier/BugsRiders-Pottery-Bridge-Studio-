using UnityEngine;

public class SpiderLegStepper : MonoBehaviour
{
    [Header("Punkty referencyjne")]
    public Transform hipAnchor;      // skąd wychodzi noga
    public Transform footTarget;     // gdzie stopa stoi
    public Transform stepTarget;     // gdzie stopa chce stać
    public Transform legRoot;        // obiekt który obracamy

    [Header("Sparowana noga")]
    public SpiderLegStepper pairedLeg;

    [Header("Parametry kroku")]
    public float stepTriggerDistance = 0.3f;
    public float stepHeight = 0.15f;
    public float stepDuration = 0.15f;
    public float raycastDistance = 2.5f;
    public LayerMask groundMask;

    public bool IsStepping => isStepping;

    private bool isStepping;
    private float stepTimer;
    private Vector3 stepFrom;
    private Vector3 stepTo;

    void Start()
    {
        if (footTarget == null || stepTarget == null) return;

        // Znajdź podłoże pod tym miejscem i tam postaw stopę
        Vector3 ground = SampleGround(stepTarget.position);
        footTarget.position = ground != Vector3.zero
            ? ground
            : stepTarget.position + Vector3.down * 0.1f;
    }

    void Update()
    {
        if (isStepping)
            DoStep();
        else
            TryTriggerStep();

        PointLegAtFoot();
    }

    // ─── Logika kroku ───────────────────────────────────────────────

    void TryTriggerStep()
    {
        if (footTarget == null || stepTarget == null) return;
        if (pairedLeg != null && pairedLeg.IsStepping) return;

        float dist = Vector3.Distance(footTarget.position, stepTarget.position);
        if (dist < stepTriggerDistance) return;

        Vector3 ground = SampleGround(stepTarget.position);
        if (ground == Vector3.zero) return;

        stepFrom = footTarget.position;
        stepTo = ground;
        stepTimer = 0f;
        isStepping = true;
    }

    void DoStep()
    {
        stepTimer += Time.deltaTime;
        float t = Mathf.Clamp01(stepTimer / stepDuration);
        float st = Mathf.SmoothStep(0f, 1f, t);

        Vector3 p = Vector3.Lerp(stepFrom, stepTo, st);
        p.y += Mathf.Sin(t * Mathf.PI) * stepHeight;
        footTarget.position = p;

        if (t >= 1f)
        {
            footTarget.position = stepTo;
            isStepping = false;
        }
    }

    // ─── Wizualizacja nogi ──────────────────────────────────────────

    void PointLegAtFoot()
    {
        // legRoot NIE jest przesuwany - tylko obracany wokół swojej pozycji
        // Noga "wychodzi" z legRoot i wskazuje w stronę footTarget
        if (legRoot == null || hipAnchor == null || footTarget == null) return;

        Vector3 dir = footTarget.position - hipAnchor.position;
        if (dir.sqrMagnitude < 0.0001f) return;

        // Obróć legRoot tak żeby jego lokalna oś Z wskazywała na footTarget
        // Vector3.up jako "góra" żeby noga nie robiła rollu
        legRoot.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
    }

    // ─── Raycast ────────────────────────────────────────────────────

    Vector3 SampleGround(Vector3 from)
    {
        Vector3 origin = from + Vector3.up * 0.5f; // Zmniejszamy wysokość startu do 0.5
        // Rysuj czerwoną linię w edytorze, żebyś widział zasięg nogi
        Debug.DrawRay(origin, Vector3.down * raycastDistance, Color.red);

        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, raycastDistance, groundMask))
            return hit.point;
        return Vector3.zero;
    }

    // ─── Debug Gizmos ───────────────────────────────────────────────

    void OnDrawGizmos()
    {
        if (footTarget != null)
        {
            Gizmos.color = isStepping ? Color.yellow : Color.green;
            Gizmos.DrawWireSphere(footTarget.position, 0.08f);
        }
        if (stepTarget != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(stepTarget.position, 0.05f);
        }
        if (hipAnchor != null && footTarget != null)
        {
            Gizmos.color = Color.white;
            Gizmos.DrawLine(hipAnchor.position, footTarget.position);
        }
        if (stepTarget != null)
        {
            // Wizualizuj raycast
            Gizmos.color = Color.red;
            Gizmos.DrawLine(
                stepTarget.position + Vector3.up,
                stepTarget.position + Vector3.down * raycastDistance);
        }
    }
}