namespace HZPackets
{
    partial class SocketBatchSend_Form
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
            this.sfdSaveSocket = new System.Windows.Forms.SaveFileDialog();
            this.ofdLoadSocket = new System.Windows.Forms.OpenFileDialog();
            this.bgwSendPacket.WorkerSupportsCancellation = true;
            this.bgwSendPacket.DoWork += new System.ComponentModel.DoWorkEventHandler(this.bgwSendPacket_DoWork);
            this.tSend.Enabled = true;
            this.tSend.Interval = 500;
            this.tSend.Tick += new System.EventHandler(this.tSend_Tick);
            this.sfdSaveSocket.Filter = "Packet Data Files (*.txt)|*.txt";
            this.sfdSaveSocket.RestoreDirectory = true;
            this.sfdSaveSocket.Title = "Save Packet Data";
            this.ofdLoadSocket.Filter = "Packet Data Files (*.txt)|*.txt";
            this.ofdLoadSocket.RestoreDirectory = true;
            this.ofdLoadSocket.Title = "Load Packet Data";

            this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
            this.ClientSize = new System.Drawing.Size(820, 480);
            this.MinimumSize = new System.Drawing.Size(740, 400);
            this.Name = "SocketBatchSend_Form";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "HYPERS — Send List";
            this.Load += new System.EventHandler(this.SocketBatchSend_Form_Load);
            this.FormClosed += new System.Windows.Forms.FormClosedEventHandler(this.SocketBatchSend_Form_FormClosed);
        }

        private System.ComponentModel.BackgroundWorker bgwSendPacket;
        private System.Windows.Forms.Timer tSend;
        private System.Windows.Forms.SaveFileDialog sfdSaveSocket;
        private System.Windows.Forms.OpenFileDialog ofdLoadSocket;
    }
}
