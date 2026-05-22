using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SonarOutline : MonoBehaviour
{
    // ?????????????????????????????????????????????
    // Inspektor
    // ?????????????????????????????????????????????
    [Header("Zasiêg i czêstotliwoœæ")]
    [SerializeField] private float sonarRadius = 40f;   // maks. zasiêg fali
    [SerializeField] private float sonarInterval = 4f;    // co ile sekund fala
    [SerializeField] private float highlightDuration = 2.5f;  // jak d³ugo œwieci obiekt

    [Header("Materia³ outlineu")]
    [SerializeField] private Material outlineMaterial;        // shader ZTest Always
    [SerializeField] private float outlineWidth = 0.04f;

    [Header("Kolory")]
    [SerializeField] private Color sonarColor = new Color(0f, 1f, 0.6f, 1f);
    [SerializeField] private Color enemyColor = new Color(1f, 0.2f, 0.2f, 1f);
    [SerializeField] private Color interactColor = new Color(1f, 0.85f, 0f, 1f);

    [Header("Tag celów")]
    [SerializeField] private string targetTag = "SonarTarget";
    [SerializeField] private string enemyTag = "Enemy";
    [SerializeField] private string interactableTag = "Interactable";

    [Header("Efekt wizualny fali (opcjonalnie)")]
    [SerializeField] private GameObject sonarRingPrefab;  // opcjonalny particle ring

    // ?????????????????????????????????????????????
    // Stan wewnêtrzny
    // ?????????????????????????????????????????????
    private Transform _origin;
    private float _timer;

    // Obiekt ? lista (renderer, indeks materia³u outlineu)
    private readonly Dictionary<GameObject, SonarTarget> _active
        = new Dictionary<GameObject, SonarTarget>();

    private class SonarTarget
    {
        public Renderer[] renderers;
        public List<int> outlineMatIndices = new List<int>();
        public Coroutine fadeRoutine;
    }

    // ?????????????????????????????????????????????
    // Unity lifecycle
    // ?????????????????????????????????????????????
    void Start()
    {
        _origin = transform;
        _timer = sonarInterval; // pierwsze uderzenie od razu
    }

    void Update()
    {
        _timer -= Time.deltaTime;
        if (_timer <= 0f)
        {
            _timer = sonarInterval;
            PulseSonar();
        }
    }

    // ?????????????????????????????????????????????
    // Publiczne API
    // ?????????????????????????????????????????????

    /// <summary>Wywo³aj rêcznie (np. na klikniêcie przycisku) aby wymusiæ puls.</summary>
    public void TriggerManual() => PulseSonar();

    // ?????????????????????????????????????????????
    // Logika sonaru
    // ?????????????????????????????????????????????
    private void PulseSonar()
    {
        if (sonarRingPrefab != null)
            Instantiate(sonarRingPrefab, _origin.position, Quaternion.identity);

        Collider[] hits = Physics.OverlapSphere(_origin.position, sonarRadius);

        foreach (var col in hits)
        {
            GameObject go = col.gameObject;

            // Filtruj po tagach
            if (!go.CompareTag(targetTag) &&
                !go.CompareTag(enemyTag) &&
                !go.CompareTag(interactableTag))
                continue;

            // Wybierz kolor na podstawie tagu
            Color chosenColor = go.CompareTag(enemyTag) ? enemyColor
                              : go.CompareTag(interactableTag) ? interactColor
                              : sonarColor;

            HighlightObject(go, chosenColor);
        }
    }

    private void HighlightObject(GameObject go, Color color)
    {
        // Jeœli ju¿ œwieci — zresetuj timer
        if (_active.TryGetValue(go, out var existing))
        {
            if (existing.fadeRoutine != null) StopCoroutine(existing.fadeRoutine);
            UpdateOutlineColor(existing, color);
            existing.fadeRoutine = StartCoroutine(FadeOut(go, existing, highlightDuration));
            return;
        }

        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;

        var target = new SonarTarget { renderers = renderers };

        foreach (var rend in renderers)
        {
            // Dodaj materia³ outlineu jako dodatkow¹ warstwê
            var mats = new List<Material>(rend.sharedMaterials);

            Material outlineMat = new Material(outlineMaterial);
            outlineMat.SetColor("_OutlineColor", color);
            outlineMat.SetFloat("_OutlineWidth", outlineWidth);
            outlineMat.SetFloat("_Alpha", 1f);

            target.outlineMatIndices.Add(mats.Count);
            mats.Add(outlineMat);
            rend.materials = mats.ToArray();
        }

        _active[go] = target;
        target.fadeRoutine = StartCoroutine(FadeOut(go, target, highlightDuration));
    }

    private void UpdateOutlineColor(SonarTarget target, Color color)
    {
        foreach (var rend in target.renderers)
        {
            // Ostatni materia³ to nasz outline
            var mats = rend.materials;
            Material last = mats[mats.Length - 1];
            if (last.HasProperty("_OutlineColor"))
            {
                last.SetColor("_OutlineColor", color);
                last.SetFloat("_Alpha", 1f);
            }
        }
    }

    private IEnumerator FadeOut(GameObject go, SonarTarget target, float duration)
    {
        float elapsed = 0f;
        float fadeStart = duration * 0.6f; // zacznij gasn¹æ po 60% czasu

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            if (go == null) yield break;

            float alpha = elapsed < fadeStart ? 1f
                        : Mathf.Lerp(1f, 0f, (elapsed - fadeStart) / (duration - fadeStart));

            foreach (var rend in target.renderers)
            {
                if (rend == null) continue;
                var mats = rend.materials;
                Material last = mats[mats.Length - 1];
                if (last.HasProperty("_Alpha"))
                    last.SetFloat("_Alpha", alpha);
            }

            yield return null;
        }

        RemoveOutline(go, target);
    }

    private void RemoveOutline(GameObject go, SonarTarget target)
    {
        if (go == null) { _active.Remove(go); return; }

        foreach (var rend in target.renderers)
        {
            if (rend == null) continue;
            var mats = new List<Material>(rend.materials);
            // Usuñ ostatni materia³ (nasz outline)
            if (mats.Count > 0)
                mats.RemoveAt(mats.Count - 1);
            rend.materials = mats.ToArray();
        }

        _active.Remove(go);
    }

    void OnDestroy()
    {
        // Wyczyœæ wszystkie aktywne outline'y przy niszczeniu obiektu
        foreach (var kvp in _active)
            RemoveOutline(kvp.Key, kvp.Value);
        _active.Clear();
    }

    // Debug — rysuj zasiêg w edytorze
    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0f, 1f, 0.6f, 0.15f);
        Gizmos.DrawSphere(transform.position, sonarRadius);
        Gizmos.color = new Color(0f, 1f, 0.6f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, sonarRadius);
    }
}

