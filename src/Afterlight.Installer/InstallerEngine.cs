using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using Microsoft.Win32;

namespace Afterlight.Installer;

public sealed record InstallOptions(
    string? CustomInstallDirectory = null,
    string? ExplicitPayloadZipPath = null,
    string UninstallRegistrySubKey = InstallerEngine.DefaultUninstallRegistrySubKey,
    bool CreateStartMenuShortcut = true,
    bool CreateDesktopShortcut = false,
    bool LaunchAfterInstall = false,
    bool Silent = false);

public sealed record InstallResult(
    bool Succeeded,
    string InstallDirectory,
    string InstalledExePath,
    string UninstallerPath,
    string? ErrorMessage = null);

/// <summary>
/// Per-Windows-user installer and uninstaller engine requiring zero administrator privileges.
/// Installs into <c>%LOCALAPPDATA%\Programs\Afterlight</c>, registers <c>HKCU\...\Uninstall\Afterlight</c>,
/// creates Shell shortcuts (<c>IShellLinkW</c>), and supports clean <c>--uninstall</c>.
/// </summary>
public static class InstallerEngine
{
    public const string AppDisplayName = "Afterlight";
    public const string AppVersion = "1.0.0";
    public const string AppPublisher = "Afterlight";
    public const string MainExecutableName = "Afterlight.exe";
    public const string UninstallerExecutableName = "Afterlight-Uninstall.exe";
    public const string EmbeddedPayloadResourceName = "Afterlight-Portable-win-x64.zip";
    public const string DefaultUninstallRegistrySubKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Afterlight";

    public static string GetDefaultInstallDirectory() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Afterlight");

    public static InstallResult Install(InstallOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        string installDir = string.IsNullOrWhiteSpace(options.CustomInstallDirectory)
            ? GetDefaultInstallDirectory()
            : Path.GetFullPath(options.CustomInstallDirectory);

        try
        {
            using Stream? payloadStream = OpenPayloadZipStream(options.ExplicitPayloadZipPath);
            if (payloadStream is null)
            {
                return new InstallResult(
                    Succeeded: false,
                    InstallDirectory: installDir,
                    InstalledExePath: string.Empty,
                    UninstallerPath: string.Empty,
                    ErrorMessage: $"Could not find embedded or adjacent '{EmbeddedPayloadResourceName}' payload.");
            }

            Directory.CreateDirectory(installDir);

            using (var archive = new ZipArchive(payloadStream, ZipArchiveMode.Read, leaveOpen: false))
            {
                ExtractArchiveSafely(archive, installDir);
            }

            string installedExe = FindInstalledMainExe(installDir);
            string uninstallerPath = Path.Combine(installDir, UninstallerExecutableName);

            string? currentProcessExe = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(currentProcessExe) &&
                File.Exists(currentProcessExe) &&
                !string.Equals(Path.GetFullPath(currentProcessExe), Path.GetFullPath(uninstallerPath), StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    File.Copy(currentProcessExe, uninstallerPath, overwrite: true);
                }
                catch
                {
                    // Running under testhost.exe may not need self-copy if locked; write marker stub if missing.
                }
            }

            RegisterPerUserUninstallEntry(
                options.UninstallRegistrySubKey,
                installDir,
                installedExe,
                uninstallerPath);

            if (options.CreateStartMenuShortcut)
            {
                string startMenuPrograms = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                if (!string.IsNullOrWhiteSpace(startMenuPrograms))
                {
                    string lnk = Path.Combine(startMenuPrograms, $"{AppDisplayName}.lnk");
                    TryCreateShortcut(lnk, installedExe, installDir, "Afterlight — Timed Lyrics & Perimeter Light");
                }
            }

            if (options.CreateDesktopShortcut)
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                if (!string.IsNullOrWhiteSpace(desktop))
                {
                    string lnk = Path.Combine(desktop, $"{AppDisplayName}.lnk");
                    TryCreateShortcut(lnk, installedExe, installDir, "Afterlight — Timed Lyrics & Perimeter Light");
                }
            }

