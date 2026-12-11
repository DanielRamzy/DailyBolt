using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Dailybolt
{
    public partial class App : Application
    {
        // Set when the app is really quitting, so windows that normally just hide can close.
        public static bool ShuttingDown;

        Mutex instanceMutex;
        HwndSource mailbox;
        Controller controller;
        string dataDir;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            TextShade.Install();

            string selfTestOut = null;
            for (int i = 0; i < e.Args.Length; i++)
            {
                if (e.Args[i] == "--data" && i + 1 < e.Args.Length) dataDir = e.Args[++i];
                else if (e.Args[i] == "--selftest" && i + 1 < e.Args.Length) selfTestOut = e.Args[++i];
            }
            if (string.IsNullOrEmpty(dataDir))
                dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Dailybolt");
            dataDir = Path.GetFullPath(dataDir);

            DispatcherUnhandledException += OnUnhandled;

            // Start CPU-only so the dot appears without waiting for Direct3D to spin up; the
            // controller enables the GPU (for the list's 60 fps animations) once the dot is
            // showing. DAILYBOLT_RENDER=software keeps everything on the CPU, e.g. to compare.
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

            // One instance per data folder; launching it again opens the running one's dashboard.
            // (A broadcast can't do this: the dot is an owned window and owned windows don't get
            // broadcasts, so the running instance keeps a hidden, named mailbox window instead.)
            string id = Hash(dataDir.ToLowerInvariant());
            bool created;
            instanceMutex = new Mutex(true, "Dailybolt-" + id, out created);
            if (!created)
            {
                IntPtr running = Native.FindWindow(null, "Dailybolt.Mailbox." + id);
                if (running != IntPtr.Zero)
                {
                    Native.AllowSetForegroundWindow(-1); // let it come to the front
                    Native.PostMessage(running, Native.ShowMeMessage, IntPtr.Zero, IntPtr.Zero);
                }
                Shutdown();
                return;
            }

            controller = new Controller(dataDir, selfTestOut != null);
            controller.Start();
            mailbox = new HwndSource(new HwndSourceParameters("Dailybolt.Mailbox." + id) { WindowStyle = 0, Width = 0, Height = 0 });
            mailbox.AddHook(delegate(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
            {
                if ((uint)msg != Native.ShowMeMessage) return IntPtr.Zero;
                handled = true;
                controller.OpenDashboard();
                return IntPtr.Zero;
            });
            if (selfTestOut != null) new SelfTest(controller, selfTestOut, dataDir).Run();
        }

        protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
        {
            ShuttingDown = true;
            if (controller != null) controller.SaveNow();
            base.OnSessionEnding(e);
        }

        protected override void OnExit(ExitEventArgs e)
        {
            ShuttingDown = true;
            if (controller != null) controller.Shutdown();
            if (instanceMutex != null) instanceMutex.Dispose();
            base.OnExit(e);
        }

        void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            Log(e.Exception);
            e.Handled = true; // a sticky note should never vanish because of one bad frame
        }

        public static void Log(Exception ex)
        {
            try
            {
                var app = Current as App;
                if (app == null || app.dataDir == null) return;
                File.AppendAllText(Path.Combine(app.dataDir, "error.log"), DateTime.Now.ToString("s") + "  " + ex + Environment.NewLine);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        static string Hash(string s)
        {
            uint h = 2166136261;
            foreach (char c in s) { h ^= c; h *= 16777619; }
            return h.ToString("x8");
        }
    }
}
