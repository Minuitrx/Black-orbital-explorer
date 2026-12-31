using System.Globalization;
using System.Text.RegularExpressions;

namespace BlackOrbital.Core;

/// <summary>« ecran bleu 0x7e » ou « bsod whea » : les codes d'arrêt de Windows les plus courants, et où chercher d'abord.</summary>
public static partial class StopCodes
{
    private static readonly (uint Code, string Name, string Hint)[] s_codes =
    [
        (0x0A, "IRQL_NOT_LESS_OR_EQUAL", "Un pilote, le plus souvent. Sinon la mémoire vive"),
        (0x19, "BAD_POOL_HEADER", "Un pilote récent, un antivirus ou la mémoire vive"),
        (0x1A, "MEMORY_MANAGEMENT", "Teste la mémoire vive, et retire son profil XMP ou EXPO"),
        (0x1E, "KMODE_EXCEPTION_NOT_HANDLED", "Un pilote : le nom du fichier est souvent affiché"),
        (0x24, "NTFS_FILE_SYSTEM", "Le disque : chkdsk et son état SMART"),
        (0x3B, "SYSTEM_SERVICE_EXCEPTION", "Un pilote, souvent celui de la carte graphique"),
        (0x50, "PAGE_FAULT_IN_NONPAGED_AREA", "Un pilote, un antivirus ou la mémoire vive"),
        (0x74, "BAD_SYSTEM_CONFIG_INFO", "Le Registre ou le démarrage : répare avec la clé d'installation"),
        (0x7A, "KERNEL_DATA_INPAGE_ERROR", "Le disque ou son câble : sauvegarde d'abord"),
        (0x7B, "INACCESSIBLE_BOOT_DEVICE", "Le contrôleur de disque a changé : regarde le mode AHCI ou RAID du BIOS"),
        (0x7E, "SYSTEM_THREAD_EXCEPTION_NOT_HANDLED", "Un pilote : retire le dernier installé, en mode sans échec"),
        (0x7F, "UNEXPECTED_KERNEL_MODE_TRAP", "Le matériel : mémoire vive, surcadençage, température"),
        (0x9F, "DRIVER_POWER_STATE_FAILURE", "Un pilote qui rate la veille ou le réveil"),
        (0xC2, "BAD_POOL_CALLER", "Un pilote"),
        (0xD1, "DRIVER_IRQL_NOT_LESS_OR_EQUAL", "Un pilote, souvent celui du réseau"),
        (0xED, "UNMOUNTABLE_BOOT_VOLUME", "Le disque de démarrage : chkdsk depuis la réparation"),
        (0xEF, "CRITICAL_PROCESS_DIED", "Un fichier de Windows abîmé ou le disque : sfc, puis DISM"),
        (0xF4, "CRITICAL_OBJECT_TERMINATION", "Le disque, souvent un SSD qui se déconnecte"),
        (0xFC, "ATTEMPTED_EXECUTE_OF_NOEXECUTE_MEMORY", "Un pilote"),
        (0x101, "CLOCK_WATCHDOG_TIMEOUT", "Le processeur : surcadençage, tension, BIOS"),
        (0x109, "CRITICAL_STRUCTURE_CORRUPTION", "La mémoire vive ou un pilote"),
        (0x116, "VIDEO_TDR_FAILURE", "La carte graphique : pilote, température, alimentation"),
        (0x119, "VIDEO_SCHEDULER_INTERNAL_ERROR", "La carte graphique ou son pilote"),
        (0x124, "WHEA_UNCORRECTABLE_ERROR", "Le matériel : surcadençage, processeur, température, alimentation"),
        (0x133, "DPC_WATCHDOG_VIOLATION", "Un pilote trop lent, souvent celui du disque : mets à jour le SSD"),
        (0x139, "KERNEL_SECURITY_CHECK_FAILURE", "Un pilote ou la mémoire vive"),
        (0x13A, "KERNEL_MODE_HEAP_CORRUPTION", "Un pilote, souvent celui de la carte graphique"),
        (0x154, "UNEXPECTED_STORE_EXCEPTION", "Le disque, le plus souvent"),
        (0xC000021A, "WINLOGON_FATAL_ERROR", "Un fichier de Windows abîmé, souvent après une mise à jour coupée")
    ];

    public static IReadOnlyList<PlanetItem>? For(string query)
    {
        var match = Typed().Match(query);
        if (!match.Success) return null;
        var wanted = match.Groups["what"].Value.Trim();
        if (wanted.Length == 0) return [.. Recipes.For("derniers ecrans bleus") ?? [], .. s_codes.Select(ToItem)];
        // Un code d'arrêt s'écrit toujours en hexadécimal, avec ou sans « 0x ».
        var digits = wanted.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? wanted[2..] : wanted;
        var number = uint.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code) ? code : uint.MaxValue;
        var name = wanted.Replace(' ', '_').ToUpperInvariant();
        var found = s_codes.Where(c => c.Code == number).ToList();
        if (found.Count == 0 && name.Length > 2) found = [.. s_codes.Where(c => c.Name.Contains(name, StringComparison.Ordinal))];
        return found.Count > 0 ? [.. found.Select(ToItem)] : null;
    }

    private static PlanetItem ToItem((uint Code, string Name, string Hint) stop) =>
        new($"{stop.Name.Replace('_', ' ')} · 0x{stop.Code:X}", stop.Hint, "Copier", $"0x{stop.Code:X8} {stop.Name} : {stop.Hint}");

    [GeneratedRegex(@"^(l'|un |mon )?([ée]crans? bleus?|bsod|codes? (d')?\s?arr[eê]t|stop ?code)( de windows| windows)?\s*:?(?<what>(\s+\w+)*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Typed();
}
