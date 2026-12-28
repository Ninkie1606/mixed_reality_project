using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace VRSchool.Editor
{
    /// <summary>
    /// Zet in de Editor de emulatie van XR Composition Layers uit.
    /// We gebruiken geen composition layers, maar het pakket moet blijven (Meta OpenXR en Android XR hangen ervan af).
    /// In de Editor voegt het toch bij elke camera een overlay-pass toe, na de post-processing, ook zonder één laag.
    /// Speel je met een headset via Link, dan botst die pass met de 4x MSAA van URP: elke frame
    /// "Mismatch in number of MSAA samples ... _CameraColorAfterPostProcessing" plus een reeks job-fouten
    /// (TilingJob, ZBinningJob), en daardoor hapert het beeld. Builds voor de Quest gebruiken die emulatie niet.
    /// Het pakket heeft hier geen instelling voor, dus dit gebeurt via de interne methodes (reflection):
    /// ontbreken ze na een update van het pakket, dan doet dit niets en verschijnt er één waarschuwing.
    /// </summary>
    [InitializeOnLoad]
    static class CompositionLayerEmulationOff
    {
        const string Namespace = "Unity.XR.CompositionLayers.Emulation.";
        const BindingFlags Internal = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        static CompositionLayerEmulationOff()
        {
            // Na de [InitializeOnLoadMethod] van het pakket, dat de emulatie koppelt.
            EditorApplication.delayCall += Disable;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode)
                    Disable();
            };
        }

        static void Disable()
        {
            var assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Unity.XR.CompositionLayers");
            if (assembly == null)
                return;   // pakket niet geïnstalleerd: niets te doen

            // Ontkoppelen, zodat een (her)start van de CompositionLayerManager de passes niet opnieuw registreert ...
            var ok = Call(assembly, "EmulatedLayerProvider", "DisconnectEmulatedLayerProvider");
            // ... en de passes die al geregistreerd zijn weghalen.
            ok &= Call(assembly, "EmulationLayerUniversalScriptableRendererPass", "UnregisterScriptableRendererPass");
            ok &= Call(assembly, "EmulationColorScaleBiasPass", "UnregisterScriptableRendererPass");
            if (!ok)
                Debug.LogWarning("[CompositionLayerEmulationOff] XR Composition Layers is veranderd: de emulatie kon niet " +
                                 "uitgezet worden. Zie Assets/Scripts/Editor/CompositionLayerEmulationOff.cs.");
        }

        static bool Call(Assembly assembly, string type, string method)
        {
            var info = assembly.GetType(Namespace + type)?.GetMethod(method, Internal, null, Type.EmptyTypes, null);
            if (info == null)
                return false;
            info.Invoke(null, null);
            return true;
        }
    }
}
