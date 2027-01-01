using EasyHook;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using HZPackets.Lib;
using static HZPackets.Lib.SocketEvent;

namespace HZPackets
{
    public partial class DLL_Form : HypersForm
    {
        private WinSockHook ws = new WinSockHook();
        private SocketOperation so = new SocketOperation();
        private BindingList<SocketInfo> lstRecPacket = new BindingList<SocketInfo>();
        private readonly List<SocketInfo> _allPackets = new List<SocketInfo>();
        private int Select_Index = -1;
        private int FilterCNT = 0;
        private int PacketIndex = 0;
        private int iShowDataLen = 40;
        private bool bDebug = true;
        private bool bWakeUp = true;
        private bool _uiReady = false;
        private bool _isCapturing = false;
        private bool _autoScroll = true;
        private int _hoverRowIndex = -1;
        private int _quickFilterTab = 0; // 0=All, 1=Send, 2=Recv, 3=UDP, 4=TCP, 5=ENet
        private string _quickSearch = string.Empty;

        // Navigation & pages
        private HypersNavRail _navRail;
        private Panel _contentHost;
        private Panel _statusBar;
        private Panel _pageStream;
        private Panel _pageFilters;
        private Panel _pageBatch;
        private Panel _pageLog;
        private Panel _pageAuto;

        // Auto Replay page
        public class AutoRpcRow
        {
            public string Name { get; set; }
            public int Length { get; set; }
            public int Count { get; set; }
            public string Last { get; set; }
            public string Payload { get; set; }
        }
        private class AutoRpcEntry
        {
            public string Name;
            public byte[] Payload;
            public int Channel;
            public DateTime LastSeen;
            public int Count;
        }
        private readonly Dictionary<string, AutoRpcEntry> _autoRpc = new Dictionary<string, AutoRpcEntry>(StringComparer.Ordinal);
        private readonly BindingList<AutoRpcRow> _autoRows = new BindingList<AutoRpcRow>();
        private DataGridView _dgAutoRpc;
        private RichTextBox _rtbAutoHex;
        private Label _lblAutoStatus;
        private Label _lblAutoInfo;
        private Label _lblAutoSel;
        private HypersToggle _cbAutoReqId;
        private HypersToggle _cbAutoQuiet;
        private HypersInput _txtAutoQuiet;
        private HypersInput _txtAutoChan;
        private HypersButton _btnAutoSend;
        private System.Windows.Forms.Timer _autoTickTimer;
        private System.Windows.Forms.Timer _autoQuietTimer;
        private uint _lastClientRpcId = 0;
        private DateTime _lastClientRpcAt = DateTime.MinValue;
        private int _autoReqOffset = 0;
        private string _autoSelectedName = string.Empty;
        private bool _autoSuppressSel = false;
        private bool _autoPendingSend = false;
        private byte[] _autoPendingPayload;
        private int _autoPendingChan = 0;
        private DateTime _autoLastGridRefresh = DateTime.MinValue;

        // Status bar labels
        private Label _lblStatusState;
        private Label _lblStatusHooks;
        private Label _lblStatusShowing;

        // Stream controls
        private HypersButton bStartHook;
        private HypersButton bStopHook;
        private HypersButton _btnClearStream;
        private HypersButton _btnAutoScroll;
        private HypersInput _inSearch;
        private HypersUnderlineTabs _quickTabs;
        private Label _lblStatTotal;
        private Label _lblStatSend;
        private Label _lblStatRecv;
        private Label _lblStatBlocked;
        private DataGridView dgSocketInfo;
        private HypersEmptyState _streamEmpty;
        private ContextMenuStrip cmsSocketInfo;

        // Right Inspector Drawer
        private Panel _inspectorPanel;
        private HypersSplitter _inspectorSplitter;
        private Label _lblInspTitle;
        private Label _lblInspSub;
        private Panel _inspDirTag;
        private string _inspDirText = "";
        private bool _inspDirIsSend = false;
        private bool _inspDirVisible = false;
        private Label _lblSocketKey;
        private Label _valTime;
        private Label _valProto;
        private Label _valSocket;
        private Label _valSource;
        private Label _valDest;
        private Label _valLen;
        private Label _lblCopiedHint;
        private System.Windows.Forms.Timer _copyHintTimer;
        private HypersButton _btnInspSend;
        private HypersButton _btnInspQueue;
        private HypersButton _btnInspCopy;
        private HypersUnderlineTabs _inspTabs;
        private HypersCard _payloadCard;
        private HypersHexView _hexView;
        private RichTextBox _rtbPayload;

        // Filter & Block controls
        private HypersCard _capCard;
        private HypersCard _fltCard;
        private HypersToggle cbDisplay_Send;
        private HypersToggle cbDisplay_SendTo;
        private HypersToggle cbDisplay_Recv;
        private HypersToggle cbDisplay_RecvFrom;
        private HypersToggle cbDisplay_EnetSend;
        private HypersToggle cbDisplay_EnetRecv;
        private HypersToggle cbInterecept_Send;
        private HypersToggle cbInterecept_SendTo;
        private HypersToggle cbInterecept_Recv;
        private HypersToggle cbInterecept_RecvFrom;
        private HypersToggle cbReset_CNT;

        private HypersToggle cbFilter_Socket;
        private HypersToggle cbFilter_IP;
        private HypersToggle cbFilter_Packet;
        private HypersToggle cbFilter_Size;
        private HypersInput txtFilter_Socket;
        private HypersInput txtFilter_IP;
        private HypersInput txtFilter_Packet;
        private HypersInput txtFilter_Size_From;
        private HypersInput txtFilter_Size_To;
        private Label _lblFilterTo;
        private Label _lblFilterApplied;

        // Batch & Log controls
        private DataGridView _dgBatchPreview;
        private HypersEmptyState _batchEmpty;
        private Label _lblBatchCount;
        private Label _lblDiagSummary;
        private RichTextBox rtbDEBUG;
        private readonly List<Tuple<string, string, Color>> _pendingLogs = new List<Tuple<string, string, Color>>();

        [field: CompilerGenerated, DebuggerBrowsable(0)]
        public event SocketPacketReceived RecSocketPacket;

        public DLL_Form()
        {
            this.AllowResize = true;
            this.ShowMaximizeButton = true;
            this.ShowMinimizeButton = true;
            this.ShowWordmarkInChrome = false;
            this.LeftRailOffset = 64;
            this.ChromeHeight = 42;
            this.ChromeTitle = "HZPackets";
            this.ChromeSubtitle = "";
            this.KeyPreview = true;

            InitializeComponent();
            BuildStudioLayout();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F5)
            {
                if (_isCapturing) bStopHook_Click(this, EventArgs.Empty);
                else bStartHook_Click(this, EventArgs.Empty);
                return true;
            }
            if (keyData == (Keys.Alt | Keys.S) && this.bStartHook != null && this.bStartHook.Enabled)
            {
                bStartHook_Click(this, EventArgs.Empty);
                return true;
            }
            if (keyData == (Keys.Alt | Keys.E) && this.bStopHook != null && this.bStopHook.Enabled)
            {
                bStopHook_Click(this, EventArgs.Empty);
                return true;
            }
            if (keyData == (Keys.Control | Keys.F))
            {
                this._navRail.SelectTab(0);
                this._inSearch?.InnerBox.Focus();
                this._inSearch?.InnerBox.SelectAll();
                return true;
            }
            if (keyData == (Keys.Control | Keys.L))
            {
                if (this._navRail.SelectedIndex == 0) ClearCapturedView();
                else if (this._navRail.SelectedIndex == 3) this.rtbDEBUG?.Clear();
                return true;
            }
            if (keyData == Keys.Escape && this._inSearch != null && this._inSearch.InnerBox.Focused && !string.IsNullOrEmpty(this._inSearch.Text))
            {
                this._inSearch.Text = "";
                return true;
            }
            if (keyData == (Keys.Control | Keys.D1)) { this._navRail.SelectTab(0); return true; }
            if (keyData == (Keys.Control | Keys.D2)) { this._navRail.SelectTab(1); return true; }
            if (keyData == (Keys.Control | Keys.D3)) { this._navRail.SelectTab(2); return true; }
            if (keyData == (Keys.Control | Keys.D4)) { this._navRail.SelectTab(3); return true; }
            if (keyData == (Keys.Control | Keys.D5)) { this._navRail.SelectTab(4); return true; }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void BuildStudioLayout()
        {
            this.SuspendLayout();

            this._copyHintTimer = new System.Windows.Forms.Timer(this.components) { Interval = 1300 };
            this._copyHintTimer.Tick += (s, e) =>
            {
                this._copyHintTimer.Stop();
                if (this._lblCopiedHint != null) this._lblCopiedHint.Visible = false;
            };

            // 1. Left HYPERS Icon Rail (64px)
            this._navRail = new HypersNavRail();
            this._navRail.SelectedIndexChanged += (s, e) => SwitchPage(this._navRail.SelectedIndex);
            this.Controls.Add(this._navRail);

            // 2. Docked Bottom Status Bar (28px, right of left rail)
            const int statusH = 28;
            this._statusBar = new Panel
            {
                Location = new Point(64, this.ClientSize.Height - statusH - 1),
                Size = new Size(this.ClientSize.Width - 64 - 1, statusH),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = HypersTheme.BgRail
            };
            this._statusBar.Paint += StatusBar_Paint;

            this._lblStatusState = new Label
            {
                Text = "Idle",
                Font = HypersTheme.FontSmallBold,
                ForeColor = HypersTheme.TextMuted,
                Location = new Point(26, 0),
                Size = new Size(76, statusH),
                TextAlign = ContentAlignment.MiddleLeft
            };
            this._lblStatusHooks = new Label
            {
                Text = "Hooks ready",
                Font = HypersTheme.FontMonoTiny,
                ForeColor = HypersTheme.TextMuted,
                Location = new Point(116, 0),
                Size = new Size(280, statusH),
                TextAlign = ContentAlignment.MiddleLeft
            };
            this._lblStatusShowing = new Label
            {
                Text = "0 packets",
                Font = HypersTheme.FontMonoTiny,
                ForeColor = HypersTheme.TextMuted,
                Location = new Point(406, 0),
                Size = new Size(200, statusH),
                TextAlign = ContentAlignment.MiddleLeft
            };
            Label lblShortcuts = new Label
            {
                Text = "F5 Start/Stop    Ctrl+F Search    Ctrl+L Clear",
                Font = HypersTheme.FontTiny,
                ForeColor = HypersTheme.TextDim,
                Dock = DockStyle.Right,
                Width = 280,
                Padding = new Padding(0, 0, 14, 0),
                TextAlign = ContentAlignment.MiddleRight
            };
            this._statusBar.Controls.AddRange(new Control[] { this._lblStatusState, this._lblStatusHooks, this._lblStatusShowing, lblShortcuts });
            this.Controls.Add(this._statusBar);

            // 3. Main Content Host
            this._contentHost = new Panel
            {
                Location = new Point(64, this.ChromeHeight),
                Size = new Size(this.ClientSize.Width - 64 - 1, this.ClientSize.Height - this.ChromeHeight - statusH - 1),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = HypersTheme.BgWindow
            };
            this.Controls.Add(this._contentHost);

            BuildStreamPage();
            BuildFiltersPage();
            BuildBatchPage();
            BuildLogPage();
            BuildAutoPage();

            this._contentHost.Controls.Add(this._pageStream);
            this._contentHost.Controls.Add(this._pageFilters);
            this._contentHost.Controls.Add(this._pageBatch);
            this._contentHost.Controls.Add(this._pageLog);
            this._contentHost.Controls.Add(this._pageAuto);

            SwitchPage(0);
            this.ResumeLayout(true);
        }

        private void StatusBar_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.None;
            using (Pen top = new Pen(HypersTheme.BorderSubtle, 1f))
                g.DrawLine(top, 0, 0, this._statusBar.Width, 0);

            // Crisp static 6x6 square state indicator (no glow halo)
            Color sqCol = _isCapturing ? HypersTheme.AccentCyan : HypersTheme.TextDim;
            using (SolidBrush sb = new SolidBrush(sqCol))
                g.FillRectangle(sb, 14, 11, 6, 6);

            using (Pen div = new Pen(HypersTheme.Border, 1f))
            {
                g.DrawLine(div, 106, 7, 106, 21);
                g.DrawLine(div, 396, 7, 396, 21);
            }
        }

        private void SwitchPage(int index)
        {
            this._pageStream.Visible = (index == 0);
            this._pageFilters.Visible = (index == 1);
            this._pageBatch.Visible = (index == 2);
            this._pageLog.Visible = (index == 3);
            this._pageAuto.Visible = (index == 4);

            if (index == 1) LayoutFiltersCards();
            if (index == 2) RefreshBatchPage();
            if (index == 4) RefreshAutoGrid(true);
        }

        // ==================== PAGE 0: LIVE CAPTURE ====================

        private void BuildStreamPage()
        {
            this._pageStream = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = HypersTheme.BgWindow
            };

            // ---- Right Resizable Inspector Drawer ----
            this._inspectorPanel = new Panel
            {
                Dock = DockStyle.Right,
                Width = 408,
                BackColor = HypersTheme.BgPanel
            };

            this._lblInspTitle = new Label
            {
                Text = "Inspector",
                Font = HypersTheme.FontHeading,
                ForeColor = HypersTheme.TextPrimary,
                Location = new Point(20, 18),
                Size = new Size(210, 26)
            };

