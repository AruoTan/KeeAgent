using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using KeePass.UI;

namespace KeeAgent.UI
{
  partial class ManageDialog
  {
    readonly CustomListViewEx keyListView = new CustomListViewEx();
    readonly TextBox searchTextBox = new TextBox();
    readonly Label emptyStateLabel = new Label();
    readonly Label statusLabel = SummaryLabel();
    readonly ContextMenuStrip keyMenu = new ContextMenuStrip();
    readonly TextBox[] detailFields = new TextBox[3];
    readonly Button[] detailButtons = new Button[3];
    Button addKeyButton, locateButton, enableKeyButton, disableKeyButton,
      disableAllButton, refreshButton, lockToggleButton, unlockButton, clearFilterButton;

    protected override void Dispose(bool disposing)
    {
      if (disposing) {
        Disconnect();
        keyMenu.Dispose();
      }
      base.Dispose(disposing);
    }

    static Label SummaryLabel()
    {
      return new Label {
        Dock = DockStyle.Fill, AutoEllipsis = true, UseMnemonic = false,
        TextAlign = ContentAlignment.MiddleLeft
      };
    }

    static Button AddButton(Control parent, string text, Action action)
    {
      var button = new Button { Text = text, AutoSize = true };
      if (parent is FlowLayoutPanel) {
        button.Margin = new Padding(0, 0, 6, 4);
        button.Padding = new Padding(6, 2, 6, 2);
      }
      else button.Anchor = AnchorStyles.Right;
      if (action != null) button.Click += delegate { action(); };
      parent.Controls.Add(button);
      return button;
    }

    static TableLayoutPanel Grid(int rows, params int[] widths)
    {
      var grid = new TableLayoutPanel {
        Dock = DockStyle.Fill, AutoSize = true, Margin = Padding.Empty,
        RowCount = rows, ColumnCount = widths.Length
      };
      foreach (int width in widths) {
        grid.ColumnStyles.Add(width == 0 ? new ColumnStyle(SizeType.AutoSize)
          : new ColumnStyle(SizeType.Percent, width));
      }
      for (int i = 0; i < rows; i++) grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
      return grid;
    }

