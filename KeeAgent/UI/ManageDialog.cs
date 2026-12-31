//
//  ManageDialog.cs
//
//  Author(s):
//      David Lechner <david@lechnology.com>
//
//  Copyright (C) 2012-2014  David Lechner
//
//  This program is free software; you can redistribute it and/or
//  modify it under the terms of the GNU General Public License
//  as published by the Free Software Foundation; either version 2
//  of the License, or (at your option) any later version.
//
//  This program is distributed in the hope that it will be useful,
//  but WITHOUT ANY WARRANTY; without even the implied warranty of
//  MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
//  GNU General Public License for more details.
//
//  You should have received a copy of the GNU General Public License
//  along with this program; if not, see <http://www.gnu.org/licenses>

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;
using dlech.SshAgentLib;
using KeePass.UI;
using KeePassLib.Utility;

namespace KeeAgent.UI
{
  public partial class ManageDialog : Form, IGwmWindow
  {
    sealed class KeyRowInfo
    {
      public readonly ISshKey Key;
      public readonly string Comment, Source, Algorithm, Constraints,
        Sha256Fingerprint, Md5Fingerprint, AuthorizedKey;

      public KeyRowInfo(ISshKey key)
      {
        Key = key;
        Comment = key.Comment ?? "";
        Source = key.Source ?? "";
        Algorithm = string.Format("{0} ({1})", key.Algorithm.GetIdentifier(), key.Size);
        Sha256Fingerprint = key.GetSha256Fingerprint();
        Md5Fingerprint = BitConverter.ToString(key.GetMD5Fingerprint()).Replace('-', ':').ToLowerInvariant();
        AuthorizedKey = key.GetAuthorizedKeyString();
        var parts = new List<string>();
        foreach (var constraint in key.Constraints) {
          switch (constraint.Type) {
            case Agent.KeyConstraintType.SSH_AGENT_CONSTRAIN_CONFIRM:
              parts.Add("Confirm");
              break;
            case Agent.KeyConstraintType.SSH_AGENT_CONSTRAIN_LIFETIME:
              parts.Add(constraint.Data is uint ? "Lifetime (" + constraint.Data + "s)" : "Lifetime");
              break;
          }
        }
        if (key.DestinationConstraint != null) {
          var rules = key.DestinationConstraint.Constraints;
          parts.Add(rules == null || rules.Count == 0 ? "Destination" : "Destination (" + rules.Count + ")");
        }
        Constraints = parts.Count == 0 ? "None" : string.Join(", ", parts);
      }

      public string Detail(int index)
      {
        return index == 0 ? Md5Fingerprint : index == 1 ? Sha256Fingerprint : AuthorizedKey;
      }

      public bool Matches(string filter)
      {
        return filter.Length == 0 || Comment.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
          Source.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
          Algorithm.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
          Sha256Fingerprint.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
          Md5Fingerprint.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
      }
    }

    sealed class ColumnComparer : IComparer
    {
      public int Column = -1;
      public SortOrder Order;

      public int Compare(object x, object y)
      {
        int result = StringComparer.CurrentCultureIgnoreCase.Compare(
          ((ListViewItem)x).SubItems[Column].Text, ((ListViewItem)y).SubItems[Column].Text);
        return Order == SortOrder.Ascending ? result : -result;
      }
    }

    readonly KeeAgentExt mExt;
    readonly Agent localAgent;
    readonly bool mono = Type.GetType("Mono.Runtime") != null;
    readonly List<KeyRowInfo> rows = new List<KeyRowInfo>();
    readonly ColumnComparer comparer = new ColumnComparer();
    readonly int[] widths;
    Timer feedbackTimer = new Timer { Interval = 3000 };
    bool updating, resizing, registered;
    volatile bool disconnected;
    int pendingRefresh;
    bool IsLocked { get { return localAgent != null && localAgent.IsLocked; } }
    public bool CanCloseWithoutDataLoss { get { return true; } }

