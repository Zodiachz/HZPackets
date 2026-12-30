using EasyHook;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace HZPackets.Lib
{
    public class MainClass : IEntryPoint
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        public MainClass(RemoteHooking.IContext context, string channelName)
        {

        }

        public void Run(RemoteHooking.IContext context, string channelName)
        {
            HZLogger.InstallCrashHandlers();
            HZLogger.Info("MainClass.Run entered");
            try
            {
                if (Environment.OSVersion.Version.Major >= 6)
                {
                    SetProcessDPIAware();
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                HypersTheme.EnableDarkAppMode();
                Application.Run(new DLL_Form());
            }
            catch (Exception ex)
            {
                HZLogger.Error("MainClass.Run fatal: " + ex);
            }
            finally
            {
                HZLogger.Info("MainClass.Run exiting");
                HZLogger.UninstallCrashHandlers();
            }
        }
    }
}
