namespace HZPackets
{
    partial class DLL_Form
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.bgwSocketInfo = new System.ComponentModel.BackgroundWorker();
            this.tSocketInfo = new System.Windows.Forms.Timer(this.components);
            this.bgwSocketInfo.DoWork += new System.ComponentModel.DoWorkEventHandler(this.bgwSocketInfo_DoWork);
            this.tSocketInfo.Interval = 100;
            this.tSocketInfo.Tick += new System.EventHandler(this.tSocketInfo_Tick);

            this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
            this.ClientSize = new System.Drawing.Size(1400, 780);
            this.MinimumSize = new System.Drawing.Size(1140, 640);
            this.Name = "DLL_Form";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "HYPERS — Packet Interceptor";
            this.Load += new System.EventHandler(this.DLL_Form_Load);
            this.FormClosed += new System.Windows.Forms.FormClosedEventHandler(this.DLL_Form_FormClosed);
        }

        private System.ComponentModel.BackgroundWorker bgwSocketInfo;
        private System.Windows.Forms.Timer tSocketInfo;
    }
}