    public ManageDialog(KeeAgentExt ext)
    {
      mExt = ext;
      localAgent = ext.agent as Agent;
      bool client = localAgent == null;
      widths = client ? new[] { 62, 38 } : new[] { 28, 32, 22, 18 };
      InitializeComponent();
      Icon = mono ? Properties.Resources.KeeAgent_icon_mono : Properties.Resources.KeeAgent_icon;
      Text = "Manage KeeAgent" + (client ? Translatable.TitleSuffixClientMode : Translatable.TitleSuffixAgentMode);
      refreshButton.Visible = client;
      lockToggleButton.Visible = !(ext.agent is PageantClient);
      unlockButton.Visible = client && !(ext.agent is PageantClient);
      string[] columns = client ? new[] { "Comment", "Algorithm" }
        : new[] { "Comment", "Source", "Algorithm", "Constraints" };
      foreach (string name in columns) keyListView.Columns.Add(name);
      feedbackTimer.Tick += delegate {
        feedbackTimer.Stop();
        UpdateStatus();
      };
    }

    protected override void OnLoad(EventArgs e)
    {
      base.OnLoad(e);
      GlobalWindowManager.AddWindow(this, this);
      registered = true;
      UIUtil.SetCueBanner(searchTextBox, "Filter by comment, source, algorithm, or fingerprint...");
      if (!mono) UIUtil.SetExplorerTheme(keyListView, true);
      if (localAgent != null) {
        localAgent.KeyAdded += AgentChanged;
        localAgent.KeyRemoved += AgentChanged;
        localAgent.Locked += AgentChanged;
      }
      Reload();
    }

    protected override void OnShown(EventArgs e)
    {
      base.OnShown(e);
      ResizeColumns();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
      Disconnect();
      base.OnFormClosed(e);
    }

    void Disconnect()
    {
      if (disconnected) return;
      disconnected = true;
      if (localAgent != null) {
        localAgent.KeyAdded -= AgentChanged;
        localAgent.KeyRemoved -= AgentChanged;
        localAgent.Locked -= AgentChanged;
      }
      feedbackTimer.Stop();
      feedbackTimer.Dispose();
      if (registered) GlobalWindowManager.RemoveWindow(this);
    }

    void AgentChanged(object sender, EventArgs e)
    {
      if (disconnected || IsDisposed || !IsHandleCreated ||
          System.Threading.Interlocked.Exchange(ref pendingRefresh, 1) != 0) return;
      try {
        BeginInvoke((MethodInvoker)delegate {
          System.Threading.Interlocked.Exchange(ref pendingRefresh, 0);
          if (!disconnected && !IsDisposed && IsHandleCreated) Reload();
        });
      }
      catch (InvalidOperationException) {
        // The window handle may have been destroyed since the check above.
        System.Threading.Interlocked.Exchange(ref pendingRefresh, 0);
      }
    }

    void ResizeColumns()
    {
      if (!keyListView.Visible || keyListView.ClientSize.Width <= 0) return;
      if (resizing || keyListView.Columns.Count != widths.Length) return;
      resizing = true;
      try {
        int available = keyListView.ClientSize.Width - 4;
        int used = 0;
        for (int i = 0; i < widths.Length; i++) {
          int width = i == widths.Length - 1 ? available - used : available * widths[i] / 100;
          width = Math.Max(DpiUtil.ScaleIntX(60), width);
          if (keyListView.Columns[i].Width != width) keyListView.Columns[i].Width = width;
          used += width;
        }
      }
      finally { resizing = false; }
    }

    void SortKeys(object sender, ColumnClickEventArgs e)
    {
      comparer.Order = comparer.Column == e.Column && comparer.Order == SortOrder.Ascending
        ? SortOrder.Descending : SortOrder.Ascending;
      comparer.Column = e.Column;
      keyListView.ListViewItemSorter = comparer;
      keyListView.Sort();
      if (!mono) UIUtil.SetSortIcon(keyListView, comparer.Column, comparer.Order);
    }

    void Reload()
    {
      rows.Clear();
      try {
        if (!IsLocked) rows.AddRange(mExt.agent.ListKeys().Select(key => new KeyRowInfo(key)).ToArray());
      }
      catch (Exception ex) {
        Feedback("Unable to load SSH keys. " + ex.Message);
      }
      ApplyFilter();
    }

