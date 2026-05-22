using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Cysharp.Threading.Tasks;

/// <summary>
/// Kontroler wejœcia do gry: po zalogowaniu szuka wolnego serwera,
/// a po wejœciu inicjalizuje sonar na kamerze gracza.
///
/// Podepnij na obiekcie w scenie lobby/g³ównego menu.
/// </summary>
public class GameEntryController : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private Button enterGameButton;
    [SerializeField] private TextMeshProUGUI statusLabel;
    [SerializeField] private GameObject loadingSpinner;

    [Header("Kamera gracza (scena gry)")]
    [SerializeField] private SonarOutline sonarOutline; // podepnij po za³adowaniu sceny

    void Start()
    {
        enterGameButton.onClick.AddListener(() => OnEnterGame().Forget());
    }

    private async UniTaskVoid OnEnterGame()
    {
        if (!AccountManager.Instance.IsLoggedIn)
        {
            SetStatus("Najpierw siê zaloguj.", error: true);
            return;
        }

        SetLoading(true);
        SetStatus("Szukam wolnego serwera…");

        // Opcjonalnie: posortuj serwery wg pingu dla najni¿szego latency
        // await ServerManager.Instance.SortByPing();

        var result = await ServerManager.Instance.ConnectToAvailable();

        if (!result.Success)
        {
            SetLoading(false);
            SetStatus($"Brak wolnych serwerów.\n{result.Error}", error: true);
            return;
        }

        SetStatus($"Po³¹czono z serwerem! ({result.Server.FreeSlots} wolnych slotów)\n£adowanie…");

        // Tu za³aduj scenê gry lub po³¹cz siê przez sieæ (Mirror, Netcode, itp.)
        // Przyk³ad: SceneManager.LoadSceneAsync("GameScene");

        await UniTask.Delay(800); // symulacja ³adowania

        // Po za³adowaniu sceny gry — aktywuj sonar na kamerze gracza
        if (sonarOutline != null)
        {
            sonarOutline.enabled = true;
            sonarOutline.TriggerManual(); // pierwszy puls od razu
        }

        SetLoading(false);
    }

    private void SetStatus(string msg, bool error = false)
    {
        if (statusLabel == null) return;
        statusLabel.text = msg;
        statusLabel.color = error
            ? new Color(0.9f, 0.2f, 0.2f)
            : new Color(0.2f, 0.7f, 0.3f);
        statusLabel.gameObject.SetActive(true);
    }

    private void SetLoading(bool on)
    {
        enterGameButton.interactable = !on;
        if (loadingSpinner != null) loadingSpinner.SetActive(on);
    }
}