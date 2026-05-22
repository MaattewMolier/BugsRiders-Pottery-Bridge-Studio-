using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Przycisk mobilny obsługujący wciśnięcie i zwolnienie.
/// Informuje MobileInputManager o stanie przycisku.
/// Umieść na każdym Button (Strzał, Przeładuj, Broń, Kamera, Menu).
/// </summary>
public class MobileButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public enum ButtonType
    {
        Shoot,        // LM
        Reload,       // R
        WeaponSwitch, // P
        CameraToggle, // T
        Menu          // ESC
    }

    [Tooltip("Wybierz typ przycisku")]
    public ButtonType buttonType;

    // ─── Dotyk: wciśnięcie ──────────────────────────────────
    public void OnPointerDown(PointerEventData eventData)
    {
        SetState(true);
    }

    // ─── Dotyk: zwolnienie ──────────────────────────────────
    public void OnPointerUp(PointerEventData eventData)
    {
        SetState(false);
    }

    private void SetState(bool pressed)
    {
        if (MobileInputManager.Instance == null) return;

        switch (buttonType)
        {
            case ButtonType.Shoot: MobileInputManager.Instance.SetShoot(pressed); break;
            case ButtonType.Reload: MobileInputManager.Instance.SetReload(pressed); break;
            case ButtonType.WeaponSwitch: MobileInputManager.Instance.SetWeaponSwitch(pressed); break;
            case ButtonType.CameraToggle: MobileInputManager.Instance.SetCameraToggle(pressed); break;
            case ButtonType.Menu: MobileInputManager.Instance.SetMenu(pressed); break;
        }
    }
}