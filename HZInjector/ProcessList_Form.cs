using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace HZInjector
{
    public partial class ProcessList_Form : HypersForm
    {
        private readonly List<ProcessRow> _allProcesses = new List<ProcessRow>();
        private readonly List<ProcessRow> _filteredProcesses = new List<ProcessRow>();
        private int _sortCol = 0; // 0=Name, 1=PID, 2=Arch, 3=Memory
        private bool _sortAsc = true;
        private int _hoverRow = -1;

        private HypersInput _inSearch;
        private DataGridView _dgProcesses;
        private Label lProcessCNT;
        private HypersButton bCreate;
        private HypersButton bRefresh;
        private HypersButton bSelected;

        private struct ProcessRow
        {
            public string Name;
            public int Pid;
            public string Arch;
            public long RamBytes;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr h);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWow64Process(IntPtr hProcess, out bool wow64);

        public ProcessList_Form()
        {
            this.ChromeHeight = 44;
            this.ChromeTitle = "Select Process";
            this.ShowMinimizeButton = false;
            this.KeyPreview = true;

            InitializeComponent();
            BuildModernLayout();
            this.GetProcess();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                if (this._inSearch != null && !string.IsNullOrEmpty(this._inSearch.Text))
                {
                    this._inSearch.Text = "";
                    return true;
                }
                this.Close();
                return true;
            }
            if (keyData == Keys.F5)
            {
                this.GetProcess();
                return true;
            }
            if (keyData == Keys.Enter && this._dgProcesses != null && this._dgProcesses.SelectedRows.Count == 1)
            {
                this.bSelected_Click(this, EventArgs.Empty);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void BuildModernLayout()
        {
            this.SuspendLayout();

            this._inSearch = new HypersInput
            {
                ShowSearchIcon = true,
                ShowClearButton = true,
                Placeholder = "Filter by process name or PID...",
                Location = new Point(20, 58),
                Size = new Size(540, 36)
            };
            this._inSearch.InputTextChanged += (s, e) => RenderProcessList();

            HypersCard listCard = new HypersCard
            {
                FillColor = HypersTheme.BgInput,
                BorderColor = HypersTheme.Border,
                CornerRadius = 8,
                Location = new Point(20, 106),
                Size = new Size(540, 426),
                Padding = new Padding(1)
            };

            this._dgProcesses = new DataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                MultiSelect = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoGenerateColumns = false
            };
            HypersTheme.StyleGrid(this._dgProcesses);

            DataGridViewTextBoxColumn cName = new DataGridViewTextBoxColumn { Name = "cName", HeaderText = "PROCESS", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 180, SortMode = DataGridViewColumnSortMode.Programmatic };
            DataGridViewTextBoxColumn cPid  = new DataGridViewTextBoxColumn { Name = "cPid",  HeaderText = "PID",     Width = 78, SortMode = DataGridViewColumnSortMode.Programmatic };
            DataGridViewTextBoxColumn cArch = new DataGridViewTextBoxColumn { Name = "cArch", HeaderText = "ARCH",    Width = 64, SortMode = DataGridViewColumnSortMode.Programmatic };
            DataGridViewTextBoxColumn cMem  = new DataGridViewTextBoxColumn { Name = "cMem",  HeaderText = "MEMORY",  Width = 104, SortMode = DataGridViewColumnSortMode.Programmatic };

            cPid.DefaultCellStyle.Alignment  = DataGridViewContentAlignment.MiddleRight;
            cPid.HeaderCell.Style.Alignment  = DataGridViewContentAlignment.MiddleRight;
            cPid.DefaultCellStyle.Font       = HypersTheme.FontMonoSmall;

            cArch.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            cArch.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            cArch.DefaultCellStyle.Font      = HypersTheme.FontMonoSmall;

            cMem.DefaultCellStyle.Alignment  = DataGridViewContentAlignment.MiddleRight;
            cMem.HeaderCell.Style.Alignment  = DataGridViewContentAlignment.MiddleRight;
            cMem.DefaultCellStyle.Font       = HypersTheme.FontMonoSmall;

            this._dgProcesses.Columns.AddRange(new DataGridViewColumn[] { cName, cPid, cArch, cMem });
            this._dgProcesses.ColumnHeaderMouseClick += DgProcesses_ColumnHeaderMouseClick;
            this._dgProcesses.CellFormatting += DgProcesses_CellFormatting;
            this._dgProcesses.CellPainting += DgProcesses_CellPainting;
            this._dgProcesses.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) this.bSelected_Click(s, e); };
            this._dgProcesses.CellMouseEnter += (s, e) =>
            {
                if (e.RowIndex != _hoverRow)
                {
                    int prev = _hoverRow; _hoverRow = e.RowIndex;
                    if (prev >= 0 && prev < _dgProcesses.Rows.Count) _dgProcesses.InvalidateRow(prev);
                    if (_hoverRow >= 0 && _hoverRow < _dgProcesses.Rows.Count) _dgProcesses.InvalidateRow(_hoverRow);
                }
            };
            this._dgProcesses.MouseLeave += (s, e) =>
            {
                int prev = _hoverRow; _hoverRow = -1;
                if (prev >= 0 && prev < _dgProcesses.Rows.Count) _dgProcesses.InvalidateRow(prev);
            };

            listCard.Controls.Add(this._dgProcesses);

            this.lProcessCNT = new Label
            {
                Text = "0 processes",
                Font = HypersTheme.FontMonoSmall,
                ForeColor = HypersTheme.TextMuted,
                Location = new Point(22, 556),
                AutoSize = true
            };

            this.bCreate = new HypersButton
            {
                Text = "Open .exe",
                Kind = HypersButtonKind.Secondary,
                Glyph = HypersGlyph.Folder,
                Location = new Point(254, 546),
                Size = new Size(102, 36)
            };
            this.bCreate.Click += this.bCreate_Click;

            this.bRefresh = new HypersButton
            {
                Text = "Refresh",
                Kind = HypersButtonKind.Secondary,
                Glyph = HypersGlyph.Refresh,
                Location = new Point(364, 546),
                Size = new Size(92, 36)
            };
            this.bRefresh.Click += this.bRefresh_Click;

            this.bSelected = new HypersButton
            {
                Text = "Select",
                Kind = HypersButtonKind.Primary,
                Location = new Point(464, 546),
                Size = new Size(96, 36)
            };
            this.bSelected.Click += this.bSelected_Click;

            this.Controls.AddRange(new Control[] { this._inSearch, listCard, this.lProcessCNT, this.bCreate, this.bRefresh, this.bSelected });
            this.ResumeLayout(true);
        }

        private void DgProcesses_ColumnHeaderMouseClick(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.ColumnIndex == _sortCol) _sortAsc = !_sortAsc;
            else
            {
                _sortCol = e.ColumnIndex;
                _sortAsc = (_sortCol == 0 || _sortCol == 1); // Memory defaults descending
            }
            UpdateHeaderSortGlyphs();
            RenderProcessList();
        }

        private void UpdateHeaderSortGlyphs()
        {
            string[] baseHeaders = { "PROCESS", "PID", "ARCH", "MEMORY" };
            for (int i = 0; i < baseHeaders.Length; i++)
            {
                string suffix = (i == _sortCol) ? (_sortAsc ? "  ▲" : "  ▼") : "";
                this._dgProcesses.Columns[i].HeaderText = baseHeaders[i] + suffix;
            }
        }

        private void DgProcesses_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0) return;
            if (e.RowIndex == _hoverRow && !this._dgProcesses.Rows[e.RowIndex].Selected)
                e.CellStyle.BackColor = HypersTheme.BgRowHover;

            if (e.ColumnIndex == 0)
            {
                e.CellStyle.ForeColor = HypersTheme.TextPrimary;
                e.CellStyle.SelectionForeColor = HypersTheme.TextPrimary;
            }
            else if (e.ColumnIndex == 1)
            {
                e.CellStyle.ForeColor = HypersTheme.TextSecondary;
                e.CellStyle.SelectionForeColor = HypersTheme.AccentCyan;
            }
            else if (e.ColumnIndex == 2)
            {
                string arch = e.Value as string;
                e.CellStyle.ForeColor = (arch == "x86") ? HypersTheme.AccentAmber : HypersTheme.TextMuted;
                e.CellStyle.SelectionForeColor = e.CellStyle.ForeColor;
            }
            else if (e.ColumnIndex == 3)
            {
                e.CellStyle.ForeColor = HypersTheme.TextSecondary;
                e.CellStyle.SelectionForeColor = HypersTheme.TextPrimary;
            }
        }

        private void DgProcesses_CellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex >= 0 && e.ColumnIndex == 0 && this._dgProcesses.Rows[e.RowIndex].Selected)
            {
                e.Paint(e.CellBounds, DataGridViewPaintParts.All);
                using (SolidBrush b = new SolidBrush(HypersTheme.AccentCyan))
                    e.Graphics.FillRectangle(b, e.CellBounds.X, e.CellBounds.Y, 2, e.CellBounds.Height);
                e.Handled = true;
            }
        }

        private static string DetectArch(int pid)
        {
            if (!Environment.Is64BitOperatingSystem) return "x86";
            const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return "—";
            try
            {
                bool wow64;
                if (IsWow64Process(h, out wow64)) return wow64 ? "x86" : "x64";
                return "—";
            }
            finally { CloseHandle(h); }
        }

        private void bCreate_Click(object sender, EventArgs e)
        {
            OpenFileDialog dlg = new OpenFileDialog
            {
                Title = "Select the application to inject",
                Multiselect = false,
                Filter = "Applications|*.exe|All Files|*.*"
            };
            if (dlg.ShowDialog() == DialogResult.OK && !string.IsNullOrEmpty(dlg.FileName))
            {
                Program.PID = -1;
                Program.PATH = dlg.FileName;
                Program.PNAME = Path.GetFileName(Program.PATH);
                this.Close();
            }
        }

        private void bRefresh_Click(object sender, EventArgs e) => this.GetProcess();

        private void bSelected_Click(object sender, EventArgs e)
        {
            if (this._dgProcesses.SelectedRows.Count == 1)
            {
                int idx = this._dgProcesses.SelectedRows[0].Index;
                if (idx >= 0 && idx < this._filteredProcesses.Count)
                {
                    ProcessRow row = this._filteredProcesses[idx];
                    Program.PID = row.Pid;
                    Program.PNAME = row.Name;
                    this.Close();
                }
            }
            else
            {
                MessageBox.Show("Please select a process!");
            }
        }

        public void GetProcess()
        {
            this._allProcesses.Clear();
            foreach (Process p in Process.GetProcesses())
            {
                try
                {
                    this._allProcesses.Add(new ProcessRow
                    {
                        Name = p.ProcessName,
                        Pid = p.Id,
                        Arch = DetectArch(p.Id),
                        RamBytes = p.WorkingSet64
                    });
                }
                catch { }
            }
            UpdateHeaderSortGlyphs();
            RenderProcessList();
        }

        private void RenderProcessList()
        {
            string q = (this._inSearch != null) ? this._inSearch.Text.Trim() : string.Empty;
            this._filteredProcesses.Clear();
            foreach (ProcessRow r in this._allProcesses)
            {
                if (!string.IsNullOrEmpty(q) &&
                    r.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 &&
                    r.Pid.ToString().IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                this._filteredProcesses.Add(r);
            }

            this._filteredProcesses.Sort((a, b) =>
            {
                int cmp;
                switch (_sortCol)
                {
                    case 1: cmp = a.Pid.CompareTo(b.Pid); break;
                    case 2: cmp = string.Compare(a.Arch, b.Arch, StringComparison.Ordinal); break;
                    case 3: cmp = a.RamBytes.CompareTo(b.RamBytes); break;
                    default: cmp = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase); break;
                }
                if (cmp == 0) cmp = a.Pid.CompareTo(b.Pid);
                return _sortAsc ? cmp : -cmp;
            });

            this._dgProcesses.SuspendLayout();
            this._dgProcesses.Rows.Clear();
            foreach (ProcessRow r in this._filteredProcesses)
            {
                double mb = r.RamBytes / (1024.0 * 1024.0);
                this._dgProcesses.Rows.Add(r.Name, r.Pid.ToString(), r.Arch, $"{mb:0.0} MB");
            }
            this._dgProcesses.ResumeLayout();

            this.lProcessCNT.Text = string.IsNullOrEmpty(q)
                ? $"{this._allProcesses.Count} processes"
                : $"{this._filteredProcesses.Count} of {this._allProcesses.Count} processes";
        }
    }
}
