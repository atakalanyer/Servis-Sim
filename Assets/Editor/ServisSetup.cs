#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using ServisMap.Levels;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tek tıkla kurulum: Tools > Servis Kurulum.
///  1) SampleScene (Serbest Mod) ve City (Görev Modu) sahnelerini Build Settings'e ekler,
///  2) Görev level kataloğunu Resources/MissionCatalogLink.asset ile menüye bağlar,
///  3) Araç modellerinin / seslerin yerinde olup olmadığını denetler ve rapor verir.
/// Güvenli ve tekrar çalıştırılabilir; hiçbir varlığı silmez.
/// </summary>
public static class ServisSetup
{
    const string LinkPath = "Assets/Resources/MissionCatalogLink.asset";

    [InitializeOnLoadMethod]
    static void AutoRun()
    {
        if (SessionState.GetBool("ServisSetupAuto", false)) return;
        SessionState.SetBool("ServisSetupAuto", true);
        EditorApplication.delayCall += () => { try { Run(false); } catch (System.Exception e) { Debug.LogWarning("[ServisKurulum] " + e.Message); } };
    }

    [MenuItem("Tools/Servis Kurulum")]
    static void Menu() { Run(true); }

    [MenuItem("Tools/Servis Test/Tüm araçları aç (sadece Editor)")]
    static void UnlockAll() { PlayerPrefs.SetInt(Vehicles.DevUnlockKey, 1); PlayerPrefs.Save(); Debug.Log("[Servis Test] Tüm araçlar Editor'de açıldı. Garajdan Transit ve Crafter'ı seçebilirsin."); }

    [MenuItem("Tools/Servis Test/Araç kilitlerini normale döndür")]
    static void LockAll() { PlayerPrefs.SetInt(Vehicles.DevUnlockKey, 0); PlayerPrefs.Save(); Debug.Log("[Servis Test] Araç kilitleri normale döndü."); }

    static string FindScene(string name)
    {
        var guids = AssetDatabase.FindAssets("t:Scene " + name);
        for (int i = 0; i < guids.Length; i++)
        {
            string p = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (Path.GetFileNameWithoutExtension(p) == name) return p;
        }
        return null;
    }

    const string BusName = "okul-servisi-beyaz_fixed";

