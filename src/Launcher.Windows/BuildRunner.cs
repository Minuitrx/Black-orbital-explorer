using System.Diagnostics;
using System.Text;
using BlackOrbital.Core;

namespace BlackOrbital.Windows;

/// <summary>Compile un projet sans ouvrir de terminal, et lit ce que le compilateur écrit.</summary>
public static class BuildRunner
{
    /// <summary>Bloque jusqu'à la fin de la compilation : à appeler depuis un fil à part.</summary>
    public static BuildReport Run(BuildStep step)
    {
        var at = DateTime.Now;
        var clock = Stopwatch.StartNew();
        try
        {
            var target = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Environment.ExpandEnvironmentVariables(step.Target)));
            var isFolder = Directory.Exists(target);
            if (!isFolder && !File.Exists(target)) return BuildReport.Impossible(at, $"Introuvable : {target}");
            var folder = isFolder ? target : Path.GetDirectoryName(target)!;
            var names = Directory.EnumerateFiles(folder).Select(f => Path.GetFileName(f)).ToList();
            if ((step.Command ?? BuildReport.CommandFor(isFolder ? null : Path.GetFileName(target), names)) is not { } command)
                return BuildReport.Impossible(at, "Projet non reconnu. Ajoute « command » à cette étape dans « scenarios »");

            var reader = new BuildReader(folder);
            using var process = new Process { StartInfo = Describe(folder, command) };
            var drained = new CountdownEvent(2);
            process.OutputDataReceived += (_, e) => Receive(e.Data);
            process.ErrorDataReceived += (_, e) => Receive(e.Data);
            process.Start();
            process.StandardInput.Close(); // une question posée par un outil échoue au lieu d'attendre pour toujours
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            // Un outil qui reste en fond, comme le serveur de Gradle, garde la sortie ouverte. Un délai infini attendrait aussi sa fin à lui.
            process.WaitForExit(int.MaxValue);
            var took = clock.Elapsed;
            drained.Wait(TimeSpan.FromSeconds(2));
            return reader.Finish(at, took, process.ExitCode);

            void Receive(string? line)
            {
                if (line is null)
                {
                    if (!drained.IsSet) drained.Signal();
                }
                else reader.Add(line);
            }
        }
        catch (Exception e)
        {
            return BuildReport.Impossible(at, e.Message);
        }
    }

    private static ProcessStartInfo Describe(string folder, string command)
    {
        var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"))
        {
            WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        };
        // RemoteSigned accepte tes scripts et refuse ceux venus d'Internet sans signature. Le réglage ne vaut que pour ce lancement.
        foreach (var argument in new[] { "-NoProfile", "-NonInteractive", "-OutputFormat", "Text", "-ExecutionPolicy", "RemoteSigned", "-Command",
            $"[Console]::OutputEncoding = [Text.Encoding]::UTF8; {command}; $ok = $?; if ($LASTEXITCODE) {{ exit $LASTEXITCODE }}; if (-not $ok) {{ exit 1 }}" }) info.ArgumentList.Add(argument);
        // Sans cela, MSBuild laisse des processus en mémoire après la compilation.
        info.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        info.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        info.Environment["DOTNET_NOLOGO"] = "1";
        return info;
    }
}
