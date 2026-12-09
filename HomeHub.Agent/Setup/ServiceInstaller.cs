using System.ComponentModel;
using System.Diagnostics;

namespace HomeHub.Agent.Setup;

/// <summary>
/// Instalace agenta jako služby, která běží po každém startu počítače:
/// Windows – služba „HomeHubAgent“, Linux – systemd „homehub-agent“, macOS – launchd „com.homehub.agent“.
/// Agent se zkopíruje do pevné složky a spustí se odtud.
/// <code>HomeHub.Agent install</code> / <code>HomeHub.Agent uninstall</code> (jako správce / přes sudo)
/// </summary>
public static class ServiceInstaller
{
    private const string WindowsServiceName = "HomeHubAgent";
    private const string SystemdUnitName = "homehub-agent";
    private const string LaunchdLabel = "com.homehub.agent";

    private static string SystemdUnitPath => $"/etc/systemd/system/{SystemdUnitName}.service";
    private static string LaunchdPlistPath => $"/Library/LaunchDaemons/{LaunchdLabel}.plist";

    public static string InstallDirectory =>
        OperatingSystem.IsWindows() ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "HomeHub Agent")
        : OperatingSystem.IsMacOS() ? "/usr/local/homehub-agent"
        : "/opt/homehub-agent";

    private static string ExecutableName => OperatingSystem.IsWindows() ? "HomeHub.Agent.exe" : "HomeHub.Agent";

    /// <summary>
    /// Instalace z průvodce: když agent nemá práva správce, spustí se znovu s nimi
    /// (Windows – okno UAC, Linux/macOS – sudo se zeptá na heslo).
    /// </summary>
    public static bool InstallWithElevation()
    {
        if (Environment.IsPrivilegedProcess) return Install(pauseAtEnd: false) == 0;

        var exe = Environment.ProcessPath;
        if (exe is null) return false;

        try
        {
            if (OperatingSystem.IsWindows())
            {
                Console.WriteLine("Windows se teď zeptá na oprávnění správce…");
                using var elevated = Process.Start(new ProcessStartInfo(exe, "install --pause")
                {
                    UseShellExecute = true,
                    Verb = "runas"
                });
                elevated?.WaitForExit();
                return elevated?.ExitCode == 0;
            }

            Console.WriteLine("Instalace potřebuje práva roota – sudo se teď může zeptat na heslo.");
            var sudo = new ProcessStartInfo("sudo") { UseShellExecute = false };
            sudo.ArgumentList.Add(exe);
            sudo.ArgumentList.Add("install");
            using var process = Process.Start(sudo);
            process?.WaitForExit();
            return process?.ExitCode == 0;
        }
        catch (Win32Exception)
        {
            Console.WriteLine("Instalace byla zrušena (oprávnění správce nebylo potvrzeno).");
            return false;
        }
    }

    public static int Install(bool pauseAtEnd)
    {
        var exitCode = InstallCore();
        if (pauseAtEnd)
        {
            Console.WriteLine();
            Console.WriteLine("Stiskni Enter pro zavření okna…");
            Console.ReadLine();
        }
        return exitCode;
    }

    private static int InstallCore()
    {
        if (!CheckPrivileges("install")) return 1;

        var processName = Path.GetFileNameWithoutExtension(Environment.ProcessPath ?? "");
        if (processName.Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine("Instalace funguje jen z publikovaného agenta (HomeHub.Agent.exe / HomeHub.Agent), ne přes „dotnet“.");
            return 1;
        }

        var source = AppContext.BaseDirectory;
        var target = InstallDirectory;
        var exe = Path.Combine(target, ExecutableName);

        try
        {
            Console.WriteLine($"Instaluji HomeHub Agenta do {target}…");
            StopService();

            if (!SameDirectory(source, target))
            {
                CopyDirectory(source, target);
            }

            if (!File.Exists(Path.Combine(target, LocalConfig.FileName)))
            {
                Console.WriteLine($"Pozor: v {target} chybí {LocalConfig.FileName} s API klíčem – agent se nepřipojí.");
                Console.WriteLine("Spusť nejdřív agenta bez parametrů, ať se zaregistruje, a pak instalaci zopakuj.");
            }

            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(exe, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                                          UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
                                          UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
            }

            var ok = OperatingSystem.IsWindows() ? RegisterWindows(exe)
                : OperatingSystem.IsMacOS() ? RegisterMac(exe, target)
                : RegisterLinux(exe, target);

            if (!ok)
            {
                Console.WriteLine("Službu se nepodařilo zaregistrovat – podívej se na chyby výše.");
                return 1;
            }

            Console.WriteLine("✔ HomeHub Agent je nainstalovaný jako služba a běží. Spustí se i po restartu počítače.");
            Console.WriteLine($"  Odinstalace: {Quote(exe)} uninstall (jako správce / přes sudo)");
            return 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.WriteLine($"Instalace selhala: {ex.Message}");
            return 1;
        }
    }

    public static int Uninstall()
    {
        if (!CheckPrivileges("uninstall")) return 1;

        Console.WriteLine("Odinstalovávám HomeHub Agenta…");
        StopService();

        if (OperatingSystem.IsWindows())
        {
            Run("sc.exe", $"delete {WindowsServiceName}", quiet: true);
        }
        else if (OperatingSystem.IsMacOS())
        {
            TryDelete(LaunchdPlistPath);
        }
        else
        {
            Run("systemctl", $"disable {SystemdUnitName}", quiet: true);
            TryDelete(SystemdUnitPath);
            Run("systemctl", "daemon-reload", quiet: true);
        }

        try
        {
            if (Directory.Exists(InstallDirectory) && !SameDirectory(AppContext.BaseDirectory, InstallDirectory))
            {
                Thread.Sleep(1000);
                Directory.Delete(InstallDirectory, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.WriteLine($"Složku {InstallDirectory} se nepodařilo smazat ({ex.Message}), smaž ji ručně.");
        }

        Console.WriteLine("✔ Hotovo. Zařízení v HomeHubu zůstalo – smaž ho tam, pokud už ho nechceš.");
        return 0;
    }

    // ------------------------------------------------------------- Windows

    private static bool RegisterWindows(string exe)
    {
        // binPath musí být v uvozovkách, protože „Program Files“ obsahuje mezeru.
        var binPath = $"binPath= \"\\\"{exe}\\\"\" start= auto";
        var exists = Run("sc.exe", $"query {WindowsServiceName}", quiet: true) == 0;

        var created = exists
            ? Run("sc.exe", $"config {WindowsServiceName} {binPath}") == 0
            : Run("sc.exe", $"create {WindowsServiceName} {binPath} DisplayName= \"HomeHub Agent\"") == 0;
        if (!created) return false;

        Run("sc.exe", $"description {WindowsServiceName} \"Posílá stav počítače na server HomeHub.\"", quiet: true);
        // Když agent spadne, Windows ho po 5 s / 5 s / 60 s spustí znovu.
        Run("sc.exe", $"failure {WindowsServiceName} reset= 86400 actions= restart/5000/restart/5000/restart/60000", quiet: true);
        return Run("sc.exe", $"start {WindowsServiceName}", quiet: true) == 0;
    }

    // --------------------------------------------------------------- Linux

    private static bool RegisterLinux(string exe, string directory)
    {
        File.WriteAllText(SystemdUnitPath, $"""
            [Unit]
            Description=HomeHub Agent
            Wants=network-online.target
            After=network-online.target

            [Service]
            Type=notify
            ExecStart={exe}
            WorkingDirectory={directory}
            Restart=always
            RestartSec=10
            NoNewPrivileges=yes
            ProtectSystem=strict
            ProtectHome=read-only
            ReadWritePaths={directory}
            PrivateTmp=yes

            [Install]
            WantedBy=multi-user.target

            """);

        return Run("systemctl", "daemon-reload") == 0
               && Run("systemctl", $"enable --now {SystemdUnitName}") == 0;
    }

    // --------------------------------------------------------------- macOS

    private static bool RegisterMac(string exe, string directory)
    {
        File.WriteAllText(LaunchdPlistPath, $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
            <plist version="1.0">
            <dict>
                <key>Label</key><string>{LaunchdLabel}</string>
                <key>ProgramArguments</key><array><string>{exe}</string></array>
                <key>WorkingDirectory</key><string>{directory}</string>
                <key>RunAtLoad</key><true/>
                <key>KeepAlive</key><true/>
                <key>ThrottleInterval</key><integer>10</integer>
                <key>StandardOutPath</key><string>/var/log/homehub-agent.log</string>
                <key>StandardErrorPath</key><string>/var/log/homehub-agent.log</string>
            </dict>
            </plist>

            """);

        return Run("launchctl", $"bootstrap system {LaunchdPlistPath}") == 0;
    }

    // ------------------------------------------------------------- Pomocné

    private static void StopService()
    {
        if (OperatingSystem.IsWindows())
        {
            if (Run("sc.exe", $"stop {WindowsServiceName}", quiet: true) == 0) Thread.Sleep(3000);
        }
        else if (OperatingSystem.IsMacOS())
        {
            Run("launchctl", $"bootout system/{LaunchdLabel}", quiet: true);
        }
        else if (File.Exists(SystemdUnitPath))
        {
            Run("systemctl", $"stop {SystemdUnitName}", quiet: true);
        }
    }

    private static bool CheckPrivileges(string command)
    {
        if (Environment.IsPrivilegedProcess) return true;

        var exe = Quote(Environment.ProcessPath ?? ExecutableName);
        Console.WriteLine(OperatingSystem.IsWindows()
            ? $"Na to jsou potřeba práva správce. Otevři příkazový řádek jako správce a spusť: {exe} {command}"
            : $"Na to jsou potřeba práva roota. Spusť: sudo {exe} {command}");
        return false;
    }

    private static void CopyDirectory(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var destination = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);

            // Soubor může být chvíli zamčený, než se zastavená služba opravdu ukončí.
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    File.Copy(file, destination, overwrite: true);
                    break;
                }
                catch (IOException) when (attempt < 10)
                {
                    Thread.Sleep(1000);
                }
            }
        }
    }

    private static bool SameDirectory(string a, string b) =>
        string.Equals(Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar),
            Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.WriteLine($"Soubor {path} se nepodařilo smazat: {ex.Message}");
        }
    }

    private static string Quote(string path) => path.Contains(' ') ? $"\"{path}\"" : path;

    /// <summary>Spustí příkaz a vrátí jeho návratový kód (-1, když program neexistuje).</summary>
    private static int Run(string fileName, string arguments, bool quiet = false)
    {
        try
        {
            var psi = new ProcessStartInfo(fileName, arguments)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var process = Process.Start(psi);
            if (process is null) return -1;

            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            process.WaitForExit();

            if (!quiet && process.ExitCode != 0)
            {
                Console.WriteLine($"  {fileName} {arguments} → kód {process.ExitCode}");
                var message = (error.Result + output.Result).Trim();
                if (message.Length > 0) Console.WriteLine("  " + message.Replace("\n", "\n  "));
            }
            return process.ExitCode;
        }
        catch (Win32Exception)
        {
            if (!quiet) Console.WriteLine($"  Program {fileName} nebyl nalezen.");
            return -1;
        }
    }
}
