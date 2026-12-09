using System.ComponentModel;
using System.Diagnostics;

namespace HomeHub.Agent.Platforms;

/// <summary>
/// Spuštění pomocného programu (nvidia-smi, vm_stat) s časovým limitem.
/// Výstup se čte asynchronně, takže zaseknutý program nezasekne agenta –
/// po vypršení limitu se ukončí a vrátí se null.
/// </summary>
public static class ProcessRunner
{
    /// <returns>Standardní výstup, nebo null při chybě / vypršení limitu.</returns>
    /// <exception cref="Win32Exception">Program neexistuje.</exception>
    public static string? Run(string fileName, string arguments, TimeSpan timeout)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo(fileName, arguments)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };
        process.Start();

        // Obě roury číst průběžně – plná roura stderr by jinak program zablokovala.
        var output = process.StandardOutput.ReadToEndAsync();
        _ = process.StandardError.ReadToEndAsync();

        if (!process.WaitForExit(timeout))
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
            {
                // Mezitím skončil sám.
            }
            return null;
        }

        process.WaitForExit(); // dočíst výstup
        if (process.ExitCode != 0) return null;
        return output.Wait(TimeSpan.FromSeconds(1)) ? output.Result : null;
    }
}
