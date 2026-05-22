using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Cysharp.Threading.Tasks;

/// <summary>
/// Ekran rejestracji konta. Podpina się pod AccountManager.
/// Umieść ten komponent na obiekcie Canvas -> RegisterPanel.
/// </summary>
public class RegisterScreen : MonoBehaviour
{
    [Header("Pola formularza")]
    [SerializeField] private TMP_InputField emailInput;
    [SerializeField] private TMP_InputField passwordInput;
    [SerializeField] private TMP_InputField confirmPasswordInput;
    [SerializeField] private TMP_InputField playerNameInput;

    [Header("Przyciski")]
    [SerializeField] private Button registerButton;
    [SerializeField] private Button goToLoginButton; // opcjonalny – przełącza panel

    [Header("Feedback")]
    [SerializeField] private TextMeshProUGUI statusText;   // label z komunikatami
    [SerializeField] private GameObject loadingSpinner;    // opcjonalny spinner

    [Header("Nawigacja (opcjonalne)")]
    [SerializeField] private GameObject registerPanel;     // ten panel
    [SerializeField] private GameObject loginPanel;        // panel logowania
    [SerializeField] private GameObject gamePanel;         // panel gry po zalogowaniu

    // ─────────────────────────────────────────────
    // Stałe walidacji
    // ─────────────────────────────────────────────
    private const int MIN_PASSWORD_LENGTH = 6;
    private const int MIN_NAME_LENGTH = 2;
    private const int MAX_NAME_LENGTH = 20;

    // ─────────────────────────────────────────────
    // Inicjalizacja
    // ─────────────────────────────────────────────
    void Start()
    {
        ClearStatus();
        SetLoading(false);

        registerButton.onClick.AddListener(() => OnRegisterClicked().Forget());

        if (goToLoginButton != null)
            goToLoginButton.onClick.AddListener(GoToLogin);

        // Sugestia nazwy gracza na bieżąco z emaila
        if (emailInput != null && playerNameInput != null)
            emailInput.onValueChanged.AddListener(SuggestNameFromEmail);
    }

    // ─────────────────────────────────────────────
    // Kliknięcie "Zarejestruj"
    // ─────────────────────────────────────────────
    private async UniTaskVoid OnRegisterClicked()
    {
        ClearStatus();

        string email = emailInput.text.Trim();
        string password = passwordInput.text;
        string confirmPassword = confirmPasswordInput.text;
        string playerName = playerNameInput.text.Trim();

        // --- 1. Walidacja hasła (Lokalna) ---
        // Tutaj ValidateForm zwróci "Password too short"
        string validationError = ValidateForm(email, password, confirmPassword, playerName);
        if (validationError != null)
        {
            ShowError(validationError); // To wyświetli "Password too short" w statusText
            return;
        }

        SetLoading(true);

        try
        {
            // --- 2. Sprawdzenie unikalności nazwy ---
            bool nameTaken = await CheckIfNameExists(playerName);
            if (nameTaken)
            {
                ShowError("Name taken"); // To wyświetli "Name taken"
                SetLoading(false);
                return;
            }

            // --- 3. Próba rejestracji ---
            var (success, error) = await AccountManager.Instance.Register(email, password, playerName);

            if (success)
            {
                ShowSuccess($"\r\nAccount created!");
                await UniTask.Delay(1200);
                GoToGame();
            }
            else
            {
                ShowError(TranslateFirebaseError(error));
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"Błąd krytyczny: {ex.Message}");
            ShowError("Database connection error.");
        }
        finally
        {
            SetLoading(false);
        }
    }

    // Pomocnicza metoda do sprawdzenia Firestore
    private async UniTask<bool> CheckIfNameExists(string name)
    {
        try
        {
            var firestore = Firebase.Firestore.FirebaseFirestore.DefaultInstance;
            // Szukamy w kolekcji 'players' dokumentu, gdzie pole 'playerName' == wpisana nazwa
            var snapshot = await firestore.Collection("players")
                                         .WhereEqualTo("playerName", name)
                                         .GetSnapshotAsync();

            return snapshot.Count > 0;
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Błąd sprawdzania nazwy: {e.Message}");
            return false;
        }
    }

