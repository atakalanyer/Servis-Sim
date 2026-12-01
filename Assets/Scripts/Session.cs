using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Sahneler arası taşınan durum. Menü her zaman Serbest Mod haritasında (SampleScene) açılır;
/// Görev Modu seçilince Salih'in City sahnesi yüklenir ve oyun orada otomatik başlar.
/// </summary>
public static class Session
{
    public static bool PendingStart;   // sahne yüklenince oyun kendiliğinden başlasın
    public static int PendingMode;     // 0 Görev, 1 Serbest
    public static int PendingLevel = 1;
    public static bool Loading;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { PendingStart = false; PendingMode = 0; PendingLevel = 1; Loading = false; }

    public static void Clear() { PendingStart = false; Loading = false; }
}

/// <summary>Harita sahnelerini bulur ve yükler.</summary>
public static class SceneRouter
{
    public const string FreeScene = "SampleScene";
    public const string MissionScene = "City";

    public static string ActiveName { get { return SceneManager.GetActiveScene().name; } }

    /// <summary>Şu anki sahne Görev haritası mı?</summary>
    public static bool InMissionScene { get { return ActiveName == MissionScene; } }

    public static string SceneForMode(int mode) { return mode == 0 ? MissionScene : FreeScene; }

    public static bool IsLoaded(string sceneName) { return ActiveName == sceneName; }

    /// <summary>Sahne yüklenebilir mi (Build Settings'te ya da Editor'de dosya olarak)?</summary>
    public static bool CanLoad(string sceneName)
    {
        if (Application.CanStreamedLevelBeLoaded(sceneName)) return true;
#if UNITY_EDITOR
        return EditorScenePath(sceneName) != null;
#else
        return false;
#endif
    }

#if UNITY_EDITOR
    static string EditorScenePath(string sceneName)
    {
        var guids = UnityEditor.AssetDatabase.FindAssets("t:Scene " + sceneName);
        for (int i = 0; i < guids.Length; i++)
        {
            string p = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
            if (System.IO.Path.GetFileNameWithoutExtension(p) == sceneName) return p;
        }
        return null;
    }
#endif

    /// <summary>Sahneyi yükler. Hiçbir şekilde yüklenemezse null döner.</summary>
    public static AsyncOperation Load(string sceneName)
    {
        try
        {
            if (Application.CanStreamedLevelBeLoaded(sceneName)) return SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
#if UNITY_EDITOR
            string path = EditorScenePath(sceneName);
            if (path != null)
                return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
#endif
        }
        catch (System.Exception e) { Debug.LogWarning("Sahne yüklenemedi (" + sceneName + "): " + e.Message); }
        return null;
    }
}
