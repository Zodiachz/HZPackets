namespace HZPackets
{
    partial class SocketSend_Form
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null)) components.Dispose();
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.bgwSendPacket = new System.ComponentModel.BackgroundWorker();
            this.tSend = new System.Windows.Forms.Timer(this.components);
            this.bgwSendPacket.WorkerSupportsCancellation = true;
            this.bgwSendPacket.DoWork += new System.ComponentModel.DoWorkEventHandler(this.bgwSendPacket_DoWork);
            this.tSend.Enabled = true;
            this.tSend.Interval = 500;
            this.tSend.Tick += new System.EventHandler(this.tSend_Tick);

            this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
            this.ClientSize = new System.Drawing.Size(840, 456);
            this.Name = "SocketSend_Form";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "HYPERS — Send Packet";
            this.Load += new System.EventHandler(this.SocketSend_Form_Load);
        }

        private System.ComponentModel.BackgroundWorker bgwSendPacket;
        private System.Windows.Forms.Timer tSend;
    }
}
