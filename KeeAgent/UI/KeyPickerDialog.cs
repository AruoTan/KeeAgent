using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using dlech.SshAgentLib;
using KeePass.UI;

namespace KeeAgent.UI
{
  internal sealed class KeyPickerDialog : Form, IGwmWindow
  {
    readonly CustomListViewEx listView = new CustomListViewEx();
    readonly Button selectButton = new Button { AutoSize = true, Text = "&Select", DialogResult = DialogResult.OK };

    public bool CanCloseWithoutDataLoss { get { return true; } }

    public IEnumerable<ISshKey> SelectedKeys {
      get { return listView.SelectedItems.Cast<ListViewItem>().Select(item => (ISshKey)item.Tag); }
    }

    public KeyPickerDialog(IEnumerable<ISshKey> keys)
    {
      if (keys == null) throw new ArgumentNullException("keys");
      SuspendLayout();
      AutoScaleDimensions = new SizeF(6F, 13F);
      AutoScaleMode = AutoScaleMode.Font;
      Text = "Select SSH Key";
      Icon = Type.GetType("Mono.Runtime") == null
        ? Properties.Resources.KeeAgent_icon : Properties.Resources.KeeAgent_icon_mono;
      Size = new Size(680, 360);
      MinimumSize = new Size(480, 260);
      StartPosition = FormStartPosition.CenterScreen;
      ShowInTaskbar = MinimizeBox = false;
      MaximizeBox = TopMost = true;

      var layout = new TableLayoutPanel {
        ColumnCount = 1, RowCount = 3, Dock = DockStyle.Fill, Padding = new Padding(9)
      };

      layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
      layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
      layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
      layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
      layout.Controls.Add(new Label {
        AutoSize = true, Text = "Select one or more SSH keys to provide to the requesting application:"
      });

      listView.Margin = new Padding(0, 6, 0, 0);
      listView.Dock = DockStyle.Fill;
      listView.View = View.Details;
      listView.FullRowSelect = listView.MultiSelect = true;
      listView.HideSelection = false;
      UIUtil.SetExplorerTheme(listView, false);
      listView.Columns.Add("Comment");
      listView.Columns.Add("Source");
      listView.Columns.Add("Algorithm");
      foreach (var key in keys) {
        var algorithm = string.Format("{0} ({1})", key.Algorithm.GetIdentifier(), key.Size);
        listView.Items.Add(new ListViewItem(new[] { key.Comment ?? "", key.Source ?? "", algorithm }) {
          Tag = key
        });
      }
      if (listView.Items.Count == 0) throw new ArgumentException("No keys supplied.", "keys");
      listView.Items[0].Selected = true;
      listView.SelectedIndexChanged += delegate { selectButton.Enabled = listView.SelectedItems.Count > 0; };
      listView.ItemActivate += delegate { selectButton.PerformClick(); };
      listView.Resize += delegate { ResizeColumns(); };
      layout.Controls.Add(listView);

      var buttons = new FlowLayoutPanel {
        AutoSize = true, Anchor = AnchorStyles.Right, WrapContents = false,
        Margin = new Padding(0, 8, 0, 0)
      };
      var cancelButton = new Button { AutoSize = true, Text = "&Cancel", DialogResult = DialogResult.Cancel };
      buttons.Controls.Add(selectButton);
      buttons.Controls.Add(cancelButton);
      layout.Controls.Add(buttons);
      AcceptButton = selectButton;
      CancelButton = cancelButton;
      Controls.Add(layout);
      ResumeLayout(true);
    }

    void ResizeColumns()
    {
      int usable = Math.Max(0, listView.ClientSize.Width - 4);
      if (!listView.Visible || usable == 0) return;
      int c0 = usable * 34 / 100;
      int c1 = usable * 36 / 100;
      listView.Columns[0].Width = c0;
      listView.Columns[1].Width = c1;
      listView.Columns[2].Width = Math.Max(60, usable - c0 - c1);
    }

    protected override void OnShown(EventArgs e)
    {
      base.OnShown(e);
      ResizeColumns();
      Activate();
      listView.Focus();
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
