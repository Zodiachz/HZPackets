using EasyHook;
using System;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using HZPackets.Lib;

namespace HZPackets
{
    public partial class SocketSend_Form : HypersForm
    {
        private int SendPacketCNT = 0;
        private int Send_Success_CNT = 0;
        private int Send_Fail_CNT = 0;
        private WinSockHook ws = new WinSockHook();
        private SocketOperation so = new SocketOperation();
        public string Send_Index;
        public string Send_Socket;
        public string Send_Len;
        public string Send_IPTo;
        public byte[] Send_Byte;
        public bool Send_IsEnet = false;      // true when replaying an ENet row (Socket = ENet channelID)
        public int Send_EnetFlags = 1;        // 1 = ENET_PACKET_FLAG_RELIABLE

        private RichTextBox rtbSocketSend_Data;
        private Label _lblHexStatus;
        private Label _lblAsciiPreview;
        private HypersInput txtSend_Socket;
        private HypersInput txtSend_Len;
        private HypersInput txtSend_IP;
        private HypersInput txtSend_Port;
        private HypersInput txtSend_CNT;
        private HypersInput txtSend_Int;
        private HypersToggle cbStep;
        private HypersStepper nudStepIndex;
        private HypersStepper nudStepLen;
        private Label lStepIndex;
        private Label lStepLen;
        private HypersButton bSend;
        private HypersButton bSendStop;
        private Label _lblSentVal;
        private Label _lblOkVal;
        private Label _lblFailVal;
        private ContextMenuStrip cmsSocketSend;

