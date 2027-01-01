using EasyHook;
using System;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using HZPackets.Lib;

namespace HZPackets
{
    public partial class SocketBatchSend_Form : HypersForm
    {
        private WinSockHook ws = new WinSockHook();
        private SocketOperation so = new SocketOperation();
        private int SendBatchCNT = 0;
        private int Send_Success_CNT = 0;
        private int Send_Fail_CNT = 0;
        private int _hoverRow = -1;

        private DataGridView dgBatchSend;
        private HypersEmptyState _emptyState;
        private Label _lblRowCount;
        private ContextMenuStrip cmsBatchSend;
        private HypersToggle cbUseSocket;
        private HypersInput txtUseSocket;
        private HypersInput txtSend_CNT;
        private HypersInput txtSend_Int;
        private HypersButton bSend;
        private HypersButton bSendStop;
        private Label _lblLoopsVal;
        private Label _lblOkVal;
        private Label _lblFailVal;

        public SocketBatchSend_Form()
        {
            this.AllowResize = true;
            this.ShowMaximizeButton = true;
            this.ShowMinimizeButton = true;
            this.ShowWordmarkInChrome = true;
            this.ChromeHeight = 42;
            this.ChromeTitle = "Send List";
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
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void BuildModernLayout()
        {
            this.SuspendLayout();

            Panel body = new Panel
            {
                Location = new Point(1, this.ChromeHeight),
                Size = new Size(this.ClientSize.Width - 2, this.ClientSize.Height - this.ChromeHeight - 1),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = HypersTheme.BgWindow,
                Padding = new Padding(22, 16, 22, 14)
            };

            // Top file toolbar
            Panel topBar = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = HypersTheme.BgWindow };
            HypersButton bSave = new HypersButton { Text = "Save List", Kind = HypersButtonKind.Secondary, Glyph = HypersGlyph.Save, Location = new Point(0, 2), Size = new Size(106, 34) };
            bSave.Click += this.bSaveSocket_Click;
            HypersButton bLoad = new HypersButton { Text = "Load List", Kind = HypersButtonKind.Secondary, Glyph = HypersGlyph.Folder, Location = new Point(114, 2), Size = new Size(106, 34) };
            bLoad.Click += this.bLoadSocket_Click;
            HypersButton bClear = new HypersButton { Text = "Clear", Kind = HypersButtonKind.Ghost, Glyph = HypersGlyph.Clear, Location = new Point(228, 2), Size = new Size(78, 34) };
            bClear.Click += (s, e) => { SocketSend.dtSocketBatchSend.Rows.Clear(); UpdateEmptyState(); };

            this._lblRowCount = new Label
            {
                Text = "0 packets",
                Font = HypersTheme.FontMonoSmall,
                ForeColor = HypersTheme.TextMuted,
                Dock = DockStyle.Right,
                Width = 140,
                TextAlign = ContentAlignment.MiddleRight
            };
            topBar.Controls.AddRange(new Control[] { bSave, bLoad, bClear, this._lblRowCount });

            // Bottom control card
            Panel bottomArea = new Panel { Dock = DockStyle.Bottom, Height = 98, BackColor = HypersTheme.BgWindow, Padding = new Padding(0, 12, 0, 0) };
            HypersCard ctrlCard = new HypersCard { Dock = DockStyle.Top, Height = 56, CornerRadius = 8 };

            this.cbUseSocket = new HypersToggle { Text = "Override Socket", SwitchOnRight = false, Location = new Point(14, 14), Size = new Size(146, 28) };
            this.txtUseSocket = new HypersInput { Location = new Point(164, 12), Size = new Size(84, 32), Placeholder = "Socket" };
            Label lLoop = new Label { Text = "Loops", Font = HypersTheme.FontSmall, ForeColor = HypersTheme.TextMuted, Location = new Point(262, 20), AutoSize = true };
            this.txtSend_CNT = new HypersInput { Text = "1", Location = new Point(304, 12), Size = new Size(64, 32) };
            Label lInt = new Label { Text = "Interval (ms)", Font = HypersTheme.FontSmall, ForeColor = HypersTheme.TextMuted, Location = new Point(382, 20), AutoSize = true };
            this.txtSend_Int = new HypersInput { Text = "1000", Location = new Point(460, 12), Size = new Size(76, 32) };

            this.bSend = new HypersButton
            {
                Text = "Send",
                Kind = HypersButtonKind.Primary,
                Glyph = HypersGlyph.Play,
                Size = new Size(96, 34),
                Top = 11,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            this.bSend.Click += this.bSend_Click;

            this.bSendStop = new HypersButton
            {
                Text = "Stop",
                Kind = HypersButtonKind.Danger,
                Glyph = HypersGlyph.Stop,
                Size = new Size(78, 34),
                Top = 11,
                Enabled = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            this.bSendStop.Click += this.bSendStop_Click;

            ctrlCard.Resize += (s, e) =>
            {
                this.bSendStop.Left = ctrlCard.Width - this.bSendStop.Width - 12;
                this.bSend.Left = this.bSendStop.Left - this.bSend.Width - 8;
            };
            ctrlCard.Controls.AddRange(new Control[] { this.cbUseSocket, this.txtUseSocket, lLoop, this.txtSend_CNT, lInt, this.txtSend_Int, this.bSend, this.bSendStop });

            Panel footer = new Panel { Dock = DockStyle.Bottom, Height = 26, BackColor = HypersTheme.BgWindow };
            this._lblLoopsVal = AddFooterStat(footer, "Loops",   "0", HypersTheme.AccentCyan, 0);
            this._lblOkVal    = AddFooterStat(footer, "Success", "0", HypersTheme.AccentLime, 110);
            this._lblFailVal  = AddFooterStat(footer, "Failed",  "0", HypersTheme.AccentRed,  230);

            bottomArea.Controls.Add(ctrlCard);
            bottomArea.Controls.Add(footer);

            // Grid Card
            HypersCard gridCard = new HypersCard { Dock = DockStyle.Fill, FillColor = HypersTheme.BgInput, BorderColor = HypersTheme.Border, CornerRadius = 8, Padding = new Padding(1) };

            this.cmsBatchSend = new ContextMenuStrip(this.components);
            this.cmsBatchSend.Items.Add("Remove from List");
            this.cmsBatchSend.Items.Add(new ToolStripSeparator());
            this.cmsBatchSend.Items.Add("Clear Send List");
            this.cmsBatchSend.ItemClicked += this.cmsBatchSend_ItemClicked;
            HypersTheme.StyleContextMenu(this.cmsBatchSend);

            this.dgBatchSend = new DataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoGenerateColumns = false,
                ContextMenuStrip = this.cmsBatchSend
            };
            HypersTheme.StyleGrid(this.dgBatchSend);
            this.dgBatchSend.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Index",       HeaderText = "#",           Width = 54,  ReadOnly = true });
            this.dgBatchSend.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Type",        HeaderText = "TYPE",        Width = 56,  ReadOnly = true });
            this.dgBatchSend.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Socket",      HeaderText = "SOCK",        Width = 70,  ReadOnly = true });
            this.dgBatchSend.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Destination", HeaderText = "DESTINATION", Width = 170, ReadOnly = true });
            this.dgBatchSend.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Length",      HeaderText = "SIZE",        Width = 62,  ReadOnly = true });
            this.dgBatchSend.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Data",        HeaderText = "PAYLOAD",     AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, ReadOnly = true });
            this.dgBatchSend.CellFormatting += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.RowIndex == _hoverRow && !this.dgBatchSend.Rows[e.RowIndex].Selected)
                    e.CellStyle.BackColor = HypersTheme.BgRowHover;
            };
            this.dgBatchSend.CellMouseEnter += (s, e) =>
            {
                int prev = _hoverRow; _hoverRow = e.RowIndex;
                if (prev >= 0 && prev < dgBatchSend.Rows.Count) dgBatchSend.InvalidateRow(prev);
                if (_hoverRow >= 0 && _hoverRow < dgBatchSend.Rows.Count) dgBatchSend.InvalidateRow(_hoverRow);
            };
            this.dgBatchSend.MouseLeave += (s, e) =>
            {
                int prev = _hoverRow; _hoverRow = -1;
                if (prev >= 0 && prev < dgBatchSend.Rows.Count) dgBatchSend.InvalidateRow(prev);
            };

