// Puts Com-Manding in its place and takes it away again. For one person only, so it needs no administrator.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace ComManding
{
    public sealed class Installer
    {
        public string Folder, Menu, SettingsFolder;  // the program, its entry in the Start menu, what it remembers
        public string Keys;                          // where in the registry, below "current user"
        public string Signal;                        // exists while Com-Manding runs. With "-quit" behind it: asks it to stop

        public string App { get { return Path.Combine(Folder, "Com-Manding.exe"); } }
        public string Remover { get { return Path.Combine(Folder, "Uninstall.exe"); } }
        public string Licence { get { return Path.Combine(Folder, "LICENSE.txt"); } }
        public string Link { get { return Path.Combine(Menu, "Com-Manding.lnk"); } }
        string Entry { get { return Keys + @"\Uninstall\Com-Manding"; } }

        public static Installer Real()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return new Installer { Folder = Path.Combine(local, "Programs", "Com-Manding"), Menu = Environment.GetFolderPath(Environment.SpecialFolder.Programs), SettingsFolder = Path.Combine(local, "Com-Manding"), Keys = @"Software\Microsoft\Windows\CurrentVersion", Signal = "Local\\Com-Manding" };
        }

        /// <summary>For tests: everything below one folder and in a registry key of its own.</summary>
        public static Installer Trial(string folder)
        {
            return new Installer { Folder = Path.Combine(folder, "Program"), Menu = Path.Combine(folder, "Menu"), SettingsFolder = Path.Combine(folder, "Settings"), Keys = @"Software\Com-Manding-test", Signal = "Local\\Com-Manding-test" };
        }

        /// <summary>The installed version, or null.</summary>
        public string Installed
        {
            get
            {
                if (!File.Exists(App)) return null;
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Entry)) return (k == null ? null : k.GetValue("DisplayVersion") as string) ?? "?";
            }
        }

        public bool Running
        {
            get
            {
                EventWaitHandle e;
                try { if (!EventWaitHandle.TryOpenExisting(Signal, out e)) return false; }
                catch (UnauthorizedAccessException) { return true; }
                e.Dispose();
                return true;
            }
        }

        /// <summary>Asks a running Com-Manding to stop, wherever it was started from. False when it is still there.</summary>
        public bool Quit(int wait)
        {
            if (!Running) return true;
            EventWaitHandle e;
            try { if (EventWaitHandle.TryOpenExisting(Signal + "-quit", out e)) using (e) e.Set(); }
            catch (UnauthorizedAccessException) { return false; }
            for (int t = 0; t < wait; t += 100) { Thread.Sleep(100); if (!Running) return true; }
            return false;
        }

        /// <summary>Tries for a few seconds: the program may be on its way out, or an antivirus may be reading the file.</summary>
        static void Patiently(Action a)
        {
            for (int tries = 0; ; tries++)
            {
                try { a(); return; }
                catch (Exception ex) { if (tries == 20 || !(ex is IOException || ex is UnauthorizedAccessException)) throw; }
                Thread.Sleep(250);
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool MoveFileEx(string from, string to, uint how);

        /// <summary>Written whole under another name first, so that a power cut cannot leave half a program. Windows refuses the swap while the old one still runs.</summary>
        static void Put(string to, Action<Stream> write)
        {
            string fresh = to + ".new";
            using (FileStream s = new FileStream(fresh, FileMode.Create, FileAccess.Write, FileShare.None)) write(s);
            try { Patiently(delegate { if (!MoveFileEx(fresh, to, 1 | 8)) throw new IOException(to + "\n" + new Win32Exception().Message); }); }
            catch (Exception) { File.Delete(fresh); throw; }
        }

        public void Install(Stream app, Stream licence, string self, string version, string page)
        {
            Directory.CreateDirectory(Folder);
            Put(App, app.CopyTo);
            Put(Licence, licence.CopyTo);
            using (FileStream me = new FileStream(self, FileMode.Open, FileAccess.Read, FileShare.Read)) Put(Remover, me.CopyTo);
            Directory.CreateDirectory(Menu);
            Shortcut.Write(Link, App, L.T("All apps of ATLAS-XV|Όλες οι εφαρμογές του ATLAS-XV"));
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Entry))
            {
                k.SetValue("DisplayName", "Com-Manding");
                k.SetValue("DisplayVersion", version);
                k.SetValue("Publisher", "ATLAS-XV");
                k.SetValue("DisplayIcon", App);
                k.SetValue("InstallLocation", Folder);
                k.SetValue("UninstallString", "\"" + Remover + "\" --uninstall");
                if (page != "") k.SetValue("URLInfoAbout", page);
                k.SetValue("EstimatedSize", (int)((new FileInfo(App).Length + new FileInfo(Remover).Length) / 1024), RegistryValueKind.DWord);
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }

        /// <summary>Takes away only what Install put there. The program goes first: if that fails, everything stays as it was.</summary>
        public void Uninstall(bool settingsToo)
        {
            if (Directory.Exists(Folder)) { Patiently(delegate { File.Delete(App); }); File.Delete(Licence); }
            if (Directory.Exists(Menu)) File.Delete(Link);
            Registry.CurrentUser.DeleteSubKeyTree(Entry, false);
            if (settingsToo && Directory.Exists(SettingsFolder))
            {
                foreach (string f in new[] { "settings.txt", "apps.json" }) File.Delete(Path.Combine(SettingsFolder, f));
                string downloads = Path.Combine(SettingsFolder, "Downloads");
                if (Directory.Exists(downloads)) Directory.Delete(downloads, true);
                RemoveIfEmpty(SettingsFolder);
            }
        }

        static void RemoveIfEmpty(string folder) { if (Directory.GetFileSystemEntries(folder).Length == 0) Directory.Delete(folder); }

        /// <summary>The last file is the remover itself. Windows does not delete a running program, so its own command line does it a moment later.</summary>
        public void Sweep(string self)
        {
            if (!Directory.Exists(Folder)) return;
            if (!string.Equals(Path.GetFullPath(self), Path.GetFullPath(Remover), StringComparison.OrdinalIgnoreCase)) { File.Delete(Remover); RemoveIfEmpty(Folder); return; }
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.System);
            ProcessStartInfo p = new ProcessStartInfo(Path.Combine(windows, "cmd.exe"), "/d /v:off /c \"for /l %i in (1,1,15) do @if exist \"%COMMANDING%\\Uninstall.exe\" (\"" + Path.Combine(windows, "ping.exe") + "\" -n 2 127.0.0.1 >nul & del /f /q \"%COMMANDING%\\Uninstall.exe\" 2>nul) & rmdir \"%COMMANDING%\"\"") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = windows };
            p.EnvironmentVariables["COMMANDING"] = Folder;
            using (Process.Start(p)) { }
        }

        public void Open(string args) { using (Process.Start(new ProcessStartInfo(App, args) { UseShellExecute = false, WorkingDirectory = Folder })) { } }
    }
}
