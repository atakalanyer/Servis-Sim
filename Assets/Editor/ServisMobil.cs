#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Tools > Servis Mobil: Android build için proje ayarlarını tek tıkla yapar ve URP netlik ayarını kalıcı yazar.
/// Güvenli, tekrar çalıştırılabilir. Platformu değiştirmez (Build Profiles'tan Android'e geçmeyi sen yaparsın).
/// </summary>
public static class ServisMobil
{
    [MenuItem("Tools/Servis Mobil/Android ayarlarını uygula")]
    static void ApplyAndroid()
    {
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;

        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.servissim.game");
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });
        PlayerSettings.gpuSkinning = true;
        PlayerSettings.stripEngineCode = true;
        AssetDatabase.SaveAssets();
        Debug.Log("[Servis Mobil] Android ayarları uygulandı: yatay yön, IL2CPP, ARM64, min API 26, Vulkan + GLES3. Paket adı: com.servissim.game (istersen Project Settings > Player'dan değiştir).");
    }

    [MenuItem("Tools/Servis Mobil/Netlik: URP ayarını kalıcı yaz (1x + MSAA 4x)")]
    static void ApplySharpness()
    {
        var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp == null) { Debug.LogWarning("[Servis Mobil] Aktif URP asset bulunamadı (Project Settings > Graphics)."); return; }
        urp.renderScale = 1f;
        urp.msaaSampleCount = 4;
        urp.supportsHDR = true;
        EditorUtility.SetDirty(urp);
        AssetDatabase.SaveAssets();
        Debug.Log("[Servis Mobil] URP: render ölçeği 1, MSAA 4x. (Oyun içinde kaliteye göre ayrıca ayarlanır.)");
    }
}
#endif