    void InitializeComponent()
    {
      SuspendLayout();
      AutoScaleDimensions = new SizeF(6F, 13F);
      AutoScaleMode = AutoScaleMode.Font;
      ClientSize = new Size(880, 540);
      MinimumSize = new Size(660, 420);
      MaximizeBox = KeyPreview = true;
      MinimizeBox = HelpButton = ShowInTaskbar = false;
      StartPosition = FormStartPosition.CenterParent;
      Padding = new Padding(12);
      KeyDown += ManageDialog_KeyDown;

      var main = Grid(5, 100);
      main.AutoSize = false;
      main.RowStyles[2] = new RowStyle(SizeType.Percent, 100);
      var sectionMargin = new Padding(0, 0, 0, 8);
      var actions = new FlowLayoutPanel {
        AutoSize = true, WrapContents = true, Dock = DockStyle.Fill, Margin = sectionMargin
      };
      addKeyButton = AddButton(actions, "Add Key...", AddKey);
      locateButton = AddButton(actions, "Locate Entry", LocateSelectedEntry);
      enableKeyButton = AddButton(actions, "Enable", EnableSelected);
      disableKeyButton = AddButton(actions, "Disable", DisableSelected);
      disableAllButton = AddButton(actions, "Disable All", DisableAll);
      refreshButton = AddButton(actions, "Refresh", Reload);
      lockToggleButton = AddButton(actions, "Lock Agent", delegate { ChangeLock(!IsLocked); });
      unlockButton = AddButton(actions, "Unlock Agent", delegate { ChangeLock(false); });
      main.Controls.Add(actions, 0, 0);

      var search = Grid(1, 100, 0);
      search.Margin = sectionMargin;
      searchTextBox.Anchor = AnchorStyles.Left | AnchorStyles.Right;
      search.Controls.Add(searchTextBox);
      clearFilterButton = AddButton(search, "Clear", ClearFilter);
      clearFilterButton.Enabled = false;
      searchTextBox.TextChanged += delegate {
        clearFilterButton.Enabled = searchTextBox.TextLength > 0;
        ApplyFilter();
      };
      main.Controls.Add(search, 0, 1);

      var panel = new Panel { Dock = DockStyle.Fill, Margin = sectionMargin };
      keyListView.Dock = DockStyle.Fill;
      keyListView.View = View.Details;
      keyListView.FullRowSelect = keyListView.MultiSelect = keyListView.ShowItemToolTips = true;
      keyListView.HideSelection = keyListView.UseCompatibleStateImageBehavior = false;
      keyListView.HeaderStyle = ColumnHeaderStyle.Clickable;
      keyListView.ClientSizeChanged += delegate { ResizeColumns(); };
      keyListView.ColumnClick += SortKeys;
      keyListView.ItemActivate += delegate { LocateSelectedEntry(); };
      keyListView.SelectedIndexChanged += delegate { if (!updating) UpdateSelection(); };
      var enable = keyMenu.Items.Add("Enable Key", null, delegate { EnableSelected(); });
      var disable = keyMenu.Items.Add("Disable Key", null, delegate { DisableSelected(); });
      keyMenu.Items.Add(new ToolStripSeparator());
      var copyPublic = keyMenu.Items.Add("Copy Public Key (authorized_keys)", null, delegate { CopySelected(2); });
      var copyMd5 = keyMenu.Items.Add("Copy MD5 Fingerprint", null, delegate { CopySelected(0); });
      var copySha = keyMenu.Items.Add("Copy SHA256 Fingerprint", null, delegate { CopySelected(1); });
      keyMenu.Items.Add(new ToolStripSeparator());
      var locate = keyMenu.Items.Add("Locate Entry in KeePass", null, delegate { LocateSelectedEntry(); });
      keyMenu.Opening += delegate(object sender, System.ComponentModel.CancelEventArgs e) {
        e.Cancel = IsLocked || keyListView.SelectedItems.Count == 0;
        enable.Enabled = enableKeyButton.Enabled;
        disable.Enabled = disableKeyButton.Enabled;
        locate.Enabled = locateButton.Enabled;
        copyPublic.Enabled = copyMd5.Enabled = copySha.Enabled =
          !e.Cancel && SelectedRows().Any(row => row.HasPublicKeyDetails);
      };
      keyListView.ContextMenuStrip = keyMenu;
      emptyStateLabel.Dock = DockStyle.Fill;
      emptyStateLabel.BorderStyle = BorderStyle.None;
      emptyStateLabel.TextAlign = ContentAlignment.MiddleCenter;
      panel.Controls.Add(keyListView);
      panel.Controls.Add(emptyStateLabel);
      main.Controls.Add(panel, 0, 2);

      var group = new GroupBox {
        Text = "Selected Key Details", Dock = DockStyle.Fill, AutoSize = true,
        Margin = sectionMargin, Padding = new Padding(8, 4, 8, 8),
        AutoSizeMode = AutoSizeMode.GrowAndShrink
      };
      var details = Grid(3, 0, 100, 0);
      var detailMargin = new Padding(3, 3, 6, 3);
      string[] captions = { "MD5:", "SHA256:", "Public Key:" };
      for (int i = 0; i < captions.Length; i++) {
        details.Controls.Add(new Label {
          Text = captions[i], Margin = detailMargin, AutoSize = true, Anchor = AnchorStyles.Left
        }, 0, i);
        int index = i;
        detailFields[i] = new TextBox {
          ReadOnly = true, Margin = detailMargin, Anchor = AnchorStyles.Left | AnchorStyles.Right
        };
        details.Controls.Add(detailFields[i], 1, i);
        detailButtons[i] = AddButton(details, "Copy", delegate { CopySelected(index); });
        detailButtons[i].Margin = detailMargin;
        details.SetCellPosition(detailButtons[i], new TableLayoutPanelCellPosition(2, i));
      }
      group.Controls.Add(details);
      main.Controls.Add(group, 0, 3);

      var footer = Grid(1, 100, 0);
      footer.Margin = new Padding(0, 4, 0, 0);
      footer.Controls.Add(statusLabel);
      var closeButton = AddButton(footer, "Close", null);
      closeButton.Padding = new Padding(12, 2, 12, 2);
      closeButton.DialogResult = DialogResult.Cancel;
      CancelButton = closeButton;
      main.Controls.Add(footer, 0, 4);
      Controls.Add(main);
      ResumeLayout(true);
    }
  }
}
