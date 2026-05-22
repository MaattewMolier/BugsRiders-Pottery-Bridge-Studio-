using UnityEngine;
using Mirror;

/// <summary>
/// Mostek między mobilnym UI a PlayerManager (Mirror).
/// Zastępuje PlayerController.cs — NIE twórz osobnego PlayerController.
/// Umieść ten skrypt na tym samym GameObject co PlayerManager.
/// </summary>
[RequireComponent(typeof(PlayerManager))]
public class MobileInputBridge : NetworkBehaviour
{
    [Header("Kamera")]
    [Tooltip("Transform kamery TPP (ten sam co w PlayerCameraTPP)")]
    public Transform cameraTransform;

    [Tooltip("Czułość joysticka kamery")]
    public float cameraSensitivity = 80f;

    [Tooltip("Limit pionowy kamery (dół)")]
    public float cameraMinY = -30f;

    [Tooltip("Limit pionowy kamery (góra)")]
    public float cameraMaxY = 60f;

    [Header("UI Menu")]
    [Tooltip("Panel pauzy / menu ESC")]
    public GameObject menuPanel;

    // ─── Prywatne ──────────────────────────────────────────
    private PlayerManager _player;
    private float _cameraPitch;
    private float _currentYaw;

    // ─── Przyciski jednoklatkowe ────────────────────────────
    // Joysticki zwracają ciągły wektor — przyciski muszą być
    // obsłużone jako impulsy (tylko pierwsza klatka wciśnięcia).
    private bool _shootHandled;
    private bool _reloadHandled;
    private bool _weaponHandled;
    private bool _cameraHandled;
    private bool _menuHandled;

    // ─── Unity ─────────────────────────────────────────────
    private void Awake()
    {
        _player = GetComponent<PlayerManager>();
        _currentYaw = transform.eulerAngles.y;
    }

    private void Update()
    {
        // Tylko lokalny gracz steruje — Mirror wymaga tego sprawdzenia
        if (!isLocalPlayer) return;

        // Nie steruj gdy gracz martwy lub UI zablokowane
        if (!_player.isAlive || !_player.IsInputEnabled()) return;

        MobileInputManager input = MobileInputManager.Instance;
        if (input == null) return;

        HandleMovement(input.MovementInput);
        HandleCamera(input.CameraInput);
        HandleButtons(input);
    }

    // ─── Ruch (lewy joystick / WASD) ───────────────────────
    private void HandleMovement(Vector2 dir)
    {
        // PlayerManager.SendMovement wysyła CmdMove przez sieć
        _player.SendMovement(dir);
    }

    // ─── Kamera (prawy joystick / mysz) ────────────────────
    private void HandleCamera(Vector2 dir)
    {
        if (dir.sqrMagnitude < 0.01f) return;

        // Obrót poziomy — wysyłamy yaw do serwera
        _currentYaw += dir.x * cameraSensitivity * Time.deltaTime;
        _player.SendRotation(_currentYaw);

        // Obrót pionowy — lokalny (kamera jest tylko u klienta)
        _cameraPitch -= dir.y * cameraSensitivity * Time.deltaTime;
        _cameraPitch = Mathf.Clamp(_cameraPitch, cameraMinY, cameraMaxY);

        if (cameraTransform != null)
            cameraTransform.localEulerAngles = new Vector3(_cameraPitch, 0f, 0f);
    }

    // ─── Przyciski akcji ────────────────────────────────────
    private void HandleButtons(MobileInputManager input)
    {
        // STRZAŁ (LM / przycisk Strzał)
        // TryShoot() robi raycast kamery i wywołuje CmdRangedAttack
        if (input.ShootPressed && !_shootHandled)
        {
            _player.TryShoot();
            _shootHandled = true;
        }
        if (!input.ShootPressed) _shootHandled = false;

        // PRZEŁADOWANIE (R / przycisk Przeładuj)
        if (input.ReloadPressed && !_reloadHandled)
        {
            _player.RequestReload();
            _reloadHandled = true;
        }
        if (!input.ReloadPressed) _reloadHandled = false;

        // ZMIANA BRONI (P / przycisk Broń)
        if (input.WeaponSwitchPressed && !_weaponHandled)
        {
            _player.CmdSwitchWeapon();
            _weaponHandled = true;
        }
        if (!input.WeaponSwitchPressed) _weaponHandled = false;

        // ZMIANA KAMERY (T / przycisk Kamera)
        // Nóż / broń do wyboru zależy od Twojej logiki
        if (input.CameraTogglePressed && !_cameraHandled)
        {
            _player.CmdToogleKnife();
            _cameraHandled = true;
        }
        if (!input.CameraTogglePressed) _cameraHandled = false;

        // MENU (ESC / przycisk Menu)
        if (input.MenuPressed && !_menuHandled)
        {
            ToggleMenu();
            _menuHandled = true;
        }
        if (!input.MenuPressed) _menuHandled = false;
    }

    // ─── Menu ───────────────────────────────────────────────
    private void ToggleMenu()
    {
        if (menuPanel == null) return;
        bool show = !menuPanel.activeSelf;
        menuPanel.SetActive(show);

        // Zablokuj wejście gracza gdy menu otwarte
        _player.SetInputEnabledLocal(!show);
        Time.timeScale = show ? 0f : 1f;
    }
}