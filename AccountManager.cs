using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking;
using Cysharp.Threading.Tasks;
using TMPro;

// Importy zależne od platformy
#if UNITY_WEBGL && !UNITY_EDITOR
using FirebaseWebGL;
#else
using Firebase.Firestore;
using Firebase.Auth;
using Firebase.Extensions;
#endif

public class AccountManager : MonoBehaviour
{
    public static AccountManager Instance { get; private set; }

    public TextMeshProUGUI playerNameText;
    public TextMeshProUGUI playerHC;
    public TextMeshProUGUI playerSC;
    public TextMeshProUGUI playerLVL;
    public Image expBar;

    [Header("Level Settings")]
    [Tooltip("Lista progów EXP dla każdego poziomu. Indeks 0 = Level 1, Indeks 1 = Level 2 itd.")]
    public List<long> levelThresholds = new List<long>() { 0, 100, 250, 400, 600, 1000 };

    public int CurrentLevel { get; private set; }

    [Serializable]
    public class AccountData
    {
        public string accountId;
        public string accountIp;
        public string playerName;
        public long exp;
        public long walutaSC;
        public long walutaHC;
        public DateTime premiumDate; // W C# pracujemy na DateTime
    }

    [Serializable]
#if !UNITY_WEBGL || UNITY_EDITOR
    [FirestoreData]
#endif
    private class FirestoreDoc
    {
#if !UNITY_WEBGL || UNITY_EDITOR
        [FirestoreProperty] public string accountId { get; set; }
        [FirestoreProperty] public string accountIp { get; set; }
        [FirestoreProperty] public string playerName { get; set; }
        [FirestoreProperty] public long exp { get; set; }
        [FirestoreProperty] public long walutaSC { get; set; }
        [FirestoreProperty] public long walutaHC { get; set; }

        // Android/Editor używa natywnego typu Timestamp
        [FirestoreProperty] public Timestamp premiumDate { get; set; }
#else
        public string accountId;
        public string accountIp;
        public string playerName;
        public long exp;
        public long walutaSC;
        public long walutaHC;
        // WebGL (JS) zwraca Timestamp jako string ISO lub obiekt, 
        // ale najbezpieczniej odebrać to jako string przez bridge.
        public string premiumDate; 
#endif
    }

    public AccountData LoadedData { get; private set; }
    public bool IsLoggedIn => LoadedData != null;
    const string COLLECTION = "players";

    void Awake()
    {
        if (Instance == null) { Instance = this; DontDestroyOnLoad(gameObject); }
        else { Destroy(gameObject); return; }

        // Inicjalizacja listy, jeśli zapomniałeś wypełnić w Inspektorze
        if (levelThresholds == null || levelThresholds.Count == 0)
        {
            levelThresholds = new List<long>() { 0, 100, 250, 500, 1000 };
        }
    }

    /// <summary>
    /// Oblicza aktualny poziom, wymagany EXP na obecny poziom i następny.
    /// </summary>
    public void CalculateLevelData(long currentExp, out int lvl, out long minExp, out long maxExp)
    {
        lvl = 1;
        minExp = 0;
        maxExp = levelThresholds[1];

        for (int i = 0; i < levelThresholds.Count; i++)
        {
            if (currentExp >= levelThresholds[i])
            {
                lvl = i + 1;
                minExp = levelThresholds[i];

                // Sprawdzamy czy istnieje następny próg
                if (i + 1 < levelThresholds.Count)
                    maxExp = levelThresholds[i + 1];
                else
                    maxExp = levelThresholds[i]; // Max level osiągnięty
            }
            else break;
        }
    }

    // ═════════════════════════════════════════════════════════════════════
    // PUBLICZNE API
    // ═════════════════════════════════════════════════════════════════════

    public async UniTask<(bool success, string error)> Register(string email, string password, string chosenName)
    {
        try
        {
            string uid = await InternalAuthRegister(email, password);
            string ip = await GetIP();

            var data = new AccountData
            {
                accountId = uid,
                accountIp = ip,
                playerName = string.IsNullOrWhiteSpace(chosenName) ? email.Split('@')[0] : chosenName.Trim(),
                exp = 0,
                walutaSC = 100,
                walutaHC = 0,
                premiumDate = DateTime.UtcNow
            };

            await InternalFirestoreSet(data);
            LoadedData = data;
            RefreshUI();
            return (true, null);
        }
        catch (Exception e) { return (false, e.Message); }
    }

    public async UniTask<(bool success, string error)> Login(string email, string password)
    {
        try
        {
            string uid = await InternalAuthLogin(email, password);
            LoadedData = await InternalFirestoreGet(uid);
            RefreshUI();
            return (true, null);
        }
        catch (Exception e) { return (false, e.Message); }
    }

