using global::Windows.Win32;
using global::Windows.Win32.Foundation;
using global::Windows.Win32.Media.Audio;
using global::Windows.Win32.Media.Audio.Endpoints;
using global::Windows.Win32.System.Com;

namespace BlackOrbital.Windows;

/// <summary>Volume général de Windows, celui du curseur près de l'horloge. Le son des applis n'est ni lu ni modifié.</summary>
internal static unsafe class SoundVolume
{
    /// <summary>À appeler depuis un fil STA. Retourne « 30 % » ou « coupé », ou null s'il n'y a aucune sortie audio.</summary>
    /// <param name="percent">Volume voulu, ou écart. Null : coupe ou remet le son.</param>
    /// <param name="relative">Vrai si <paramref name="percent"/> est un écart.</param>
    public static string? Change(int? percent, bool relative)
    {
        IMMDeviceEnumerator* devices = null;
        IMMDevice* output = null;
        IAudioEndpointVolume* volume = null;
        try
        {
            var kind = typeof(MMDeviceEnumerator).GUID;
            fixed (Guid* type = &IMMDeviceEnumerator.IID_Guid)
                if (PInvoke.CoCreateInstance(&kind, null, CLSCTX.CLSCTX_ALL, type, (void**)&devices).Failed) return null;
            // GetDefaultAudioEndpoint échoue sur un PC sans haut-parleur ni casque.
            devices->GetDefaultAudioEndpoint(EDataFlow.eRender, ERole.eMultimedia, &output);
            void* endpoint;
            fixed (Guid* type = &IAudioEndpointVolume.IID_Guid) output->Activate(type, CLSCTX.CLSCTX_ALL, null, &endpoint);
            volume = (IAudioEndpointVolume*)endpoint;

            BOOL muted;
            volume->GetMute(&muted);
            if (percent is not { } value)
            {
                volume->SetMute(!muted, null);
                if (!muted) return "coupé";
            }
            else
            {
                float level = value / 100f, current;
                if (relative)
                {
                    volume->GetMasterVolumeLevelScalar(&current);
                    level += current;
                }
                volume->SetMasterVolumeLevelScalar(Math.Clamp(level, 0, 1), null);
                // Demander un volume veut dire vouloir l'entendre.
                if (muted && (!relative || value > 0)) volume->SetMute(false, null);
            }
            float now;
            volume->GetMasterVolumeLevelScalar(&now);
            return $"{now * 100:0} %";
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or InvalidOperationException or ArgumentException or NotImplementedException)
        {
            return null;
        }
        finally
        {
            if (volume != null) volume->Release();
            if (output != null) output->Release();
            if (devices != null) devices->Release();
        }
    }
}
