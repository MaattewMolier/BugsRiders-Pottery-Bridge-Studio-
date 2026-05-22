using UnityEngine;

/// <summary>
/// Singleton zbierający wejście z mobilnego UI i klawiatury PC.
/// NIE zawiera logiki gracza — tylko przechowuje stan wejścia.
/// </summary>
public class MobileInputManager : MonoBehaviour
{
    // ─── Singleton ──────────────────────────────────────────
    public static MobileInputManager Instance { get; private set; }

    // ─── Joysticki ──────────────────────────────────────────
    [Header("Joysticki (przypisz w Inspektorze)")]
    public MobileJoystick movementJoystick;
    public MobileJoystick cameraJoystick;

    // ─── Publiczny stan wejścia ─────────────────────────────
    public Vector2 MovementInput { get; private set; }
    public Vector2 CameraInput { get; private set; }

    public bool ShootPressed { get; private set; }
    public bool ReloadPressed { get; private set; }
    public bool WeaponSwitchPressed { get; private set; }
    public bool CameraTogglePressed { get; private set; }
    public bool MenuPressed { get; private set; }

    // ─── Awake ─────────────────────────────────────────────
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    // ─── Update ────────────────────────────────────────────
    private void Update()
    {
        ReadMovement();
        ReadCamera();
        ReadKeyboardButtons();
    }

    // ─── Ruch ──────────────────────────────────────────────
    private void ReadMovement()
    {
        if (movementJoystick != null && movementJoystick.InputDirection != Vector2.zero)
        {
            MovementInput = movementJoystick.InputDirection;
        }
        else
        {
            float h = Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");
            Vector2 kb = new Vector2(h, v);
            MovementInput = kb.magnitude > 0.1f ? kb.normalized : Vector2.zero;
        }
    }

    // ─── Kamera ────────────────────────────────────────────
    private void ReadCamera()
    {
        if (cameraJoystick != null && cameraJoystick.InputDirection != Vector2.zero)
        {
            CameraInput = cameraJoystick.InputDirection;
        }
        else
        {
            float mx = Input.GetAxis("Mouse X");
            float my = Input.GetAxis("Mouse Y");
            CameraInput = new Vector2(mx, my);
        }
    }

    // ─── Klawiatura PC (fallback) ───────────────────────────
    private void ReadKeyboardButtons()
    {
        if (Application.isMobilePlatform) return;

        ShootPressed = Input.GetMouseButton(0);
        ReloadPressed = Input.GetKeyDown(KeyCode.R);
        WeaponSwitchPressed = Input.GetKeyDown(KeyCode.P);
        CameraTogglePressed = Input.GetKeyDown(KeyCode.T);
        MenuPressed = Input.GetKeyDown(KeyCode.Escape);
    }

    // ─── API dla MobileButton.cs ────────────────────────────
    public void SetShoot(bool value) => ShootPressed = value;
    public void SetReload(bool value) => ReloadPressed = value;
    public void SetWeaponSwitch(bool value) => WeaponSwitchPressed = value;
    public void SetCameraToggle(bool value) => CameraTogglePressed = value;
    public void SetMenu(bool value) => MenuPressed = value;
}