    IEnumerable<KeyRowInfo> SelectedRows()
    {
      return keyListView.SelectedItems.Cast<ListViewItem>().Select(item => (KeyRowInfo)item.Tag);
    }

    void ApplyFilter()
    {
      bool locked = IsLocked;
      string filter = searchTextBox.Text.Trim();
      var selected = new HashSet<string>(SelectedRows().Select(row => row.Sha256Fingerprint));
      updating = true;
      keyListView.BeginUpdate();
      try {
        keyListView.Items.Clear();
        foreach (var row in rows) {
          if (locked || !row.Matches(filter)) continue;
          string comment = string.IsNullOrEmpty(row.Comment) ? "(no comment)" : row.Comment;
          string[] cells = localAgent == null
            ? new[] { comment, row.Algorithm }
            : new[] { comment, row.Source, row.Algorithm, row.Constraints };
          var item = new ListViewItem(cells) { Tag = row, ToolTipText = string.Join(Environment.NewLine, cells) };
          item.Selected = selected.Contains(row.Sha256Fingerprint);
          keyListView.Items.Add(item);
        }
      }
      finally {
        keyListView.EndUpdate();
        updating = false;
      }
      bool empty = keyListView.Items.Count == 0;
      emptyStateLabel.Text = locked ? "Agent Locked. Unlock the agent to view keys."
        : rows.Count > 0 ? "No keys match the filter."
        : localAgent == null ? "No keys loaded in Client Mode. Click Refresh to check again."
        : "No keys loaded. Click Add Key... to select a KeePass entry.";
      emptyStateLabel.Visible = empty;
      bool wasVisible = keyListView.Visible;
      keyListView.Visible = !empty;
      if (!wasVisible && !empty) ResizeColumns();
      lockToggleButton.Text = locked ? "Unlock Agent" : "Lock Agent";
      addKeyButton.Enabled = !locked;
      removeAllButton.Enabled = !locked && rows.Count > 0;
      UpdateSelection();
      UpdateStatus();
    }

    void UpdateSelection()
    {
      int count = IsLocked ? 0 : keyListView.SelectedItems.Count;
      removeKeyButton.Enabled = count > 0;
      locateButton.Enabled = count == 1;
      var row = count == 1 ? SelectedRows().First() : null;
      for (int i = 0; i < detailFields.Length; i++) {
        detailFields[i].Enabled = detailButtons[i].Enabled = row != null;
        detailFields[i].Text = row == null ? "" : row.Detail(i);
      }
    }

    void UpdateStatus()
    {
      if (feedbackTimer.Enabled) return;
      string mode = localAgent == null ? "Client Mode | Lock state unknown"
        : IsLocked ? "Agent Mode | Locked" : "Agent Mode | Unlocked";
      statusLabel.Text = mode + " | " + (IsLocked ? "Keys hidden"
        : searchTextBox.Text.Trim().Length > 0
        ? string.Format("Showing {0} of {1} keys", keyListView.Items.Count, rows.Count)
        : rows.Count + (rows.Count == 1 ? " key loaded" : " keys loaded"));
    }

    void Feedback(string message)
    {
      feedbackTimer.Stop();
      statusLabel.Text = message;
      feedbackTimer.Start();
    }

    void ClearFilter()
    {
      searchTextBox.Clear();
      searchTextBox.Focus();
    }

    void AddKey()
    {
      if (mExt.pluginHost.MainWindow.DocumentManager.GetOpenDatabases().Count == 0) {
        MessageService.ShowWarning("No open databases found.", "Please open or unlock a database and then try again.");
        return;
      }
      using (var picker = new EntryPickerDialog(mExt, !(mExt.agent is PageantClient))) {
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        try {
          mExt.AddEntry(picker.SelectedEntry, picker.Constraints);
        }
        catch (Exception) {
          // AddEntry already displayed the error.
        }
      }
      if (localAgent == null) Reload();
    }

