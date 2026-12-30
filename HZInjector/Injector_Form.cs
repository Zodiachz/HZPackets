using EasyHook;
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Windows.Forms;

namespace HZInjector
{
    public partial class Injector_Form : HypersForm
    {
        private string Version = "";
        private string ProcessName = "";
        private string ProcessPath = "";
        private int ProcessID = -1;
        private ComputerInfo ci = new ComputerInfo();

        private HypersInput tbProcessID;
        private HypersButton bSelectProcess;
        private HypersButton bInject;
        private RichTextBox rtbLog;

        public Injector_Form()
        {
            this.ChromeHeight = 44;
            this.ChromeTitle = "HZPackets Injector";
            this.ChromeRightNote = "x64 / x86 Auto";
            this.ShowMinimizeButton = true;
            this.KeyPreview = true;

            InitializeComponent();
            BuildModernLayout();

            this.Version = Assembly.GetExecutingAssembly().GetName().Version.ToString();
            this.ShowLog($"[HZ] Ready (kernel {this.Version})", HypersTheme.AccentCyan);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.O))
            {
                bSelectProcess_Click(this, EventArgs.Empty);
                return true;
            }
            if (keyData == (Keys.Control | Keys.Enter))
            {
                bInject_Click(this, EventArgs.Empty);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private static bool IsAdministrator()
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                    return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }

        private void BuildModernLayout()
        {
            this.SuspendLayout();

            Label lblSection = new Label
            {
                Text = "Target Process",
                Font = HypersTheme.FontSection,
                ForeColor = HypersTheme.TextPrimary,
                Location = new Point(24, 60),
                AutoSize = true
            };

            HypersCard targetCard = new HypersCard
            {
                Location = new Point(24, 86),
                Size = new Size(572, 64),
                CornerRadius = 8
            };

            this.tbProcessID = new HypersInput
            {
                Placeholder = "Select a running process or executable...",
                ShowClearButton = true,
                Location = new Point(12, 14),
                Size = new Size(346, 36)
            };
            this.tbProcessID.InputTextChanged += (s, e) =>
            {
                if (string.IsNullOrEmpty(this.tbProcessID.Text))
                {
                    Program.PID = -1;
                    Program.PNAME = "";
                    Program.PATH = "";
                }
            };

            this.bSelectProcess = new HypersButton
            {
                Text = "Browse",
                Kind = HypersButtonKind.Secondary,
                Glyph = HypersGlyph.Folder,
                Location = new Point(366, 14),
                Size = new Size(96, 36)
            };
            this.bSelectProcess.Click += this.bSelectProcess_Click;

            this.bInject = new HypersButton
            {
                Text = "Inject",
                Kind = HypersButtonKind.Primary,
                Glyph = HypersGlyph.Play,
                Location = new Point(470, 14),
                Size = new Size(90, 36)
            };
            this.bInject.Click += this.bInject_Click;
            targetCard.Controls.AddRange(new Control[] { this.tbProcessID, this.bSelectProcess, this.bInject });

            Label lblActivity = new Label
            {
                Text = "Activity",
                Font = HypersTheme.FontSection,
                ForeColor = HypersTheme.TextPrimary,
                Location = new Point(24, 166),
                AutoSize = true
            };

            HypersCard logCard = new HypersCard
            {
                FillColor = Color.FromArgb(12, 12, 12),
                BorderColor = HypersTheme.Border,
                CornerRadius = 8,
                Location = new Point(24, 192),
                Size = new Size(572, 134),
                Padding = new Padding(14, 10, 10, 10)
            };
            this.rtbLog = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(12, 12, 12),
                ForeColor = HypersTheme.TextSecondary,
                Font = HypersTheme.FontMonoSmall,
                BorderStyle = BorderStyle.None,
                ReadOnly = true
            };
            HypersTheme.ApplyDarkScrollbar(this.rtbLog);
            logCard.Controls.Add(this.rtbLog);

            // Docked bottom environment status strip
            bool isAdmin = IsAdministrator();
            string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? "";
            bool hasDll = File.Exists(Path.Combine(dir, "HZPackets.dll"));

