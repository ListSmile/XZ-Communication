namespace XZCommunication.WinformTestApp
{
    partial class Form1
    {
        /// <summary>
        ///  Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        ///  Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        ///  Required method for Designer support - do not modify
        ///  the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            ttxt_addr = new XZCommunication.WinForms.TagTextBox();
            timer1 = new System.Windows.Forms.Timer(components);
            label1 = new Label();
            SuspendLayout();
            // 
            // ttxt_addr
            // 
            ttxt_addr.Location = new Point(88, 71);
            ttxt_addr.Name = "ttxt_addr";
            ttxt_addr.Size = new Size(541, 30);
            ttxt_addr.TabIndex = 0;
            ttxt_addr.TagPath = "PLC1.40001:int16";
            // 
            // timer1
            // 
            timer1.Enabled = true;
            timer1.Tick += timer1_Tick;
            // 
            // label1
            // 
            label1.AutoSize = true;
            label1.Location = new Point(105, 204);
            label1.Name = "label1";
            label1.Size = new Size(35, 24);
            label1.TabIndex = 1;
            label1.Text = "⚪";
            // 
            // Form1
            // 
            AutoScaleDimensions = new SizeF(11F, 24F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(800, 450);
            Controls.Add(label1);
            Controls.Add(ttxt_addr);
            Name = "Form1";
            Text = "Form1";
            Load += Form1_Load;
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private WinForms.TagTextBox ttxt_addr;
        private System.Windows.Forms.Timer timer1;
        private Label label1;
    }
}
