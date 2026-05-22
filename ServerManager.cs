using System;
using System.Collections.Generic;
using UnityEngine;
using Cysharp.Threading.Tasks;

#if UNITY_WEBGL && !UNITY_EDITOR
using FirebaseWebGL;
#else
using Firebase.Firestore;
using Firebase.Extensions;
#endif

/// <summary>
/// ServerManager — Opcja A: Firestore jako rejestr serwerów.
/// Nie wymaga własnego backendu. Klient czyta kolekcję "servers"
/// z Firestore i łączy się z pierwszym online serwerem z wolnym slotem.
///
/// SETUP FIRESTORE — Firebase Console → Firestore → utwórz kolekcję "servers":
///
///   Dokument ID: "server-1"
///   Pola:
///     url        (string)  → "https://game-server-1.example.com"
///     slots_used (number)  → 0
///     slots_max  (number)  → 20
///     version    (string)  → "1.0.0"
///     online     (boolean) → true
///     region     (string)  → "eu"   ← opcjonalne
///
///   Dokument ID: "server-2"
///   Pola: (jak wyżej, inny url)
///
/// REGUŁY FIRESTORE (Firebase Console → Firestore → Rules):
///   match /servers/{server} {
///     allow read:  if request.auth != null;  // tylko zalogowany gracz
///     allow write: if false;                 // klient NIE może pisać
///   }
///
/// AKTUALIZACJA SLOTÓW — wykonuje serwer gry (nie klient Unity):
///   Gracz wchodzi:  db.Document("servers/server-1").UpdateAsync("slots_used", FieldValue.Increment(1));
///   Gracz wychodzi: db.Document("servers/server-1").UpdateAsync("slots_used", FieldValue.Increment(-1));
/// </summary>
public class ServerManager : MonoBehaviour
{
    public static ServerManager Instance { get; private set; }

    // ─────────────────────────────────────────────
    // Typy danych
    // ─────────────────────────────────────────────
    [Serializable]
    public class ServerEntry
    {
        public string serverDocId;
        public string url;
        public int slots_used;
        public int slots_max;
        public string version;
        public bool online;
        public string region;

        public int FreeSlots => slots_max - slots_used;
        public bool HasFreeSlot => online && FreeSlots > 0;
        public float OccupancyPercent => slots_max > 0
            ? (float)slots_used / slots_max * 100f : 0f;
    }

    public class ConnectResult
    {
        public bool Success;
        public ServerEntry Server;
        public string Error;
        public int TriedServers;
    }

    // ─────────────────────────────────────────────
    // Publiczny stan
    // ─────────────────────────────────────────────
    public ServerEntry CurrentServer { get; private set; }
    public bool IsConnected => CurrentServer != null;

    const string COLLECTION = "servers";

    // ─────────────────────────────────────────────
    // Unity lifecycle
    // ─────────────────────────────────────────────
    void Awake()
    {
        if (Instance == null) { Instance = this; DontDestroyOnLoad(gameObject); }
        else { Destroy(gameObject); }
    }

    // ─────────────────────────────────────────────
    // PUBLICZNE API
    // ─────────────────────────────────────────────

    /// <summary>
    /// Czyta kolekcję "servers" z Firestore i łączy z pierwszym
    /// serwerem który jest online i ma wolny slot.
    /// </summary>
    public async UniTask<ConnectResult> ConnectToAvailable()
    {
        CurrentServer = null;

        try
        {
            List<ServerEntry> servers = await FetchServerList();

            if (servers.Count == 0)
                return Fail("Brak serwerów w kolekcji Firestore.", 0);

            int tried = 0;
            foreach (var entry in servers)
            {
                tried++;

                if (!entry.online)
                {
                    Debug.Log($"[ServerManager] {entry.serverDocId} → offline, pomijam.");
                    continue;
                }

                if (!entry.HasFreeSlot)
                {
                    Debug.Log($"[ServerManager] {entry.serverDocId} → pełny " +
                              $"({entry.slots_used}/{entry.slots_max}), pomijam.");
                    continue;
                }

                CurrentServer = entry;
                Debug.Log($"[ServerManager] <color=green>Połączono: {entry.serverDocId} " +
                          $"| {entry.url} | wolne sloty: {entry.FreeSlots}</color>");

                return new ConnectResult
                {
                    Success = true,
                    Server = entry,
                    TriedServers = tried
                };
            }

            return Fail($"Wszystkie serwery pełne lub offline. Sprawdzono: {tried}.", tried);
        }
        catch (Exception e)
        {
            return Fail($"Błąd Firestore: {e.Message}", 0);
        }
    }