            this._emptyState = new HypersEmptyState
            {
                Title = "Send list is empty",
                Subtitle = "Load a saved packet file or add packets from Live Capture.",
                ShowPulseGlyph = false,
                BackColor = HypersTheme.BgInput,
                Visible = true
            };

            gridCard.Controls.Add(this.dgBatchSend);
            gridCard.Controls.Add(this._emptyState);
            this._emptyState.BringToFront();
            gridCard.Resize += (s, e) =>
            {
                this._emptyState.Bounds = new Rectangle(1, 35, Math.Max(10, gridCard.Width - 2), Math.Max(10, gridCard.Height - 36));
            };

            body.Controls.Add(gridCard);
            body.Controls.Add(bottomArea);
            body.Controls.Add(topBar);
            this.Controls.Add(body);
            this.ResumeLayout(true);
        }

        private void UpdateEmptyState()
        {
            int count = SocketSend.dtSocketBatchSend.Rows.Count;
            if (this._lblRowCount != null)
                this._lblRowCount.Text = count == 1 ? "1 packet" : $"{count} packets";
            if (this._emptyState != null)
                this._emptyState.Visible = (count == 0);
        }

        private Label AddFooterStat(Control parent, string name, string init, Color col, int x)
        {
            Label l = new Label { Text = name, Font = HypersTheme.FontSmall, ForeColor = HypersTheme.TextMuted, Location = new Point(x, 6), AutoSize = true };
            parent.Controls.Add(l);
            Label v = new Label { Text = init, Font = HypersTheme.FontMonoBold, ForeColor = col, Location = new Point(x + TextRenderer.MeasureText(name, HypersTheme.FontSmall).Width + 4, 5), AutoSize = true };
            parent.Controls.Add(v);
            return v;
        }