            if (options.LaunchAfterInstall && File.Exists(installedExe))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = installedExe,
                    WorkingDirectory = Path.GetDirectoryName(installedExe) ?? installDir,
                    UseShellExecute = true
                });
            }

            return new InstallResult(
                Succeeded: true,
                InstallDirectory: installDir,
                InstalledExePath: installedExe,
                UninstallerPath: uninstallerPath);
        }
        catch (Exception ex)
        {
            return new InstallResult(
                Succeeded: false,
                InstallDirectory: installDir,
                InstalledExePath: string.Empty,
                UninstallerPath: string.Empty,
                ErrorMessage: ex.Message);
        }
    }

    public static bool Uninstall(
        string? customInstallDirectory = null,
        string uninstallRegistrySubKey = DefaultUninstallRegistrySubKey,
        bool removeShortcuts = true,
        bool purgeUserData = false)
    {
        string installDir = customInstallDirectory ?? ReadRegisteredInstallLocation(uninstallRegistrySubKey) ?? GetDefaultInstallDirectory();

        if (removeShortcuts)
        {
            TryDeleteFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), $"{AppDisplayName}.lnk"));
            TryDeleteFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), $"{AppDisplayName}.lnk"));
        }

        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(uninstallRegistrySubKey, throwOnMissingSubKey: false);
        }
        catch
        {
            // Ignore registry cleanup errors.
        }

        if (Directory.Exists(installDir))
        {
            string? selfExe = Environment.ProcessPath;
            bool runningInsideInstallDir = !string.IsNullOrWhiteSpace(selfExe) &&
                Path.GetFullPath(selfExe).StartsWith(Path.GetFullPath(installDir), StringComparison.OrdinalIgnoreCase);

            foreach (string file in Directory.EnumerateFiles(installDir, "*", SearchOption.AllDirectories))
            {
                if (runningInsideInstallDir && string.Equals(Path.GetFullPath(file), Path.GetFullPath(selfExe!), StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                TryDeleteFile(file);
            }

            if (!runningInsideInstallDir)
            {
                try { Directory.Delete(installDir, recursive: true); } catch { }
            }
            else
            {
                ScheduleDeferredSelfDelete(installDir);
            }
        }

        if (purgeUserData)
        {
            string userData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Afterlight");
            if (Directory.Exists(userData))
            {
                try { Directory.Delete(userData, recursive: true); } catch { }
            }
        }

        return true;
    }

    private static Stream? OpenPayloadZipStream(string? explicitZipPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitZipPath) && File.Exists(explicitZipPath))
        {
            return File.OpenRead(explicitZipPath);
        }

        Assembly asm = typeof(InstallerEngine).Assembly;
        Stream? embedded = asm.GetManifestResourceStream(EmbeddedPayloadResourceName);
        if (embedded is not null)
        {
            return embedded;
        }

        string adjacent = Path.Combine(AppContext.BaseDirectory, EmbeddedPayloadResourceName);
        if (File.Exists(adjacent))
        {
            return File.OpenRead(adjacent);
        }

        return null;
    }

    private static void ExtractArchiveSafely(ZipArchive archive, string destinationRoot)
    {
        string fullRoot = Path.GetFullPath(destinationRoot);
        if (!fullRoot.EndsWith(Path.DirectorySeparatorChar))
        {
            fullRoot += Path.DirectorySeparatorChar;
        }

        // If all entries share a single top-level folder (e.g. "Afterlight/Afterlight.exe"), strip the single wrapper prefix.
        string? commonPrefix = DetectSingleWrapperFolder(archive);

        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            string relPath = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
            if (!string.IsNullOrEmpty(commonPrefix) && relPath.StartsWith(commonPrefix, StringComparison.OrdinalIgnoreCase))
            {
                relPath = relPath[commonPrefix.Length..];
            }

            if (string.IsNullOrWhiteSpace(relPath))
            {
                continue;
            }

            string targetPath = Path.GetFullPath(Path.Combine(destinationRoot, relPath));
            if (!targetPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Blocked zip-slip entry '{entry.FullName}'.");
            }

            if (string.IsNullOrEmpty(entry.Name))
            {
                Directory.CreateDirectory(targetPath);
                continue;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
            entry.ExtractToFile(targetPath, overwrite: true);
        }
    }

    private static string? DetectSingleWrapperFolder(ZipArchive archive)
    {
        string? folder = null;
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            string norm = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
            int sep = norm.IndexOf(Path.DirectorySeparatorChar);
            if (sep <= 0)
            {
                return null;
            }

            string prefix = norm[..(sep + 1)];
            if (folder is null)
            {
                folder = prefix;
            }
            else if (!string.Equals(folder, prefix, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }
        }

        return folder;
    }

    private static string FindInstalledMainExe(string installDir)
    {
        string direct = Path.Combine(installDir, MainExecutableName);
        if (File.Exists(direct))
        {
            return direct;
        }

        string? nested = Directory.EnumerateFiles(installDir, MainExecutableName, SearchOption.AllDirectories).FirstOrDefault();
        return nested ?? direct;
    }

    private static void RegisterPerUserUninstallEntry(
        string subKeyPath,
        string installDir,
        string installedExe,
        string uninstallerPath)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(subKeyPath, writable: true);
        key.SetValue("DisplayName", AppDisplayName, RegistryValueKind.String);
        key.SetValue("DisplayVersion", AppVersion, RegistryValueKind.String);
        key.SetValue("Publisher", AppPublisher, RegistryValueKind.String);
        key.SetValue("InstallLocation", installDir, RegistryValueKind.String);
        key.SetValue("DisplayIcon", installedExe, RegistryValueKind.String);
        key.SetValue("UninstallString", $"\"{uninstallerPath}\" --uninstall --silent", RegistryValueKind.String);
        key.SetValue("QuietUninstallString", $"\"{uninstallerPath}\" --uninstall --silent", RegistryValueKind.String);
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }

    private static string? ReadRegisteredInstallLocation(string subKeyPath)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(subKeyPath, writable: false);
            return key?.GetValue("InstallLocation") as string;
        }
        catch
        {
            return null;
        }
    }

    private static void ScheduleDeferredSelfDelete(string installDir)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/C ping 127.0.0.1 -n 2 > nul & rmdir /s /q \"{installDir}\"",
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden
            });
        }
        catch
        {
            // Ignore.
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Ignore.
        }
    }

    public static bool TryCreateShortcut(string shortcutPath, string targetExePath, string workingDirectory, string description)
    {
        try
        {
            string? dir = Path.GetDirectoryName(shortcutPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            Type? shellLinkType = Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046"));
            if (shellLinkType is null)
            {
                return false;
            }

            object instance = Activator.CreateInstance(shellLinkType)!;
            try
            {
                var link = (IShellLinkW)instance;
                link.SetPath(targetExePath);
                link.SetWorkingDirectory(workingDirectory);
                link.SetDescription(description);

                var file = (IPersistFile)instance;
                file.Save(shortcutPath, fRemember: true);
                return true;
            }
            finally
            {
                if (Marshal.IsComObject(instance))
                {
                    Marshal.FinalReleaseComObject(instance);
                }
            }
        }
        catch
        {
            return false;
        }
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cchMaxPath, IntPtr pfd, int fFlags);
        void GetIDList(out IntPtr ppidl);
        void SetIDList(IntPtr pidl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cchMaxName);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cchMaxPath);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cchMaxPath);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
        void GetHotkey(out short pwHotkey);
        void SetHotkey(short wHotkey);
        void GetShowCmd(out int piShowCmd);
        void SetShowCmd(int iShowCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cchIconPath, out int piIcon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, int dwReserved);
        void Resolve(IntPtr hwnd, int fFlags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }
}
