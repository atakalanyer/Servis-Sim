using UnityEngine;

/// <summary>
/// Sahneye hiçbir şey eklemeden arayüzü kendiliğinden başlatır (RuntimeInitializeOnLoadMethod).
/// Menü Serbest Mod haritasında (SampleScene) açılır; Görev Modu seçilince City sahnesi yüklenir (SceneLoader).
/// </summary>
public static class UIBootstrap
{
    static bool started;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { started = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        if (started) return;
        started = true;
        Time.timeScale = 1f;
        Fonts.Init();
        GameData.ApplySettings();
        UIAudio.Ensure();
        UIInput.EnsureEventSystem();
        GameData.OnAchievement += a => UIToast.Show("Başarım: " + a.title + "  +" + a.reward, a.icon, Theme.Yellow);

        var dev = new GameObject("DevTools");
        Object.DontDestroyOnLoad(dev);
        dev.AddComponent<DevTools>();

        RemoveOldUi();
        // Görev haritası (City) doğrudan açıldıysa menü Serbest Mod haritasında açılır
        if (SceneRouter.InMissionScene && SceneRouter.CanLoad(SceneRouter.FreeScene))
        {
            SceneLoader.ToMenu();
            return;
        }
        var map = MapRuntime.Ensure();
        if (map.HasCar)
        {
            map.SetVehicle(Vehicles.Selected);
            map.EnterMenuCamera(MenuUI.introSeen ? 0 : 3);
        }
        StartMenu();
    }

    /// <summary>Eski sürümlerden kalan menü / HUD nesneleri varsa temizler.</summary>
    static void RemoveOldUi()
    {
        string[] names = { "MenuCanvas", "MenuUI", "UIManager", "GameManager" };
        for (int i = 0; i < names.Length; i++)
        {
            var old = GameObject.Find(names[i]);
            if (old != null) Object.Destroy(old);
        }
    }

    public static void StartMenu()
    {
        if (Object.FindAnyObjectByType<MenuUI>() != null) return;
        new GameObject("MenuUI").AddComponent<MenuUI>();
    }

    public static void DestroyMenu()
    {
        var m = Object.FindAnyObjectByType<MenuUI>();
        if (m != null) Object.DestroyImmediate(m.gameObject);
    }

    /// <summary>Çalışan oyunu (GameManager, HUD, duraklar) yok eder.</summary>
    public static void TeardownRun()
    {
        TrafficSystem.End();
        if (UIManager.Instance != null) Object.DestroyImmediate(UIManager.Instance.gameObject);
        if (GameManager.Instance != null) Object.DestroyImmediate(GameManager.Instance.gameObject);
        UIDrive.Locked = true;
        UIDrive.ClearTouch();
        Time.timeScale = 1f;
    }
}

/// <summary>Geliştirici kısayolları (sadece Editor / Development Build).</summary>
public class DevTools : MonoBehaviour
{
    bool showFps;
    float fps;
    GUIStyle style;

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (dt > 0f) fps = Mathf.Lerp(fps, 1f / dt, 0.1f);
        showFps = GameData.D.showFps;

        if (!(Application.isEditor || Debug.isDebugBuild)) return;
        if (UIInput.Down(UIKey.F2)) { GameData.D.coins += 500; GameData.D.totalCoins += 500; GameData.Save(); UIToast.Show("+500 altın", "coin", Theme.Yellow); }
        if (UIInput.Down(UIKey.F3)) { GameData.D.showFps = !GameData.D.showFps; GameData.Save(); }
        if (UIInput.Down(UIKey.F4)) { GameData.ResetAll(); UIToast.Show("Kayıt sıfırlandı (isim korundu)", "warning", Theme.Red); }
        var gm = GameManager.Instance;
        if (gm != null)
        {
            if (UIInput.Down(UIKey.F5)) gm.CompleteLevel();
            if (UIInput.Down(UIKey.F9)) gm.FailLevel("Geliştirici: bölüm bitirildi");
        }
    }

    void OnGUI()
    {
        if (!showFps) return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label);
            style.fontSize = 18;
            style.fontStyle = FontStyle.Bold;
            style.normal.textColor = new Color(0.6f, 1f, 0.7f);
        }
        GUI.Label(new Rect(10f, 2f, 140f, 28f), Mathf.RoundToInt(fps) + " FPS", style);
    }
}