        private void SocketBatchSend_Form_Load(object sender, EventArgs e)
        {
            string processName = Process.GetCurrentProcess().ProcessName;
            int currentProcessId = RemoteHooking.GetCurrentProcessId();
            this.ChromeTitle = "Send List";
            this.ChromeSubtitle = $"{processName}.exe   PID {currentProcessId}";
            this.Text = "HYPERS — Send List";
            SocketSend.bHasBatchSendForm = true;
            this.bSend.Enabled = true;
            this.bSendStop.Enabled = false;
            if (SocketSend.iUseSocket > 0) this.txtUseSocket.Text = SocketSend.iUseSocket.ToString();
            this.dgBatchSend.DataSource = SocketSend.dtSocketBatchSend;
            UpdateEmptyState();
            this.Invalidate();
        }

        private void SocketBatchSend_Form_FormClosed(object sender, FormClosedEventArgs e)
        {
            SocketSend.bHasBatchSendForm = false;
        }

        private void bLoadSocket_Click(object sender, EventArgs e)
        {
            int success = 0, fail = 0;
            try
            {
                if (this.ofdLoadSocket.ShowDialog() != DialogResult.OK) return;
                string fileName = this.ofdLoadSocket.FileName;
                if (!string.IsNullOrEmpty(fileName))
                {
                    string[] send_list = File.ReadAllLines(fileName, Encoding.Default);
                    SocketSend.dtSocketBatchSend.Rows.Clear();
                    foreach (string packet in send_list)
                    {
                        try
                        {
                            string[] send_data = packet.Split('|');
                            byte[] buffer = this.so.Hex_To_Byte(send_data[4]);
                            DataRow row = SocketSend.dtSocketBatchSend.NewRow();
                            row[0] = int.Parse(send_data[0]);
                            row[1] = int.Parse(send_data[1]);
                            row[2] = send_data[2];
                            row[3] = int.Parse(send_data[3]);
                            row[4] = send_data[4];
                            row[5] = buffer;
                            SocketSend.dtSocketBatchSend.Rows.Add(row);
                            success++;
                        }
                        catch { fail++; }
                    }
                    UpdateEmptyState();
                }
                MessageBox.Show($"Load complete: {success} succeeded, {fail} failed.", "Info", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Load failed: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void bSaveSocket_Click(object sender, EventArgs e)
        {
            int success = 0, fail = 0;
            if ((this.dgBatchSend.Rows.Count > 0) && (this.sfdSaveSocket.ShowDialog() == DialogResult.OK))
            {
                try
                {
                    using (StreamWriter writer = new StreamWriter(this.sfdSaveSocket.FileName, false, Encoding.UTF8))
                    {
                        for (int i = 0; i < this.dgBatchSend.Rows.Count; i++)
                        {
                            try
                            {
                                byte[] data = (byte[])SocketSend.dtSocketBatchSend.Rows[i]["Bytes"];
                                string index = (i + 1).ToString();
                                string socket = this.dgBatchSend.Rows[i].Cells[1].Value.ToString().Trim();
                                string to = this.dgBatchSend.Rows[i].Cells[2].Value.ToString().Trim();
                                string length = this.dgBatchSend.Rows[i].Cells[3].Value.ToString().Trim();
                                string buffer = this.so.Byte_To_Hex(data);
                                writer.WriteLine($"{index}|{socket}|{to}|{length}|{buffer}");
                                success++;
                            }
                            catch { fail++; }
                        }
                    }
                    MessageBox.Show($"Save complete: {success} succeeded, {fail} failed.", "Info", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Save failed: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void bSend_Click(object sender, EventArgs e)
        {
            if (this.cbUseSocket.Checked)
            {
                int val;
                if (!int.TryParse(this.txtUseSocket.Text.Trim(), out val) || val <= 0)
                {
                    MessageBox.Show("Please enter a valid socket!");
                    return;
                }
            }
            this.bSend.Enabled = false;
            this.bSendStop.Enabled = true;
            this.cbUseSocket.Enabled = false;
            this.txtUseSocket.Enabled = false;
            this.SendBatchCNT = 0;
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

        private void cmsBatchSend_ItemClicked(object sender, ToolStripItemClickedEventArgs e)
        {
            string text = e.ClickedItem.Text;
            if (text == "Remove from List" && this.dgBatchSend.SelectedRows.Count == 1)
            {
                SocketSend.dtSocketBatchSend.Rows[this.dgBatchSend.SelectedRows[0].Index].Delete();
                UpdateEmptyState();
            }
            else if (text == "Clear Send List")
            {
                SocketSend.dtSocketBatchSend.Rows.Clear();
                UpdateEmptyState();
            }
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
                    this.cbUseSocket.Enabled = true;
                    this.txtUseSocket.Enabled = true;
                });
            }
        }

        private void tSend_Tick(object sender, EventArgs e)
        {
            this._lblLoopsVal.Text = this.SendBatchCNT.ToString();
            this._lblOkVal.Text = this.Send_Success_CNT.ToString();
            this._lblFailVal.Text = this.Send_Fail_CNT.ToString();
            UpdateEmptyState();
        }

        public void SendPacket()
        {
            try
            {
                int number = 1, times = 1000, customSocket = 0;
                bool useCustomSocket = false;
                this.Invoke((MethodInvoker)delegate
                {
                    number = int.Parse(this.txtSend_CNT.Text.Trim());
                    times = int.Parse(this.txtSend_Int.Text.Trim());
                    useCustomSocket = this.cbUseSocket.Checked;
                    if (useCustomSocket) customSocket = int.Parse(this.txtUseSocket.Text.Trim());
                });

                for (int i = 0; i < number; i++)
                {
                    for (int j = 0; j < SocketSend.dtSocketBatchSend.Rows.Count; j++)
                    {
                        if (this.bgwSendPacket.CancellationPending) return;
                        int socket = useCustomSocket ? customSocket : int.Parse(SocketSend.dtSocketBatchSend.Rows[j]["Socket"].ToString());
                        string destIpPort = SocketSend.dtSocketBatchSend.Rows[j]["Destination"].ToString();
                        byte[] buffer = (byte[])SocketSend.dtSocketBatchSend.Rows[j]["Bytes"];
                        string rowType = "";
                        try { rowType = Convert.ToString(SocketSend.dtSocketBatchSend.Rows[j]["Type"]) ?? ""; } catch { }
                        bool isEnet = rowType.StartsWith("ENet", StringComparison.OrdinalIgnoreCase);
                        if ((isEnet || socket > 0) && buffer != null && buffer.Length != 0)
                        {
                            IntPtr destination = Marshal.AllocHGlobal(buffer.Length);
                            try
                            {
                                Marshal.Copy(buffer, 0, destination, buffer.Length);
                                bool ok = isEnet
                                    ? this.ws.SendEnetPacket(socket, destination, buffer.Length, 1)
                                    : this.ws.SendPacket(socket, destination, buffer.Length, destIpPort);
                                if (ok) this.Send_Success_CNT++;
                                else this.Send_Fail_CNT++;
                            }
                            finally { Marshal.FreeHGlobal(destination); }
                            Thread.Sleep(times);
                        }
                    }
                    this.SendBatchCNT++;
                    int cnt = number - this.SendBatchCNT;
                    if (cnt > 0 && !this.IsDisposed && this.IsHandleCreated)
                    {
                        this.Invoke((MethodInvoker)delegate { this.txtSend_CNT.Text = cnt.ToString(); });
                    }
                }
            }
            catch { }
        }
    }
}
