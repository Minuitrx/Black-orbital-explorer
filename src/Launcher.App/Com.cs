using global::Windows.Win32.System.Com;

namespace BlackOrbital.App;

internal static unsafe class Com
{
    /// <summary>Rend un objet COM et remet le pointeur à zéro. Retourne le nombre de références qui restent.</summary>
    public static uint Release<T>(ref T* pointer) where T : unmanaged
    {
        if (pointer == null) return 0;
        var left = ((IUnknown*)pointer)->Release();
        pointer = null;
        return left;
    }
}
