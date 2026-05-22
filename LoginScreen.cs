using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Cysharp.Threading.Tasks;

/// <summary>
/// Ekran logowania. Podpina siê pod AccountManager.
/// Umieœæ ten komponent na obiekcie Canvas -> LoginPanel.
/// </summary>
public class LoginScreen : MonoBehaviour
{
    [Header("Pola formularza")]
    [SerializeField] private TMP_InputField emailInput;
    [SerializeField] private TMP_InputField passwordInput;

    [Header("Przyciski")]
    [SerializeField] private Button loginButton;
    [SerializeField] private Button goToRegisterButton;
    [SerializeField] private Button logoutButton;

    [Header("Feedback")]
    [SerializeField] private TextMeshProUGUI statusText;
    [SerializeField] private GameObject loadingSpinner;

    [Header("Nawigacja (opcjonalne)")]
    [SerializeField] private GameObject loginPanel;
    [SerializeField] private GameObject registerPanel;
    [SerializeField] private GameObject gamePanel;
    [SerializeField] private GameObject buttonLogin;
    [SerializeField] private GameObject buttonLogout;

    [Header("Opcje")]
    [SerializeField] private Toggle rememberMeToggle;

    private const string PREF_EMAIL = "saved_email";
    private const string PREF_PASSWORD = "saved_password";
    private const string PREF_REMEMBER = "remember_me";

    private async void Start()
    {
        ClearStatus();
        SetLoading(false);
        loginPanel.SetActive(false);
        registerPanel.SetActive(false);

        loginButton.onClick.AddListener(() => OnLoginClicked().Forget());

        if (goToRegisterButton != null)
            goToRegisterButton.onClick.AddListener(GoToRegister);

        await LoadSavedLogin();

        // Enter na haœle wywo³uje logowanie
        passwordInput.onSubmit.AddListener(_ => OnLoginClicked().Forget());
    }

    private async UniTask OnLoginClicked()
    {
        ClearStatus();

        string email = emailInput.text.Trim();
        string password = passwordInput.text;

        string validationError = ValidateForm(email, password);
        if (validationError != null)
        {
            ShowError(validationError);
            return;
        }

        SetLoading(true);

        var (success, error) = await AccountManager.Instance.Login(email, password);

        SetLoading(false);

        if (success)
        {
            SaveLogin(email, password);
            var data = AccountManager.Instance.LoadedData;
            int level = AccountManager.LevelFrom(data.exp);
            ShowSuccess($"Witaj z powrotem, {data.playerName}! (Poziom {level})");

            await UniTask.Delay(100);
            GoToGame();
        }
        else
        {
            ShowError(TranslateFirebaseError(error));
        }
    }

    private string ValidateForm(string email, string password)
    {
        if (string.IsNullOrWhiteSpace(email))
            return "Adres e-mail jest wymagany.";

        if (!email.Contains("@") || !email.Contains("."))
            return "Podaj prawid³owy adres e-mail.";

        if (string.IsNullOrWhiteSpace(password))
            return "Has³o jest wymagane.";

        if (password.Length < 6)
            return "Has³o musi mieæ co najmniej 6 znaków.";

        return null;
    }

    private async UniTask LoadSavedLogin()
    {
        bool remember = PlayerPrefs.GetInt(PREF_REMEMBER, 0) == 1;

        if (rememberMeToggle != null)
            rememberMeToggle.isOn = remember;

        if (!remember)
            return;

        string savedEmail = PlayerPrefs.GetString(PREF_EMAIL, "");
        string savedPassword = PlayerPrefs.GetString(PREF_PASSWORD, "");

        if (string.IsNullOrEmpty(savedEmail) || string.IsNullOrEmpty(savedPassword))
            return;

        emailInput.text = savedEmail;
        passwordInput.text = savedPassword;

        ShowSuccess("Przywracanie sesji...");

        await UniTask.Delay(300);

        await OnLoginClicked();
    }