    void CopySelected(int index)
    {
      if (IsLocked || keyListView.SelectedItems.Count == 0) return;
      try {
        Clipboard.SetText(string.Join(Environment.NewLine, SelectedRows().Select(row => row.Detail(index))));
        Feedback(index == 0 ? "MD5 fingerprint copied."
          : index == 1 ? "SHA256 fingerprint copied." : "Public key copied.");
      }
      catch (Exception ex) {
        MessageService.ShowWarning("Could not copy to the clipboard.", ex.Message);
      }
    }

    void LocateSelectedEntry()
    {
      if (IsLocked || keyListView.SelectedItems.Count != 1) return;
      if (mExt.TryLocateEntryForKey(SelectedRows().First().Key)) Close();
      else Feedback("Matching entry not found in open databases.");
    }

    void RemoveSelected()
    {
      if (IsLocked) return;
      foreach (var row in SelectedRows().ToArray()) {
        try { mExt.RemoveKey(row.Key); }
        catch (Exception ex) {
          string name = string.IsNullOrEmpty(row.Comment) ? row.Sha256Fingerprint : row.Comment;
          MessageService.ShowWarning("Could not remove " + name, ex.Message);
        }
      }
      if (localAgent == null) Reload();
    }

    void RemoveAll()
    {
      if (!MessageService.AskYesNo("Remove all loaded SSH keys from the agent?", "Manage KeeAgent")) return;
      try { mExt.RemoveAllKeys(); }
      catch (Exception ex) { MessageService.ShowWarning("Could not remove all keys.", ex.Message); }
      if (localAgent == null) Reload();
    }

    void ChangeLock(bool locking)
    {
      string title = locking ? "Lock Agent" : "Unlock Agent";
      string prompt = locking ? "Choose a passphrase to lock the agent." : "Enter the agent passphrase.";
      using (var dialog = new AgentPassphraseDialog(title, prompt)) {
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        if (locking && dialog.IsEmpty && !MessageService.AskYesNo("Lock the agent with an empty passphrase?", title)) return;
        byte[] bytes = dialog.GetPassphraseUtf8();
        try {
          if (locking) mExt.agent.Lock(bytes);
          else mExt.agent.Unlock(bytes);
        }
        catch (PassphraseException) {
          MessageService.ShowWarning("The agent passphrase is incorrect.");
        }
        catch (AgentLockedException) {
          MessageService.ShowWarning(locking ? "The agent is already locked." : "The agent is not locked.");
        }
        catch (AgentFailureException) {
          MessageService.ShowWarning(locking ? "The agent refused to lock." : "Unlock failed. Check the passphrase and agent state.");
        }
        catch (Exception ex) {
          MessageService.ShowWarning("Could not change the agent lock state.", ex.Message);
        }
        finally { Array.Clear(bytes, 0, bytes.Length); }
      }
      if (localAgent == null) Reload();
    }

    // WinForms routes Escape to the cancel button before KeyDown.
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
      if (keyData == Keys.Escape && searchTextBox.Focused && searchTextBox.TextLength > 0) {
        ClearFilter();
        return true;
      }
      return base.ProcessCmdKey(ref msg, keyData);
    }

    void ManageDialog_KeyDown(object sender, KeyEventArgs e)
    {
      switch (e.KeyData) {
        case Keys.Control | Keys.F:
          searchTextBox.Focus();
          searchTextBox.SelectAll();
          break;
        case Keys.F5:
          Reload();
          break;
        case Keys.F1:
          Process.Start(Properties.Resources.WebHelpKeeAgentManager);
          break;
        case Keys.Delete:
          if (!keyListView.Focused || !removeKeyButton.Enabled) return;
          RemoveSelected();
          break;
        case Keys.Control | Keys.C:
          if (!keyListView.Focused || IsLocked || keyListView.SelectedItems.Count == 0) return;
          CopySelected(2);
          break;
        case Keys.Escape:
          if (!searchTextBox.Focused || searchTextBox.TextLength == 0) return;
          ClearFilter();
          break;
        default:
          return;
      }
      e.SuppressKeyPress = true;
    }
  }
}