            this._inspDirTag = new Panel
            {
                Location = new Point(240, 20),
                Size = new Size(160, 22),
                BackColor = HypersTheme.BgPanel
            };
            this._inspDirTag.Paint += InspDirTag_Paint;

            this._lblInspSub = new Label
            {
                Text = "Select a packet row to inspect payload bytes",
                Font = HypersTheme.FontSmall,
                ForeColor = HypersTheme.TextMuted,
                Location = new Point(20, 45),
                Size = new Size(380, 18)
            };

            this._btnInspSend = new HypersButton
            {
                Text = "Edit & Replay",
                Kind = HypersButtonKind.Primary,
                Glyph = HypersGlyph.Play,
                Location = new Point(20, 74),
                Size = new Size(380, 36),
                Enabled = false
            };
            this._btnInspSend.Click += (s, e) => OpenSendFormForSelected();

            this._btnInspQueue = new HypersButton
            {
                Text = "Add to Queue",
                Kind = HypersButtonKind.Secondary,
                Glyph = HypersGlyph.Plus,
                Location = new Point(20, 118),
                Size = new Size(186, 32),
                Enabled = false
            };
            this._btnInspQueue.Click += (s, e) => AddSelectedToBatch();

            this._btnInspCopy = new HypersButton
            {
                Text = "Copy Hex",
                Kind = HypersButtonKind.Secondary,
                Glyph = HypersGlyph.Copy,
                Location = new Point(214, 118),
                Size = new Size(186, 32),
                Enabled = false
            };
            this._btnInspCopy.Click += (s, e) => CopySelectedHex();

            // Structured Metadata Rows
            int metaY = 166;
            Label ignoredKey;
            this._valTime   = AddMetaRow(this._inspectorPanel, "Time",        "-", ref metaY, out ignoredKey);
            this._valProto  = AddMetaRow(this._inspectorPanel, "Protocol",    "-", ref metaY, out ignoredKey);
            this._valSocket = AddMetaRow(this._inspectorPanel, "Socket",      "-", ref metaY, out this._lblSocketKey);
            this._valSource = AddMetaRow(this._inspectorPanel, "Source",      "-", ref metaY, out ignoredKey);
            this._valDest   = AddMetaRow(this._inspectorPanel, "Destination", "-", ref metaY, out ignoredKey);
            this._valLen    = AddMetaRow(this._inspectorPanel, "Length",      "-", ref metaY, out ignoredKey);

            this._lblCopiedHint = new Label
            {
                Text = "Copied",
                Font = HypersTheme.FontSmallBold,
                ForeColor = HypersTheme.AccentCyan,
                Location = new Point(340, 146),
                Size = new Size(60, 16),
                TextAlign = ContentAlignment.MiddleRight,
                Visible = false
            };

            this._inspTabs = new HypersUnderlineTabs
            {
                Tabs = new[] { "Hex + ASCII", "HEX", "UTF-8", "DEC", "BIN" },
                Location = new Point(20, metaY + 8),
                Size = new Size(380, 32)
            };
            this._inspTabs.SelectedIndexChanged += (s, e) => ShowPacketInfo();

            this._payloadCard = new HypersCard
            {
                FillColor = HypersTheme.BgWindow,
                BorderColor = HypersTheme.Border,
                CornerRadius = 8,
                Location = new Point(20, metaY + 48),
                Size = new Size(368, 220),
                Padding = new Padding(2)
            };

            this._hexView = new HypersHexView
            {
                Dock = DockStyle.Fill,
                Visible = true
            };

