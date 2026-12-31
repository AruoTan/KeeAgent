namespace KeeAgent.UI
{
  partial class EntryPickerDialog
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
      this.mCancelButton = new System.Windows.Forms.Button();
      this.mOkButton = new System.Windows.Forms.Button();
      this.mTableLayoutPanel = new System.Windows.Forms.TableLayoutPanel();
      this.mConfirmCheckBox = new System.Windows.Forms.CheckBox();
      this.mLifetimePanel = new System.Windows.Forms.FlowLayoutPanel();
      this.mLifetimeCheckBox = new System.Windows.Forms.CheckBox();
      this.mLifetimeNumericUpDown = new System.Windows.Forms.NumericUpDown();
      this.mLifetimeUnitsLabel = new System.Windows.Forms.Label();
      this.mCustomTreeViewEx = new KeeAgent.UI.TreeViewEx();
      ((System.ComponentModel.ISupportInitialize)(this.mLifetimeNumericUpDown)).BeginInit();
      this.mTableLayoutPanel.SuspendLayout();
      this.SuspendLayout();
      // 
      // mCancelButton
      // 
      this.mCancelButton.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
      this.mCancelButton.DialogResult = System.Windows.Forms.DialogResult.Cancel;
      this.mCancelButton.Location = new System.Drawing.Point(292, 388);
      this.mCancelButton.Name = "mCancelButton";
      this.mCancelButton.Size = new System.Drawing.Size(75, 23);
      this.mCancelButton.TabIndex = 1;
      this.mCancelButton.Text = "Cancel";
      this.mCancelButton.UseVisualStyleBackColor = true;
      // 
      // mOkButton
      // 
      this.mOkButton.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
      this.mOkButton.DialogResult = System.Windows.Forms.DialogResult.OK;
      this.mOkButton.Location = new System.Drawing.Point(211, 388);
      this.mOkButton.Name = "mOkButton";
      this.mOkButton.Size = new System.Drawing.Size(75, 23);
      this.mOkButton.TabIndex = 2;
      this.mOkButton.Text = "OK";
      this.mOkButton.UseVisualStyleBackColor = true;
      // 
      // mTableLayoutPanel
      // 
      this.mTableLayoutPanel.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
      this.mTableLayoutPanel.AutoSize = true;
      this.mTableLayoutPanel.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
      this.mTableLayoutPanel.ColumnCount = 2;
      this.mTableLayoutPanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
      this.mTableLayoutPanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.AutoSize));
      this.mTableLayoutPanel.Controls.Add(this.mConfirmCheckBox, 0, 0);
      this.mTableLayoutPanel.Controls.Add(this.mLifetimePanel, 1, 0);
      this.mTableLayoutPanel.Location = new System.Drawing.Point(12, 356);
      this.mTableLayoutPanel.Margin = new System.Windows.Forms.Padding(0);
      this.mTableLayoutPanel.Name = "mTableLayoutPanel";
      this.mTableLayoutPanel.RowCount = 1;
      this.mTableLayoutPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
      this.mTableLayoutPanel.Size = new System.Drawing.Size(354, 20);
      this.mTableLayoutPanel.TabIndex = 3;
      // 
      // Confirmation and lifetime constraints
      mConfirmCheckBox.Text = "Require Confirmation";
      mConfirmCheckBox.AutoSize = true;
      mConfirmCheckBox.Anchor = System.Windows.Forms.AnchorStyles.Left;
      mConfirmCheckBox.UseVisualStyleBackColor = true;
      mLifetimePanel.AutoSize = true;
      mLifetimePanel.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
      mLifetimePanel.WrapContents = false;
      mLifetimePanel.Margin = System.Windows.Forms.Padding.Empty;
      mLifetimePanel.Anchor = System.Windows.Forms.AnchorStyles.Left;
      mLifetimeCheckBox.Text = "Lifetime";
      mLifetimeCheckBox.AutoSize = true;
      mLifetimeCheckBox.Margin = System.Windows.Forms.Padding.Empty;
      mLifetimeCheckBox.Anchor = System.Windows.Forms.AnchorStyles.Left;
      mLifetimeCheckBox.UseVisualStyleBackColor = true;
      mLifetimeCheckBox.CheckedChanged += mLifetimeCheckBox_CheckedChanged;
      mLifetimeNumericUpDown.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
      mLifetimeNumericUpDown.Anchor = System.Windows.Forms.AnchorStyles.Left;
      mLifetimeNumericUpDown.Minimum = 1M;
      mLifetimeNumericUpDown.Maximum = 4294967295M;
      mLifetimeNumericUpDown.Value = 600M;
      mLifetimeNumericUpDown.Width = 68;
      mLifetimeNumericUpDown.Enabled = false;
      mLifetimeUnitsLabel.Text = "seconds";
      mLifetimeUnitsLabel.AutoSize = true;
      mLifetimeUnitsLabel.Enabled = false;
      mLifetimeUnitsLabel.Margin = System.Windows.Forms.Padding.Empty;
      mLifetimeUnitsLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
      mLifetimePanel.Controls.Add(mLifetimeCheckBox);
      mLifetimePanel.Controls.Add(mLifetimeNumericUpDown);
      mLifetimePanel.Controls.Add(mLifetimeUnitsLabel);
      // 
      // mCustomTreeViewEx
      // 
      this.mCustomTreeViewEx.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
      this.mCustomTreeViewEx.Location = new System.Drawing.Point(12, 12);
      this.mCustomTreeViewEx.Name = "mCustomTreeViewEx";
      this.mCustomTreeViewEx.ShowNodeToolTips = true;
      this.mCustomTreeViewEx.Size = new System.Drawing.Size(355, 336);
      this.mCustomTreeViewEx.TabIndex = 0;
      this.mCustomTreeViewEx.AfterSelect += new System.Windows.Forms.TreeViewEventHandler(this.customTreeViewEx_AfterSelect);
      this.mCustomTreeViewEx.NodeMouseDoubleClick += new System.Windows.Forms.TreeNodeMouseClickEventHandler(this.customTreeViewEx_NodeMouseDoubleClick);
      // 
      // EntryPickerDialog
      // 
      this.AcceptButton = this.mOkButton;
      this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
      this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
      this.CancelButton = this.mCancelButton;
      this.ClientSize = new System.Drawing.Size(379, 423);
      this.Controls.Add(this.mTableLayoutPanel);
      this.Controls.Add(this.mOkButton);
      this.Controls.Add(this.mCancelButton);
      this.Controls.Add(this.mCustomTreeViewEx);
      this.HelpButton = true;
      this.MaximizeBox = false;
      this.MinimizeBox = false;
      this.Name = "EntryPickerDialog";
      this.ShowInTaskbar = false;
      this.SizeGripStyle = System.Windows.Forms.SizeGripStyle.Hide;
      this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
      this.Text = "Select Entry";
      this.HelpButtonClicked += new System.ComponentModel.CancelEventHandler(this.EntryPickerDialog_HelpButtonClicked);
      this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.EntryPickerDialog_FormClosing);
      this.HelpRequested += new System.Windows.Forms.HelpEventHandler(this.EntryPickerDialog_HelpRequested);
      ((System.ComponentModel.ISupportInitialize)(this.mLifetimeNumericUpDown)).EndInit();
      this.mTableLayoutPanel.ResumeLayout(false);
      this.mTableLayoutPanel.PerformLayout();
      this.ResumeLayout(false);
      this.PerformLayout();

    }

    #endregion

    private System.Windows.Forms.Button mCancelButton;
    private System.Windows.Forms.Button mOkButton;
    private KeeAgent.UI.TreeViewEx mCustomTreeViewEx;
    private System.Windows.Forms.TableLayoutPanel mTableLayoutPanel;
    private System.Windows.Forms.CheckBox mConfirmCheckBox;
    private System.Windows.Forms.FlowLayoutPanel mLifetimePanel;
    private System.Windows.Forms.CheckBox mLifetimeCheckBox;
    private System.Windows.Forms.NumericUpDown mLifetimeNumericUpDown;
    private System.Windows.Forms.Label mLifetimeUnitsLabel;
  }
}