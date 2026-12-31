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
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using KeePassLib;
using SshAgentLib.Keys;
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
      public readonly ISshKey LoadedKey;
      public readonly PwDatabase Database;
      public readonly PwEntry Entry;
      public readonly int OriginalIndex;
      public readonly string RowId, Comment, Source, Algorithm, Constraints,
        Sha256Fingerprint, Md5Fingerprint, AuthorizedKey;
      public readonly bool HasPublicKeyDetails;
      public bool IsEnabled { get { return LoadedKey != null; } }
      public string Status { get { return IsEnabled ? "Enabled" : "Disabled"; } }

      public KeyRowInfo(int index, ISshKey loadedKey, PwDatabase db, PwEntry entry,
        SshPublicKey pubKey, EntrySettings settings, bool alwaysConfirm)
      {
        OriginalIndex = index;
        LoadedKey = loadedKey;
        Database = db;
        Entry = entry;
        ISshKey key = loadedKey;
        if (IsEnabled) {
          Comment = key.Comment ?? "";
          Source = key.Source;
          Constraints = LoadedConstraints(key);
        }
        else {
          Comment = pubKey == null || string.IsNullOrWhiteSpace(pubKey.Comment)
            ? entry.Strings.ReadSafe(PwDefs.TitleField) : pubKey.Comment;
          if (pubKey != null) {
            key = new SshKey(pubKey.Parameter, null, Comment, pubKey.Nonce, pubKey.Certificate, pubKey.Application);
          }
          var parts = new List<string>();
          if (settings.UseConfirmConstraintWhenAdding || alwaysConfirm) parts.Add("Confirm");
          if (settings.UseLifetimeConstraintWhenAdding) parts.Add("Lifetime (" + settings.LifetimeConstraintDuration + "s)");
          if (settings.UseDestinationConstraintWhenAdding) parts.Add(DestinationLabel(settings.DestinationConstraints == null ? 0 : settings.DestinationConstraints.Length));
          Constraints = parts.Count == 0 ? "None" : string.Join(", ", parts);
        }
        if (string.IsNullOrEmpty(Source)) {
          Source = entry == null ? "" : string.Format("{0}: {1}", db.Name, entry.GetFullPath());
        }
        HasPublicKeyDetails = key != null;
        Algorithm = key == null ? "(unavailable)" : string.Format("{0} ({1})", key.Algorithm.GetIdentifier(), key.Size);
        Sha256Fingerprint = key == null ? "" : key.GetSha256Fingerprint();
        Md5Fingerprint = key == null ? "" : BitConverter.ToString(key.GetMD5Fingerprint()).Replace('-', ':').ToLowerInvariant();
        AuthorizedKey = key == null ? "" : key.GetAuthorizedKeyString();
        RowId = entry == null ? "key:" + Sha256Fingerprint : "entry:" + BitConverter.ToString(entry.Uuid.UuidBytes);
      }

      static string DestinationLabel(int count)
      {
        return count == 0 ? "Destination" : "Destination (" + count + ")";
      }

      static string LoadedConstraints(ISshKey key)
      {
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
          parts.Add(DestinationLabel(rules == null ? 0 : rules.Count));
        }
        return parts.Count == 0 ? "None" : string.Join(", ", parts);
      }

      public string Detail(int index)
      {
        return index == 0 ? Md5Fingerprint : index == 1 ? Sha256Fingerprint : AuthorizedKey;
      }

      public bool Matches(string filter)
      {
        return filter.Length == 0 || Status.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
          Comment.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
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
        if (result == 0) {
          var left = (KeyRowInfo)((ListViewItem)x).Tag;
          var right = (KeyRowInfo)((ListViewItem)y).Tag;
          return left.OriginalIndex.CompareTo(right.OriginalIndex);
        }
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
      widths = client ? new[] { 13, 28, 37, 22 } : new[] { 11, 25, 28, 20, 16 };
      InitializeComponent();
      Icon = mono ? Properties.Resources.KeeAgent_icon_mono : Properties.Resources.KeeAgent_icon;
      Text = "Manage KeeAgent" + (client ? Translatable.TitleSuffixClientMode : Translatable.TitleSuffixAgentMode);
      refreshButton.Visible = client;
      lockToggleButton.Visible = !(ext.agent is PageantClient);
      unlockButton.Visible = client && !(ext.agent is PageantClient);
      string[] columns = client ? new[] { "Status", "Comment", "Source", "Algorithm" }
        : new[] { "Status", "Comment", "Source", "Algorithm", "Constraints" };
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
      UIUtil.SetCueBanner(searchTextBox, "Filter by status, comment, source, algorithm, or fingerprint...");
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
      ApplyFilter();
      if (!mono) UIUtil.SetSortIcon(keyListView, comparer.Column, comparer.Order);
    }

    void Reload()
    {
      rows.Clear();
      if (IsLocked) {
        ApplyFilter();
        return;
      }
      try {
        var loadedKeys = mExt.agent.ListKeys().ToList();
        var owners = loadedKeys.Select(k => mExt.TryGetRecordedEntryUuid(k.GetSha256Fingerprint())).ToArray();
        var entries = new List<Tuple<PwDatabase, PwEntry, EntrySettings>>();
        var openIds = new HashSet<PwUuid>();
        foreach (var db in mExt.pluginHost.MainWindow.DocumentManager.GetOpenDatabases()) {
          if (db == null || db.RootGroup == null) continue;
          var bin = db.RecycleBinEnabled ? db.RootGroup.FindGroup(db.RecycleBinUuid, true) : null;
          foreach (var entry in db.RootGroup.GetEntries(true)) {
            if (bin != null && entry.IsContainedIn(bin)) continue;
            EntrySettings settings;
            try { settings = entry.GetKeeAgentSettings(); }
            catch (Exception ex) {
              Debug.WriteLine(ex.Message);
              continue;
            }
            if (!settings.AllowUseOfSshKey) continue;
            entries.Add(Tuple.Create(db, entry, settings));
            openIds.Add(entry.Uuid);
          }
        }

        // Reserve recorded keys only for eligible entries, regardless of entry order.
        foreach (var candidate in entries) {
          var entry = candidate.Item2;
          SshPublicKey pubKey = null;
          try { pubKey = entry.TryGetSshPublicKey(); }
          catch (Exception ex) { Debug.WriteLine(ex.Message); }

          int match = -1;
          for (int i = 0; i < loadedKeys.Count; i++) {
            if (loadedKeys[i] != null && entry.Uuid.Equals(owners[i])) {
              match = i;
              break;
            }
          }
          if (match < 0 && pubKey != null) {
            for (int i = 0; i < loadedKeys.Count; i++) {
              if (loadedKeys[i] == null || (owners[i] != null && openIds.Contains(owners[i]))) continue;
              if (pubKey.Matches(loadedKeys[i].GetPublicKeyBlob())) {
                match = i;
                break;
              }
            }
          }
          rows.Add(new KeyRowInfo(rows.Count, match < 0 ? null : loadedKeys[match],
            candidate.Item1, entry, pubKey, candidate.Item3, mExt.Options.AlwaysConfirm));
          if (match >= 0) loadedKeys[match] = null;
        }
        foreach (var key in loadedKeys) {
          if (key != null) rows.Add(new KeyRowInfo(rows.Count, key, null, null, null, null, false));
        }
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

    const int LVM_SETSELECTIONMARK = 0x1043;

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam);

    void ApplyFilter()
    {
      bool locked = IsLocked;
      string filter = searchTextBox.Text.Trim();
      var selected = new HashSet<string>(SelectedRows().Select(row => row.RowId));
      var focused = keyListView.FocusedItem;
      string focusedId = focused == null ? null : ((KeyRowInfo)focused.Tag).RowId;
      updating = true;
      try {
        keyListView.BeginUpdate();
        try {
          keyListView.ListViewItemSorter = null;
          keyListView.Items.Clear();
          foreach (var row in rows) {
            if (locked || !row.Matches(filter)) continue;
            string comment = string.IsNullOrEmpty(row.Comment) ? "(no comment)" : row.Comment;
            string[] cells = localAgent == null
              ? new[] { row.Status, comment, row.Source, row.Algorithm }
              : new[] { row.Status, comment, row.Source, row.Algorithm, row.Constraints };
            var item = new ListViewItem(cells) { Tag = row, ToolTipText = string.Join(Environment.NewLine, cells) };
            if (!row.IsEnabled) item.ForeColor = SystemColors.GrayText;
            keyListView.Items.Add(item);
          }
          if (comparer.Column >= 0) {
            keyListView.ListViewItemSorter = comparer;
            keyListView.Sort();
          }
          foreach (ListViewItem item in keyListView.Items) {
            string id = ((KeyRowInfo)item.Tag).RowId;
            item.Selected = selected.Contains(id);
            if (id == focusedId) item.Focused = true;
          }
          if (keyListView.FocusedItem == null && keyListView.SelectedItems.Count > 0) {
            keyListView.SelectedItems[0].Focused = true;
          }
          var focusedItem = keyListView.FocusedItem;
          if (!mono && keyListView.IsHandleCreated && focusedItem != null) {
            SendMessage(keyListView.Handle, LVM_SETSELECTIONMARK, IntPtr.Zero, (IntPtr)focusedItem.Index);
          }
        }
        finally { keyListView.EndUpdate(); }
      }
      finally { updating = false; }
      bool empty = keyListView.Items.Count == 0;
      emptyStateLabel.Text = locked ? "Agent Locked. Unlock the agent to view keys."
        : rows.Count > 0 ? "No keys match the filter."
        : localAgent == null ? "No SSH keys found in open databases or agent. Click Refresh to check again."
        : "No SSH keys found. Enable KeeAgent on a KeePass entry or click Add Key...";
      emptyStateLabel.Visible = empty;
      bool wasVisible = keyListView.Visible;
      keyListView.Visible = !empty;
      if (!wasVisible && !empty) ResizeColumns();
      lockToggleButton.Text = locked ? "Unlock Agent" : "Lock Agent";
      addKeyButton.Enabled = !locked;
      disableAllButton.Enabled = !locked && rows.Any(r => r.IsEnabled);
      UpdateSelection();
      UpdateStatus();
    }

    void UpdateSelection()
    {
      bool locked = IsLocked;
      var selectedRows = SelectedRows().ToList();
      enableKeyButton.Enabled = !locked && selectedRows.Any(r => !r.IsEnabled && r.Entry != null);
      disableKeyButton.Enabled = !locked && selectedRows.Any(r => r.IsEnabled);
      var row = !locked && selectedRows.Count == 1 ? selectedRows[0] : null;
      locateButton.Enabled = row != null && row.Entry != null;
      if (row != null && !row.HasPublicKeyDetails) row = null;
      for (int i = 0; i < detailFields.Length; i++) {
        detailFields[i].Enabled = detailButtons[i].Enabled = row != null;
        detailFields[i].Text = row == null ? "" : row.Detail(i);
      }
    }

    void UpdateStatus()
    {
      if (feedbackTimer.Enabled) return;
      int enabled = rows.Count(r => r.IsEnabled);
      string mode = localAgent == null ? "Client Mode | Lock state unknown"
        : IsLocked ? "Agent Mode | Locked" : "Agent Mode | Unlocked";
      statusLabel.Text = mode + " | " + (IsLocked ? "Keys hidden"
        : searchTextBox.Text.Trim().Length > 0
        ? string.Format("Showing {0} of {1} keys ({2} enabled)", keyListView.Items.Count, rows.Count, enabled)
        : rows.Count == 0 ? "0 keys"
        : string.Format("{0} of {1} {2} enabled", enabled, rows.Count, rows.Count == 1 ? "key" : "keys"));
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
        var details = SelectedRows().Where(r => r.HasPublicKeyDetails).Select(r => r.Detail(index)).ToArray();
        if (details.Length == 0) return;
        Clipboard.SetText(string.Join(Environment.NewLine, details));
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
      var row = SelectedRows().First();
      if ((row.Entry != null && row.Database != null && mExt.TryLocateEntry(row.Database, row.Entry)) ||
          (row.LoadedKey != null && mExt.TryLocateEntryForKey(row.LoadedKey))) Close();
      else Feedback("Matching entry not found in open databases.");
    }

    void EnableSelected()
    {
      if (IsLocked) return;
      foreach (var row in SelectedRows().Where(r => !r.IsEnabled && r.Entry != null).ToArray()) {
        try { mExt.AddEntry(row.Entry, null); }
        catch (Exception) { /* AddEntry already displayed the error. */ }
      }
      if (localAgent == null) Reload();
    }

    void DisableSelected()
    {
      if (IsLocked) return;
      foreach (var row in SelectedRows().Where(r => r.IsEnabled).ToArray()) {
        try { mExt.RemoveKey(row.LoadedKey); }
        catch (Exception ex) {
          string name = string.IsNullOrEmpty(row.Comment) ? row.Sha256Fingerprint : row.Comment;
          MessageService.ShowWarning("Could not disable " + name, ex.Message);
        }
      }
      if (localAgent == null) Reload();
    }

    void DisableAll()
    {
      if (IsLocked) return;
      string prompt = "Disable all loaded SSH keys?";
      if (rows.Any(r => r.Entry == null)) prompt += Environment.NewLine + "External keys will be removed from the agent.";
      if (!MessageService.AskYesNo(prompt, "Manage KeeAgent")) return;
      try { mExt.RemoveAllKeys(); }
      catch (Exception ex) { MessageService.ShowWarning("Could not disable all keys.", ex.Message); }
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
          if (!keyListView.Focused || !disableKeyButton.Enabled) return;
          DisableSelected();
          break;
        case Keys.Control | Keys.A:
          if (!keyListView.Focused || IsLocked) return;
          updating = true;
          try {
            foreach (ListViewItem item in keyListView.Items) item.Selected = true;
          }
          finally { updating = false; }
          UpdateSelection();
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
