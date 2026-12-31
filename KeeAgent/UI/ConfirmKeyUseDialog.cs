using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using dlech.SshAgentLib;
using KeePass.UI;

namespace KeeAgent.UI
{
  internal sealed class ConfirmKeyUseDialog : Form, IGwmWindow
  {
    readonly Button denyButton = new Button { AutoSize = true, Text = "&Deny", DialogResult = DialogResult.No };

    public bool CanCloseWithoutDataLoss { get { return true; } }

    public static bool Confirm(ISshKey key, Process process, string user, string fromHost, string toHost)
    {
      using (var dialog = new ConfirmKeyUseDialog(key, process, user, fromHost, toHost)) {
        return dialog.ShowDialog() == DialogResult.Yes;
      }
    }

    ConfirmKeyUseDialog(ISshKey key, Process process, string user, string fromHost, string toHost)
    {
      SuspendLayout();
      AutoScaleDimensions = new SizeF(6F, 13F);
      AutoScaleMode = AutoScaleMode.Font;
      Text = "KeeAgent - Confirm Key Use";
      Icon = Type.GetType("Mono.Runtime") == null
        ? Properties.Resources.KeeAgent_icon : Properties.Resources.KeeAgent_icon_mono;
      FormBorderStyle = FormBorderStyle.FixedDialog;
      StartPosition = FormStartPosition.CenterScreen;
      MaximizeBox = MinimizeBox = ShowInTaskbar = false;
      TopMost = AutoSize = true;
      AutoSizeMode = AutoSizeMode.GrowAndShrink;

      var layout = new TableLayoutPanel {
        ColumnCount = 1, RowCount = 3, Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(12)
      };

      layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
      layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
      layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
      layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

      string programName = "Another application";
      if (process != null) {
        try {
          programName = process.ProcessName;
          string title = process.MainWindowTitle;
          if (!string.IsNullOrEmpty(title)) programName = title + " (" + programName + ")";
        } catch (InvalidOperationException) {
          programName = "Another application";
        }
      }
      layout.Controls.Add(new Label {
        AutoSize = true, MaximumSize = new Size(460, 0), UseMnemonic = false,
        Text = programName + " has requested to use the following SSH key. Do you want to allow this?"
      });

      var details = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Fill };
      details.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
      details.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
      details.Margin = new Padding(0, 8, 0, 0);
      AddDetail(details, "Comment", key.Comment);
      AddDetail(details, "Algorithm", string.Format("{0} ({1})", key.Algorithm.GetIdentifier(), key.Size));
      AddDetail(details, "SHA256", key.GetSha256Fingerprint());
      AddDetail(details, "MD5", BitConverter.ToString(key.GetMD5Fingerprint()).Replace('-', ':').ToLowerInvariant());
      string destination = toHost;
      if (!string.IsNullOrEmpty(user)) {
        destination = string.IsNullOrEmpty(toHost) ? user : user + "@" + toHost;
      }
      if (!string.IsNullOrEmpty(fromHost)) {
        destination = string.IsNullOrEmpty(destination) ? fromHost : fromHost + " -> " + destination;
      }
      if (!string.IsNullOrEmpty(destination)) AddDetail(details, "Destination", destination);
      layout.Controls.Add(details);

      var buttons = new FlowLayoutPanel {
        AutoSize = true, Anchor = AnchorStyles.Right, WrapContents = false,
        Margin = new Padding(0, 10, 0, 0)
      };
      buttons.Controls.Add(new Button { AutoSize = true, Text = "&Allow", DialogResult = DialogResult.Yes });
      buttons.Controls.Add(denyButton);
      layout.Controls.Add(buttons);
      AcceptButton = CancelButton = denyButton;
      Controls.Add(layout);
      ResumeLayout(true);
    }

    static void AddDetail(TableLayoutPanel details, string label, string value)
    {
      details.Controls.Add(new Label {
        AutoSize = true, Text = label + ":", Anchor = AnchorStyles.Left,
        Margin = new Padding(0, 4, 8, 4)
      });
      details.Controls.Add(new TextBox {
        ReadOnly = true, Text = value ?? string.Empty, Dock = DockStyle.Fill,
        MinimumSize = new Size(360, 0), TabStop = false, Margin = new Padding(0, 2, 0, 2)
      });
    }

    protected override void OnShown(EventArgs e)
    {
      base.OnShown(e);
      Activate();
      denyButton.Focus();
    }

    protected override void OnLoad(EventArgs e)
    {
      base.OnLoad(e);
      GlobalWindowManager.AddWindow(this, this);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
      GlobalWindowManager.RemoveWindow(this);
      base.OnFormClosed(e);
    }
  }
}