    // ═════════════════════════════════════════════════════════════════════
    // WARSTWA ABSTRAKCJI
    // ═════════════════════════════════════════════════════════════════════

    private async UniTask<string> InternalAuthLogin(string email, string password)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        var result = await FirebaseWebGL.FirebaseAuth.SignInWithEmailAndPassword(email, password);
        return result.user.uid;
#else
        var auth = FirebaseAuth.DefaultInstance;
        var result = await auth.SignInWithEmailAndPasswordAsync(email, password);
        return result.User.UserId;
#endif
    }

    private async UniTask<string> InternalAuthRegister(string email, string password)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        var result = await FirebaseWebGL.FirebaseAuth.CreateUserWithEmailAndPassword(email, password);
        return result.user.uid;
#else
        var auth = FirebaseAuth.DefaultInstance;
        var result = await auth.CreateUserWithEmailAndPasswordAsync(email, password);
        return result.User.UserId;
#endif
    }

    private async UniTask InternalFirestoreSet(AccountData d)
    {
        string path = $"{COLLECTION}/{d.accountId}";

#if UNITY_WEBGL && !UNITY_EDITOR
        // Dla WebGL konwertujemy datę na string ISO, bo JS bridge tak najlepiej przyjmuje
        var webDoc = new {
            accountId = d.accountId,
            accountIp = d.accountIp,
            playerName = d.playerName,
            exp = d.exp,
            walutaSC = d.walutaSC,
            walutaHC = d.walutaHC,
            premiumDate = d.premiumDate.ToString("o") 
        };
        await FirebaseFirestore.SetDocument(path, JsonUtility.ToJson(webDoc));
#else
        var doc = DataToDoc(d);
        var db = FirebaseFirestore.DefaultInstance;
        await db.Document(path).SetAsync(doc);
#endif
    }

    private async UniTask<AccountData> InternalFirestoreGet(string uid)
    {
        string path = $"{COLLECTION}/{uid}";
#if UNITY_WEBGL && !UNITY_EDITOR
        string json = await FirebaseFirestore.GetDocument(path);
        return DocToData(JsonUtility.FromJson<FirestoreDoc>(json));
#else
        var db = FirebaseFirestore.DefaultInstance;
        var snapshot = await db.Document(path).GetSnapshotAsync();
        if (!snapshot.Exists) throw new Exception("No player data");

        var doc = snapshot.ConvertTo<FirestoreDoc>();
        return DocToData(doc);
#endif
    }

    // ═════════════════════════════════════════════════════════════════════
    // KONWERSJA DANYCH
    // ═════════════════════════════════════════════════════════════════════

    private AccountData DocToData(FirestoreDoc doc) => new AccountData
    {
        accountId = doc.accountId,
        accountIp = doc.accountIp,
        playerName = doc.playerName,        
        exp = doc.exp,
        walutaSC = doc.walutaSC,
        walutaHC = doc.walutaHC,
#if !UNITY_WEBGL || UNITY_EDITOR
        premiumDate = doc.premiumDate.ToDateTime() // Timestamp -> DateTime
#else
        premiumDate = DateTime.Parse(doc.premiumDate) // String -> DateTime
#endif
    };

    private FirestoreDoc DataToDoc(AccountData d) => new FirestoreDoc
    {
        accountId = d.accountId,
        accountIp = d.accountIp,
        playerName = d.playerName,
        exp = d.exp,
        walutaSC = d.walutaSC,
        walutaHC = d.walutaHC,
#if !UNITY_WEBGL || UNITY_EDITOR
        premiumDate = Timestamp.FromDateTime(d.premiumDate.ToUniversalTime()) // DateTime -> Timestamp
#else
        premiumDate = d.premiumDate.ToString("o") // DateTime -> String
#endif
    };

    private async UniTask<string> GetIP()
    {
        try
        {
            using var req = UnityWebRequest.Get("https://api.ipify.org");
            await req.SendWebRequest();
            return req.result == UnityWebRequest.Result.Success ? req.downloadHandler.text : "unknown";
        }
        catch { return "unknown"; }
    }

    public static int LevelFrom(long exp)
    {
        // Przykład: co 500 EXP = 1 poziom, start od 1
        return Mathf.FloorToInt(exp / 500f) + 1;
    }

    public async UniTask<(bool success, string error)> AddExp(long amount)
    {
        if (LoadedData == null) return (false, "Nie zalogowano");
        try
        {
            LoadedData.exp += amount;
            await InternalFirestoreSet(LoadedData);
            return (true, null);
        }
        catch (Exception e) { LoadedData.exp -= amount; return (false, e.Message); }
    }

    public async UniTask<(bool success, string error)> ModifySC(long amount)
    {
        if (LoadedData == null) return (false, "Nie zalogowano");
        if (LoadedData.walutaSC + amount < 0) return (false, "Za mało SC");
        try
        {
            LoadedData.walutaSC += amount;
            await InternalFirestoreSet(LoadedData);
            return (true, null);
        }
        catch (Exception e) { LoadedData.walutaSC -= amount; return (false, e.Message); }
    }

    public async UniTask<(bool success, string error)> ModifyHC(long amount)
    {
        if (LoadedData == null) return (false, "Nie zalogowano");
        if (LoadedData.walutaHC + amount < 0) return (false, "Za mało HC");
        try
        {
            LoadedData.walutaHC += amount;
            await InternalFirestoreSet(LoadedData);
            return (true, null);
        }
        catch (Exception e) { LoadedData.walutaHC -= amount; return (false, e.Message); }
    }

    public async UniTask<(bool success, string error)> ExtendPremium(int days)
    {
        if (LoadedData == null) return (false, "Nie zalogowano");
        try
        {
            // Jeśli premium już wygasło, liczymy od teraz; jeśli aktywne - przedłużamy
            DateTime baseline = LoadedData.premiumDate > DateTime.UtcNow
                ? LoadedData.premiumDate
                : DateTime.UtcNow;
            LoadedData.premiumDate = baseline.AddDays(days);
            await InternalFirestoreSet(LoadedData);
            return (true, null);
        }
        catch (Exception e) { return (false, e.Message); }
    }

    private void RefreshUI()
    {
        if (playerNameText != null && LoadedData != null)
        {
            playerNameText.text = LoadedData.playerName;
            playerHC.text = LoadedData.walutaSC.ToString() + " SC";
            playerSC.text = LoadedData.walutaHC.ToString() + " HC";


            CalculateLevelData(LoadedData.exp, out int lvl, out long min, out long max);

            CurrentLevel = lvl; // Przypisanie do publicznej zmiennej

            if (playerLVL != null)
                playerLVL.text = CurrentLevel.ToString();

            if (expBar != null)
            {
                if (max == min) // Obsługa max levelu
                {
                    expBar.fillAmount = 1f;
                }
                else
                {
                    // Przykład: EXP 444, Min 400, Max 450
                    // (444 - 400) / (450 - 400) = 44 / 50 = 0.88 fillAmount
                    float progress = (float)(LoadedData.exp - min) / (max - min);
                    expBar.fillAmount = Mathf.Clamp01(progress);
                }
            }
        }
    }

    public void Logout()
    {
        LoadedData = null;
        playerNameText.text = "Login or register";
        playerSC.text = "no cash";
        playerHC.text = "No diamond";
        playerNameText.text = "0";
    }

    // --- DODAWANIE ---

    public async UniTask AddEXP(int exp)
    {
        await AddExp((long)exp);
        RefreshUI();
    }

    public async UniTask AddSC(int SC)
    {
        await ModifySC((long)SC);
        RefreshUI();
    }

    public async UniTask AddHC(int HC)
    {
        await ModifyHC((long)HC);
        RefreshUI();
    }

    // --- ZABIERANIE ---

    public async UniTask takeEXP(int exp)
    {
        // EXP zazwyczaj nie powinno spadać poniżej 0
        long amountToTake = Math.Min(LoadedData.exp, (long)exp);
        await AddExp(-amountToTake);
        RefreshUI();
    }

    public async UniTask takeSC(int SC)
    {
        // ModifySC ma już wbudowany warunek: if (walutaSC + amount < 0) return error
        var result = await ModifySC(-(long)SC);
        if (!result.success) Debug.LogWarning($"Nie udało się zabrać SC: {result.error}");
        RefreshUI();
    }

    public async UniTask takeHC(int HC)
    {
        var result = await ModifyHC(-(long)HC);
        if (!result.success) Debug.LogWarning($"Nie udało się zabrać HC: {result.error}");
        RefreshUI();
    }

    //public async UniTask<(bool success, string error)> AddExp(long amount)
    //{
    //    if (LoadedData == null) return (false, "Nie zalogowano");
    //    try
    //    {
    //        LoadedData.exp += amount;
    //        await InternalFirestoreSet(LoadedData);
    //        RefreshUI(); // Ważne: odświeżamy paski po zmianie
    //        return (true, null);
    //    }
    //    catch (Exception e) { LoadedData.exp -= amount; return (false, e.Message); }
    //}
}