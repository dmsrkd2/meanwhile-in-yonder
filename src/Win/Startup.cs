using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Meanwhile.Win
{
    /// Starting together with the PC. Installed from the Store this is a startup task of the package, otherwise an entry in the registry.
    static class Startup
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        const string Entry = "Meanwhile", TaskId = "MeanwhileStartup";
        const int NoPackage = 15700, DisabledByUser = 1, Enabled = 2, EnabledByPolicy = 4;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetCurrentPackageFullName(ref int length, System.Text.StringBuilder name);

        static bool? packaged;

        public static bool Packaged
        {
            get
            {
                if (packaged == null)
                {
                    int length = 0;
                    try { packaged = GetCurrentPackageFullName(ref length, null) != NoPackage; }
                    catch (EntryPointNotFoundException) { packaged = false; }
                }
                return packaged.Value;
            }
        }

        public static bool On
        {
            get
            {
                if (!Packaged) return (RunValue ?? "").Equals(RunLine, StringComparison.OrdinalIgnoreCase) && !SwitchedOff;
                int state = State(StoreTask());
                return state == Enabled || state == EnabledByPolicy;
            }
        }

        public static void Turn(bool on)
        {
            if (!Packaged)
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                    if (on) k.SetValue(Entry, RunLine); else k.DeleteValue(Entry, false);
                if (on && SwitchedOff) using (RegistryKey k = Registry.CurrentUser.OpenSubKey(ApprovedKey, true)) k.DeleteValue(Entry, false);
                return;
            }
            object task = StoreTask();
            if (!on) { TaskType.GetMethod("Disable").Invoke(task, null); return; }
            // once switched off in Windows it can only be switched on again there
            if (State(task) == DisabledByUser) { Process.Start("ms-settings:startupapps"); return; }
            Finish(TaskType.GetMethod("RequestEnableAsync").Invoke(task, null), Type.GetType("Windows.ApplicationModel.StartupTaskState, Windows.ApplicationModel, ContentType=WindowsRuntime", true));
        }

        /// The folder may have moved, or a newer copy may be running, since this was switched on.
        public static bool FollowFolder()
        {
            string old = Packaged ? null : RunValue;
            if (old == null || old.Equals(RunLine, StringComparison.OrdinalIgnoreCase)) return false;
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey)) k.SetValue(Entry, RunLine);
            return true;
        }

        static string RunLine { get { return "\"" + Application.ExecutablePath + "\""; } }
        static string RunValue { get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k == null ? null : k.GetValue(Entry) as string; } }

        /// Whether the task manager keeps it from starting.
        static bool SwitchedOff
        {
            get
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(ApprovedKey))
                {
                    var b = k == null ? null : k.GetValue(Entry) as byte[];
                    return b != null && b.Length > 0 && b[0] % 2 == 1;
                }
            }
        }

        // The Windows Runtime is reached by name, so the compiler that comes with Windows can build this without its metadata.
        static Type TaskType { get { return Type.GetType("Windows.ApplicationModel.StartupTask, Windows.ApplicationModel, ContentType=WindowsRuntime", true); } }
        static object StoreTask() { return Finish(TaskType.GetMethod("GetAsync").Invoke(null, new object[] { TaskId }), TaskType); }
        static int State(object task) { return Convert.ToInt32(TaskType.GetProperty("State").GetValue(task, null)); }

        static object Finish(object operation, Type result)
        {
            Type tools = Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089").GetType("System.WindowsRuntimeSystemExtensions", true);
            foreach (MethodInfo m in tools.GetMethods())
            {
                if (m.Name != "AsTask" || !m.IsGenericMethod || m.GetGenericArguments().Length != 1 || m.GetParameters().Length != 1) continue;
                if (m.GetParameters()[0].ParameterType.Name != "IAsyncOperation`1") continue;
                var task = (Task)m.MakeGenericMethod(result).Invoke(null, new[] { operation });
                if (!task.Wait(4000)) throw new TimeoutException("startup task");
                return task.GetType().GetProperty("Result").GetValue(task, null);
            }
            throw new MissingMethodException("AsTask");
        }
    }
}
