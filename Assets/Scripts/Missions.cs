using System.Collections.Generic;
using ServisMap.Levels;
using UnityEngine;

/// <summary>Editor kurulum betiği bu varlığı Resources içine koyar; menüde (Görev haritası yüklü değilken de) level listesine erişmek için.</summary>
public class CatalogLink : ScriptableObject
{
    public LevelCatalog catalog;
}

/// <summary>Görev Modu verisi: Salih'in 100 level'i (LevelCatalog). Tüm ServisMap.Levels bağımlılığı bu sınıfta toplanır.</summary>
public static class Missions
{
    static LevelCatalog cat;
    static bool tried;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { cat = null; tried = false; }

    public static LevelCatalog Catalog
    {
        get
        {
            if (cat != null) return cat;
            if (tried && !Application.isEditor) return null;
            tried = true;
            try
            {
                var link = Resources.Load<CatalogLink>("MissionCatalogLink");
                if (link != null && link.catalog != null) cat = link.catalog;
                if (cat == null)
                {
                    var lp = Object.FindFirstObjectByType<LevelPreview>(FindObjectsInactive.Include);
                    if (lp != null && lp.catalog != null) cat = lp.catalog;
                }
                if (cat == null)
                {
                    var all = Resources.FindObjectsOfTypeAll<LevelCatalog>();
                    if (all != null && all.Length > 0) cat = all[0];
                }
#if UNITY_EDITOR
                if (cat == null)
                {
                    var gs = UnityEditor.AssetDatabase.FindAssets("t:LevelCatalog");
                    if (gs.Length > 0) cat = UnityEditor.AssetDatabase.LoadAssetAtPath<LevelCatalog>(UnityEditor.AssetDatabase.GUIDToAssetPath(gs[0]));
                }
#endif
            }
            catch (System.Exception e) { Debug.LogWarning("Level kataloğu okunamadı: " + e.Message); }
            return cat;
        }
    }

    public static bool Available { get { return Count > 0; } }
    public static int Count { get { var c = Catalog; return c != null ? Mathf.Min(c.Count, GameConfig.Levels) : 0; } }

    public static LevelData Get(int n)
    {
        var c = Catalog;
        return c != null ? c.Get(n) : null;
    }

    public static bool Kids(int n)
    {
        var d = Get(n);
        return d == null || d.mode == LevelMode.SchoolService;
    }

    public static string Name(int n)
    {
        var d = Get(n);
        if (d == null) return "Görev " + n;
        return "Görev " + n + " • " + KindText(n);
    }

    public static string KindText(int n)
    {
        var d = Get(n);
        if (d == null) return "";
        string k = d.mode == LevelMode.SchoolService ? "Okul Servisi" : (d.mode == LevelMode.StaffService ? "Personel Servisi" : "Organizasyon");
        string dir = d.direction == TripDirection.Outbound ? "Gidiş" : "Dönüş";
        return k + " • " + dir;
    }

    public static string DetailText(int n)
    {
        var d = Get(n);
        if (d == null) return "";
        string weather = d.weather == Weather.Clear ? "" : (d.weather == Weather.Rain ? "  •  Yağmur" : "  •  Sağanak");
        string tod = d.timeOfDay == TimeOfDay.Night ? "  •  Gece" : (d.timeOfDay == TimeOfDay.Evening ? "  •  Akşam" : "");
        return d.stops.Count + " durak  •  " + d.TotalPassengers + " yolcu  •  " + Mathf.RoundToInt(d.timeLimitSeconds / 60f * 10f) / 10f + " dk" + weather + tod;
    }

    public static string ConditionText(int n)
    {
        var d = Get(n);
        if (d == null) return "-";
        string w = d.weather == Weather.Clear ? "Açık" : (d.weather == Weather.Rain ? "Yağmur" : "Sağanak");
        string t = d.timeOfDay == TimeOfDay.Morning ? "Sabah" : (d.timeOfDay == TimeOfDay.Noon ? "Öğle" : (d.timeOfDay == TimeOfDay.Evening ? "Akşam" : "Gece"));
        return w + " • " + t;
    }

    public static LevelDef Def(int n)
    {
        LevelDef l;
        var d = Get(n);
        l.name = Name(n);
        l.time = d != null ? d.timeLimitSeconds : 150f;
        l.passengers = d != null ? d.TotalPassengers : 5;
        l.difficulty = d != null ? Mathf.Clamp(Mathf.CeilToInt(d.difficulty01 * 5f), 1, 5) : 1;
        return l;
    }

    /// <summary>MapRuntime.SetTimeOfDay için: 0 gündüz, 1 akşam, 2 gece.</summary>
    public static int TimeOfDayIndex(LevelData d)
    {
        if (d == null) return 0;
        switch (d.timeOfDay)
        {
            case TimeOfDay.Evening: return 1;
            case TimeOfDay.Night: return 2;
            default: return 0;
        }
    }

    /// <summary>Başlangıçtaki yön: rotanın ilk anlamlı parçası; yoksa level'in kendi yönü.</summary>
    public static float StartYaw(LevelData d)
    {
        if (d == null) return 0f;
        if (d.routePath != null)
        {
            Vector3 a = d.start.position;
            for (int i = 0; i < d.routePath.Count; i++)
            {
                Vector3 v = d.routePath[i] - a;
                v.y = 0f;
                if (v.magnitude > 3f) return Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
            }
        }
        return d.start.yaw;
    }
}
