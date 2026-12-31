namespace KeeAgent.UI
{
  partial class KeyLocationPanel
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null)) {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(KeyLocationPanel));
            this.locationSettingsBindingSource = new System.Windows.Forms.BindingSource(this.components);
            this.locationGroupBox = new System.Windows.Forms.GroupBox();
            this.errorMessage = new KeeAgent.UI.InPlaceMessage();
            this.saveKeyToTempFileCheckBox = new System.Windows.Forms.CheckBox();
            this.attachmentComboBox = new System.Windows.Forms.ComboBox();
            this.attachmentLabel = new System.Windows.Forms.Label();
            this.attachButton = new System.Windows.Forms.Button();
            ((System.ComponentModel.ISupportInitialize)(this.locationSettingsBindingSource)).BeginInit();
            this.locationGroupBox.SuspendLayout();
            this.SuspendLayout();
            // 
            // locationSettingsBindingSource
            // 
            this.locationSettingsBindingSource.DataSource = typeof(KeeAgent.EntrySettings.LocationData);
            this.locationSettingsBindingSource.BindingComplete += new System.Windows.Forms.BindingCompleteEventHandler(this.locationSettingsBindingSource_BindingComplete);
            // 
            // locationGroupBox
            // 
            this.locationGroupBox.Controls.Add(this.attachButton);
            this.locationGroupBox.Controls.Add(this.errorMessage);
            this.locationGroupBox.Controls.Add(this.saveKeyToTempFileCheckBox);
            this.locationGroupBox.Controls.Add(this.attachmentComboBox);
            this.locationGroupBox.Controls.Add(this.attachmentLabel);
            resources.ApplyResources(this.locationGroupBox, "locationGroupBox");
            this.locationGroupBox.Name = "locationGroupBox";
            this.locationGroupBox.TabStop = false;
            // 
            // errorMessage
            // 
            this.errorMessage.BackColor = System.Drawing.Color.Transparent;
            resources.ApplyResources(this.errorMessage, "errorMessage");
            this.errorMessage.Name = "errorMessage";
            this.errorMessage.StockIcon = KeeAgent.UI.SystemIcon.StockIconId.Warning;
            // 
            // saveKeyToTempFileCheckBox
            // 
            resources.ApplyResources(this.saveKeyToTempFileCheckBox, "saveKeyToTempFileCheckBox");
            this.saveKeyToTempFileCheckBox.DataBindings.Add(new System.Windows.Forms.Binding("Checked", this.locationSettingsBindingSource, "SaveAttachmentToTempFile", true));
            this.saveKeyToTempFileCheckBox.Name = "saveKeyToTempFileCheckBox";
            this.saveKeyToTempFileCheckBox.UseVisualStyleBackColor = true;
            // 
            // attachmentComboBox
            // 
            resources.ApplyResources(this.attachmentComboBox, "attachmentComboBox");
            this.attachmentComboBox.DataBindings.Add(new System.Windows.Forms.Binding("SelectedValue", this.locationSettingsBindingSource, "AttachmentName", true, System.Windows.Forms.DataSourceUpdateMode.OnPropertyChanged));
            this.attachmentComboBox.DisplayMember = "Key";
            this.attachmentComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.attachmentComboBox.FormattingEnabled = true;
            this.attachmentComboBox.Name = "attachmentComboBox";
            this.attachmentComboBox.ValueMember = "Key";
            // 
            // attachmentLabel
            // 
            resources.ApplyResources(this.attachmentLabel, "attachmentLabel");
            this.attachmentLabel.Name = "attachmentLabel";
            // 
            // attachButton
            // 
            resources.ApplyResources(this.attachButton, "attachButton");
            this.attachButton.Name = "attachButton";
            this.attachButton.UseVisualStyleBackColor = true;
            this.attachButton.Click += new System.EventHandler(this.attachButton_Click);
            // 
            // KeyLocationPanel
            // 
            resources.ApplyResources(this, "$this");
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.Controls.Add(this.locationGroupBox);
            this.Name = "KeyLocationPanel";
            ((System.ComponentModel.ISupportInitialize)(this.locationSettingsBindingSource)).EndInit();
            this.locationGroupBox.ResumeLayout(false);
            this.locationGroupBox.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.Label attachmentLabel;
        private System.Windows.Forms.GroupBox locationGroupBox;
        private System.Windows.Forms.ComboBox attachmentComboBox;
        internal System.Windows.Forms.BindingSource locationSettingsBindingSource;
        private System.Windows.Forms.CheckBox saveKeyToTempFileCheckBox;
    private InPlaceMessage errorMessage;
    private System.Windows.Forms.Button attachButton;
  }
}