            this._rtbPayload = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BackColor = HypersTheme.BgWindow,
                ForeColor = HypersTheme.TextPrimary,
                Font = HypersTheme.FontMonoSmall,
                BorderStyle = BorderStyle.None,
                ReadOnly = true,
                WordWrap = true,
                Visible = false
            };
            HypersTheme.ApplyDarkScrollbar(this._rtbPayload);
            this._payloadCard.Controls.Add(this._hexView);
            this._payloadCard.Controls.Add(this._rtbPayload);

            this._inspectorPanel.Controls.AddRange(new Control[] {
                this._lblInspTitle, this._inspDirTag, this._lblInspSub, this._lblCopiedHint,
                this._btnInspSend, this._btnInspQueue, this._btnInspCopy,
                this._inspTabs, this._payloadCard
            });
            this._inspectorPanel.Resize += (s, e) => LayoutInspectorControls();

            this._inspectorSplitter = new HypersSplitter
            {
                TargetRightPanel = this._inspectorPanel,
                MinPanelWidth = 340,
                MaxPanelWidth = 680
            };

            // ---- Center Live Capture Canvas ----
            Panel mainCanvas = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = HypersTheme.BgWindow,
                Padding = new Padding(22, 16, 18, 16)
            };

            // Row 1: Title + Inline Tabular Counters
            Panel topHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 36,
                BackColor = HypersTheme.BgWindow
            };
            Label lblTitle = new Label
            {
                Text = "Live Capture",
                Font = HypersTheme.FontTitle,
                ForeColor = HypersTheme.TextPrimary,
                Location = new Point(0, 1),
                AutoSize = true
            };

            FlowLayoutPanel statFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, 7, 0, 0),
                BackColor = HypersTheme.BgWindow
            };
            this._lblStatTotal   = CreateStatPair(statFlow, "Total",   "0", HypersTheme.TextPrimary);
            this._lblStatSend    = CreateStatPair(statFlow, "Send",    "0", HypersTheme.AccentRed);
            this._lblStatRecv    = CreateStatPair(statFlow, "Recv",    "0", HypersTheme.AccentLime);
            this._lblStatBlocked = CreateStatPair(statFlow, "Blocked", "0", HypersTheme.AccentAmber);

            topHeader.Controls.Add(lblTitle);
            topHeader.Controls.Add(statFlow);

            // Row 2: Action Bar (Start + Stop + Clear + Follow + Search)
            Panel toolbar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 48,
                BackColor = HypersTheme.BgWindow
            };
            this.bStartHook = new HypersButton
            {
                Name = "bStartHook",
                Text = "Start",
                Kind = HypersButtonKind.Primary,
                Glyph = HypersGlyph.Play,
                Location = new Point(0, 6),
                Size = new Size(94, 34)
            };
            this.bStartHook.Click += this.bStartHook_Click;

            this.bStopHook = new HypersButton
            {
                Name = "bStopHook",
                Text = "Stop",
                Kind = HypersButtonKind.Danger,
                Glyph = HypersGlyph.Stop,
                Location = new Point(102, 6),
                Size = new Size(84, 34),
                Enabled = false
            };
            this.bStopHook.Click += this.bStopHook_Click;

            this._btnClearStream = new HypersButton
            {
                Text = "Clear",
                Kind = HypersButtonKind.Secondary,
                Glyph = HypersGlyph.Clear,
                Location = new Point(194, 6),
                Size = new Size(78, 34)
            };
            this._btnClearStream.Click += (s, e) => ClearCapturedView();

            this._btnAutoScroll = new HypersButton
            {
                Text = "Follow",
                Kind = HypersButtonKind.Secondary,
                Glyph = HypersGlyph.Follow,
                ActiveState = true,
                Location = new Point(280, 6),
                Size = new Size(82, 34)
            };
            this._btnAutoScroll.Click += (s, e) =>
            {
                this._autoScroll = !this._autoScroll;
                this._btnAutoScroll.ActiveState = this._autoScroll;
                this._btnAutoScroll.Invalidate();
            };

            this._inSearch = new HypersInput
            {
                ShowSearchIcon = true,
                ShowClearButton = true,
                Placeholder = "Search hex, ASCII, IP, port, or socket...",
                Location = new Point(372, 6),
                Size = new Size(440, 34),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            this._inSearch.InputTextChanged += (s, e) =>
            {
                this._quickSearch = this._inSearch.Text.Trim();
                RebuildFilteredView();
            };

            toolbar.Controls.AddRange(new Control[] {
                this.bStartHook, this.bStopHook, this._btnClearStream, this._btnAutoScroll, this._inSearch
            });

            // Row 3: Quick Underline Filter Tabs with Live Counts
            Panel tabStripRow = new Panel
            {
                Dock = DockStyle.Top,
                Height = 36,
                BackColor = HypersTheme.BgWindow
            };
            this._quickTabs = new HypersUnderlineTabs
            {
                Tabs = new[] { "All", "Send", "Recv", "UDP", "TCP", "ENet" },
                Dock = DockStyle.Fill
            };
            this._quickTabs.SetCounts(new[] { 0, 0, 0, 0, 0, 0 });
            this._quickTabs.SelectedIndexChanged += (s, e) =>
            {
                this._quickFilterTab = this._quickTabs.SelectedIndex;
                RebuildFilteredView();
            };
            tabStripRow.Controls.Add(this._quickTabs);

            Panel gap = new Panel { Dock = DockStyle.Top, Height = 10, BackColor = HypersTheme.BgWindow };

            // Row 4: Rounded Packet Stream Card
            HypersCard gridCard = new HypersCard
            {
                Dock = DockStyle.Fill,
                FillColor = HypersTheme.BgInput,
                BorderColor = HypersTheme.Border,
                CornerRadius = 8,
                Padding = new Padding(1)
            };

            this.cmsSocketInfo = new ContextMenuStrip(this.components);
            this.cmsSocketInfo.Items.Add("Edit & Replay");
            this.cmsSocketInfo.Items.Add("Add to Send Queue");
            this.cmsSocketInfo.Items.Add(new ToolStripSeparator());
            this.cmsSocketInfo.Items.Add("Copy Hex");
            this.cmsSocketInfo.Items.Add("Copy ASCII");
            this.cmsSocketInfo.Items.Add(new ToolStripSeparator());
            this.cmsSocketInfo.Items.Add("Filter by This Socket");
            this.cmsSocketInfo.Items.Add("Filter by This Destination");
            this.cmsSocketInfo.Items.Add("Use This Socket");
            this.cmsSocketInfo.Items.Add(new ToolStripSeparator());
            this.cmsSocketInfo.Items.Add("Open Send List");
            this.cmsSocketInfo.ItemClicked += this.cmsSocketInfo_ItemClicked;
            HypersTheme.StyleContextMenu(this.cmsSocketInfo);

            this.dgSocketInfo = new DataGridView
            {
                Name = "dgSocketInfo",
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoGenerateColumns = false,
                ContextMenuStrip = this.cmsSocketInfo
            };
            HypersTheme.StyleGrid(this.dgSocketInfo);

            AddGridCol("cIndex",  "Index",  "#",           40,  DataGridViewContentAlignment.MiddleCenter);
            AddGridCol("cTime",   "Time",   "TIME",        86,  DataGridViewContentAlignment.MiddleCenter);
            AddGridCol("cType",   "Type",   "DIRECTION",   104, DataGridViewContentAlignment.MiddleLeft);
            AddGridCol("cSocket", "Socket", "SOCK",        54,  DataGridViewContentAlignment.MiddleRight);
            AddGridCol("cFrom",   "From",   "SOURCE",      166, DataGridViewContentAlignment.MiddleLeft);
            AddGridCol("cTo",     "To",     "DESTINATION", 166, DataGridViewContentAlignment.MiddleLeft);
            AddGridCol("cLen",    "Length", "SIZE",        56,  DataGridViewContentAlignment.MiddleRight);
            DataGridViewTextBoxColumn colData = AddGridCol("cData", "Data", "PREVIEW", 160, DataGridViewContentAlignment.MiddleLeft);
            colData.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            colData.MinimumWidth = 140;

            this.dgSocketInfo.CellFormatting += this.dgSocketInfo_CellFormatting;
            this.dgSocketInfo.CellPainting += this.dgSocketInfo_CellPainting;
            this.dgSocketInfo.SelectionChanged += this.dgSocketInfo_SelectionChanged;
            this.dgSocketInfo.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) OpenSendFormForSelected(); };
            this.dgSocketInfo.CellMouseEnter += (s, e) =>
            {
                if (e.RowIndex != _hoverRowIndex)
                {
                    int prev = _hoverRowIndex;
                    _hoverRowIndex = e.RowIndex;
                    if (prev >= 0 && prev < dgSocketInfo.Rows.Count) dgSocketInfo.InvalidateRow(prev);
                    if (_hoverRowIndex >= 0 && _hoverRowIndex < dgSocketInfo.Rows.Count) dgSocketInfo.InvalidateRow(_hoverRowIndex);
                }
            };
            this.dgSocketInfo.MouseLeave += (s, e) =>
            {
                if (_hoverRowIndex >= 0)
                {
                    int prev = _hoverRowIndex;
                    _hoverRowIndex = -1;
                    if (prev < dgSocketInfo.Rows.Count) dgSocketInfo.InvalidateRow(prev);
                }
            };

            this._streamEmpty = new HypersEmptyState
            {
                Title = "No packets captured",
                Subtitle = "Press Start or F5 to intercept Winsock2 and ENet traffic.",
                BackColor = HypersTheme.BgInput,
                Visible = true
            };

            gridCard.Controls.Add(this.dgSocketInfo);
            gridCard.Controls.Add(this._streamEmpty);
            this._streamEmpty.BringToFront();
            gridCard.Resize += (s, e) =>
            {
                this._streamEmpty.Bounds = new Rectangle(1, 35, Math.Max(10, gridCard.Width - 2), Math.Max(10, gridCard.Height - 36));
            };

            mainCanvas.Controls.Add(gridCard);
            mainCanvas.Controls.Add(gap);
            mainCanvas.Controls.Add(tabStripRow);
            mainCanvas.Controls.Add(toolbar);
            mainCanvas.Controls.Add(topHeader);

            this._pageStream.Controls.Add(mainCanvas);
            this._pageStream.Controls.Add(this._inspectorSplitter);
            this._pageStream.Controls.Add(this._inspectorPanel);
            LayoutInspectorControls();
        }

        private void LayoutInspectorControls()
        {
            if (this._inspectorPanel == null || this._btnInspSend == null) return;
            int w = this._inspectorPanel.Width;
            int innerW = Math.Max(200, w - 40);

            this._inspDirTag.Location = new Point(w - 20 - this._inspDirTag.Width, 20);
            this._lblInspTitle.Width = Math.Max(100, this._inspDirTag.Left - 26);
            this._lblInspSub.Width = innerW;
            this._lblCopiedHint.Left = w - 20 - this._lblCopiedHint.Width;

            this._btnInspSend.Width = innerW;
            int halfW = (innerW - 8) / 2;
            this._btnInspQueue.Size = new Size(halfW, 32);
            this._btnInspCopy.Location = new Point(20 + halfW + 8, 118);
            this._btnInspCopy.Size = new Size(innerW - halfW - 8, 32);

            this._inspTabs.Width = innerW;

            if (this._payloadCard != null)
            {
                int topY = this._inspTabs.Bottom + 8;
                int availH = Math.Max(120, this._inspectorPanel.ClientSize.Height - topY - 16);
                this._payloadCard.Bounds = new Rectangle(20, topY, innerW, availH);
            }

            foreach (Control c in this._inspectorPanel.Controls)
            {
                if (c.Tag as string == "metaVal")
                {
                    c.Width = Math.Max(80, innerW - 92);
                }
                else if (c.Tag as string == "metaLine")
                {
                    c.Width = innerW;
                }
            }
        }

        private void InspDirTag_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.None;
            g.Clear(HypersTheme.BgPanel);
            if (!_inspDirVisible || string.IsNullOrEmpty(_inspDirText)) return;

            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            Color bg = _inspDirIsSend ? HypersTheme.SendTagBg : HypersTheme.RecvTagBg;
            Color brd = _inspDirIsSend ? HypersTheme.SendTagBorder : HypersTheme.RecvTagBorder;
            Color fg = _inspDirIsSend ? HypersTheme.AccentRed : HypersTheme.AccentLime;

            Size textSz = TextRenderer.MeasureText(g, _inspDirText, HypersTheme.FontSmallBold, Size.Empty, TextFormatFlags.NoPadding);
            int badgeW = Math.Min(this._inspDirTag.Width - 2, textSz.Width + 24);
            int bx = this._inspDirTag.Width - badgeW;
            RectangleF r = new RectangleF(bx + 0.5f, 0.5f, badgeW - 1f, this._inspDirTag.Height - 1f);

            using (GraphicsPath path = HypersTheme.RoundedRectF(r, 4f))
            {
                using (SolidBrush sb = new SolidBrush(bg)) g.FillPath(sb, path);
                using (Pen bp = new Pen(brd, 1f)) g.DrawPath(bp, path);
            }

            DrawDirectionArrow(g, bx + 9, this._inspDirTag.Height / 2f, _inspDirIsSend, fg);
            TextRenderer.DrawText(g, _inspDirText, HypersTheme.FontSmallBold,
                new Rectangle(bx + 17, 0, badgeW - 20, this._inspDirTag.Height),
                fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }

        private static void DrawDirectionArrow(Graphics g, float cx, float cy, bool isUp, Color col)
        {
            using (Pen p = new Pen(col, 1.45f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                if (isUp)
                {
                    g.DrawLine(p, cx, cy + 3.4f, cx, cy - 3.4f);
                    g.DrawLine(p, cx - 2.8f, cy - 0.8f, cx, cy - 3.6f);
                    g.DrawLine(p, cx + 2.8f, cy - 0.8f, cx, cy - 3.6f);
                }
                else
                {
                    g.DrawLine(p, cx, cy - 3.4f, cx, cy + 3.4f);
                    g.DrawLine(p, cx - 2.8f, cy + 0.8f, cx, cy + 3.6f);
                    g.DrawLine(p, cx + 2.8f, cy + 0.8f, cx, cy + 3.6f);
                }
            }
        }

        private DataGridViewTextBoxColumn AddGridCol(string name, string prop, string header, int width, DataGridViewContentAlignment align)
        {
            DataGridViewTextBoxColumn col = new DataGridViewTextBoxColumn
            {
                Name = name,
                DataPropertyName = prop,
                HeaderText = header,
                Width = width,
                ReadOnly = true,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            col.DefaultCellStyle.Alignment = align;
            col.HeaderCell.Style.Alignment = align;
            this.dgSocketInfo.Columns.Add(col);
            return col;
        }

        private Label AddMetaRow(Panel parent, string key, string val, ref int y, out Label keyLabel)
        {
            keyLabel = new Label
            {
                Text = key,
                Font = HypersTheme.FontSmall,
                ForeColor = HypersTheme.TextMuted,
                Location = new Point(20, y),
                Size = new Size(88, 22),
                TextAlign = ContentAlignment.MiddleLeft
            };
            Label lv = new Label
            {
                Text = val,
                Tag = "metaVal",
                Font = HypersTheme.FontMonoSmall,
                ForeColor = HypersTheme.TextPrimary,
                Location = new Point(112, y),
                Size = new Size(288, 22),
                TextAlign = ContentAlignment.MiddleRight,
                Cursor = Cursors.Hand
            };
            lv.Click += (s, e) =>
            {
                if (!string.IsNullOrEmpty(lv.Text) && lv.Text != "-")
                {
                    try
                    {
                        Clipboard.SetText(lv.Text);
                        FlashCopied();
                    }
                    catch { }
                }
            };
            Panel line = new Panel
            {
                Tag = "metaLine",
                BackColor = HypersTheme.BorderSubtle,
                Location = new Point(20, y + 23),
                Size = new Size(380, 1)
            };
            parent.Controls.Add(keyLabel);
            parent.Controls.Add(lv);
            parent.Controls.Add(line);
            y += 26;
            return lv;
        }

        private void FlashCopied()
        {
            if (this._lblCopiedHint == null) return;
            this._lblCopiedHint.Visible = true;
            this._copyHintTimer.Stop();
            this._copyHintTimer.Start();
        }

        private Label CreateStatPair(FlowLayoutPanel flow, string label, string initial, Color valColor)
        {
            Label lbl = new Label
            {
                Text = label,
                Font = HypersTheme.FontSmall,
                ForeColor = HypersTheme.TextMuted,
                AutoSize = true,
                Margin = new Padding(16, 2, 5, 0)
            };
            Label val = new Label
            {
                Text = initial,
                Font = HypersTheme.FontMonoBold,
                ForeColor = valColor,
                AutoSize = true,
                Margin = new Padding(0, 1, 2, 0)
            };
            flow.Controls.Add(lbl);
            flow.Controls.Add(val);
            return val;
        }

        // ==================== PAGE 1: FILTERS & CAPTURE RULES ====================

        private void BuildFiltersPage()
        {
            this._pageFilters = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = HypersTheme.BgWindow,
                Padding = new Padding(26, 20, 26, 20),
                AutoScroll = true
            };

            Label title = new Label
            {
                Text = "Filters & Capture Rules",
                UseMnemonic = false,
                Font = HypersTheme.FontTitle,
                ForeColor = HypersTheme.TextPrimary,
                Location = new Point(26, 18),
                AutoSize = true
            };
            this._pageFilters.Controls.Add(title);

            // Card 1: Capture & Block Matrix (properly aligned CAPTURE / BLOCK columns!)
            this._capCard = new HypersCard
            {
                Location = new Point(26, 62),
                Size = new Size(560, 490),
                CornerRadius = 8
            };
            Label capTitle = new Label
            {
                Text = "Capture & Block Matrix",
                UseMnemonic = false,
                Font = HypersTheme.FontSection,
                ForeColor = HypersTheme.TextPrimary,
                Location = new Point(22, 18),
                AutoSize = true
            };

            // One-click capture presets
            HypersButton preAll  = CreatePresetBtn("All",       22,  52, 46, () => ApplyCapturePreset(true,  true,  true,  true,  true,  true));
            HypersButton preEnet = CreatePresetBtn("ENet Only", 74,  52, 82, () => ApplyCapturePreset(false, false, false, false, true,  true));
            HypersButton preUdp  = CreatePresetBtn("UDP Only",  162, 52, 76, () => ApplyCapturePreset(false, true,  false, true,  false, false));
            HypersButton preTcp  = CreatePresetBtn("TCP Only",  244, 52, 76, () => ApplyCapturePreset(true,  false, true,  false, false, false));

            Label colDisp = new Label { Text = "CAPTURE", Font = HypersTheme.FontSmallBold, ForeColor = HypersTheme.TextMuted, Location = new Point(358, 94), AutoSize = true, Tag = "capColHead" };
            Label colBlk  = new Label { Text = "BLOCK",   Font = HypersTheme.FontSmallBold, ForeColor = HypersTheme.TextMuted, Location = new Point(458, 94), AutoSize = true, Tag = "blkColHead" };
            this._capCard.Controls.AddRange(new Control[] { capTitle, preAll, preEnet, preUdp, preTcp, colDisp, colBlk });

            int ry = 122;
            AddSwitchPair(this._capCard, "TCP Send",     "send / WSASend",           out this.cbDisplay_Send,     out this.cbInterecept_Send,     ref ry);
            AddSwitchPair(this._capCard, "UDP SendTo",   "sendto / WSASendTo",       out this.cbDisplay_SendTo,   out this.cbInterecept_SendTo,   ref ry);
            AddSwitchPair(this._capCard, "TCP Recv",     "recv / WSARecv",           out this.cbDisplay_Recv,     out this.cbInterecept_Recv,     ref ry);
            AddSwitchPair(this._capCard, "UDP RecvFrom", "recvfrom / WSARecvFrom",   out this.cbDisplay_RecvFrom, out this.cbInterecept_RecvFrom, ref ry);
            AddPassiveSwitchRow(this._capCard, "ENet Send", "enet_peer_send",        out this.cbDisplay_EnetSend, ref ry);
            AddPassiveSwitchRow(this._capCard, "ENet Recv", "enet_host_check_events",out this.cbDisplay_EnetRecv, ref ry);

            Panel sessDiv = new Panel { BackColor = HypersTheme.Border, Location = new Point(22, ry + 8), Size = new Size(516, 1), Tag = "capDiv" };
            this._capCard.Controls.Add(sessDiv);

            this.cbReset_CNT = new HypersToggle
            {
                Text = "Clear captured rows on Start",
                Checked = true,
                OnColor = HypersTheme.AccentCyan,
                SwitchOnRight = true,
                Location = new Point(22, ry + 22),
                Size = new Size(516, 28),
                Tag = "capFullRow"
            };
            this._capCard.Controls.Add(this.cbReset_CNT);

            this.cbDisplay_Send.CheckedChanged     += this.cbDisplay_CheckedChanged;
            this.cbDisplay_SendTo.CheckedChanged   += this.cbDisplay_CheckedChanged;
            this.cbDisplay_Recv.CheckedChanged     += this.cbDisplay_CheckedChanged;
            this.cbDisplay_RecvFrom.CheckedChanged += this.cbDisplay_CheckedChanged;
            this.cbDisplay_EnetSend.CheckedChanged += this.cbDisplay_CheckedChanged;
            this.cbDisplay_EnetRecv.CheckedChanged += this.cbDisplay_CheckedChanged;
            this.cbInterecept_Send.CheckedChanged     += this.cbDisplay_CheckedChanged;
            this.cbInterecept_SendTo.CheckedChanged   += this.cbDisplay_CheckedChanged;
            this.cbInterecept_Recv.CheckedChanged     += this.cbDisplay_CheckedChanged;
            this.cbInterecept_RecvFrom.CheckedChanged += this.cbDisplay_CheckedChanged;

            // Card 2: Incoming Filter Rules
            this._fltCard = new HypersCard
            {
                Location = new Point(606, 62),
                Size = new Size(580, 490),
                CornerRadius = 8
            };
            Label fltTitle = new Label
            {
                Text = "Incoming Filter Rules",
                Font = HypersTheme.FontSection,
                ForeColor = HypersTheme.TextPrimary,
                Location = new Point(22, 18),
                AutoSize = true
            };
            Label fltSub = new Label
            {
                Text = "Separate multiple values with a semicolon (;)",
                Font = HypersTheme.FontSmall,
                ForeColor = HypersTheme.TextMuted,
                Location = new Point(22, 42),
                AutoSize = true
            };
            this._fltCard.Controls.AddRange(new Control[] { fltTitle, fltSub });

            int fy = 78;
            AddFilterInputRow(this._fltCard, "Filter by Socket",      "e.g. 1428;2044",                  out this.cbFilter_Socket, out this.txtFilter_Socket, ref fy);
            AddFilterInputRow(this._fltCard, "Filter by IP or Port",  "e.g. 127.0.0.1;203.0.113.42:7777", out this.cbFilter_IP,  out this.txtFilter_IP,     ref fy);
            AddFilterInputRow(this._fltCard, "Filter by Hex Pattern", "e.g. 01 FA 00;73 70 61",          out this.cbFilter_Packet, out this.txtFilter_Packet, ref fy);

            this.cbFilter_Size = new HypersToggle
            {
                Text = "Filter by Packet Size (bytes)",
                Location = new Point(22, fy),
                Size = new Size(536, 26),
                Checked = false,
                Tag = "fltFull"
            };
            this.txtFilter_Size_From = new HypersInput { Text = "0",   Location = new Point(22, fy + 32),  Size = new Size(240, 34), Placeholder = "Min bytes" };
            this._lblFilterTo = new Label { Text = "to", ForeColor = HypersTheme.TextMuted, Font = HypersTheme.FontSmall, Location = new Point(272, fy + 41), AutoSize = true };
            this.txtFilter_Size_To   = new HypersInput { Text = "100", Location = new Point(296, fy + 32), Size = new Size(240, 34), Placeholder = "Max bytes" };

            HypersButton btnApplyFilters = new HypersButton
            {
                Text = "Apply Filter Rules",
                Kind = HypersButtonKind.Primary,
                Location = new Point(22, fy + 86),
                Size = new Size(160, 36)
            };
            btnApplyFilters.Click += (s, e) =>
            {
                SyncFilterOptions();
                this._lblFilterApplied.Text = "Rules applied";
                this._lblFilterApplied.Visible = true;
                this.ShowDebug("[HZ] Filter rules updated.");
            };

            HypersButton btnResetFilters = new HypersButton
            {
                Text = "Reset",
                Kind = HypersButtonKind.Secondary,
                Location = new Point(190, fy + 86),
                Size = new Size(80, 36)
            };
            btnResetFilters.Click += (s, e) =>
            {
                this.cbFilter_Socket.Checked = false;
                this.cbFilter_IP.Checked = false;
                this.cbFilter_Packet.Checked = false;
                this.cbFilter_Size.Checked = false;
                this.txtFilter_Socket.Text = "";
                this.txtFilter_IP.Text = "";
                this.txtFilter_Packet.Text = "";
                this.txtFilter_Size_From.Text = "0";
                this.txtFilter_Size_To.Text = "100";
                SyncFilterOptions();
                this._lblFilterApplied.Text = "Rules cleared";
                this._lblFilterApplied.Visible = true;
            };

            this._lblFilterApplied = new Label
            {
                Text = "",
                Font = HypersTheme.FontSmall,
                ForeColor = HypersTheme.AccentLime,
                Location = new Point(282, fy + 96),
                AutoSize = true,
                Visible = false
            };

            this._fltCard.Controls.AddRange(new Control[] {
                this.cbFilter_Size, this.txtFilter_Size_From, this._lblFilterTo, this.txtFilter_Size_To,
                btnApplyFilters, btnResetFilters, this._lblFilterApplied
            });

            this._pageFilters.Controls.Add(this._capCard);
            this._pageFilters.Controls.Add(this._fltCard);
            this._pageFilters.Resize += (s, e) => LayoutFiltersCards();
            LayoutFiltersCards();
        }

        private HypersButton CreatePresetBtn(string text, int x, int y, int w, Action onClick)
        {
            HypersButton btn = new HypersButton
            {
                Text = text,
                Kind = HypersButtonKind.Secondary,
                CornerRadius = 6,
                Location = new Point(x, y),
                Size = new Size(w, 26)
            };
            btn.Click += (s, e) => onClick();
            return btn;
        }

        private void ApplyCapturePreset(bool tcpSend, bool udpSend, bool tcpRecv, bool udpRecv, bool enetSend, bool enetRecv)
        {
            this._uiReady = false;
            this.cbDisplay_Send.Checked = tcpSend;
            this.cbDisplay_SendTo.Checked = udpSend;
            this.cbDisplay_Recv.Checked = tcpRecv;
            this.cbDisplay_RecvFrom.Checked = udpRecv;
            this.cbDisplay_EnetSend.Checked = enetSend;
            this.cbDisplay_EnetRecv.Checked = enetRecv;
            this._uiReady = true;
            this.SyncDisplayOptions();
            this.ws.PushOptionsToNative();
        }

        private void LayoutFiltersCards()
        {
            if (this._pageFilters == null || this._capCard == null || this._fltCard == null) return;
            int availW = Math.Max(920, this._pageFilters.ClientSize.Width - 52);
            int gap = 20;
            int leftW = (availW - gap) / 2;
            int rightW = availW - gap - leftW;

            this._capCard.Location = new Point(26, 62);
            this._capCard.Size = new Size(leftW, 476);

            int capColX = leftW - 150;
            int blkColX = leftW - 72;
            foreach (Control c in this._capCard.Controls)
            {
                string tag = c.Tag as string;
                if (tag == "capColHead") c.Left = capColX - 6;
                else if (tag == "blkColHead") c.Left = blkColX - 1;
                else if (tag == "capToggle") c.Left = capColX;
                else if (tag == "blkToggle") c.Left = blkColX;
                else if (tag == "blkDash") c.Left = blkColX + 12;
                else if (tag == "capDiv" || tag == "capFullRow") c.Width = leftW - 44;
            }

            this._fltCard.Location = new Point(26 + leftW + gap, 62);
            this._fltCard.Size = new Size(rightW, 476);
            int fltInner = rightW - 44;
            foreach (Control c in this._fltCard.Controls)
            {
                if (c.Tag as string == "fltFull") c.Width = fltInner;
            }
            int halfIn = (fltInner - 32) / 2;
            this.txtFilter_Size_From.Width = halfIn;
            this._lblFilterTo.Left = 22 + halfIn + 10;
            this.txtFilter_Size_To.Left = 22 + halfIn + 32;
            this.txtFilter_Size_To.Width = fltInner - halfIn - 32;
        }

        private void AddSwitchPair(HypersCard card, string label, string apiSub, out HypersToggle disp, out HypersToggle blk, ref int y)
        {
            Label l = new Label
            {
                Text = label,
                Font = HypersTheme.FontUI,
                ForeColor = HypersTheme.TextPrimary,
                Location = new Point(22, y + 1),
                Size = new Size(140, 18)
            };
            Label sub = new Label
            {
                Text = apiSub,
                Font = HypersTheme.FontMonoTiny,
                ForeColor = HypersTheme.TextDim,
                Location = new Point(22, y + 19),
                Size = new Size(210, 15)
            };
            disp = new HypersToggle
            {
                Text = "",
                Checked = true,
                OnColor = HypersTheme.AccentCyan,
                SwitchOnRight = false,
                Location = new Point(362, y + 5),
                Size = new Size(40, 26),
                Tag = "capToggle"
            };
            blk = new HypersToggle
            {
                Text = "",
                Checked = false,
                OnColor = HypersTheme.AccentRed,
                SwitchOnRight = false,
                Location = new Point(458, y + 5),
                Size = new Size(40, 26),
                Tag = "blkToggle"
            };
            Panel line = new Panel { BackColor = HypersTheme.BorderSubtle, Location = new Point(22, y + 40), Size = new Size(516, 1), Tag = "capDiv" };
            card.Controls.AddRange(new Control[] { l, sub, disp, blk, line });
            y += 46;
        }

        private void AddPassiveSwitchRow(HypersCard card, string label, string apiSub, out HypersToggle disp, ref int y)
        {
            Label l = new Label
            {
                Text = label,
                Font = HypersTheme.FontUI,
                ForeColor = HypersTheme.TextPrimary,
                Location = new Point(22, y + 1),
                Size = new Size(140, 18)
            };
            Label sub = new Label
            {
                Text = apiSub,
                Font = HypersTheme.FontMonoTiny,
                ForeColor = HypersTheme.TextDim,
                Location = new Point(22, y + 19),
                Size = new Size(210, 15)
            };
            disp = new HypersToggle
            {
                Text = "",
                Checked = true,
                OnColor = HypersTheme.AccentCyan,
                SwitchOnRight = false,
                Location = new Point(362, y + 5),
                Size = new Size(40, 26),
                Tag = "capToggle"
            };
            Label dash = new Label
            {
                Text = "—",
                Font = HypersTheme.FontMono,
                ForeColor = HypersTheme.TextDim,
                Location = new Point(470, y + 9),
                Size = new Size(20, 18),
                Tag = "blkDash"
            };
            Panel line = new Panel { BackColor = HypersTheme.BorderSubtle, Location = new Point(22, y + 40), Size = new Size(516, 1), Tag = "capDiv" };
            card.Controls.AddRange(new Control[] { l, sub, disp, dash, line });
            y += 46;
        }

        private void AddFilterInputRow(HypersCard card, string title, string placeholder, out HypersToggle toggle, out HypersInput input, ref int y)
        {
            toggle = new HypersToggle
            {
                Text = title,
                Checked = false,
                Location = new Point(22, y),
                Size = new Size(536, 26),
                Tag = "fltFull"
            };
            input = new HypersInput
            {
                Placeholder = placeholder,
                ShowClearButton = true,
                Location = new Point(22, y + 30),
                Size = new Size(536, 34),
                Tag = "fltFull"
            };
            card.Controls.Add(toggle);
            card.Controls.Add(input);
            y += 78;
        }

        // ==================== PAGE 2: SEND QUEUE ====================

        private void BuildBatchPage()
        {
            this._pageBatch = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = HypersTheme.BgWindow,
                Padding = new Padding(26, 20, 26, 20)
            };

            Panel top = new Panel { Dock = DockStyle.Top, Height = 54, BackColor = HypersTheme.BgWindow };
            Label title = new Label
            {
                Text = "Send Queue",
                Font = HypersTheme.FontTitle,
                ForeColor = HypersTheme.TextPrimary,
                Location = new Point(0, 2),
                AutoSize = true
            };
            this._lblBatchCount = new Label
            {
                Text = "0 queued packets",
                Font = HypersTheme.FontSmall,
                ForeColor = HypersTheme.TextMuted,
                Location = new Point(128, 9),
                AutoSize = true
            };

            HypersButton btnOpenBatch = new HypersButton
            {
                Text = "Open Batch Sender",
                Kind = HypersButtonKind.Primary,
                Glyph = HypersGlyph.Play,
                Location = new Point(0, 4),
                Size = new Size(166, 34),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnOpenBatch.Click += (s, e) =>
            {
                if (!SocketSend.bHasBatchSendForm) new SocketBatchSend_Form().Show();
            };

            HypersButton btnClearBatch = new HypersButton
            {
                Text = "Clear Queue",
                Kind = HypersButtonKind.Secondary,
                Glyph = HypersGlyph.Clear,
                Location = new Point(0, 4),
                Size = new Size(116, 34),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnClearBatch.Click += (s, e) =>
            {
                SocketSend.dtSocketBatchSend.Rows.Clear();
                RefreshBatchPage();
            };

            top.Resize += (s, e) =>
            {
                btnOpenBatch.Left = top.Width - btnOpenBatch.Width;
                btnClearBatch.Left = btnOpenBatch.Left - btnClearBatch.Width - 10;
            };
            top.Controls.AddRange(new Control[] { title, this._lblBatchCount, btnClearBatch, btnOpenBatch });

            HypersCard card = new HypersCard
            {
                Dock = DockStyle.Fill,
                FillColor = HypersTheme.BgInput,
                BorderColor = HypersTheme.Border,
                CornerRadius = 8,
                Padding = new Padding(1)
            };

            ContextMenuStrip cmsBatchPreview = new ContextMenuStrip(this.components);
            cmsBatchPreview.Items.Add("Remove Selected");
            cmsBatchPreview.Items.Add("Clear Queue");
            cmsBatchPreview.Items.Add(new ToolStripSeparator());
            cmsBatchPreview.Items.Add("Open Batch Sender");
            cmsBatchPreview.ItemClicked += (s, e) =>
            {
                if (e.ClickedItem.Text == "Remove Selected" && this._dgBatchPreview.SelectedRows.Count == 1)
                {
                    int idx = this._dgBatchPreview.SelectedRows[0].Index;
                    if (idx >= 0 && idx < SocketSend.dtSocketBatchSend.Rows.Count)
                        SocketSend.dtSocketBatchSend.Rows[idx].Delete();
                    RefreshBatchPage();
                }
                else if (e.ClickedItem.Text == "Clear Queue")
                {
                    SocketSend.dtSocketBatchSend.Rows.Clear();
                    RefreshBatchPage();
                }
                else if (e.ClickedItem.Text == "Open Batch Sender" && !SocketSend.bHasBatchSendForm)
                {
                    new SocketBatchSend_Form().Show();
                }
            };
            HypersTheme.StyleContextMenu(cmsBatchPreview);

            this._dgBatchPreview = new DataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoGenerateColumns = false,
                ContextMenuStrip = cmsBatchPreview
            };
            HypersTheme.StyleGrid(this._dgBatchPreview);
            this._dgBatchPreview.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Index",       HeaderText = "#",           Width = 54,  ReadOnly = true });
            this._dgBatchPreview.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Type",        HeaderText = "TYPE",        Width = 56,  ReadOnly = true });
            this._dgBatchPreview.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Socket",      HeaderText = "SOCK",        Width = 70,  ReadOnly = true });
            this._dgBatchPreview.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Destination", HeaderText = "DESTINATION", Width = 180, ReadOnly = true });
            this._dgBatchPreview.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Length",      HeaderText = "SIZE",        Width = 64,  ReadOnly = true });
            this._dgBatchPreview.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Data",        HeaderText = "PAYLOAD",     AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, ReadOnly = true });

            this._batchEmpty = new HypersEmptyState
            {
                Title = "Send queue is empty",
                Subtitle = "Right-click a captured packet or use Add to Queue in the inspector.",
                ShowPulseGlyph = false,
                BackColor = HypersTheme.BgInput,
                Visible = true
            };

            card.Controls.Add(this._dgBatchPreview);
            card.Controls.Add(this._batchEmpty);
            this._batchEmpty.BringToFront();
            card.Resize += (s, e) =>
            {
                this._batchEmpty.Bounds = new Rectangle(1, 35, Math.Max(10, card.Width - 2), Math.Max(10, card.Height - 36));
            };

            this._pageBatch.Controls.Add(card);
            this._pageBatch.Controls.Add(top);
        }

        private void RefreshBatchPage()
        {
            int count = SocketSend.dtSocketBatchSend.Rows.Count;
            this._navRail.QueueBadge = count;
            if (this._lblBatchCount != null)
                this._lblBatchCount.Text = count == 1 ? "1 queued packet" : $"{count} queued packets";
            if (this._dgBatchPreview != null)
            {
                this._dgBatchPreview.DataSource = null;
                this._dgBatchPreview.DataSource = SocketSend.dtSocketBatchSend;
            }
            if (this._batchEmpty != null)
                this._batchEmpty.Visible = (count == 0);
        }

        // ==================== PAGE 4: AUTO REPLAY ====================

        private void BuildAutoPage()
        {
            this._pageAuto = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = HypersTheme.BgWindow,
                Padding = new Padding(26, 20, 26, 20)
            };

            Panel top = new Panel { Dock = DockStyle.Top, Height = 54, BackColor = HypersTheme.BgWindow };
            Label title = new Label
            {
                Text = "Auto Replay",
                Font = HypersTheme.FontTitle,
                ForeColor = HypersTheme.TextPrimary,
                Location = new Point(0, 2),
                AutoSize = true
            };
            this._lblAutoInfo = new Label
            {
                Text = "waiting for ENet RPCs on ch0…",
                Font = HypersTheme.FontSmall,
                ForeColor = HypersTheme.TextMuted,
                Location = new Point(148, 10),
                AutoSize = true
            };
            top.Controls.AddRange(new Control[] { title, this._lblAutoInfo });

            // Right editor panel
            Panel editorWrap = new Panel
            {
                Dock = DockStyle.Right,
                Width = 410,
                BackColor = HypersTheme.BgWindow,
                Padding = new Padding(14, 0, 0, 0)
            };
            HypersCard editorCard = new HypersCard
            {
                Dock = DockStyle.Fill,
                FillColor = HypersTheme.BgInput,
                BorderColor = HypersTheme.Border,
                CornerRadius = 8
            };

            this._lblAutoSel = new Label
            {
                Text = "No RPC selected",
                Font = HypersTheme.FontSection,
                ForeColor = HypersTheme.TextPrimary,
                Location = new Point(14, 12),
                Size = new Size(360, 20),
                AutoEllipsis = true
            };
            this._cbAutoReqId = new HypersToggle
            {
                Text = "Auto request_id  (next = last + 1)",
                Location = new Point(14, 42),
                Size = new Size(362, 26),
                Checked = true
            };
            this._cbAutoQuiet = new HypersToggle
            {
                Text = "Wait quiet before send",
                Location = new Point(14, 74),
                Size = new Size(230, 26),
                Checked = true
            };
            this._txtAutoQuiet = new HypersInput
            {
                Location = new Point(250, 70),
                Size = new Size(74, 30),
                Text = "1700"
            };
            Label lblMs = new Label
            {
                Text = "ms",
                Font = HypersTheme.FontSmall,
                ForeColor = HypersTheme.TextMuted,
                Location = new Point(330, 77),
                AutoSize = true
            };
            Label lblCh = new Label
            {
                Text = "Channel",
                Font = HypersTheme.FontSmall,
                ForeColor = HypersTheme.TextMuted,
                Location = new Point(14, 114),
                AutoSize = true
            };
            this._txtAutoChan = new HypersInput
            {
                Location = new Point(78, 106),
                Size = new Size(58, 30),
                Text = "0"
            };
            Label lblHex = new Label
            {
                Text = "Payload (Hex) — editable",
                Font = HypersTheme.FontSmall,
                ForeColor = HypersTheme.TextMuted,
                Location = new Point(14, 146),
                AutoSize = true
            };
            HypersCard hexCard = new HypersCard
            {
                FillColor = HypersTheme.BgInput,
                BorderColor = HypersTheme.Border,
                CornerRadius = 8,
                Location = new Point(14, 168),
                Size = new Size(368, 196),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Padding = new Padding(10)
            };
            this._rtbAutoHex = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BackColor = HypersTheme.BgInput,
                ForeColor = HypersTheme.TextPrimary,
                Font = HypersTheme.FontMono,
                BorderStyle = BorderStyle.None
            };
            HypersTheme.ApplyDarkScrollbar(this._rtbAutoHex);
            hexCard.Controls.Add(this._rtbAutoHex);

            this._btnAutoSend = new HypersButton
            {
                Text = "Send",
                Kind = HypersButtonKind.Primary,
                Glyph = HypersGlyph.Play,
                Location = new Point(14, 372),
                Size = new Size(120, 34),
                Anchor = AnchorStyles.Top | AnchorStyles.Left
            };
            this._btnAutoSend.Click += this.AutoSend_Click;

            HypersButton btnAutoReload = new HypersButton
            {
                Text = "Load Latest",
                Kind = HypersButtonKind.Secondary,
                Location = new Point(144, 372),
                Size = new Size(112, 34),
                Anchor = AnchorStyles.Top | AnchorStyles.Left
            };
            btnAutoReload.Click += (s, e) => AutoReloadSelected();

            this._lblAutoStatus = new Label
            {
                Text = "",
                Font = HypersTheme.FontSmall,
                ForeColor = HypersTheme.TextMuted,
                Location = new Point(14, 414),
                Size = new Size(368, 44),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            editorCard.Controls.AddRange(new Control[] {
                this._lblAutoSel, this._cbAutoReqId, this._cbAutoQuiet, this._txtAutoQuiet, lblMs,
                lblCh, this._txtAutoChan, lblHex, hexCard, this._btnAutoSend, btnAutoReload, this._lblAutoStatus
            });
            editorWrap.Controls.Add(editorCard);

            // Left detected RPC list
            HypersCard gridCard = new HypersCard
            {
                Dock = DockStyle.Fill,
                FillColor = HypersTheme.BgInput,
                BorderColor = HypersTheme.Border,
                CornerRadius = 8,
                Padding = new Padding(1)
            };
            this._dgAutoRpc = new DataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                ReadOnly = true,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoGenerateColumns = false
            };
            HypersTheme.StyleGrid(this._dgAutoRpc);
            this._dgAutoRpc.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Name",    HeaderText = "RPC",     Width = 205, ReadOnly = true });
            this._dgAutoRpc.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Length",  HeaderText = "LEN",     Width = 54,  ReadOnly = true });
            this._dgAutoRpc.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Count",   HeaderText = "SEEN",    Width = 54,  ReadOnly = true });
            this._dgAutoRpc.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Last",    HeaderText = "LAST",    Width = 76,  ReadOnly = true });
            this._dgAutoRpc.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Payload", HeaderText = "PAYLOAD (LAST CAPTURED)", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, ReadOnly = true });
            this._dgAutoRpc.DataSource = this._autoRows;
            this._dgAutoRpc.SelectionChanged += (s, e) => AutoGrid_SelectionChanged();
            gridCard.Controls.Add(this._dgAutoRpc);

            this._pageAuto.Controls.Add(gridCard);
            this._pageAuto.Controls.Add(editorWrap);
            this._pageAuto.Controls.Add(top);

            this._autoTickTimer = new System.Windows.Forms.Timer(this.components) { Interval = 250 };
            this._autoTickTimer.Tick += (s, e) => RefreshAutoGrid(false);
            this._autoTickTimer.Start();

            this._autoQuietTimer = new System.Windows.Forms.Timer(this.components) { Interval = 25 };
            this._autoQuietTimer.Tick += AutoQuiet_Tick;
        }

        private void TrackAutoPacket(SocketInfo si)
        {
            if (si == null || si.Buffer == null || si.Buffer.Length < 13) return;
            if (si.Type != "ENet Send" || si.Socket != 0) return;
            byte[] b = si.Buffer;
            if (b[0] != 0x01) return;

            uint rid = (uint)b[1] | ((uint)b[2] << 8) | ((uint)b[3] << 16) | ((uint)b[4] << 24);
            this._lastClientRpcId = rid;
            this._lastClientRpcAt = DateTime.Now;
            this._autoReqOffset = 0;

            int nlen = b[5];
            if (nlen <= 0 || 13 + nlen > b.Length) return;
            for (int i = 13; i < 13 + nlen; i++)
            {
                if (b[i] < 0x20 || b[i] > 0x7E) return;
            }
            string name = Encoding.ASCII.GetString(b, 13, nlen);
            AutoRpcEntry e;
            if (!this._autoRpc.TryGetValue(name, out e))
            {
                e = new AutoRpcEntry { Name = name };
                this._autoRpc[name] = e;
            }
            e.Payload = b;
            e.Channel = si.Socket;
            e.LastSeen = DateTime.Now;
            e.Count++;
        }

        private void RefreshAutoGrid(bool force)
        {
            if (this._dgAutoRpc == null || this._dgAutoRpc.IsDisposed) return;
            if (!force && this._navRail.SelectedIndex != 4) return;
            if (!force && (DateTime.Now - this._autoLastGridRefresh).TotalMilliseconds < 200) return;
            this._autoLastGridRefresh = DateTime.Now;

            List<AutoRpcRow> rows = new List<AutoRpcRow>();
            foreach (var kv in this._autoRpc)
            {
                AutoRpcEntry e = kv.Value;
                if (e.Payload == null) continue;
                int showN = Math.Min(e.Payload.Length, 24);
                StringBuilder sb = new StringBuilder(showN * 3);
                for (int i = 0; i < showN; i++) sb.Append(e.Payload[i].ToString("X2")).Append(' ');
                if (e.Payload.Length > showN) sb.Append("…");
                rows.Add(new AutoRpcRow
                {
                    Name = e.Name,
                    Length = e.Payload.Length,
                    Count = e.Count,
                    Last = e.LastSeen.ToString("HH:mm:ss"),
                    Payload = sb.ToString().Trim()
                });
            }
            rows.Sort((a, b2) => string.CompareOrdinal(a.Name, b2.Name));

            bool same = (rows.Count == this._autoRows.Count);
            if (same)
            {
                for (int i = 0; i < rows.Count; i++)
                {
                    if (this._autoRows[i].Name != rows[i].Name || this._autoRows[i].Length != rows[i].Length ||
                        this._autoRows[i].Count != rows[i].Count || this._autoRows[i].Last != rows[i].Last ||
                        this._autoRows[i].Payload != rows[i].Payload)
                    {
                        same = false; break;
                    }
                }
            }
            if (!same)
            {
                this._autoSuppressSel = true;
                this._autoRows.Clear();
                foreach (AutoRpcRow r in rows) this._autoRows.Add(r);
                int sel = -1;
                for (int i = 0; i < this._autoRows.Count; i++) if (this._autoRows[i].Name == this._autoSelectedName) { sel = i; break; }
                if (sel >= 0 && this._dgAutoRpc.Rows.Count > sel)
                {
                    this._dgAutoRpc.ClearSelection();
                    this._dgAutoRpc.Rows[sel].Selected = true;
                }
                this._autoSuppressSel = false;
            }

            if (this._lblAutoInfo != null)
            {
                string age = this._lastClientRpcAt == DateTime.MinValue
                    ? "no client RPC yet"
                    : $"last req 0x{this._lastClientRpcId:X} · {Math.Max(0, (int)(DateTime.Now - this._lastClientRpcAt).TotalMilliseconds)} ms ago";
                this._lblAutoInfo.Text = $"{this._autoRpc.Count} RPCs detected on ch0 · {age} · {(_isCapturing ? "capture ON" : "capture OFF — req id stale")}";
            }
        }

        private void AutoGrid_SelectionChanged()
        {
            if (this._autoSuppressSel) return;
            if (this._dgAutoRpc.SelectedRows.Count == 0) return;
            AutoRpcRow row = this._dgAutoRpc.SelectedRows[0].DataBoundItem as AutoRpcRow;
            if (row == null) return;
            this._autoSelectedName = row.Name;
            AutoReloadSelected();
        }

        private void AutoReloadSelected()
        {
            if (string.IsNullOrEmpty(this._autoSelectedName)) return;
            AutoRpcEntry e;
            if (!this._autoRpc.TryGetValue(this._autoSelectedName, out e) || e.Payload == null) return;
            this._rtbAutoHex.Text = this.so.Byte_To_Hex(e.Payload);
            this._txtAutoChan.Text = e.Channel.ToString();
            if (this._lblAutoSel != null) this._lblAutoSel.Text = $"{e.Name}   ·   {e.Payload.Length} B";
            if (this._lblAutoStatus != null) { this._lblAutoStatus.Text = ""; this._lblAutoStatus.ForeColor = HypersTheme.TextMuted; }
        }

        private void AutoSend_Click(object sender, EventArgs e)
        {
            byte[] payload;
            try { payload = this.so.Hex_To_Byte(this._rtbAutoHex.Text ?? string.Empty); }
            catch { payload = null; }
            if (payload == null || payload.Length < 5)
            {
                if (this._lblAutoStatus != null) { this._lblAutoStatus.Text = "Invalid hex payload"; this._lblAutoStatus.ForeColor = HypersTheme.AccentAmber; }
                return;
            }
            if (payload[0] != 0x01)
            {
                if (this._lblAutoStatus != null) { this._lblAutoStatus.Text = "Payload must start with 01 (RPC request)"; this._lblAutoStatus.ForeColor = HypersTheme.AccentAmber; }
                return;
            }
            int chan = 0;
            int.TryParse((this._txtAutoChan.Text ?? "0").Trim(), out chan);
            if (chan < 0 || chan > 255) chan = 0;

            this._autoPendingPayload = payload;
            this._autoPendingChan = chan;
            this._autoPendingSend = true;

            if (this._cbAutoQuiet.Checked)
            {
                if (this._lblAutoStatus != null) { this._lblAutoStatus.Text = "Waiting quiet…"; this._lblAutoStatus.ForeColor = HypersTheme.TextMuted; }
                this._autoQuietTimer.Start();
            }
            else
            {
                DoAutoSendNow();
            }
        }

        private void AutoQuiet_Tick(object sender, EventArgs e)
        {
            double quietMs = 1700;
            double.TryParse((this._txtAutoQuiet != null ? this._txtAutoQuiet.Text : "1700").Trim(), out quietMs);
            if (quietMs < 0) quietMs = 0;
            double age = this._lastClientRpcAt == DateTime.MinValue ? 999999 : (DateTime.Now - this._lastClientRpcAt).TotalMilliseconds;
            if (age >= quietMs)
            {
                this._autoQuietTimer.Stop();
                DoAutoSendNow();
            }
            else if (this._lblAutoStatus != null)
            {
                this._lblAutoStatus.Text = $"Waiting quiet… {(int)Math.Ceiling(quietMs - age)} ms";
            }
        }

        private void DoAutoSendNow()
        {
            if (!this._autoPendingSend) return;
            this._autoPendingSend = false;
            byte[] payload = this._autoPendingPayload;
            if (payload == null || payload.Length < 5) return;
            uint req = 0;
            if (this._cbAutoReqId.Checked && payload[0] == 0x01)
            {
                req = this._lastClientRpcId + 1 + (uint)this._autoReqOffset;
                payload[1] = (byte)(req & 0xFF);
                payload[2] = (byte)((req >> 8) & 0xFF);
                payload[3] = (byte)((req >> 16) & 0xFF);
                payload[4] = (byte)((req >> 24) & 0xFF);
            }
            IntPtr ptr = IntPtr.Zero;
            try
            {
                ptr = Marshal.AllocHGlobal(payload.Length);
                Marshal.Copy(payload, 0, ptr, payload.Length);
                bool ok = this.ws.SendEnetPacket(this._autoPendingChan, ptr, payload.Length, 1);
                if (this._lblAutoStatus != null)
                {
                    this._lblAutoStatus.Text = ok
                        ? $"Sent OK  ·  ch{this._autoPendingChan}  ·  {payload.Length} B  ·  req 0x{req:X}"
                        : "Send failed — see Activity Log / hz_packets.log";
                    this._lblAutoStatus.ForeColor = ok ? HypersTheme.AccentLime : HypersTheme.AccentRed;
                }
                if (ok)
                {
                    this._autoReqOffset++;
                    ShowDebug($"+ [done] Auto Replay sent ch={this._autoPendingChan} len={payload.Length} req=0x{req:X}");
                    if (this._cbAutoReqId.Checked) this._rtbAutoHex.Text = this.so.Byte_To_Hex(payload);
                }
            }
            catch (Exception ex)
            {
                if (this._lblAutoStatus != null) this._lblAutoStatus.Text = "Error: " + ex.Message;
            }
            finally
            {
                if (ptr != IntPtr.Zero) Marshal.FreeHGlobal(ptr);
            }
        }

        // ==================== PAGE 3: ACTIVITY LOG ====================

        private void BuildLogPage()
        {
            this._pageLog = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = HypersTheme.BgWindow,
                Padding = new Padding(26, 20, 26, 20)
            };

            Panel top = new Panel { Dock = DockStyle.Top, Height = 50, BackColor = HypersTheme.BgWindow };
            Label title = new Label
            {
                Text = "Activity Log",
                Font = HypersTheme.FontTitle,
                ForeColor = HypersTheme.TextPrimary,
                Location = new Point(0, 2),
                AutoSize = true
            };

            HypersButton btnClearLog = new HypersButton
            {
                Text = "Clear",
                Kind = HypersButtonKind.Secondary,
                Glyph = HypersGlyph.Clear,
                Size = new Size(84, 34),
                Top = 4,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnClearLog.Click += (s, e) => this.rtbDEBUG.Clear();

            HypersButton btnCopyLog = new HypersButton
            {
                Text = "Copy Log",
                Kind = HypersButtonKind.Secondary,
                Glyph = HypersGlyph.Copy,
                Size = new Size(102, 34),
                Top = 4,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnCopyLog.Click += (s, e) =>
            {
                try { if (!string.IsNullOrEmpty(this.rtbDEBUG.Text)) Clipboard.SetText(this.rtbDEBUG.Text); } catch { }
            };

            HypersButton btnOpenLog = new HypersButton
            {
                Text = "Open File",
                Kind = HypersButtonKind.Secondary,
                Glyph = HypersGlyph.External,
                Size = new Size(102, 34),
                Top = 4,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnOpenLog.Click += (s, e) =>
            {
                try
                {
                    if (!string.IsNullOrEmpty(HZLogger.LogPath) && File.Exists(HZLogger.LogPath))
                        Process.Start("notepad.exe", HZLogger.LogPath);
                }
                catch { }
            };

            top.Resize += (s, e) =>
            {
                btnClearLog.Left = top.Width - btnClearLog.Width;
                btnCopyLog.Left = btnClearLog.Left - btnCopyLog.Width - 8;
                btnOpenLog.Left = btnCopyLog.Left - btnOpenLog.Width - 8;
            };
            top.Controls.AddRange(new Control[] { title, btnOpenLog, btnCopyLog, btnClearLog });

            // Compact Hook Diagnostics Strip
            Panel diagWrap = new Panel { Dock = DockStyle.Top, Height = 50, BackColor = HypersTheme.BgWindow, Padding = new Padding(0, 0, 0, 10) };
            HypersCard diagCard = new HypersCard { Dock = DockStyle.Fill, FillColor = HypersTheme.BgCard, BorderColor = HypersTheme.Border, CornerRadius = 8, Padding = new Padding(2) };
            this._lblDiagSummary = new Label
            {
                Text = $"Native shim: {(IntPtr.Size == 8 ? "HZNativeHook64.dll" : "HZNativeHook32.dll")}    Status: Idle",
                Font = HypersTheme.FontMonoSmall,
                ForeColor = HypersTheme.TextSecondary,
                BackColor = HypersTheme.BgCard,
                Dock = DockStyle.Fill,
                Padding = new Padding(12, 0, 12, 0),
                TextAlign = ContentAlignment.MiddleLeft
            };
            diagCard.Controls.Add(this._lblDiagSummary);
            diagWrap.Controls.Add(diagCard);

            HypersCard logCard = new HypersCard
            {
                Dock = DockStyle.Fill,
                FillColor = Color.FromArgb(12, 12, 12),
                BorderColor = HypersTheme.Border,
                CornerRadius = 8,
                Padding = new Padding(14, 12, 10, 12)
            };
            this.rtbDEBUG = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(12, 12, 12),
                ForeColor = HypersTheme.TextSecondary,
                Font = HypersTheme.FontMonoSmall,
                BorderStyle = BorderStyle.None,
                ReadOnly = true
            };
            HypersTheme.ApplyDarkScrollbar(this.rtbDEBUG);
            this.rtbDEBUG.HandleCreated += (s, e) => FlushPendingLogs();
            logCard.Controls.Add(this.rtbDEBUG);

            this._pageLog.Controls.Add(logCard);
            this._pageLog.Controls.Add(diagWrap);
            this._pageLog.Controls.Add(top);
        }

        // ----------------- Lifecycle & Hook Events -----------------

        private void DLL_Form_Load(object sender, EventArgs e)
        {
            HZLogger.InstallCrashHandlers();
            string procName = Process.GetCurrentProcess().ProcessName;
            int pid = RemoteHooking.GetCurrentProcessId();
            string arch = IntPtr.Size == 8 ? "x64" : "x86";
            HZLogger.Info($"DLL_Form_Load proc={procName} pid={pid}");
            this.Init();
            this.bStartHook.Enabled = true;
            this.bStopHook.Enabled = false;
            this.Text = "HYPERS — HZPackets";
            this.ChromeSubtitle = $"{procName}.exe   PID {pid}   {arch}";
            this.Invalidate(new Rectangle(0, 0, this.Width, this.ChromeHeight));

            this.ShowDebug($"[HZ] Session attached to {procName}.exe (PID {pid}, {arch})");
            this.ShowDebug($"[HZ] Log file: {HZLogger.LogPath}");

            if (SocketSend.dtSocketBatchSend.Columns.Count == 0)
            {
                SocketSend.dtSocketBatchSend.Columns.Add("Index", typeof(int));
                SocketSend.dtSocketBatchSend.Columns.Add("Socket", typeof(int));
                SocketSend.dtSocketBatchSend.Columns.Add("Destination", typeof(string));
                SocketSend.dtSocketBatchSend.Columns.Add("Length", typeof(int));
                SocketSend.dtSocketBatchSend.Columns.Add("Data", typeof(string));
                SocketSend.dtSocketBatchSend.Columns.Add("Bytes", typeof(byte[]));
                SocketSend.dtSocketBatchSend.Columns.Add("Type", typeof(string));
            }

            this.dgSocketInfo.DataSource = this.lstRecPacket;
            this.RecSocketPacket += new SocketEvent.SocketPacketReceived(this.Event_RecSocketPacket);
            this.tSocketInfo.Enabled = true;
            this._uiReady = true;
            UpdateEmptyAndCounts();
        }

        private void DLL_Form_FormClosed(object sender, FormClosedEventArgs e)
        {
            try
            {
                this.ws.StopHook();
                LocalHook.Release();
            }
            catch (Exception ex)
            {
                this.ShowDebug("Error: " + ex.Message);
            }
            finally
            {
                if (this.bWakeUp)
                {
                    RemoteHooking.WakeUpProcess();
                    this.bWakeUp = false;
                }
            }
        }

        private void tSocketInfo_Tick(object sender, EventArgs e)
        {
            this.ws.SyncStats();
            int pending = this.ws.PendingQueueCount;
            this._lblStatTotal.Text = (this.ws.Recv_CNT + this.ws.Send_CNT).ToString("N0");
            this._lblStatSend.Text = this.ws.Send_CNT.ToString("N0");
            this._lblStatRecv.Text = this.ws.Recv_CNT.ToString("N0");
            this._lblStatBlocked.Text = this.ws.Interecept_CNT.ToString("N0");
            this._navRail.QueueBadge = SocketSend.dtSocketBatchSend.Rows.Count;
            if (!this.bgwSocketInfo.IsBusy && pending > 0)
            {
                this.bgwSocketInfo.RunWorkerAsync();
            }
        }

        private void bgwSocketInfo_DoWork(object sender, DoWorkEventArgs e)
        {
            this.ShowSocketInfo();
        }

        private void bStartHook_Click(object sender, EventArgs e)
        {
            this.Init();
            this.bStartHook.Enabled = false;
            this.bStopHook.Enabled = true;
            this._isCapturing = true;
            this.ws.StartHook();
            string diag = this.ws.GetDiagnosticSummary();
            this.ShowDebug("+ [done] Capture active | " + diag);
            UpdateCaptureStatusUi(diag);

            if (this.bWakeUp)
            {
                RemoteHooking.WakeUpProcess();
                this.bWakeUp = false;
            }
        }

        private void bStopHook_Click(object sender, EventArgs e)
        {
            this.bStartHook.Enabled = true;
            this.bStopHook.Enabled = false;
            this._isCapturing = false;
            this.ws.StopHook();
            string diag = this.ws.GetDiagnosticSummary();
            this.ShowDebug("[HZ] Capture stopped.");
            UpdateCaptureStatusUi(diag);
        }

        private void UpdateCaptureStatusUi(string diag)
        {
            this._lblStatusState.Text = _isCapturing ? "Capturing" : "Idle";
            this._lblStatusState.ForeColor = _isCapturing ? HypersTheme.AccentCyan : HypersTheme.TextMuted;
            this._statusBar.Invalidate();

            string arch = IntPtr.Size == 8 ? "HZNativeHook64.dll" : "HZNativeHook32.dll";
            string shortDiag = FormatShortDiag(diag);
            this._lblStatusHooks.Text = shortDiag;
            if (this._lblDiagSummary != null)
                this._lblDiagSummary.Text = $"{arch}    {(_isCapturing ? "Active" : "Idle")}    {diag}";
        }

        private static string FormatShortDiag(string diag)
        {
            if (string.IsNullOrEmpty(diag) || diag.StartsWith("native=")) return "Hooks ready";
            string wsMask = ExtractKv(diag, "mask=");
            string enetMask = ExtractKv(diag, "enetMask=");
            string drop = ExtractKv(diag, "drop=");
            string s = string.IsNullOrEmpty(wsMask) ? "WS2 active" : ("WS2 " + wsMask);
            if (!string.IsNullOrEmpty(enetMask)) s += "   ENet " + enetMask;
            if (!string.IsNullOrEmpty(drop) && drop != "0") s += "   Drop " + drop;
            return s;
        }

        private static string ExtractKv(string src, string key)
        {
            int i = src.IndexOf(key, StringComparison.OrdinalIgnoreCase);
            if (i < 0) return "";
            int start = i + key.Length;
            int end = start;
            while (end < src.Length && src[end] != ' ' && src[end] != ',' && src[end] != '|') end++;
            return src.Substring(start, end - start);
        }

        private void cbDisplay_CheckedChanged(object sender, EventArgs e)
        {
            if (!this._uiReady) return;
            this.SyncDisplayOptions();
            this.ws.PushOptionsToNative();
        }

        private void SyncDisplayOptions()
        {
            this.ws.Display_Recv = this.cbDisplay_Recv.Checked;
            this.ws.Display_RecvFrom = this.cbDisplay_RecvFrom.Checked;
            this.ws.Display_Send = this.cbDisplay_Send.Checked;
            this.ws.Display_SendTo = this.cbDisplay_SendTo.Checked;
            this.ws.Display_EnetSend = this.cbDisplay_EnetSend.Checked;
            this.ws.Display_EnetRecv = this.cbDisplay_EnetRecv.Checked;
            this.ws.Interecept_Recv = this.cbInterecept_Recv.Checked;
            this.ws.Interecept_RecvFrom = this.cbInterecept_RecvFrom.Checked;
            this.ws.Interecept_Send = this.cbInterecept_Send.Checked;
            this.ws.Interecept_SendTo = this.cbInterecept_SendTo.Checked;
        }

        private void SyncFilterOptions()
        {
            this.so.Filter_Size = this.cbFilter_Size.Checked;
            this.so.Filter_Socket = this.cbFilter_Socket.Checked;
            this.so.Filter_IP = this.cbFilter_IP.Checked;
            this.so.Filter_Packet = this.cbFilter_Packet.Checked;
            this.so.Filter_Size_From = this.txtFilter_Size_From.Text.Trim();
            this.so.Filter_Size_To = this.txtFilter_Size_To.Text.Trim();
            this.so.Filter_Socket_txt = this.txtFilter_Socket.Text.Trim();
            this.so.Filter_IP_txt = this.txtFilter_IP.Text.Trim();
            this.so.Filter_Packet_txt = this.txtFilter_Packet.Text.Trim();
        }

        private void Init()
        {
            this.SyncDisplayOptions();
            this.SyncFilterOptions();
            this.ws.Reset_CNT = this.cbReset_CNT.Checked;
            if (this.cbReset_CNT.Checked)
            {
                ClearCapturedView();
            }
        }

        private void ClearCapturedView()
        {
            this.FilterCNT = 0;
            this.PacketIndex = 0;
            this._allPackets.Clear();
            this.lstRecPacket.Clear();
            this.Select_Index = -1;
            this._hoverRowIndex = -1;
            ResetInspector();
            UpdateEmptyAndCounts();
        }

        private bool MatchesQuickFilter(SocketInfo si)
        {
            if (si == null) return false;
            string t = si.Type ?? string.Empty;
            switch (this._quickFilterTab)
            {
                case 1: if (t.IndexOf("Send", StringComparison.OrdinalIgnoreCase) < 0) return false; break;
                case 2: if (t.IndexOf("Recv", StringComparison.OrdinalIgnoreCase) < 0) return false; break;
                case 3: if (t.IndexOf("UDP",  StringComparison.OrdinalIgnoreCase) < 0) return false; break;
                case 4: if (t.IndexOf("TCP",  StringComparison.OrdinalIgnoreCase) < 0) return false; break;
                case 5: if (t.IndexOf("ENet", StringComparison.OrdinalIgnoreCase) < 0) return false; break;
            }
            if (!string.IsNullOrEmpty(this._quickSearch))
            {
                string q = this._quickSearch;
                bool hit = (si.Data != null && si.Data.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
                           (si.From != null && si.From.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
                           (si.To   != null && si.To.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
                           (si.Time != null && si.Time.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
                           (si.Type != null && si.Type.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
                           si.Socket.ToString().IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;

                if (!hit && si.Buffer != null && si.Buffer.Length > 0)
                {
                    int scanLen = Math.Min(si.Buffer.Length, 2048);
                    string ascii = Encoding.ASCII.GetString(si.Buffer, 0, scanLen);
                    if (ascii.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) hit = true;
                }
                if (!hit) return false;
            }
            return true;
        }

        private void RebuildFilteredView()
        {
            this.lstRecPacket.RaiseListChangedEvents = false;
            this.lstRecPacket.Clear();
            for (int i = 0; i < this._allPackets.Count; i++)
            {
                if (MatchesQuickFilter(this._allPackets[i]))
                {
                    this.lstRecPacket.Add(this._allPackets[i]);
                }
            }
            this.lstRecPacket.RaiseListChangedEvents = true;
            this.lstRecPacket.ResetBindings();
            UpdateEmptyAndCounts();
        }

        private void UpdateEmptyAndCounts()
        {
            int total = this._allPackets.Count;
            int shown = this.lstRecPacket.Count;

            int cSend = 0, cRecv = 0, cUdp = 0, cTcp = 0, cEnet = 0;
            for (int i = 0; i < total; i++)
            {
                string t = this._allPackets[i].Type ?? "";
                if (t.IndexOf("Send", StringComparison.OrdinalIgnoreCase) >= 0) cSend++;
                if (t.IndexOf("Recv", StringComparison.OrdinalIgnoreCase) >= 0) cRecv++;
                if (t.IndexOf("UDP",  StringComparison.OrdinalIgnoreCase) >= 0) cUdp++;
                if (t.IndexOf("TCP",  StringComparison.OrdinalIgnoreCase) >= 0) cTcp++;
                if (t.IndexOf("ENet", StringComparison.OrdinalIgnoreCase) >= 0) cEnet++;
            }
            this._quickTabs?.SetCounts(new[] { total, cSend, cRecv, cUdp, cTcp, cEnet });

            if (this._lblStatusShowing != null)
            {
                this._lblStatusShowing.Text = (shown == total)
                    ? $"{total:N0} packets"
                    : $"Showing {shown:N0} of {total:N0}";
            }

            if (this._streamEmpty != null)
            {
                if (shown == 0)
                {
                    if (total == 0)
                    {
                        this._streamEmpty.Title = "No packets captured";
                        this._streamEmpty.Subtitle = "Press Start or F5 to intercept Winsock2 and ENet traffic.";
                    }
                    else
                    {
                        this._streamEmpty.Title = "No matching packets";
                        this._streamEmpty.Subtitle = $"0 of {total:N0} captured packets match the active tab or search query.";
                    }
                    this._streamEmpty.Visible = true;
                    this._streamEmpty.Invalidate();
                }
                else
                {
                    this._streamEmpty.Visible = false;
                }
            }
        }

        // ----------------- Grid Painting & Inspector -----------------

        private void dgSocketInfo_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= this.lstRecPacket.Count) return;
            SocketInfo row = this.lstRecPacket[e.RowIndex];
            string type = row.Type ?? string.Empty;
            bool isSend = type.IndexOf("Send", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isRecv = type.IndexOf("Recv", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isEnet = type.IndexOf("ENet", StringComparison.OrdinalIgnoreCase) >= 0;

            if (e.RowIndex == _hoverRowIndex && !this.dgSocketInfo.Rows[e.RowIndex].Selected)
            {
                e.CellStyle.BackColor = HypersTheme.BgRowHover;
            }

            string colName = this.dgSocketInfo.Columns[e.ColumnIndex].Name;
            if (colName == "cIndex")
            {
                e.CellStyle.ForeColor = HypersTheme.TextMuted;
                e.CellStyle.SelectionForeColor = HypersTheme.TextSecondary;
            }
            else if (colName == "cTime")
            {
                e.CellStyle.ForeColor = HypersTheme.TextSecondary;
                e.CellStyle.SelectionForeColor = HypersTheme.TextPrimary;
            }
            else if (colName == "cSocket")
            {
                if (isEnet)
                {
                    e.Value = "ch" + row.Socket;
                    e.FormattingApplied = true;
                }
                e.CellStyle.ForeColor = isSend ? HypersTheme.SendRowText : (isRecv ? HypersTheme.RecvRowText : HypersTheme.TextSecondary);
                e.CellStyle.SelectionForeColor = HypersTheme.TextPrimary;
            }
            else if (colName == "cLen")
            {
                e.Value = row.Length + " B";
                e.FormattingApplied = true;
                e.CellStyle.ForeColor = HypersTheme.TextSecondary;
                e.CellStyle.SelectionForeColor = HypersTheme.TextPrimary;
            }
            else if (colName == "cType")
            {
                // Rendered by custom badge in CellPainting
                e.CellStyle.ForeColor = isSend ? HypersTheme.AccentRed : (isRecv ? HypersTheme.AccentLime : HypersTheme.TextPrimary);
                e.CellStyle.SelectionForeColor = e.CellStyle.ForeColor;
            }
            else
            {
                if (isSend)
                {
                    e.CellStyle.ForeColor = HypersTheme.SendRowText;
                    e.CellStyle.SelectionForeColor = HypersTheme.AccentRedSel;
                }
                else if (isRecv)
                {
                    e.CellStyle.ForeColor = HypersTheme.RecvRowText;
                    e.CellStyle.SelectionForeColor = HypersTheme.AccentLimeSel;
                }
            }
        }

        private void dgSocketInfo_CellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= this.lstRecPacket.Count) return;

            bool isSelected = this.dgSocketInfo.Rows[e.RowIndex].Selected;
            string colName = this.dgSocketInfo.Columns[e.ColumnIndex].Name;

            if (colName == "cType")
            {
                e.PaintBackground(e.CellBounds, isSelected);
                SocketInfo row = this.lstRecPacket[e.RowIndex];
                string type = row.Type ?? "";
                bool isSend = type.IndexOf("Send", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isRecv = type.IndexOf("Recv", StringComparison.OrdinalIgnoreCase) >= 0;

                Color bg  = isSend ? HypersTheme.SendTagBg     : (isRecv ? HypersTheme.RecvTagBg     : HypersTheme.BgRaised);
                Color brd = isSend ? HypersTheme.SendTagBorder : (isRecv ? HypersTheme.RecvTagBorder : HypersTheme.Border);
                Color fg  = isSend ? HypersTheme.AccentRed     : (isRecv ? HypersTheme.AccentLime    : HypersTheme.TextPrimary);

                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                int padY = (e.CellBounds.Height - 20) / 2;
                RectangleF tagRect = new RectangleF(e.CellBounds.X + 7.5f, e.CellBounds.Y + padY + 0.5f, Math.Max(40, e.CellBounds.Width - 15f), 19f);
                using (GraphicsPath path = HypersTheme.RoundedRectF(tagRect, 4f))
                {
                    using (SolidBrush sb = new SolidBrush(bg)) g.FillPath(sb, path);
                    using (Pen bp = new Pen(brd, 1f)) g.DrawPath(bp, path);
                }

                if (isSend || isRecv)
                    DrawDirectionArrow(g, tagRect.X + 9.5f, tagRect.Y + tagRect.Height / 2f, isSend, fg);

                TextRenderer.DrawText(g, type, HypersTheme.FontSmallBold,
                    new Rectangle((int)tagRect.X + 17, (int)tagRect.Y, (int)tagRect.Width - 20, (int)tagRect.Height),
                    fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

                // Bottom row grid hairline
                g.SmoothingMode = SmoothingMode.None;
                using (Pen gp = new Pen(HypersTheme.BorderSubtle, 1f))
                    g.DrawLine(gp, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right, e.CellBounds.Bottom - 1);

                e.Handled = true;
                return;
            }

            if (e.ColumnIndex == 0 && isSelected)
            {
                e.Paint(e.CellBounds, DataGridViewPaintParts.All);
                using (SolidBrush b = new SolidBrush(HypersTheme.AccentCyan))
                    e.Graphics.FillRectangle(b, e.CellBounds.X, e.CellBounds.Y, 2, e.CellBounds.Height);
                e.Handled = true;
            }
        }

        private void dgSocketInfo_SelectionChanged(object sender, EventArgs e)
        {
            if (this.dgSocketInfo.SelectedRows.Count == 1)
            {
                this.Select_Index = this.dgSocketInfo.SelectedRows[0].Index;
                this.ShowPacketInfo();
            }
        }

        private SocketInfo GetSelectedPacket()
        {
            if (this.Select_Index >= 0 && this.Select_Index < this.lstRecPacket.Count)
                return this.lstRecPacket[this.Select_Index];
            return null;
        }

        private void ResetInspector()
        {
            this._lblInspTitle.Text = "Inspector";
            this._lblInspSub.Text = "Select a packet row to inspect payload bytes";
            this._inspDirVisible = false;
            this._inspDirTag.Invalidate();
            this._lblSocketKey.Text = "Socket";
            this._valTime.Text = "-";
            this._valProto.Text = "-";
            this._valSocket.Text = "-";
            this._valSource.Text = "-";
            this._valDest.Text = "-";
            this._valLen.Text = "-";
            this._btnInspSend.Enabled = false;
            this._btnInspQueue.Enabled = false;
            this._btnInspCopy.Enabled = false;
            this._hexView.SetData(null);
            this._rtbPayload.Clear();
        }

        private void ShowPacketInfo()
        {
            try
            {
                SocketInfo pkt = GetSelectedPacket();
                if (pkt == null) { ResetInspector(); return; }

                string type = pkt.Type ?? "";
                bool isSend = type.IndexOf("Send", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isEnet = type.IndexOf("ENet", StringComparison.OrdinalIgnoreCase) >= 0;

                this._lblInspTitle.Text = $"Packet #{pkt.Index}";
                this._lblInspSub.Text = $"{pkt.Length} bytes captured at {pkt.Time}";
                this._inspDirText = type;
                this._inspDirIsSend = isSend;
                this._inspDirVisible = true;
                this._inspDirTag.Invalidate();

                this._lblSocketKey.Text = isEnet ? "Channel" : "Socket";
                this._valTime.Text = pkt.Time ?? "-";
                this._valProto.Text = string.IsNullOrEmpty(type) ? "-" : type;
                this._valSocket.Text = pkt.Socket.ToString();
                this._valSource.Text = string.IsNullOrEmpty(pkt.From) ? "-" : pkt.From;
                this._valDest.Text = string.IsNullOrEmpty(pkt.To) ? "-" : pkt.To;
                this._valLen.Text = $"{pkt.Length} bytes";

                this._btnInspSend.Enabled = true;
                this._btnInspQueue.Enabled = true;
                this._btnInspCopy.Enabled = true;

                byte[] buf = pkt.Buffer ?? new byte[0];
                int tab = this._inspTabs.SelectedIndex;
                if (tab == 0)
                {
                    this._rtbPayload.Visible = false;
                    this._hexView.Visible = true;
                    this._hexView.SetData(buf);
                }
                else
                {
                    this._hexView.Visible = false;
                    this._rtbPayload.Visible = true;
                    this._rtbPayload.Clear();
                    this._rtbPayload.ForeColor = HypersTheme.TextPrimary;
                    switch (tab)
                    {
                        case 1: this._rtbPayload.Text = this.so.Byte_To_Hex(buf); break;
                        case 2: this._rtbPayload.Text = this.so.Byte_To_UTF8(buf); break;
                        case 3: this._rtbPayload.Text = this.so.Byte_To_Dec(buf); break;
                        case 4: this._rtbPayload.Text = this.so.Byte_To_Bin(buf); break;
                    }
                }
            }
            catch (Exception ex)
            {
                this.ShowDebug("Error: ShowPacketInfo: " + ex.Message);
            }
        }

        // ----------------- Context Menu & Actions -----------------

        private void OpenSendFormForSelected()
        {
            SocketInfo pkt = GetSelectedPacket();
            if (pkt == null) return;
            new SocketSend_Form
            {
                Send_Index = pkt.Index.ToString(),
                Send_Socket = pkt.Socket.ToString(),
                Send_Len = pkt.Length.ToString(),
                Send_IPTo = pkt.To,
                Send_Byte = pkt.Buffer,
                Send_IsEnet = !string.IsNullOrEmpty(pkt.Type) && pkt.Type.StartsWith("ENet", StringComparison.OrdinalIgnoreCase)
            }.Show();
        }

        private void AddSelectedToBatch()
        {
            SocketInfo pkt = GetSelectedPacket();
            if (pkt == null) return;
            DataRow row = SocketSend.dtSocketBatchSend.NewRow();
            row[0] = pkt.Index;
            row[1] = pkt.Socket;
            row[2] = pkt.To;
            row[3] = pkt.Length;
            row[4] = pkt.Data;
            row[5] = pkt.Buffer;
            if (SocketSend.dtSocketBatchSend.Columns.Contains("Type"))
                row[6] = (!string.IsNullOrEmpty(pkt.Type) && pkt.Type.StartsWith("ENet", StringComparison.OrdinalIgnoreCase)) ? "ENet" : "";
            SocketSend.dtSocketBatchSend.Rows.Add(row);
            this._navRail.QueueBadge = SocketSend.dtSocketBatchSend.Rows.Count;
            if (!SocketSend.bHasBatchSendForm) new SocketBatchSend_Form().Show();
        }

        private void CopySelectedHex()
        {
            SocketInfo pkt = GetSelectedPacket();
            if (pkt == null || pkt.Buffer == null) return;
            try { Clipboard.SetText(this.so.Byte_To_Hex(pkt.Buffer).Trim()); FlashCopied(); } catch { }
        }

        private void CopySelectedAscii()
        {
            SocketInfo pkt = GetSelectedPacket();
            if (pkt == null || pkt.Buffer == null) return;
            try
            {
                StringBuilder sb = new StringBuilder(pkt.Buffer.Length);
                foreach (byte b in pkt.Buffer) sb.Append((b >= 32 && b <= 126) ? (char)b : '.');
                Clipboard.SetText(sb.ToString());
                FlashCopied();
            }
            catch { }
        }

        private void cmsSocketInfo_ItemClicked(object sender, ToolStripItemClickedEventArgs e)
        {
            string text = e.ClickedItem.Text;
            if (text == "Open Send List" || text == "View Send List")
            {
                if (!SocketSend.bHasBatchSendForm) new SocketBatchSend_Form().Show();
            }
            else if (text == "Edit & Replay" || text == "Edit & Send" || text == "Send")
            {
                OpenSendFormForSelected();
            }
            else if (text == "Add to Send Queue" || text == "Add to Send List")
            {
                AddSelectedToBatch();
            }
            else if (text == "Copy Hex")
            {
                CopySelectedHex();
            }
            else if (text == "Copy ASCII")
            {
                CopySelectedAscii();
            }
            else if (text == "Filter by This Socket")
            {
                SocketInfo pkt = GetSelectedPacket();
                if (pkt != null) this._inSearch.Text = pkt.Socket.ToString();
            }
            else if (text == "Filter by This Destination")
            {
                SocketInfo pkt = GetSelectedPacket();
                if (pkt != null && !string.IsNullOrEmpty(pkt.To)) this._inSearch.Text = pkt.To;
            }
            else if (text == "Use This Socket")
            {
                SocketInfo pkt = GetSelectedPacket();
                if (pkt != null) SocketSend.iUseSocket = pkt.Socket;
            }
        }

        // ----------------- Packet Ingestion -----------------

        private void Event_RecSocketPacket(SocketInfo si)
        {
            if (this.dgSocketInfo.InvokeRequired)
            {
                this.dgSocketInfo.Invoke((MethodInvoker)delegate { AppendPacketOnUI(si); });
            }
            else
            {
                AppendPacketOnUI(si);
            }
        }

        private void AppendPacketOnUI(SocketInfo si)
        {
            TrackAutoPacket(si);
            this._allPackets.Add(si);
            if (MatchesQuickFilter(si))
            {
                this.lstRecPacket.Add(si);
                if (this._autoScroll && this.dgSocketInfo.Rows.Count > 0)
                {
                    try { this.dgSocketInfo.FirstDisplayedScrollingRowIndex = this.dgSocketInfo.Rows.Count - 1; } catch { }
                }
            }
            UpdateEmptyAndCounts();
        }

        private void ShowDebug(string sLog)
        {
            HZLogger.Info("[UI_DEBUG] " + sLog);
            if (!this.bDebug || this.IsDisposed || this.rtbDEBUG == null || this.rtbDEBUG.IsDisposed) return;

            string ts = DateTime.Now.ToString("HH:mm:ss");
            Color bodyCol = HypersTheme.TextSecondary;
            if (sLog.StartsWith("+ [done]", StringComparison.OrdinalIgnoreCase)) bodyCol = HypersTheme.AccentLime;
            else if (sLog.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0 || sLog.IndexOf("fail", StringComparison.OrdinalIgnoreCase) >= 0) bodyCol = HypersTheme.AccentRed;
            else if (sLog.StartsWith("[HZ]", StringComparison.OrdinalIgnoreCase)) bodyCol = HypersTheme.AccentCyanSoft;

            try
            {
                if (!this.rtbDEBUG.IsHandleCreated)
                {
                    lock (this._pendingLogs)
                    {
                        if (this._pendingLogs.Count < 1000)
                            this._pendingLogs.Add(Tuple.Create(ts, sLog, bodyCol));
                    }
                    return;
                }

                Action write = () =>
                {
                    if (this.rtbDEBUG.IsDisposed) return;
                    FlushPendingLogs();
                    AppendColoredLog($"[{ts}] ", HypersTheme.TextDim);
                    AppendColoredLog(sLog + "\n", bodyCol);
                    this.rtbDEBUG.ScrollToCaret();
                };

                if (this.rtbDEBUG.InvokeRequired) this.rtbDEBUG.BeginInvoke((MethodInvoker)delegate { write(); });
                else write();
            }
            catch { }
        }

        private void FlushPendingLogs()
        {
            if (this.rtbDEBUG == null || this.rtbDEBUG.IsDisposed || !this.rtbDEBUG.IsHandleCreated) return;
            List<Tuple<string, string, Color>> snapshot = null;
            lock (this._pendingLogs)
            {
                if (this._pendingLogs.Count == 0) return;
                snapshot = new List<Tuple<string, string, Color>>(this._pendingLogs);
                this._pendingLogs.Clear();
            }
            foreach (var item in snapshot)
            {
                AppendColoredLog($"[{item.Item1}] ", HypersTheme.TextDim);
                AppendColoredLog(item.Item2 + "\n", item.Item3);
            }
            this.rtbDEBUG.ScrollToCaret();
        }

        private void AppendColoredLog(string text, Color color)
        {
            int start = this.rtbDEBUG.TextLength;
            this.rtbDEBUG.AppendText(text);
            this.rtbDEBUG.Select(start, text.Length);
            this.rtbDEBUG.SelectionColor = color;
            this.rtbDEBUG.SelectionLength = 0;
        }

        private void ShowSocketInfo()
        {
            try
            {
                this.ws.DrainToQueue(200);
                List<SocketInfo> batch = new List<SocketInfo>(64);
                SocketPacket s;
                while (batch.Count < 200 && this.ws._SocketQueue.TryDequeue(out s))
                {
                    if (this.so.Filter(s))
                    {
                        int index = Interlocked.Increment(ref this.PacketIndex);
                        string rawType = s.Type;
                        int socket = s.Socket;
                        int length = s.Length;
                        byte[] buffer = s.Buffer;
                        string data;
                        if (length > this.iShowDataLen)
                        {
                            byte[] buffer2 = new byte[this.iShowDataLen];
                            Buffer.BlockCopy(buffer, 0, buffer2, 0, this.iShowDataLen);
                            data = this.so.Byte_To_Hex(buffer2) + " ...";
                        }
                        else
                        {
                            data = this.so.Byte_To_Hex(buffer);
                        }

                        string type;
                        string from = s.FromAddr;
                        string to = s.ToAddr;
                        if (rawType.Equals("R"))
                        {
                            type = s.IsUdp ? "UDP Recv" : "TCP Recv";
                            if (string.IsNullOrEmpty(from)) from = this.so.GetSocketIP(socket, "T");
                            if (string.IsNullOrEmpty(to)) to = this.so.GetSocketIP(socket, "F");
                        }
                        else if (rawType.Equals("S"))
                        {
                            type = s.IsUdp ? "UDP Send" : "TCP Send";
                            if (string.IsNullOrEmpty(from)) from = this.so.GetSocketIP(socket, "F");
                            if (string.IsNullOrEmpty(to)) to = this.so.GetSocketIP(socket, "T");
                        }
                        else if (rawType.Equals("ST"))
                        {
                            type = "UDP Send";
                            if (string.IsNullOrEmpty(from)) from = this.so.GetSocketIP(socket, "F");
                            if (string.IsNullOrEmpty(to)) to = this.so.GetSocketIP(s.Addr.sin_addr, s.Addr.sin_port);
                        }
                        else if (rawType.Equals("RF"))
                        {
                            type = "UDP Recv";
                            if (string.IsNullOrEmpty(from)) from = this.so.GetSocketIP(s.Addr.sin_addr, s.Addr.sin_port);
                            if (string.IsNullOrEmpty(to)) to = this.so.GetSocketIP(socket, "F");
                        }
                        else if (rawType.Equals("ES"))
                        {
                            type = "ENet Send";
                        }
                        else if (rawType.Equals("ER"))
                        {
                            type = "ENet Recv";
                        }
                        else
                        {
                            type = rawType;
                        }

                        batch.Add(new SocketInfo(index, s.Time, type, socket, from, to, length, data, buffer));
                    }
                    else
                    {
                        Interlocked.Increment(ref this.FilterCNT);
                    }
                }

                if (batch.Count > 0 && !this.IsDisposed && this.dgSocketInfo.IsHandleCreated)
                {
                    this.dgSocketInfo.Invoke((MethodInvoker)delegate
                    {
                        for (int i = 0; i < batch.Count; i++)
                        {
                            if (this.RecSocketPacket != null)
                            {
                                this.RecSocketPacket(batch[i]);
                            }
                            else
                            {
                                AppendPacketOnUI(batch[i]);
                            }
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                this.ShowDebug("Error: " + ex.Message);
            }
        }
    }
}