    private void SaveLogin(string email, string password)
    {
        bool remember = rememberMeToggle != null && rememberMeToggle.isOn;

        PlayerPrefs.SetInt(PREF_REMEMBER, remember ? 1 : 0);

        if (remember)
        {
            PlayerPrefs.SetString(PREF_EMAIL, email);
            PlayerPrefs.SetString(PREF_PASSWORD, password);
        }
        else
        {
            PlayerPrefs.DeleteKey(PREF_EMAIL);
            PlayerPrefs.DeleteKey(PREF_PASSWORD);
        }

        PlayerPrefs.Save();
    }

    private void SetLoading(bool isLoading)
    {
        loginButton.interactable = !isLoading;
        emailInput.interactable = !isLoading;
        passwordInput.interactable = !isLoading;

        if (goToRegisterButton != null) goToRegisterButton.interactable = !isLoading;
        if (rememberMeToggle != null) rememberMeToggle.interactable = !isLoading;
        if (loadingSpinner != null) loadingSpinner.SetActive(isLoading);
    }

    private void ShowError(string message)
    {
        if (statusText == null) { Debug.LogWarning($"[LoginScreen] B£¥D: {message}"); return; }
        statusText.text = message;
        statusText.color = new Color(0.9f, 0.2f, 0.2f);
        statusText.gameObject.SetActive(true);
    }

    private void ShowSuccess(string message)
    {
        if (statusText == null) { Debug.Log($"[LoginScreen] SUKCES: {message}"); return; }
        statusText.text = message;
        statusText.color = new Color(0.2f, 0.7f, 0.3f);
        statusText.gameObject.SetActive(true);
        GoToGame();
        buttonLogin.SetActive(false);
        buttonLogout.SetActive(true);
    }

    private void ClearStatus()
    {
        if (statusText != null) statusText.gameObject.SetActive(false);
    }

    private void GoToRegister()
    {
        if (loginPanel != null) loginPanel.SetActive(false);
        if (registerPanel != null) registerPanel.SetActive(true);
    }

    private void GoToGame()
    {
        if (loginPanel != null) loginPanel.SetActive(false);
        if (registerPanel != null) registerPanel.SetActive(false);
        if (gamePanel != null) gamePanel.SetActive(true);
    }

    private static string TranslateFirebaseError(string rawError)
    {
        if (rawError == null) return "Nieznany b³¹d.";

        string e = rawError.ToLower();

        if (e.Contains("user-not-found") || e.Contains("no user record"))
            return "Nie znaleziono konta z tym adresem e-mail.";

        if (e.Contains("wrong-password") || e.Contains("invalid credential") || e.Contains("invalid login"))
            return "Nieprawid³owe has³o. Spróbuj ponownie.";

        if (e.Contains("invalid-email") || e.Contains("invalid email"))
            return "Nieprawid³owy format adresu e-mail.";

        if (e.Contains("user-disabled"))
            return "To konto zosta³o zablokowane. Skontaktuj siê z pomoc¹.";

        if (e.Contains("too-many-requests"))
            return "Zbyt wiele nieudanych prób. Odczekaj chwilê i spróbuj ponownie.";

        if (e.Contains("network") || e.Contains("connection"))
            return "Brak po³¹czenia z internetem. SprawdŸ sieæ.";

        return rawError.Length > 80 ? rawError.Substring(0, 80) + "…" : rawError;
    }

    public void Logout()
    {
        // Czyœcimy dane sesji
        if (AccountManager.Instance != null)
        {
            AccountManager.Instance.Logout();
        }

        ClearStatus();

        // Czyœcimy wpisane has³o z pola
        passwordInput.text = "";

        // Pokazujemy login
        if (loginPanel != null)
            loginPanel.SetActive(true);

        // Chowamy resztê
        if (registerPanel != null)
            registerPanel.SetActive(false);

        if (gamePanel != null)
            gamePanel.SetActive(true);

        // Focus na email
        emailInput.Select();
        PlayerPrefs.DeleteKey(PREF_PASSWORD);
        PlayerPrefs.Save();
    }
}