using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Joystick mobilny – obsługuje ruch gracza LUB kamerę.
/// Cały Panel jest obszarem dotykowym (IPointerDownHandler na rodzicu).
/// Umieść ten skrypt na obiekcie Panel (np. LeftJoystickPanel).
/// </summary>
public class MobileJoystick : MonoBehaviour,
    IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [Header("Referencje UI")]
    [Tooltip("Obraz tła joysticka (BG circle)")]
    public RectTransform joystickBackground;

    [Tooltip("Obraz uchwytu joysticka (Handle circle)")]
    public RectTransform joystickHandle;

    [Header("Ustawienia")]
    [Tooltip("Maksymalny promień przesunięcia uchwytu (px)")]
    public float handleRange = 60f;

    [Tooltip("Strefa martwa – wartości poniżej tej wartości = 0")]
    [Range(0f, 1f)]
    public float deadZone = 0.1f;

    // --- Publiczny output (czytany przez PlayerController) ---
    public Vector2 InputDirection { get; private set; }

    private Vector2 _startPos;
    private RectTransform _canvasRect;
    private bool _isActive;

    private void Awake()
    {
        // Pobierz Canvas nadrzędny
        Canvas canvas = GetComponentInParent<Canvas>();
        _canvasRect = canvas.GetComponent<RectTransform>();

        // Schowaj tło i uchwyt na starcie (pojawią się przy dotyku)
        SetJoystickVisible(false);
    }

    // ─── Dotyk: wciśnięcie ──────────────────────────────────
    public void OnPointerDown(PointerEventData eventData)
    {
        _isActive = true;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            _canvasRect, eventData.position, eventData.pressEventCamera, out _startPos);

        joystickBackground.anchoredPosition = _startPos;
        joystickHandle.anchoredPosition = _startPos;
        SetJoystickVisible(true);
    }

    // ─── Dotyk: przesunięcie ────────────────────────────────
    public void OnDrag(PointerEventData eventData)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            _canvasRect, eventData.position, eventData.pressEventCamera, out Vector2 currentPos);

        Vector2 delta = currentPos - _startPos;
        Vector2 clamped = Vector2.ClampMagnitude(delta, handleRange);

        joystickHandle.anchoredPosition = _startPos + clamped;

        Vector2 normalized = clamped / handleRange;
        InputDirection = normalized.magnitude > deadZone ? normalized : Vector2.zero;
    }

    // ─── Dotyk: zwolnienie ──────────────────────────────────
    public void OnPointerUp(PointerEventData eventData)
    {
        _isActive = false;
        InputDirection = Vector2.zero;
        joystickHandle.anchoredPosition = joystickBackground.anchoredPosition;
        SetJoystickVisible(false);
    }

    private void SetJoystickVisible(bool visible)
    {
        if (joystickBackground != null) joystickBackground.gameObject.SetActive(visible);
        if (joystickHandle != null) joystickHandle.gameObject.SetActive(visible);
    }
}