    // ─────────────────────────────────────────────
    // Walidacja formularza
    // ─────────────────────────────────────────────
    private string ValidateForm(string email, string password, string confirm, string name)
    {
        if (string.IsNullOrWhiteSpace(email))
            return "E-mail is required.";

        if (!email.Contains("@") || !email.Contains("."))
            return "Provide a valid email address";

        if (string.IsNullOrWhiteSpace(password))
            return "Password is required.";

        if (password.Length < MIN_PASSWORD_LENGTH)
            return $"Password must have minimum {MIN_PASSWORD_LENGTH} characters.";

        if (password != confirm)
            return "The passwords are not identical.";

        if (string.IsNullOrWhiteSpace(name))
            return "Nazwa gracza jest wymagana.";

        if (name.Length < MIN_NAME_LENGTH)
            return $"Player name must have minimum {MIN_NAME_LENGTH} characters.";

        if (name.Length > MAX_NAME_LENGTH)
            return $"Player name must have maximum {MAX_NAME_LENGTH} characters.";

        // Dozwolone: litery, cyfry, podkreślnik, myślnik
        foreach (char c in name)
        {
            if (!char.IsLetterOrDigit(c) && c != '_' && c != '-')
                return "Nazwa gracza może zawierać tylko litery, cyfry, _ i -.";
        }

        return null; // brak błędów
    }

    // ─────────────────────────────────────────────
    // Pomocnicze – UI state
    // ─────────────────────────────────────────────
    private void SetLoading(bool isLoading)
    {
        registerButton.interactable = !isLoading;
        emailInput.interactable = !isLoading;
        passwordInput.interactable = !isLoading;
        confirmPasswordInput.interactable = !isLoading;
        playerNameInput.interactable = !isLoading;

        if (goToLoginButton != null)
            goToLoginButton.interactable = !isLoading;

        if (loadingSpinner != null)
            loadingSpinner.SetActive(isLoading);
    }

    private void ShowError(string message)
    {
        if (statusText == null) { Debug.LogWarning($"[RegisterScreen] BŁĄD: {message}"); return; }
        statusText.text = message;
        statusText.color = new Color(0.9f, 0.2f, 0.2f); // czerwony
        statusText.gameObject.SetActive(true);
    }

    private void ShowSuccess(string message)
    {
        if (statusText == null) { Debug.Log($"[RegisterScreen] SUKCES: {message}"); return; }
        statusText.text = message;
        statusText.color = new Color(0.2f, 0.7f, 0.3f); // zielony
        statusText.gameObject.SetActive(true);
    }

    private void ClearStatus()
    {
        if (statusText != null) statusText.gameObject.SetActive(false);
    }

    // ─────────────────────────────────────────────
    // Nawigacja między panelami
    // ─────────────────────────────────────────────
    private void GoToLogin()
    {
        if (registerPanel != null) registerPanel.SetActive(false);
        if (loginPanel != null) loginPanel.SetActive(true);
    }

    private void GoToGame()
    {
        if (registerPanel != null) registerPanel.SetActive(false);
        if (gamePanel != null) gamePanel.SetActive(true);
    }

    // ─────────────────────────────────────────────
    // Sugestia nazwy z emaila
    // ─────────────────────────────────────────────
    private void SuggestNameFromEmail(string email)
    {
        // Wypełnij nazwę tylko gdy użytkownik jeszcze jej nie wpisał
        if (playerNameInput == null || !string.IsNullOrWhiteSpace(playerNameInput.text))
            return;

        int atIndex = email.IndexOf('@');
        if (atIndex <= 0) return;

        string suggestion = email.Substring(0, atIndex);

        // Przytnij do max długości i usuń niedozwolone znaki
        suggestion = suggestion.Length > MAX_NAME_LENGTH
            ? suggestion.Substring(0, MAX_NAME_LENGTH)
            : suggestion;

        playerNameInput.text = suggestion;
    }

    // ─────────────────────────────────────────────
    // Tłumaczenie błędów Firebase → PL
    // ─────────────────────────────────────────────
    private static string TranslateFirebaseError(string rawError)
    {
        if (rawError == null) return "Unknown error.";

        string e = rawError.ToLower();

        if (e.Contains("email-already-in-use") || e.Contains("email already in use"))
            return "E-mail is used.";

        if (e.Contains("invalid-email") || e.Contains("invalid email"))
            return "Wrong e-mail.";

        if (e.Contains("weak-password") || e.Contains("weak password"))
            return "Password too short. Mininum 6.";

        if (e.Contains("network") || e.Contains("connection"))
            return "Network error.";

        if (e.Contains("too-many-requests"))
            return "Too many requests. Try later.";

        // Fallback – pokaż oryginalny komunikat w skrócie
        return rawError.Length > 80 ? rawError.Substring(0, 80) + "…" : rawError;
    }
}