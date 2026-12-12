namespace CHIFA.Pro.Views
{
    partial class CloseAppForm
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

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(CloseAppForm));
            picIcon = new DevExpress.XtraEditors.PictureEdit();
            lblMessage = new DevExpress.XtraEditors.LabelControl();
            btnMinimize = new DevExpress.XtraEditors.SimpleButton();
            btnExit = new DevExpress.XtraEditors.SimpleButton();
            btnCancel = new DevExpress.XtraEditors.SimpleButton();
            ((System.ComponentModel.ISupportInitialize)picIcon.Properties).BeginInit();
            SuspendLayout();
            //
            // picIcon
            //
            picIcon.EditValue = resources.GetObject("picIcon.EditValue");
            picIcon.Location = new Point(28, 24);
            picIcon.Name = "picIcon";
            picIcon.Properties.AllowFocused = false;
            picIcon.Properties.Appearance.BackColor = Color.Transparent;
            picIcon.Properties.Appearance.Options.UseBackColor = true;
            picIcon.Properties.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
            picIcon.Properties.ReadOnly = true;
            picIcon.Properties.ShowMenu = false;
            picIcon.Properties.SizeMode = DevExpress.XtraEditors.Controls.PictureSizeMode.Squeeze;
            picIcon.Size = new Size(36, 36);
            picIcon.TabIndex = 0;
            picIcon.TabStop = false;
            //
            // lblMessage
            //
            lblMessage.AllowHtmlString = true;
            lblMessage.Appearance.Options.UseTextOptions = true;
            lblMessage.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Top;
            lblMessage.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
            lblMessage.AutoSizeMode = DevExpress.XtraEditors.LabelAutoSizeMode.None;
            lblMessage.Location = new Point(84, 20);
            lblMessage.Name = "lblMessage";
            lblMessage.Size = new Size(366, 60);
            lblMessage.TabIndex = 1;
            lblMessage.Text = "<b>Voulez-vous quitter SmartCHIFA ?</b><br><br>Réduire le garde ouvert dans la zone de notification.";
            //
            // btnMinimize
            //
            btnMinimize.DialogResult = DialogResult.OK;
            btnMinimize.ImageOptions.Image = (Image)resources.GetObject("btnMinimize.ImageOptions.Image");
            btnMinimize.ImageOptions.ImageToTextAlignment = DevExpress.XtraEditors.ImageAlignToText.LeftCenter;
            btnMinimize.Location = new Point(84, 108);
            btnMinimize.Name = "btnMinimize";
            btnMinimize.Size = new Size(116, 34);
            btnMinimize.TabIndex = 2;
            btnMinimize.Text = "Réduire";
            btnMinimize.Click += btnMinimize_Click;
            //
            // btnExit
            //
            btnExit.DialogResult = DialogResult.OK;
            btnExit.ImageOptions.Image = (Image)resources.GetObject("btnExit.ImageOptions.Image");
            btnExit.ImageOptions.ImageToTextAlignment = DevExpress.XtraEditors.ImageAlignToText.LeftCenter;
            btnExit.Location = new Point(206, 108);
            btnExit.Name = "btnExit";
            btnExit.Size = new Size(116, 34);
            btnExit.TabIndex = 3;
            btnExit.Text = "Quitter";
            btnExit.Click += btnExit_Click;
            //
            // btnCancel
            //
            btnCancel.DialogResult = DialogResult.Cancel;
            btnCancel.ImageOptions.Image = (Image)resources.GetObject("btnCancel.ImageOptions.Image");
            btnCancel.ImageOptions.ImageToTextAlignment = DevExpress.XtraEditors.ImageAlignToText.LeftCenter;
            btnCancel.Location = new Point(328, 108);
            btnCancel.Name = "btnCancel";
            btnCancel.Size = new Size(116, 34);
            btnCancel.TabIndex = 4;
            btnCancel.Text = "Annuler";
            //
            // CloseAppForm
            //
            AcceptButton = btnMinimize;
            AutoScaleDimensions = new SizeF(7F, 16F);
            AutoScaleMode = AutoScaleMode.Font;
            CancelButton = btnCancel;
            ClientSize = new Size(470, 160);
            Controls.Add(btnCancel);
            Controls.Add(btnExit);
            Controls.Add(btnMinimize);
            Controls.Add(lblMessage);
            Controls.Add(picIcon);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "CloseAppForm";
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "SmartCHIFA";
            ((System.ComponentModel.ISupportInitialize)picIcon.Properties).EndInit();
            ResumeLayout(false);
        }

        #endregion

        private DevExpress.XtraEditors.PictureEdit picIcon;
        private DevExpress.XtraEditors.LabelControl lblMessage;
        private DevExpress.XtraEditors.SimpleButton btnMinimize;
        private DevExpress.XtraEditors.SimpleButton btnExit;
        private DevExpress.XtraEditors.SimpleButton btnCancel;
    }
}