    /// <summary>
    /// Sahnedeki servis modeli (Assets içinde herhangi bir yerde) Resources/Bus altında değilse oraya TAŞIR.
    /// Taşıma GUID'i korur; SampleScene'deki servis bağlantısı bozulmaz.
    /// </summary>
    static void EnsureBusModel(List<string> report)
    {
        if (Resources.Load<GameObject>("Bus/" + BusName) != null) return;
        var guids = AssetDatabase.FindAssets(BusName);
        string src = null;
        for (int i = 0; i < guids.Length; i++)
        {
            string p = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (Path.GetFileNameWithoutExtension(p) != BusName) continue;
            string ext = Path.GetExtension(p).ToLowerInvariant();
            if (ext == ".glb" || ext == ".gltf" || ext == ".fbx" || ext == ".prefab") { src = p; break; }
        }
        if (src == null) { report.Add("EKSİK: '" + BusName + "' modeli projede bulunamadı."); return; }

        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder("Assets/Resources/Bus")) AssetDatabase.CreateFolder("Assets/Resources", "Bus");
        string dst = "Assets/Resources/Bus/" + BusName + Path.GetExtension(src);
        string err = AssetDatabase.MoveAsset(src, dst);
        if (string.IsNullOrEmpty(err)) { AssetDatabase.SaveAssets(); AssetDatabase.Refresh(); report.Add("Servis modeli Resources/Bus içine taşındı: " + src + " -> " + dst); }
        else report.Add("Servis modeli taşınamadı: " + err);
    }

    static void Run(bool verbose)
    {
        var report = new List<string>();
        bool problem = false;

        // 1) sahneler
        string[] names = { SceneRouter.FreeScene, SceneRouter.MissionScene };
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        bool changed = false;
        for (int i = 0; i < names.Length; i++)
        {
            string path = FindScene(names[i]);
            if (path == null) { report.Add("EKSİK sahne: " + names[i] + (i == 1 ? " (mainmod.unitypackage içe aktarılmamış)" : "")); problem = true; continue; }
            int idx = scenes.FindIndex(s => s.path == path);
            if (idx < 0) { scenes.Add(new EditorBuildSettingsScene(path, true)); changed = true; report.Add("Build Settings'e eklendi: " + path); }
            else if (!scenes[idx].enabled) { scenes[idx].enabled = true; changed = true; report.Add("Build Settings'te etkinleştirildi: " + path); }
            else report.Add("Tamam: " + path);
        }
        // SampleScene ilk sırada olsun (uygulama menüyle açılır)
        int ss = scenes.FindIndex(s => Path.GetFileNameWithoutExtension(s.path) == SceneRouter.FreeScene);
        if (ss > 0) { var t = scenes[ss]; scenes.RemoveAt(ss); scenes.Insert(0, t); changed = true; }
        if (changed) EditorBuildSettings.scenes = scenes.ToArray();

        // 2) katalog bağlantısı
        var cats = AssetDatabase.FindAssets("t:LevelCatalog");
        if (cats.Length == 0)
        {
            // katalog yoksa level üreticisini kendimiz çalıştırmayı dene
            try { EditorApplication.ExecuteMenuItem("ServisMap/Generate Levels"); AssetDatabase.SaveAssets(); AssetDatabase.Refresh(); } catch (System.Exception) { }
            cats = AssetDatabase.FindAssets("t:LevelCatalog");
        }
        if (cats.Length == 0)
        {
            report.Add("EKSİK: LevelCatalog. Önce menüden ServisMap > Generate Levels çalıştır.");
            problem = true;
        }
        else
        {
            var cat = AssetDatabase.LoadAssetAtPath<LevelCatalog>(AssetDatabase.GUIDToAssetPath(cats[0]));
            if (!Directory.Exists("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            var link = AssetDatabase.LoadAssetAtPath<CatalogLink>(LinkPath);
            if (link == null)
            {
                link = ScriptableObject.CreateInstance<CatalogLink>();
                link.catalog = cat;
                AssetDatabase.CreateAsset(link, LinkPath);
                report.Add("Görev kataloğu bağlandı (" + cat.Count + " level).");
            }
            else if (link.catalog != cat)
            {
                link.catalog = cat;
                EditorUtility.SetDirty(link);
                report.Add("Görev kataloğu güncellendi (" + cat.Count + " level).");
            }
            else report.Add("Tamam: görev kataloğu (" + cat.Count + " level).");
            if (cat.Count < 100) { report.Add("UYARI: katalogda " + cat.Count + " level var (100 bekleniyor)."); }
            AssetDatabase.SaveAssets();
        }

        // 3a) okul servisi modeli Resources/Bus içinde olmalı (Görev haritasında araç koddan kurulur)
        try { EnsureBusModel(report); }
        catch (System.Exception e) { report.Add("Servis modeli taşınamadı: " + e.Message); }

        // 3) modeller ve sesler
        string[] res = { "Bus/okul-servisi-beyaz_fixed", "Cars/ford-transit-l2h2-okul-tasiti", "Cars/volkswagen-crafter-okul-tasiti" };
        for (int i = 0; i < res.Length; i++)
        {
            var go = Resources.Load<GameObject>(res[i]);
            if (go == null)
            {
                report.Add("EKSİK model: Resources/" + res[i] + ".glb" + (i == 0 ? "  (addon paketinden SADECE Resources/Bus klasörünü al)" : "  (glb dosyasını Assets/Resources/Cars/ içine bu adla koy)"));
                if (i == 0) problem = true;
            }
            else report.Add("Tamam: model " + res[i]);
        }
        string[] snd = { "Bus/EngineSound", "Bus/Horn", "Bus/ReverseMelody" };
        for (int i = 0; i < snd.Length; i++)
        {
            if (Resources.Load<AudioClip>(snd[i]) == null) report.Add("Eksik ses (isteğe bağlı): Resources/" + snd[i]);
        }

        string text = "[Servis Kurulum]\n- " + string.Join("\n- ", report.ToArray());
        if (problem) Debug.LogWarning(text); else Debug.Log(text);
        if (verbose) EditorUtility.DisplayDialog("Servis Kurulum", string.Join("\n", report.ToArray()), "Tamam");
    }
}
#endif
