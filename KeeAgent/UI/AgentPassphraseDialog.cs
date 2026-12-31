using System;
using System.Drawing;
using System.Windows.Forms;
using KeePass.UI;

namespace KeeAgent.UI
{
  internal sealed class AgentPassphraseDialog : Form, IGwmWindow
  {
    readonly SecureTextBoxEx passphraseTextBox = new SecureTextBoxEx();

    public bool CanCloseWithoutDataLoss { get { return true; } }
    public bool IsEmpty { get { return passphraseTextBox.TextEx.IsEmpty; } }

    public byte[] GetPassphraseUtf8()
    {
      return passphraseTextBox.TextEx.ReadUtf8();
    }

    public AgentPassphraseDialog(string title, string prompt)
    {
      SuspendLayout();
      Text = title;
      AutoScaleDimensions = new SizeF(6F, 13F);
      AutoScaleMode = AutoScaleMode.Font;
      FormBorderStyle = FormBorderStyle.FixedDialog;
      StartPosition = FormStartPosition.CenterParent;
      MaximizeBox = MinimizeBox = ShowInTaskbar = false;
      AutoSize = true;
      AutoSizeMode = AutoSizeMode.GrowAndShrink;
      var layout = new TableLayoutPanel {
        AutoSize = true, ColumnCount = 1, RowCount = 4, Padding = new Padding(12),
        Dock = DockStyle.Fill, MinimumSize = new Size(360, 0)
      };
      layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
      for (int i = 0; i < layout.RowCount; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
      layout.Controls.Add(new Label { Text = prompt, AutoSize = true, Margin = Padding.Empty });
      passphraseTextBox.Margin = new Padding(0, 6, 0, 6);
      passphraseTextBox.Dock = DockStyle.Fill;
      passphraseTextBox.EnableProtection(true);
      layout.Controls.Add(passphraseTextBox);
      var show = new CheckBox { Text = "Show passphrase", AutoSize = true, Margin = Padding.Empty };
      show.CheckedChanged += delegate { passphraseTextBox.EnableProtection(!show.Checked); };
      layout.Controls.Add(show);
      var buttons = new FlowLayoutPanel {
        AutoSize = true, Anchor = AnchorStyles.Right, WrapContents = false,
        Margin = new Padding(0, 8, 0, 0)
      };
      var ok = new Button { Text = "OK", AutoSize = true, DialogResult = DialogResult.OK };
      var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
      buttons.Controls.Add(ok);
      buttons.Controls.Add(cancel);
      layout.Controls.Add(buttons);
      Controls.Add(layout);
      AcceptButton = ok;
      CancelButton = cancel;
      ResumeLayout(true);
    }

    protected override void OnLoad(EventArgs e)
    {
      base.OnLoad(e);
      GlobalWindowManager.AddWindow(this, this);
    }

    protected override void OnShown(EventArgs e)
    {
      base.OnShown(e);
      passphraseTextBox.Focus();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
      GlobalWindowManager.RemoveWindow(this);
      base.OnFormClosed(e);
    }
  }
}