            Panel statusBar = new Panel
            {
                Location = new Point(1, this.ClientSize.Height - 29),
                Size = new Size(this.ClientSize.Width - 2, 28),
                BackColor = Color.FromArgb(15, 15, 15)
            };
            statusBar.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.None;
                using (Pen p = new Pen(HypersTheme.BorderSubtle, 1f))
                    e.Graphics.DrawLine(p, 0, 0, statusBar.Width, 0);
                using (Pen d = new Pen(HypersTheme.Border, 1f))
                    e.Graphics.DrawLine(d, 136, 7, 136, 21);
            };

            Label lblPriv = new Label
            {
                Text = isAdmin ? "Administrator" : "Standard user",
                Font = HypersTheme.FontSmallBold,
                ForeColor = isAdmin ? HypersTheme.AccentLime : HypersTheme.AccentAmber,
                Location = new Point(18, 0),
                Size = new Size(112, 28),
                TextAlign = ContentAlignment.MiddleLeft
            };
            Label lblDll = new Label
            {
                Text = hasDll ? "HZPackets.dll ready" : "HZPackets.dll missing",
                Font = HypersTheme.FontMonoSmall,
                ForeColor = hasDll ? HypersTheme.TextSecondary : HypersTheme.AccentRed,
                Location = new Point(148, 0),
                Size = new Size(210, 28),
                TextAlign = ContentAlignment.MiddleLeft
            };
            Label lblEngine = new Label
            {
                Text = "Native WS2 + ENet",
                Font = HypersTheme.FontMonoSmall,
                ForeColor = HypersTheme.TextDim,
                Dock = DockStyle.Right,
                Width = 170,
                Padding = new Padding(0, 0, 16, 0),
                TextAlign = ContentAlignment.MiddleRight
            };
            statusBar.Controls.AddRange(new Control[] { lblPriv, lblDll, lblEngine });

            this.Controls.AddRange(new Control[] { lblSection, targetCard, lblActivity, logCard, statusBar });
            this.ResumeLayout(true);
        }

        private void bSelectProcess_Click(object sender, EventArgs e)
        {
            new ProcessList_Form().ShowDialog();
            if ((Program.PID != -1) && (Program.PNAME != string.Empty))
            {
                this.tbProcessID.Text = Program.PNAME + " [" + Program.PID.ToString() + "]";
            }
            else if ((Program.PID == -1) && !string.IsNullOrEmpty(Program.PNAME) && !string.IsNullOrEmpty(Program.PATH))
            {
                this.tbProcessID.Text = Program.PNAME;
            }
        }

        private void bInject_Click(object sender, EventArgs e)
        {
            this.rtbLog.Clear();
            this.ProcessID = Program.PID;
            this.ProcessPath = Program.PATH;
            this.ProcessName = Program.PNAME;
            string library = "HZPackets.dll";
            try
            {
                if (string.IsNullOrEmpty(this.ProcessPath) && string.IsNullOrEmpty(this.ProcessName))
                {
                    MessageBox.Show("Please select a target process first!");
                }
                else
                {
                    this.ShowLog($"[HZ] Injecting module into {this.ProcessName}...", HypersTheme.AccentCyan);
                    string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                    string libPath = Path.Combine(dir, library);
                    object[] inPassThruArgs = new object[] { "" };
                    if (this.ProcessID > -1)
                    {
                        RemoteHooking.Inject(this.ProcessID, libPath, libPath, inPassThruArgs);
                    }
                    else
                    {
                        RemoteHooking.CreateAndInject(this.ProcessPath, string.Empty, 0, libPath, libPath, out this.ProcessID, inPassThruArgs);
                    }
                    int bits = this.IsWin64Process(this.ProcessID) ? 64 : 32;
                    this.ShowLog($"[HZ] Target architecture: {bits}-bit", HypersTheme.TextSecondary);
                    this.ShowLog($"+ [done] Injected into {this.ProcessName} [{this.ProcessID}]", HypersTheme.AccentLime);
                }
            }
            catch (Exception ex)
            {
                this.ShowLog("Error: " + ex.Message, HypersTheme.AccentRed);
            }
        }

        private bool IsWin64Process(int ProcessID)
        {
            bool retVal = false;
            Process process = Process.GetProcessById(ProcessID);
            if (process != null)
            {
                if ((Environment.OSVersion.Version.Major == 5 && Environment.OSVersion.Version.Minor >= 1) ||
                    Environment.OSVersion.Version.Major > 5)
                {
                    IsWow64Process(process.Handle, out retVal);
                    return !retVal;
                }
            }
            return retVal;
        }

        [return: MarshalAs(UnmanagedType.Bool)]
        [DllImport("kernel32.dll", SetLastError = true)]
        internal static extern bool IsWow64Process([In] IntPtr process, [Out] out bool wow64Process);

        private void ShowLog(string showInfo, Color? color = null)
        {
            string ts = DateTime.Now.ToString("HH:mm:ss");
            int tsStart = this.rtbLog.TextLength;
            string tsPrefix = $"[{ts}] ";
            this.rtbLog.AppendText(tsPrefix);
            this.rtbLog.Select(tsStart, tsPrefix.Length);
            this.rtbLog.SelectionColor = HypersTheme.TextDim;

            int start = this.rtbLog.TextLength;
            this.rtbLog.AppendText(showInfo + "\n");
            this.rtbLog.Select(start, showInfo.Length);
            this.rtbLog.SelectionColor = color ?? HypersTheme.TextSecondary;
            this.rtbLog.SelectionLength = 0;

            try
            {
                string logPath = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "hz_packets.log");
                File.AppendAllText(logPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [INJECTOR] {showInfo}{Environment.NewLine}", Encoding.UTF8);
            }
            catch { }
        }
    }
}
