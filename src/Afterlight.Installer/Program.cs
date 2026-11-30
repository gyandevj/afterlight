namespace Afterlight.Installer;

internal static class Program
{
    public static int Main(string[] args)
    {
        bool uninstall = false;
        bool silent = false;
        bool desktopShortcut = false;
        bool noShortcuts = false;
        bool launch = false;
        bool purgeUserData = false;
        string? customDir = null;
        string? payloadZip = null;

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            switch (arg.ToLowerInvariant())
            {
                case "--uninstall":
                case "/uninstall":
                    uninstall = true;
                    break;
                case "--silent":
                case "/s":
                case "/quiet":
                    silent = true;
                    break;
                case "--desktop-shortcut":
                    desktopShortcut = true;
                    break;
                case "--no-shortcuts":
                    noShortcuts = true;
                    break;
                case "--launch":
                    launch = true;
                    break;
                case "--purge-user-data":
                    purgeUserData = true;
                    break;
                case "--install-dir":
                    if (i + 1 < args.Length) customDir = args[++i];
                    break;
                case "--payload-zip":
                    if (i + 1 < args.Length) payloadZip = args[++i];
                    break;
            }
        }

        if (uninstall)
        {
            InstallerEngine.Uninstall(
                customInstallDirectory: customDir,
                removeShortcuts: !noShortcuts,
                purgeUserData: purgeUserData);

            if (!silent)
            {
                Console.WriteLine("Afterlight has been uninstalled.");
            }
            return 0;
        }

        var options = new InstallOptions(
            CustomInstallDirectory: customDir,
            ExplicitPayloadZipPath: payloadZip,
            CreateStartMenuShortcut: !noShortcuts,
            CreateDesktopShortcut: desktopShortcut,
            LaunchAfterInstall: launch,
            Silent: silent);

        InstallResult result = InstallerEngine.Install(options);
        if (!result.Succeeded)
        {
            Console.Error.WriteLine($"Afterlight installation failed: {result.ErrorMessage}");
            return 1;
        }

        if (!silent)
        {
            Console.WriteLine($"Afterlight installed successfully to: {result.InstallDirectory}");
        }

        return 0;
    }
}