        public SocketSend_Form()
        {
            this.AllowResize = false;
            this.ShowMaximizeButton = false;
            this.ShowMinimizeButton = true;
            this.ShowWordmarkInChrome = true;
            this.ChromeHeight = 42;
            this.ChromeTitle = "Send Packet";
            this.KeyPreview = true;

            InitializeComponent();
            BuildModernLayout();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if ((keyData == (Keys.Control | Keys.Enter) || keyData == (Keys.Alt | Keys.S)) && this.bSend != null && this.bSend.Enabled)
            {
                bSend_Click(this, EventArgs.Empty);
                return true;
            }
            if (keyData == Keys.Escape)
            {
                this.Close();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void BuildModernLayout()
        {
            this.SuspendLayout();

            this.cmsSocketSend = new ContextMenuStrip(this.components);
            this.cmsSocketSend.Items.Add("Add to Send Queue");
            this.cmsSocketSend.ItemClicked += this.cmsSocketSend_ItemClicked;
            HypersTheme.StyleContextMenu(this.cmsSocketSend);

            // Payload Section Header + Live Validator
            Label lblPayload = new Label
            {
                Text = "Payload (Hex)",
                Font = HypersTheme.FontSection,
                ForeColor = HypersTheme.TextPrimary,
                Location = new Point(22, 54),
                AutoSize = true
            };
            this._lblHexStatus = new Label
            {
                Text = "0 bytes",
                Font = HypersTheme.FontMonoSmall,
                ForeColor = HypersTheme.TextMuted,
                Location = new Point(560, 56),
                Size = new Size(258, 18),
                TextAlign = ContentAlignment.MiddleRight
            };

            HypersCard hexCard = new HypersCard
            {
                FillColor = HypersTheme.BgInput,
                BorderColor = HypersTheme.Border,
                CornerRadius = 8,
                Location = new Point(22, 80),
                Size = new Size(796, 124),
                Padding = new Padding(12, 10, 10, 10)
            };
            this.rtbSocketSend_Data = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BackColor = HypersTheme.BgInput,
                ForeColor = HypersTheme.TextPrimary,
                Font = HypersTheme.FontMono,
                BorderStyle = BorderStyle.None,
                ContextMenuStrip = this.cmsSocketSend
            };
            this.rtbSocketSend_Data.TextChanged += (s, e) => UpdateLivePayloadMeta();
            HypersTheme.ApplyDarkScrollbar(this.rtbSocketSend_Data);
            hexCard.Controls.Add(this.rtbSocketSend_Data);

            // Live ASCII Preview Strip
            HypersCard asciiCard = new HypersCard
            {
                FillColor = HypersTheme.BgPanel,
                BorderColor = HypersTheme.BorderSubtle,
                CornerRadius = 7,
                Location = new Point(22, 212),
                Size = new Size(796, 32)
            };
            Label lblAsciiKey = new Label
            {
                Text = "ASCII",
                Font = HypersTheme.FontMonoTiny,
                ForeColor = HypersTheme.TextMuted,
                BackColor = HypersTheme.BgPanel,
                Location = new Point(12, 2),
                Size = new Size(44, 28),
                TextAlign = ContentAlignment.MiddleLeft
            };
            this._lblAsciiPreview = new Label
            {
                Text = "",
                Font = HypersTheme.FontMonoSmall,
                ForeColor = HypersTheme.AccentCyanSoft,
                BackColor = HypersTheme.BgPanel,
                Location = new Point(60, 2),
                Size = new Size(724, 28),
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };
            asciiCard.Controls.Add(lblAsciiKey);
            asciiCard.Controls.Add(this._lblAsciiPreview);

            // Left Card: Target Endpoint
            HypersCard targetCard = new HypersCard
            {
                Location = new Point(22, 256),
                Size = new Size(346, 134),
                CornerRadius = 8
            };
            AddField(targetCard, "Socket",    14,  14, 152, out this.txtSend_Socket);
            AddField(targetCard, "Length",    180, 14, 152, out this.txtSend_Len);
            AddField(targetCard, "Dest IP",   14,  70, 206, out this.txtSend_IP);
            AddField(targetCard, "Dest Port", 230, 70, 102, out this.txtSend_Port);

            // Middle Card: Byte Step Mutation
            HypersCard stepCard = new HypersCard
            {
                Location = new Point(380, 256),
                Size = new Size(222, 134),
                CornerRadius = 8
            };
            this.cbStep = new HypersToggle
            {
                Text = "Byte Step",
                Location = new Point(14, 12),
                Size = new Size(194, 26),
                Checked = false
            };
            this.cbStep.CheckedChanged += (s, e) => UpdateStepEnabled();

            Label lPos = new Label { Text = "Position", Font = HypersTheme.FontSmall, ForeColor = HypersTheme.TextMuted, Location = new Point(14, 52), AutoSize = true };
            this.nudStepIndex = new HypersStepper { Location = new Point(78, 46), Size = new Size(92, 28), Minimum = 1, Value = 1, Enabled = false };
            this.nudStepIndex.ValueChanged += (s, e) => ShowStepValue();
            this.lStepIndex = new Label { Text = "--", Font = HypersTheme.FontMonoBold, ForeColor = HypersTheme.AccentCyan, Location = new Point(178, 52), AutoSize = true };

            Label lInc = new Label { Text = "Increment", Font = HypersTheme.FontSmall, ForeColor = HypersTheme.TextMuted, Location = new Point(14, 92), AutoSize = true };
            this.nudStepLen = new HypersStepper { Location = new Point(78, 86), Size = new Size(92, 28), Minimum = 1, Value = 1, Enabled = false };
            this.nudStepLen.ValueChanged += (s, e) => ShowStepValue();
            this.lStepLen = new Label { Text = "--", Font = HypersTheme.FontMonoBold, ForeColor = HypersTheme.AccentLime, Location = new Point(178, 92), AutoSize = true };

            stepCard.Controls.AddRange(new Control[] { this.cbStep, lPos, this.nudStepIndex, this.lStepIndex, lInc, this.nudStepLen, this.lStepLen });

            // Right Card: Repeat & Execute
            HypersCard runCard = new HypersCard
            {
                Location = new Point(614, 256),
                Size = new Size(204, 134),
                CornerRadius = 8
            };
            AddField(runCard, "Count",      14,  14, 82, out this.txtSend_CNT);
            AddField(runCard, "Delay (ms)", 106, 14, 84, out this.txtSend_Int);
            this.txtSend_CNT.Text = "1";
            this.txtSend_Int.Text = "1000";

            this.bSend = new HypersButton
            {
                Text = "Send",
                Kind = HypersButtonKind.Primary,
                Glyph = HypersGlyph.Play,
                Location = new Point(14, 80),
                Size = new Size(98, 36)
            };
            this.bSend.Click += this.bSend_Click;

            this.bSendStop = new HypersButton
            {
                Text = "Stop",
                Kind = HypersButtonKind.Danger,
                Glyph = HypersGlyph.Stop,
                Location = new Point(118, 80),
                Size = new Size(72, 36),
                Enabled = false
            };
            this.bSendStop.Click += this.bSendStop_Click;
            runCard.Controls.AddRange(new Control[] { this.bSend, this.bSendStop });

            // Bottom Stats Bar
            Panel footer = new Panel
            {
                Location = new Point(22, 404),
                Size = new Size(796, 36),
                BackColor = HypersTheme.BgWindow
            };
            this._lblSentVal = AddFooterStat(footer, "Sent",    "0", HypersTheme.AccentCyan, 0);
            this._lblOkVal   = AddFooterStat(footer, "Success", "0", HypersTheme.AccentLime, 108);
            this._lblFailVal = AddFooterStat(footer, "Failed",  "0", HypersTheme.AccentRed,  238);

            HypersButton btnAddQueue = new HypersButton
            {
                Text = "Add to Queue",
                Kind = HypersButtonKind.Secondary,
                Glyph = HypersGlyph.Plus,
                Location = new Point(664, 2),
                Size = new Size(132, 30)
            };
            btnAddQueue.Click += (s, e) => AddCurrentToBatch();
            footer.Controls.Add(btnAddQueue);

            this.Controls.AddRange(new Control[] {
                lblPayload, this._lblHexStatus, hexCard, asciiCard, targetCard, stepCard, runCard, footer
            });
            this.ResumeLayout(true);
        }

        private void UpdateStepEnabled()
        {
            bool on = this.cbStep.Checked;
            this.nudStepIndex.Enabled = on;
            this.nudStepLen.Enabled = on;
            this.lStepIndex.ForeColor = on ? HypersTheme.AccentCyan : HypersTheme.TextDim;
            this.lStepLen.ForeColor = on ? HypersTheme.AccentLime : HypersTheme.TextDim;
        }

        private void UpdateLivePayloadMeta()
        {
            string raw = (this.rtbSocketSend_Data.Text ?? "").Trim();
            if (string.IsNullOrEmpty(raw))
            {
                this._lblHexStatus.Text = "0 bytes";
                this._lblHexStatus.ForeColor = HypersTheme.TextMuted;
                this._lblAsciiPreview.Text = "";
                return;
            }
            try
            {
                string compact = raw.Replace(" ", "").Replace("\r", "").Replace("\n", "").Replace("\t", "");
                if (compact.Length % 2 != 0)
                {
                    this._lblHexStatus.Text = "Odd hex nibble";
                    this._lblHexStatus.ForeColor = HypersTheme.AccentAmber;
                    return;
                }
                byte[] bytes = this.so.Hex_To_Byte(raw);
                this._lblHexStatus.Text = $"{bytes.Length} bytes   Valid";
                this._lblHexStatus.ForeColor = HypersTheme.AccentLime;
                this.txtSend_Len.Text = bytes.Length.ToString();

                int cap = Math.Min(bytes.Length, 128);
                StringBuilder sb = new StringBuilder(cap);
                for (int i = 0; i < cap; i++)
                {
                    byte b = bytes[i];
                    sb.Append((b >= 32 && b <= 126) ? (char)b : '.');
                }
                if (bytes.Length > cap) sb.Append(" ...");
                this._lblAsciiPreview.Text = sb.ToString();
                ShowStepValue();
            }
            catch
            {
                this._lblHexStatus.Text = "Invalid hex";
                this._lblHexStatus.ForeColor = HypersTheme.AccentRed;
            }
        }

        private void AddField(Control parent, string label, int x, int y, int width, out HypersInput input)
        {
            Label l = new Label
            {
                Text = label,
                Font = HypersTheme.FontSmall,
                ForeColor = HypersTheme.TextMuted,
                Location = new Point(x, y),
                AutoSize = true
            };
            input = new HypersInput
            {
                Location = new Point(x, y + 18),
                Size = new Size(width, 32)
            };
            parent.Controls.Add(l);
            parent.Controls.Add(input);
        }

        private Label AddFooterStat(Control parent, string name, string init, Color col, int x)
        {
            Label l = new Label { Text = name, Font = HypersTheme.FontSmall, ForeColor = HypersTheme.TextMuted, Location = new Point(x, 9), AutoSize = true };
            parent.Controls.Add(l);
            Label v = new Label { Text = init, Font = HypersTheme.FontMonoBold, ForeColor = col, Location = new Point(x + TextRenderer.MeasureText(name, HypersTheme.FontSmall).Width + 4, 8), AutoSize = true };
            parent.Controls.Add(v);
            return v;
        }

        private void SocketSend_Form_Load(object sender, EventArgs e)
        {
            string processName = Process.GetCurrentProcess().ProcessName;
            int currentProcessId = RemoteHooking.GetCurrentProcessId();
            this.ChromeTitle = this.Send_IsEnet
                ? $"Send Packet #{this.Send_Index}  ·  ENet ch{this.Send_Socket}"
                : $"Send Packet #{this.Send_Index}";
            this.ChromeSubtitle = $"{processName}.exe   PID {currentProcessId}";
            this.Text = $"HYPERS — Send Packet #{this.Send_Index}";
            this.bSend.Enabled = true;
            this.bSendStop.Enabled = false;
            this.InitSendSocketInfo();
            this.UpdateStepEnabled();
            this.UpdateLivePayloadMeta();
            this.Invalidate();
        }

        private void tSend_Tick(object sender, EventArgs e)
        {
            this._lblSentVal.Text = this.SendPacketCNT.ToString();
            this._lblOkVal.Text = this.Send_Success_CNT.ToString();
            this._lblFailVal.Text = this.Send_Fail_CNT.ToString();
        }

        private void bSend_Click(object sender, EventArgs e)
        {
            if (this.cbStep.Checked)
            {
                string sIndex = this.lStepIndex.Text.Trim();
                string sLen = this.lStepLen.Text.Trim();
                if (string.IsNullOrEmpty(sIndex) || string.IsNullOrEmpty(sLen) || sIndex == "--")
                {
                    MessageBox.Show("Please configure a valid step position!");
                    return;
                }
            }
            this.bSend.Enabled = false;
            this.bSendStop.Enabled = true;
            this.SendPacketCNT = 0;
            this.Send_Success_CNT = 0;
            this.Send_Fail_CNT = 0;
            if (!this.bgwSendPacket.IsBusy) this.bgwSendPacket.RunWorkerAsync();
        }

        private void bSendStop_Click(object sender, EventArgs e)
        {
            this.bgwSendPacket.CancelAsync();
            this.bSend.Enabled = true;
            this.bSendStop.Enabled = false;
        }

        private void cmsSocketSend_ItemClicked(object sender, ToolStripItemClickedEventArgs e)
        {
            if (e.ClickedItem.Text.Contains("Queue") || e.ClickedItem.Text.Contains("List")) AddCurrentToBatch();
        }

        private void AddCurrentToBatch()
        {
            try
            {
                string socket = this.txtSend_Socket.Text.Trim();
                string data = this.rtbSocketSend_Data.Text.Trim();
                byte[] buffer = this.so.Hex_To_Byte(data);
                string ip = this.txtSend_IP.Text.Trim();
                string port = this.txtSend_Port.Text.Trim();
                string dest = (!string.IsNullOrEmpty(ip) && !string.IsNullOrEmpty(port)) ? (ip + ":" + port) : (this.Send_IPTo ?? string.Empty);
                DataRow row = SocketSend.dtSocketBatchSend.NewRow();
                int idxVal; int.TryParse(this.Send_Index, out idxVal);
                row[0] = idxVal;
                row[1] = int.Parse(socket);
                row[2] = dest;
                row[3] = buffer.Length;
                row[4] = data;
                row[5] = buffer;
                if (SocketSend.dtSocketBatchSend.Columns.Contains("Type"))
                    row[6] = this.Send_IsEnet ? "ENet" : "";
                SocketSend.dtSocketBatchSend.Rows.Add(row);
                if (!SocketSend.bHasBatchSendForm) new SocketBatchSend_Form().Show();
            }
            catch { }
        }

        private void bgwSendPacket_DoWork(object sender, DoWorkEventArgs e)
        {
            this.SendPacket();
            if (!this.IsDisposed && this.IsHandleCreated)
            {
                this.Invoke((MethodInvoker)delegate
                {
                    this.bSend.Enabled = true;
                    this.bSendStop.Enabled = false;
                });
            }
        }

        private void InitSendSocketInfo()
        {
            try
            {
                this.txtSend_Socket.Text = this.Send_Socket ?? "";
                this.txtSend_Len.Text = this.Send_Len ?? "";
                if (!string.IsNullOrEmpty(this.Send_IPTo))
                {
                    int colonIdx = this.Send_IPTo.LastIndexOf(':');
                    if (colonIdx > 0 && colonIdx + 1 < this.Send_IPTo.Length)
                    {
                        this.txtSend_IP.Text = this.Send_IPTo.Substring(0, colonIdx);
                        this.txtSend_Port.Text = this.Send_IPTo.Substring(colonIdx + 1);
                    }
                }
                if (this.Send_Byte != null)
                {
                    this.rtbSocketSend_Data.Text = this.so.Byte_To_Hex(this.Send_Byte);
                }
            }
            catch { }
        }

        public void SendPacket()
        {
            int number = 1, times = 1000, socket = 0, stepIndex = 0, stepLen = 1;
            string data = string.Empty, destIpPort = string.Empty;
            bool useStep = false;
            bool isEnet = this.Send_IsEnet;

            this.Invoke((MethodInvoker)delegate
            {
                number = int.Parse(this.txtSend_CNT.Text.Trim());
                times = int.Parse(this.txtSend_Int.Text.Trim());
                data = this.rtbSocketSend_Data.Text;
                socket = int.Parse(this.txtSend_Socket.Text.Trim());
                useStep = this.cbStep.Checked;
                stepIndex = this.nudStepIndex.Value - 1;
                stepLen = this.nudStepLen.Value;
                string ip = this.txtSend_IP.Text.Trim();
                string port = this.txtSend_Port.Text.Trim();
                destIpPort = (!string.IsNullOrEmpty(ip) && !string.IsNullOrEmpty(port)) ? (ip + ":" + port) : string.Empty;
            });

            for (int i = 0; i < number; i++)
            {
                if (this.bgwSendPacket.CancellationPending) break;
                IntPtr buffer = IntPtr.Zero;
                try
                {
                    if (useStep)
                    {
                        data = this.so.ReplaceValueByIndexAndLen_HEX(data, stepIndex, stepLen);
                        if (string.IsNullOrEmpty(data)) { this.Send_Fail_CNT++; break; }
                    }
                    byte[] source = this.so.Hex_To_Byte(data);
                    if ((isEnet || socket > 0) && source.Length != 0)
                    {
                        buffer = Marshal.AllocHGlobal(source.Length);
                        Marshal.Copy(source, 0, buffer, source.Length);
                        bool ok = isEnet
                            ? this.ws.SendEnetPacket(socket, buffer, source.Length, this.Send_EnetFlags)
                            : this.ws.SendPacket(socket, buffer, source.Length, destIpPort);
                        if (ok) this.Send_Success_CNT++;
                        else this.Send_Fail_CNT++;

                        int cnt = number - (i + 1);
                        if (cnt > 0 && !this.IsDisposed && this.IsHandleCreated)
                        {
                            this.Invoke((MethodInvoker)delegate { this.txtSend_CNT.Text = cnt.ToString(); });
                        }
                        Thread.Sleep(times);
                    }
                }
                catch { this.Send_Fail_CNT++; }
                finally { if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer); }
                this.SendPacketCNT++;
            }
        }

        private void ShowStepValue()
        {
            int iIndex = this.nudStepIndex.Value - 1;
            int iLen = this.nudStepLen.Value;
            string sHex = this.rtbSocketSend_Data.Text.Trim();
            string sIndex = this.so.GetValueByIndex_HEX(sHex, iIndex);
            string sLen = this.so.GetValueByLen_HEX(sIndex, iLen);
            this.lStepIndex.Text = string.IsNullOrEmpty(sIndex) ? "--" : sIndex;
            this.lStepLen.Text = string.IsNullOrEmpty(sLen) ? "--" : sLen;
        }
    }
}