    /// <summary>
    /// Odświeża dane bieżącego serwera (np. co minutę w lobby).
    /// </summary>
    public async UniTask<bool> RefreshCurrentServer()
    {
        if (CurrentServer == null) return false;
        try
        {
            var fresh = await FetchSingleServer(CurrentServer.serverDocId);
            if (fresh == null) return false;
            CurrentServer = fresh;
            return true;
        }
        catch { return false; }
    }

    /// <summary>
    /// Zwraca pełną listę serwerów (np. do wyświetlenia w UI lobby).
    /// </summary>
    public async UniTask<List<ServerEntry>> GetAllServers()
    {
        try { return await FetchServerList(); }
        catch { return new List<ServerEntry>(); }
    }

    // ─────────────────────────────────────────────
    // Firestore — odczyt listy
    // ─────────────────────────────────────────────
    private async UniTask<List<ServerEntry>> FetchServerList()
    {
        var list = new List<ServerEntry>();

#if UNITY_WEBGL && !UNITY_EDITOR
        // ── WebGL bridge ──────────────────────────────────────────────────
        string json = await FirebaseFirestore.GetCollection(COLLECTION);
        var docs = JsonHelper.FromJson<FirestoreServerDoc>(json);
        foreach (var doc in docs)
            list.Add(DocToEntry(doc));
#else
        // ── Android / PC / Editor ─────────────────────────────────────────
        var db = FirebaseFirestore.DefaultInstance;
        var snapshot = await db.Collection(COLLECTION).GetSnapshotAsync();

        foreach (var doc in snapshot.Documents)
        {
            if (!doc.Exists) continue;
            list.Add(ParseDoc(doc));
        }
#endif
        return list;
    }

    // ─────────────────────────────────────────────
    // Firestore — odczyt jednego dokumentu
    // ─────────────────────────────────────────────
    private async UniTask<ServerEntry> FetchSingleServer(string docId)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        string json = await FirebaseFirestore.GetDocument($"{COLLECTION}/{docId}");
        var doc = JsonUtility.FromJson<FirestoreServerDoc>(json);
        return DocToEntry(doc, docId);
#else
        var db = FirebaseFirestore.DefaultInstance;
        var snapshot = await db.Document($"{COLLECTION}/{docId}").GetSnapshotAsync();
        if (!snapshot.Exists) return null;
        return ParseDoc(snapshot);
#endif
    }

    // ─────────────────────────────────────────────
    // Parsowanie dokumentu (non-WebGL)
    // ─────────────────────────────────────────────
#if !UNITY_WEBGL || UNITY_EDITOR
    private static ServerEntry ParseDoc(DocumentSnapshot doc) => new ServerEntry
    {
        serverDocId = doc.Id,
        url = doc.ContainsField("url") ? doc.GetValue<string>("url") : "",
        slots_used = doc.ContainsField("slots_used") ? (int)doc.GetValue<long>("slots_used") : 0,
        slots_max = doc.ContainsField("slots_max") ? (int)doc.GetValue<long>("slots_max") : 0,
        version = doc.ContainsField("version") ? doc.GetValue<string>("version") : "",
        online = doc.ContainsField("online") && doc.GetValue<bool>("online"),
        region = doc.ContainsField("region") ? doc.GetValue<string>("region") : ""
    };
#endif

    // ─────────────────────────────────────────────
    // WebGL helpers
    // ─────────────────────────────────────────────
#if UNITY_WEBGL && !UNITY_EDITOR
    [Serializable]
    private class FirestoreServerDoc
    {
        public string url;
        public long   slots_used;
        public long   slots_max;
        public string version;
        public bool   online;
        public string region;
    }

    private static ServerEntry DocToEntry(FirestoreServerDoc doc, string id = "") => new ServerEntry
    {
        serverDocId = id,
        url         = doc.url,
        slots_used  = (int)doc.slots_used,
        slots_max   = (int)doc.slots_max,
        version     = doc.version,
        online      = doc.online,
        region      = doc.region
    };

    // JsonUtility nie obsługuje tablic na root level — wrapper
    private static class JsonHelper
    {
        public static T[] FromJson<T>(string json)
        {
            string wrapped = "{\"items\":" + json + "}";
            return JsonUtility.FromJson<Wrapper<T>>(wrapped).items;
        }
        [Serializable] private class Wrapper<T> { public T[] items; }
    }
#endif

    // ─────────────────────────────────────────────
    // Utility
    // ─────────────────────────────────────────────
    private static ConnectResult Fail(string error, int tried)
    {
        Debug.LogWarning($"[ServerManager] {error}");
        return new ConnectResult { Success = false, Error = error, TriedServers = tried };
    }
}