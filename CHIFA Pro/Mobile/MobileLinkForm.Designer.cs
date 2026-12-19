namespace CHIFA.Pro.Mobile
{
    partial class MobileLinkForm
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
            components = new System.ComponentModel.Container();
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(MobileLinkForm));
            lblTitle = new LabelControl();
            _lblIntro = new LabelControl();
            _rdoRole = new RadioGroup();
            _qr = new PictureEdit();
            _lblCode = new LabelControl();
            _lblExpiry = new LabelControl();
            _lblStatus = new LabelControl();
            _btnNewCode = new SimpleButton();
            _btnCopy = new SimpleButton();
            lblDevices = new LabelControl();
            _lstDevices = new ListBoxControl();
            _btnRemove = new SimpleButton();
            _btnRole = new SimpleButton();
            _lblService = new LabelControl();
            _btnService = new SimpleButton();
            _btnClose = new SimpleButton();
            _clock = new System.Windows.Forms.Timer(components);
            _devicesPoll = new System.Windows.Forms.Timer(components);
            ((System.ComponentModel.ISupportInitialize)_rdoRole.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)_qr.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)_lstDevices).BeginInit();
            SuspendLayout();
            // 
            // lblTitle
            // 
            lblTitle.Appearance.Font = new Font("Segoe UI", 15F, FontStyle.Bold);
            lblTitle.Appearance.Options.UseFont = true;
            lblTitle.Location = new Point(30, 22);
            lblTitle.Margin = new Padding(4);
            lblTitle.Name = "lblTitle";
            lblTitle.Size = new Size(208, 35);
            lblTitle.TabIndex = 0;
            lblTitle.Text = "Lier un téléphone";
            // 
            // _lblIntro
            // 
            _lblIntro.Appearance.Font = new Font("Segoe UI", 9.75F);
            _lblIntro.Appearance.ForeColor = Color.DimGray;
            _lblIntro.Appearance.Options.UseFont = true;
            _lblIntro.Appearance.Options.UseForeColor = true;
            _lblIntro.Appearance.Options.UseTextOptions = true;
            _lblIntro.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
            _lblIntro.AutoSizeMode = LabelAutoSizeMode.None;
            _lblIntro.Location = new Point(30, 70);
            _lblIntro.Margin = new Padding(4);
            _lblIntro.Name = "_lblIntro";
            _lblIntro.Size = new Size(740, 52);
            _lblIntro.TabIndex = 1;
            _lblIntro.Text = "1. Sur le téléphone, scannez le QR code ou ouvrez l'adresse du site\r\n2. Saisissez le code ci-dessous. Il ne sert qu'une fois : le téléphone reste ensuite connecté.";
            //
            // _rdoRole
            //
            _rdoRole.Location = new Point(30, 130);
            _rdoRole.Margin = new Padding(4);
            _rdoRole.Name = "_rdoRole";
            _rdoRole.Properties.Appearance.Font = new Font("Segoe UI", 9.75F);
            _rdoRole.Properties.Appearance.Options.UseFont = true;
            _rdoRole.Properties.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
            _rdoRole.Properties.Columns = 2;
            _rdoRole.Size = new Size(740, 44);
            _rdoRole.TabIndex = 2;
            _rdoRole.SelectedIndexChanged += RdoRole_SelectedIndexChanged;
            //
            // _qr
            //
            _qr.Location = new Point(30, 188);
            _qr.Margin = new Padding(4);
            _qr.Name = "_qr";
            _qr.Properties.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
            _qr.Properties.ReadOnly = true;
            _qr.Properties.ShowMenu = false;
            _qr.Properties.SizeMode = DevExpress.XtraEditors.Controls.PictureSizeMode.Zoom;
            _qr.Size = new Size(238, 238);
            _qr.TabIndex = 2;
            // 
            // _lblCode
            // 
            _lblCode.Appearance.Font = new Font("Consolas", 34F, FontStyle.Bold);
            _lblCode.Appearance.ForeColor = Color.FromArgb(14, 124, 102);
            _lblCode.Appearance.Options.UseFont = true;
            _lblCode.Appearance.Options.UseForeColor = true;
            _lblCode.AutoSizeMode = LabelAutoSizeMode.None;
            _lblCode.Location = new Point(295, 200);
            _lblCode.Margin = new Padding(4);
            _lblCode.Name = "_lblCode";
            _lblCode.Size = new Size(475, 80);
            _lblCode.TabIndex = 3;
            // 
            // _lblExpiry
            // 
            _lblExpiry.Appearance.Font = new Font("Segoe UI", 9.75F);
            _lblExpiry.Appearance.Options.UseFont = true;
            _lblExpiry.AutoSizeMode = LabelAutoSizeMode.None;
            _lblExpiry.Location = new Point(300, 282);
            _lblExpiry.Margin = new Padding(4);
            _lblExpiry.Name = "_lblExpiry";
            _lblExpiry.Size = new Size(470, 28);
            _lblExpiry.TabIndex = 4;
            // 
            // _lblStatus
            // 
            _lblStatus.Appearance.Font = new Font("Segoe UI", 9.75F, FontStyle.Bold);
            _lblStatus.Appearance.Options.UseFont = true;
            _lblStatus.Appearance.Options.UseTextOptions = true;
            _lblStatus.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Top;
            _lblStatus.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
            _lblStatus.AutoSizeMode = LabelAutoSizeMode.None;
            _lblStatus.Location = new Point(300, 318);
            _lblStatus.Margin = new Padding(4);
            _lblStatus.Name = "_lblStatus";
            _lblStatus.Size = new Size(470, 55);
            _lblStatus.TabIndex = 5;
            // 
            // _btnNewCode
            // 
            _btnNewCode.Appearance.Font = new Font("Microsoft Sans Serif", 10.2F);
            _btnNewCode.Appearance.Options.UseFont = true;
            _btnNewCode.ImageOptions.Image = (Image)resources.GetObject("_btnNewCode.ImageOptions.Image");
            _btnNewCode.Location = new Point(300, 380);
            _btnNewCode.Margin = new Padding(4);
            _btnNewCode.Name = "_btnNewCode";
            _btnNewCode.Size = new Size(200, 40);
            _btnNewCode.TabIndex = 6;
            _btnNewCode.Text = "Nouveau code";
            _btnNewCode.Click += BtnNewCode_Click;
            // 
            // _btnCopy
            // 
            _btnCopy.Appearance.Font = new Font("Microsoft Sans Serif", 10.2F);
            _btnCopy.Appearance.Options.UseFont = true;
            _btnCopy.Enabled = false;
            _btnCopy.ImageOptions.Image = MobileLinkForm.CopyImage;
            _btnCopy.Location = new Point(510, 380);
            _btnCopy.Margin = new Padding(4);
            _btnCopy.Name = "_btnCopy";
            _btnCopy.Size = new Size(200, 40);
            _btnCopy.TabIndex = 13;
            _btnCopy.Text = "Copier le code";
            _btnCopy.Click += BtnCopy_Click;
            // 
            // lblDevices
            // 
            lblDevices.Appearance.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
            lblDevices.Appearance.Options.UseFont = true;
            lblDevices.Location = new Point(30, 450);
            lblDevices.Margin = new Padding(4);
            lblDevices.Name = "lblDevices";
            lblDevices.Size = new Size(131, 25);
            lblDevices.TabIndex = 7;
            lblDevices.Text = "Téléphones liés";
            // 
            // _lstDevices
            // 
            _lstDevices.Appearance.Font = new Font("Microsoft Sans Serif", 10.2F);
            _lstDevices.Appearance.Options.UseFont = true;
            _lstDevices.Location = new Point(30, 482);
            _lstDevices.Margin = new Padding(4);
            _lstDevices.Name = "_lstDevices";
            _lstDevices.Size = new Size(740, 162);
            _lstDevices.TabIndex = 8;
            _lstDevices.SelectedIndexChanged += LstDevices_SelectedIndexChanged;
            // 
            // _btnRemove
            // 
            _btnRemove.Appearance.Font = new Font("Microsoft Sans Serif", 10.2F);
            _btnRemove.Appearance.Options.UseFont = true;
            _btnRemove.Enabled = false;
            _btnRemove.ImageOptions.Image = (Image)resources.GetObject("_btnRemove.ImageOptions.Image");
            _btnRemove.Location = new Point(30, 655);
            _btnRemove.Margin = new Padding(4);
            _btnRemove.Name = "_btnRemove";
            _btnRemove.Size = new Size(238, 38);
            _btnRemove.TabIndex = 9;
            _btnRemove.Text = "Retirer ce téléphone";
            _btnRemove.Click += BtnRemove_Click;
            //
            // _btnRole
            //
            _btnRole.Appearance.Font = new Font("Microsoft Sans Serif", 10.2F);
            _btnRole.Appearance.Options.UseFont = true;
            _btnRole.Enabled = false;
            _btnRole.Location = new Point(280, 655);
            _btnRole.Margin = new Padding(4);
            _btnRole.Name = "_btnRole";
            _btnRole.Size = new Size(275, 38);
            _btnRole.TabIndex = 10;
            _btnRole.Text = "Passer en employé";
            _btnRole.Click += BtnRole_Click;
            //
            // _lblService
            // 
            _lblService.Appearance.Font = new Font("Segoe UI", 9.5F);
            _lblService.Appearance.Options.UseFont = true;
            _lblService.Appearance.Options.UseTextOptions = true;
            _lblService.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
            _lblService.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
            _lblService.AutoSizeMode = LabelAutoSizeMode.None;
            _lblService.Location = new Point(30, 705);
            _lblService.Margin = new Padding(4);
            _lblService.Name = "_lblService";
            _lblService.Size = new Size(525, 50);
            _lblService.TabIndex = 10;
            // 
            // _btnService
            // 
            _btnService.Appearance.Font = new Font("Microsoft Sans Serif", 10.2F);
            _btnService.Appearance.Options.UseFont = true;
            _btnService.ImageOptions.Image = (Image)resources.GetObject("_btnService.ImageOptions.Image");
            _btnService.Location = new Point(570, 710);
            _btnService.Margin = new Padding(4);
            _btnService.Name = "_btnService";
            _btnService.Size = new Size(200, 38);
            _btnService.TabIndex = 11;
            _btnService.Text = "Installer le service";
            _btnService.Click += BtnService_Click;
            // 
            // _btnClose
            // 
            _btnClose.Appearance.Font = new Font("Microsoft Sans Serif", 10.2F);
            _btnClose.Appearance.Options.UseFont = true;
            _btnClose.ImageOptions.Image = (Image)resources.GetObject("_btnClose.ImageOptions.Image");
            _btnClose.Location = new Point(570, 752);
            _btnClose.Margin = new Padding(4);
            _btnClose.Name = "_btnClose";
            _btnClose.Size = new Size(200, 38);
            _btnClose.TabIndex = 12;
            _btnClose.Text = "Fermer";
            _btnClose.Click += BtnClose_Click;
            // 
            // _clock
            // 
            _clock.Interval = 1000;
            _clock.Tick += Clock_Tick;
            // 
            // _devicesPoll
            // 
            _devicesPoll.Interval = 5000;
            _devicesPoll.Tick += DevicesPoll_Tick;
            // 
            // MobileLinkForm
            // 
            AutoScaleDimensions = new SizeF(120F, 120F);
            AutoScaleMode = AutoScaleMode.Dpi;
            CancelButton = _btnClose;
            ClientSize = new Size(792, 805);
            Controls.Add(lblTitle);
            Controls.Add(_lblIntro);
            Controls.Add(_rdoRole);
            Controls.Add(_qr);
            Controls.Add(_lblCode);
            Controls.Add(_lblExpiry);
            Controls.Add(_lblStatus);
            Controls.Add(_btnNewCode);
            Controls.Add(_btnCopy);
            Controls.Add(lblDevices);
            Controls.Add(_lstDevices);
            Controls.Add(_btnRemove);
            Controls.Add(_btnRole);
            Controls.Add(_lblService);
            Controls.Add(_btnService);
            Controls.Add(_btnClose);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            IconOptions.Image = (Image)resources.GetObject("MobileLinkForm.IconOptions.Image");
            Margin = new Padding(4);
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "MobileLinkForm";
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "Application mobile";
            Shown += MobileLinkForm_Shown;
            ((System.ComponentModel.ISupportInitialize)_rdoRole.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)_qr.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)_lstDevices).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        private LabelControl lblTitle;
        private LabelControl _lblIntro;
        private RadioGroup _rdoRole;
        private PictureEdit _qr;
        private LabelControl _lblCode;
        private LabelControl _lblExpiry;
        private LabelControl _lblStatus;
        private SimpleButton _btnNewCode;
        private SimpleButton _btnCopy;
        private LabelControl lblDevices;
        private ListBoxControl _lstDevices;
        private SimpleButton _btnRemove;
        private SimpleButton _btnRole;
        private LabelControl _lblService;
        private SimpleButton _btnService;
        private SimpleButton _btnClose;
        private System.Windows.Forms.Timer _clock;
        private System.Windows.Forms.Timer _devicesPoll;
    }
}
