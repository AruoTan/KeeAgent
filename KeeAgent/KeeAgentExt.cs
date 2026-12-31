// SPDX-License-Identifier: GPL-2.0-only
// Copyright (c) 2012-2017,2022 David Lechner <david@lechnology.com>

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows.Forms;

using dlech.SshAgentLib;
using KeeAgent.Properties;
using KeeAgent.UI;
using KeePass.App;
using KeePass.Forms;
using KeePass.Plugins;
using KeePass.Resources;
using KeePass.UI;
using KeePass.Util;
using KeePass.Util.Spr;
using KeePassLib;
using KeePassLib.Utility;

namespace KeeAgent
{
  public sealed partial class KeeAgentExt : Plugin
  {
    internal IPluginHost pluginHost;
    internal IAgent agent;

    ToolStripMenuItem keeAgentMenuItem;
    ToolStripMenuItem notifyIconContextMenuItem;
    List<ISshKey> removeKeyList;
    UIHelper uiHelper;
    bool saveBeforeCloseQuestionMessageShown = false;
    readonly Dictionary<string, PwUuid> keyEntryUuidMap = new Dictionary<string, PwUuid>();
    Dictionary<string, string> keyFileMap = new Dictionary<string, string>();
    KeeAgentColumnProvider columnProvider;
    KeeAgentUiThread _uiThread;

    const string pluginNamespace = "KeeAgent";
    const string alwaysConfirmOptionName = pluginNamespace + ".AlwaysConfirm";
    const string showBalloonOptionName = pluginNamespace + ".ShowBalloon";
    const string agentModeOptionName = pluginNamespace + ".AgentMode";
    const string unlockOnActivityOptionName = pluginNamespace + ".UnlockOnActivity";
    const string useCygwinSocketOptionName = pluginNamespace + ".UseCygwinSocket";
    const string cygwinSocketPathOptionName = pluginNamespace + ".CygwinSocketPath";
    const string useMsysSocketOptionName = pluginNamespace + ".UseMsysSocket";
    const string msysSocketPathOptionName = pluginNamespace + ".MsysSocketPath";
    const string useWslSocketOptionName = pluginNamespace + ".UseWslSocket";
    const string wslSocketPathOptionName = pluginNamespace + ".WslSocketPath";
    const string useWindowsOpenSshPipeName = pluginNamespace + ".UseWindowsOpenSshPipe";
    const string unixSocketPathOptionName = pluginNamespace + ".UnixSocketPath";
    const string userPicksKeyOnRequestIdentitiesOptionName =
      pluginNamespace + ".UserPicksKeyOnRequestIdentities";
    const string disableKeyDecryptionProgressBarName = pluginNamespace + ".DisableKeyDecryptionProgressBar";
    const string preferSshPassphraseFieldOptionName = pluginNamespace + ".PreferSshPassphraseField";
    const string keyFilePathSprPlaceholder = @"{KEEAGENT:KEYFILEPATH}";
    const string identFileOptSprPlaceholder = @"{KEEAGENT:IDENTFILEOPT}";
    const string groupMenuItemName = "KeeAgentGroupMenuItem";
    const string entryMenuItemName = "KeeAgentEntryMenuItem";

    public Options Options { get; private set; }

    public override bool Initialize(IPluginHost host)
    {
      pluginHost = host;
      uiHelper = new UIHelper(pluginHost);
      removeKeyList = new List<ISshKey>();

      CustomResourceManager.Override(typeof(Resources));

      LoadOptions();

      var isWindows = Environment.OSVersion.Platform == PlatformID.Win32NT;
      var domainSocketPath =
        Environment.GetEnvironmentVariable(UnixClient.SshAuthSockName);
      try {
        // background UI thread breaks Mono
        if (Type.GetType("Mono.Runtime") == null) {
          _uiThread = new KeeAgentUiThread();
        }
        if (Options.AgentMode != AgentMode.Client) {
          if (isWindows) {
            // In windows, try to start an agent. If Pageant is running, we will
            // get an exception.
            try {
              var pagent = new PageantAgent();
              pagent.Locked += PageantAgent_Locked;
              pagent.KeyUsed += PageantAgent_KeyUsed;
              pagent.KeyAdded += PageantAgent_KeyAdded;
              pagent.KeyRemoved += PageantAgent_KeyRemoved;
              pagent.MessageReceived += PageantAgent_MessageReceived;
              // IMPORTANT: if you change either of these callbacks, you need
              // to make sure that they do not block the main event loop.
              if (Type.GetType("Mono.Runtime") == null) {
                pagent.FilterKeyListCallback = FilterKeyList;
                pagent.ConfirmUserPermissionCallback = ConfirmUserPermissionCallback;
              } else {
                pagent.FilterKeyListCallback = FilterKeyListMono;
                pagent.ConfirmUserPermissionCallback = ConfirmKeyUseDialog.Confirm;
              }
              agent = pagent;
              if (Options.UseCygwinSocket) {
                StartCygwinSocket();
              }
              if (Options.UseMsysSocket) {
                StartMsysSocket();
              }
              if (Options.UseWslSocket) {
                StartWslSocket();
              }
              if (Options.UseWindowsOpenSshPipe) {
                StartWindowsOpenSshPipe();
              }
            }
            catch (PageantRunningException) {
              if (Options.AgentMode != AgentMode.Auto) {
                throw;
              }
            }
          }
          else {
            // In Unix, we only try to start an agent if Agent mode was explicitly
            // selected or there is no agent running (indicated by environment variable).
            if (Options.AgentMode == AgentMode.Server || string.IsNullOrWhiteSpace(domainSocketPath)) {
              var unixAgent = new UnixAgent();
              unixAgent.Locked += PageantAgent_Locked;
              unixAgent.KeyUsed += PageantAgent_KeyUsed;
              unixAgent.KeyAdded += PageantAgent_KeyAdded;
              unixAgent.KeyRemoved += PageantAgent_KeyRemoved;
              unixAgent.MessageReceived += PageantAgent_MessageReceived;
              // IMPORTANT: if you change either of these callbacks, you need
              // to make sure that they do not block the main event loop.
              if (Type.GetType("Mono.Runtime") == null) {
                unixAgent.FilterKeyListCallback = FilterKeyList;
                unixAgent.ConfirmUserPermissionCallback = ConfirmUserPermissionCallback;
              } else {
                unixAgent.FilterKeyListCallback = FilterKeyListMono;
                unixAgent.ConfirmUserPermissionCallback = ConfirmKeyUseDialog.Confirm;
              }
              agent = unixAgent;
              if (Options.UnixSocketPath == null) {
                var autoModeMessage = Options.AgentMode == AgentMode.Auto
                  ? " to use KeeAgent in Agent mode or enable an external SSH agent in your " +
                  "desktop session manager to use KeeAgent in Client mode."
                  : ".";
                MessageService.ShowWarning("KeeAgent: No path specified for Agent socket file.",
                   "Please enter a file in the KeeAgent options (Tools > Options... > KeeAgent tab) and restart KeePass" +
                   autoModeMessage);
              }
              else {
                try {
                  var socketPath = Options.UnixSocketPath.ExpandEnvironmentVariables();
                  unixAgent.StartUnixSocket(socketPath);
                }
                catch (Exception ex) {
                  MessageService.ShowWarning(ex.Message);
                }
              }
            }
          }
        }
        if (agent == null) {
          if (isWindows) {
            agent = new PageantClient();
          }
          else {
            agent = new UnixClient();
          }
        }
        pluginHost.MainWindow.FileOpened += MainForm_FileOpened;
        pluginHost.MainWindow.FileClosingPost += MainForm_FileClosing;
        pluginHost.MainWindow.FileClosed += MainForm_FileClosed;
        // load all database that are already opened
        foreach (var database in pluginHost.MainWindow.DocumentManager.Documents) {
          MainForm_FileOpened(this, new FileOpenedEventArgs(database.Database));
        }
        AddMenuItems();
        GlobalWindowManager.WindowAdded += WindowAddedHandler;
        MessageService.MessageShowing += MessageService_MessageShowing;
        columnProvider = new KeeAgentColumnProvider(this);
        host.ColumnProviderPool.Add(columnProvider);
        SprEngine.FilterCompile += SprEngine_FilterCompile;
        SprEngine.FilterPlaceholderHints.Add(keyFilePathSprPlaceholder);
        SprEngine.FilterPlaceholderHints.Add(identFileOptSprPlaceholder);
        return true;
      }
      catch (PageantRunningException) {
        ShowPageantRunningErrorMessage();
      }
      catch (Exception ex) {
        MessageService.ShowWarning("KeeAgent failed to load:", ex.Message);
      }
      Terminate();
      return false;
    }

    private bool ConfirmUserPermissionCallback(ISshKey key, Process process, string user, string fromHost,
      string toHost)
    {
      var result = false;
      _uiThread.Invoke(() => result = ConfirmKeyUseDialog.Confirm(key, process, user, fromHost, toHost));
      return result;
    }

    public override void Terminate()
    {
      var mainWindow = pluginHost == null ? null : pluginHost.MainWindow;
      if (mainWindow != null) {
        if (mainWindow.MainMenu != null) {
          var entryMenu = mainWindow.MainMenu.Items.Find("m_menuEntry", false).SingleOrDefault() as ToolStripMenuItem;
          if (entryMenu != null) {
            entryMenu.DropDownOpening -= EntryMenu_DropDownOpening;
          }
          var groupMenu = mainWindow.MainMenu.Items.Find("m_menuGroup", false).SingleOrDefault() as ToolStripMenuItem;
          if (groupMenu != null) {
            groupMenu.DropDownOpening -= GroupMenu_DropDownOpening;
          }
        }
        if (mainWindow.EntryContextMenu != null) {
          mainWindow.EntryContextMenu.Opening -= EntryContextMenu_Opening;
        }
        if (mainWindow.GroupContextMenu != null) {
          mainWindow.GroupContextMenu.Opening -= GroupContextMenu_Opening;
        }
      }

      GlobalWindowManager.WindowAdded -= WindowAddedHandler;
      MessageService.MessageShowing -= MessageService_MessageShowing;
      SprEngine.FilterCompile -= SprEngine_FilterCompile;
      SprEngine.FilterPlaceholderHints.Remove(keyFilePathSprPlaceholder);
      SprEngine.FilterPlaceholderHints.Remove(identFileOptSprPlaceholder);
      if (columnProvider != null) {
        pluginHost.ColumnProviderPool.Remove(columnProvider);
        columnProvider.Dispose();
        columnProvider = null;
      }
      var agentModeAgent = agent as Agent;
      if (agentModeAgent != null) {
        // need to shutdown agent or app won't exit
        agentModeAgent.Dispose();
      }

      if (_uiThread != null) {
        _uiThread.Dispose();
      }
    }

    public override Image SmallIcon {
      get { return Resources.KeeAgentIcon_png; }
    }

    private void ShowPageantRunningErrorMessage()
    {
      MessageService.ShowWarning(new object[] {
                Translatable.ErrPageantRunning
            });
    }

    /// <summary>
    /// Returns url for automatic updating of plugin
    /// </summary>
    public override string UpdateUrl {
      get { return "https://updates.lechnology.com/KeePassPlugins"; }
    }

    public override ToolStripMenuItem GetMenuItem(PluginMenuType t)
    {
      switch (t) {
        case PluginMenuType.Entry:
          var loadKeyMenuItem = new ToolStripMenuItem() {
            Name = entryMenuItemName,
            Text = Translatable.LoadKeyContextMenuItem,
            Image = Resources.KeeAgentIcon_png,
            ShortcutKeys = Keys.Control | Keys.M,
          };
          loadKeyMenuItem.Click += PwEntryMenuLoadKeyItem_Clicked;
          var entryMenu = pluginHost.MainWindow.MainMenu.Items.Find("m_menuEntry", false).SingleOrDefault() as ToolStripMenuItem;
          if (entryMenu != null) {
            entryMenu.DropDownOpening -= EntryMenu_DropDownOpening;
            entryMenu.DropDownOpening += EntryMenu_DropDownOpening;
          }
          pluginHost.MainWindow.EntryContextMenu.Opening -= EntryContextMenu_Opening;
          pluginHost.MainWindow.EntryContextMenu.Opening += EntryContextMenu_Opening;
          return loadKeyMenuItem;
        case PluginMenuType.Group:
          var groupContextMenuLoadKeysMenuItem = new ToolStripMenuItem() {
            Name = groupMenuItemName,
            Text = Translatable.LoadKeysContextMenuItem,
            Image = Resources.KeeAgentIcon_png,
            ShortcutKeys = Keys.Control | Keys.M,
          };
          groupContextMenuLoadKeysMenuItem.Click += GroupContextMenuLoadKeysMenuItem_Click;
          var groupMenu = pluginHost.MainWindow.MainMenu.Items.Find("m_menuGroup", false).SingleOrDefault() as ToolStripMenuItem;
          if (groupMenu != null) {
            groupMenu.DropDownOpening -= GroupMenu_DropDownOpening;
            groupMenu.DropDownOpening += GroupMenu_DropDownOpening;
          }
          pluginHost.MainWindow.GroupContextMenu.Opening -= GroupContextMenu_Opening;
          pluginHost.MainWindow.GroupContextMenu.Opening += GroupContextMenu_Opening;
          return groupContextMenuLoadKeysMenuItem;
        case PluginMenuType.Main:
          keeAgentMenuItem = new ToolStripMenuItem();
          keeAgentMenuItem.Text = Translatable.KeeAgent;
          keeAgentMenuItem.ToolTipText = Translatable.KeeAgentMenuItemToolTip;
          keeAgentMenuItem.Image = Resources.KeeAgentIcon_png;
          keeAgentMenuItem.Click += manageKeeAgentMenuItem_Click;
          return keeAgentMenuItem;
        case PluginMenuType.Tray:
          notifyIconContextMenuItem = new ToolStripMenuItem();
          notifyIconContextMenuItem.Text = Translatable.KeeAgent;
          notifyIconContextMenuItem.ToolTipText = Translatable.KeeAgentMenuItemToolTip;
          notifyIconContextMenuItem.Image = Resources.KeeAgentIcon_png;
          notifyIconContextMenuItem.Click += manageKeeAgentMenuItem_Click;
          return notifyIconContextMenuItem;
      }

      return null;
    }

    private void EntryMenu_DropDownOpening(object sender, EventArgs e)
    {
      var menu = sender as ToolStripMenuItem;
      if (menu == null) {
        Debug.Fail("Entry menu is null");
        return;
      }
      var menuItem = menu.DropDownItems.Find(entryMenuItemName, false).SingleOrDefault() as ToolStripMenuItem;
      if (menuItem == null) {
        Debug.Fail("entryMenuItemName not found");
        return;
      }

      UpdateEntryMenuItem(menuItem, menu.DropDownItems);
    }

    private void GroupMenu_DropDownOpening(object sender, EventArgs e)
    {
      var menu = sender as ToolStripMenuItem;
      if (menu == null) {
        Debug.Fail("Group menu is null");
        return;
      }
      var menuItem = menu.DropDownItems.Find(groupMenuItemName, false).SingleOrDefault() as ToolStripMenuItem;
      if (menuItem == null) {
        Debug.Fail("groupMenuItemName not found");
        return;
      }

      UpdateGroupMenuItem(menuItem);
    }

    public void StartCygwinSocket()
    {
      var pagent = agent as PageantAgent;
      if (pagent == null)
        return;
      try {
        pagent.StopCygwinSocket();
        pagent.StartCygwinSocket(Environment.ExpandEnvironmentVariables(
          Options.CygwinSocketPath));
      }
      catch (Exception ex) {
        MessageService.ShowWarning("Failed to start Cygwin socket:",
          ex.Message);
        // TODO: show better explanation of common errors.
      }
    }

    public void StopCygwinSocket()
    {
      var pagent = agent as PageantAgent;
      if (pagent == null)
        return;
      pagent.StopCygwinSocket();
    }

    public void StartMsysSocket()
    {
      var pagent = agent as PageantAgent;
      if (pagent == null)
        return;
      try {
        pagent.StopMsysSocket();
        pagent.StartMsysSocket(Environment.ExpandEnvironmentVariables(
          Options.MsysSocketPath));
      }
      catch (Exception ex) {
        MessageService.ShowWarning("Failed to start MSYS socket:",
          ex.Message);
        // TODO: show better explanation of common errors.
      }
    }

    public void StopMsysSocket()
    {
      var pagent = agent as PageantAgent;
      if (pagent == null)
        return;
      pagent.StopMsysSocket();
    }

    public void StartWslSocket()
    {
      var pagent = agent as PageantAgent;
      if (pagent == null)
        return;
      try {
        pagent.StopWslSocket();
        try {
          pagent.StartWslSocket(Environment.ExpandEnvironmentVariables(
            Options.WslSocketPath));
        }
        catch (SocketException ex) {
          if (ex.SocketErrorCode != SocketError.AddressFamilyNotSupported) {
            throw;
          }
          // Ignore this error otherwise; UNIX sockets just aren't supported here
        }
      }
      catch (Exception ex) {
        MessageService.ShowWarning("Failed to start Wsl socket:",
          ex.Message);
        // TODO: show better explanation of common errors.
      }
    }

    public void StopWslSocket()
    {
      var pagent = agent as PageantAgent;
      if (pagent == null)
        return;
      pagent.StopWslSocket();
    }

    public void StartWindowsOpenSshPipe()
    {
      var pagent = agent as PageantAgent;
      if (pagent == null)
        return;
      try {
        pagent.StopWindowsOpenSshPipe();
        pagent.StartWindowsOpenSshPipe();
      }
      catch (PageantRunningException) {
        MessageService.ShowWarning("Windows OpenSSH agent is already running.",
          "KeeAgent cannot listen for Windows OpenSSH requests.");
      }
      catch (Exception ex) {
        MessageService.ShowWarning("Failed to start Windows OpenSSH agent:",
          ex.Message);
        // TODO: show better explanation of common errors.
      }
    }

    public void StopWindowsOpenSsh()
    {
      var pagent = agent as PageantAgent;
      if (pagent == null)
        return;
      pagent.StopWindowsOpenSshPipe();
    }

    public void StartUnixSocket()
    {
      var unixAgent = agent as UnixAgent;
      if (unixAgent == null)
        return;
      try {
        unixAgent.StopUnixSocket();
        var socketPath = Options.UnixSocketPath.ExpandEnvironmentVariables();
        unixAgent.StartUnixSocket(Environment.ExpandEnvironmentVariables(
          socketPath));
      }
      catch (Exception ex) {
        MessageService.ShowWarning("Failed to start Unix socket:",
          ex.Message);
        // TODO: show better explanation of common errors.
      }
    }

    public void StopUnixSocket()
    {
      var unixAgent = agent as UnixAgent;
      if (unixAgent == null)
        return;
      unixAgent.StopUnixSocket();
    }

    private void AddMenuItems()
    {
      /* add item to help menu */
      var foundToolstripItem = pluginHost.MainWindow.MainMenuStrip.Items.Find("m_menuHelp", false);
      if (foundToolstripItem.Length > 0) {
        var helpMenu = foundToolstripItem[0] as ToolStripMenuItem;
        var keeAgentHelpMenuItem = new ToolStripMenuItem();
        keeAgentHelpMenuItem.Text = "KeeAgent Help";
        keeAgentHelpMenuItem.Image = Resources.KeeAgentIcon_png;
        keeAgentHelpMenuItem.Click += (sender, e) => {
          Process.Start("https://keeagent.readthedocs.io");
        };
        var firstSeparatorIndex = helpMenu.DropDownItems.IndexOfKey("m_menuHelpSep0");
        helpMenu.DropDownItems.Insert(firstSeparatorIndex, keeAgentHelpMenuItem);
      }
    }

    private void EntryContextMenu_Opening(object sender, CancelEventArgs e)
    {
      var menu = sender as ContextMenuStrip;
      if (menu == null) {
        Debug.Fail("failed to get entry context menu");
        return;
      }
      var menuItem = menu.Items.Find(entryMenuItemName, false).SingleOrDefault() as ToolStripMenuItem;
      if (menuItem == null) {
        Debug.Fail("could not find entry menu item");
        return;
      }
      UpdateEntryMenuItem(menuItem, menu.Items);
    }

    private void GroupContextMenu_Opening(object sender, CancelEventArgs e)
    {
      var menu = sender as ContextMenuStrip;
      if (menu == null) {
        Debug.Fail("failed to get group context menu");
        return;
      }
      var menuItem = menu.Items.Find(groupMenuItemName, false).SingleOrDefault() as ToolStripMenuItem;
      if (menuItem == null) {
        Debug.Fail("could not find group menu item");
        return;
      }
      UpdateGroupMenuItem(menuItem);
    }

    private void UpdateGroupMenuItem(ToolStripMenuItem groupMenuItem)
    {
      groupMenuItem.Enabled = false;
      var activeDatabase = pluginHost.MainWindow.ActiveDatabase;
      if (activeDatabase == null || activeDatabase.RootGroup == null) {
        return;
      }
      var recycleBin = activeDatabase.RootGroup.FindGroup(activeDatabase.RecycleBinUuid, true);
      var selectedGroup = pluginHost.MainWindow.GetSelectedGroup();
      foreach (var entry in selectedGroup.GetEntries(true)) {
        if (activeDatabase.RecycleBinEnabled) {
          if (entry.IsContainedIn(recycleBin)) {
            continue;
          }
        }
        var settings = entry.GetKeeAgentSettings();
        if (settings.AllowUseOfSshKey) {
          groupMenuItem.Enabled = true;
          break;
        }
      }
    }

    private void GroupContextMenuLoadKeysMenuItem_Click(object sender, EventArgs e)
    {
      var activeDatabase = pluginHost.MainWindow.ActiveDatabase;
      if (activeDatabase == null || activeDatabase.RootGroup == null) {
        return;
      }
      var recycleBin = activeDatabase.RootGroup.FindGroup(activeDatabase.RecycleBinUuid, true);
      var selectedGroup = pluginHost.MainWindow.GetSelectedGroup();
      var dtNow = DateTime.UtcNow;
      foreach (var entry in selectedGroup.GetEntries(true)) {
        if (activeDatabase.RecycleBinEnabled) {
          if (entry.IsContainedIn(recycleBin)) {
            continue;
          }
        }
        if (entry.Expires && entry.ExpiryTime <= dtNow) {
          continue;
        }
        var settings = entry.GetKeeAgentSettings();
        if (settings.AllowUseOfSshKey) {
          AddEntry(entry, null);
        }
      }
    }

    private static bool HasSshKeyAttachment(PwEntry entry)
    {
      if (entry == null) {
        return false;
      }

      EntrySettings settings;
      try {
        settings = entry.GetKeeAgentSettings();
      }
      catch (Exception ex) {
        Debug.WriteLine(ex.Message);
        return false;
      }

      return settings != null && settings.AllowUseOfSshKey && settings.Location != null &&
        settings.Location.SelectedType == EntrySettings.LocationType.Attachment &&
        !string.IsNullOrWhiteSpace(settings.Location.AttachmentName) &&
        entry.Binaries != null && entry.Binaries.Get(settings.Location.AttachmentName) != null;
    }

    private void UpdateEntryMenuItem(ToolStripMenuItem entryMenuItem, ToolStripItemCollection parentItems)
    {
      entryMenuItem.Visible = false;
      entryMenuItem.Enabled = false;
      entryMenuItem.Text = Translatable.LoadKeyContextMenuItem;
      var selectedEntries = pluginHost.MainWindow.GetSelectedEntries();
      if (selectedEntries != null) {
        foreach (var entry in selectedEntries) {
          if (HasSshKeyAttachment(entry)) {
            entryMenuItem.Visible = true;
            var agentModeAgent = agent as Agent;
            if (agentModeAgent != null && agentModeAgent.IsLocked) {
              entryMenuItem.Text = Translatable.StatusLocked;
            }
            else {
              entryMenuItem.Enabled = true;
            }
            break;
          }
        }
      }
      UpdatePluginSeparatorVisibility(parentItems, entryMenuItem);
    }

    private static void UpdatePluginSeparatorVisibility(ToolStripItemCollection items, ToolStripMenuItem entryMenuItem)
    {
      if (items == null || entryMenuItem == null) {
        return;
      }
      var index = items.IndexOf(entryMenuItem);
      if (index < 0) {
        return;
      }

      for (var sepIndex = index - 1; sepIndex >= 0; sepIndex--) {
        var sep = items[sepIndex] as ToolStripSeparator;
        if (sep == null) {
          continue;
        }
        if (!string.IsNullOrEmpty(sep.Name)) {
          return;
        }

        var hasVisibleItemAfter = false;
        for (var i = sepIndex + 1; i < items.Count; i++) {
          if (items[i] is ToolStripSeparator) {
            break;
          }
          // Visible depends on the parent menu, which is still opening.
          if (items[i].Available) {
            hasVisibleItemAfter = true;
            break;
          }
        }
        sep.Visible = hasVisibleItemAfter;
        break;
      }
    }

    private void PwEntryMenuLoadKeyItem_Clicked(object sender, EventArgs e)
    {
      var selectedEntries = pluginHost.MainWindow.GetSelectedEntries();
      if (selectedEntries == null) {
        return;
      }
      foreach (var entry in selectedEntries) {
        if (HasSshKeyAttachment(entry)) {
          try {
            AddEntry(entry, null);
          }
          catch (Exception) {
            // AddEntry should have already shown error message
          }
        }
      }
    }

    private void manageKeeAgentMenuItem_Click(object sender, EventArgs e)
    {
      ShowManageDialog();
    }

    private void ShowManageDialog()
    {
      using (ManageDialog dialog = new ManageDialog(this)) {
        dialog.ShowDialog(pluginHost.MainWindow);
      }
    }

    internal void SaveGlobalOptions()
    {
      var config = pluginHost.CustomConfig;
      config.SetBool(alwaysConfirmOptionName, Options.AlwaysConfirm);
      config.SetString(showBalloonOptionName, Options.ShowBalloon.ToString());
      config.SetString(agentModeOptionName, Options.AgentMode.ToString());
      config.SetBool(unlockOnActivityOptionName, Options.UnlockOnActivity);
      config.SetBool(useCygwinSocketOptionName, Options.UseCygwinSocket);
      config.SetString(cygwinSocketPathOptionName, Options.CygwinSocketPath);
      config.SetBool(useMsysSocketOptionName, Options.UseMsysSocket);
      config.SetString(msysSocketPathOptionName, Options.MsysSocketPath);
      config.SetBool(useWslSocketOptionName, Options.UseWslSocket);
      config.SetString(wslSocketPathOptionName, Options.WslSocketPath);
      config.SetBool(useWindowsOpenSshPipeName, Options.UseWindowsOpenSshPipe);
      config.SetString(unixSocketPathOptionName, Options.UnixSocketPath);
      config.SetBool(userPicksKeyOnRequestIdentitiesOptionName,
        Options.UserPicksKeyOnRequestIdentities);
      config.SetBool(disableKeyDecryptionProgressBarName, Options.DisableKeyDecryptionProgressBar);
      config.SetBool(preferSshPassphraseFieldOptionName, Options.PreferSshPassphraseField);
    }

    private void LoadOptions()
    {
      Options = new Options();
      var config = pluginHost.CustomConfig;

      Options.AlwaysConfirm = config.GetBool(alwaysConfirmOptionName, false);
      Options.ShowBalloon = config.GetBool(showBalloonOptionName, true);
      Options.UnlockOnActivity = config.GetBool(unlockOnActivityOptionName, false);
      Options.UseCygwinSocket = config.GetBool(useCygwinSocketOptionName, false);
      Options.CygwinSocketPath = config.GetString(cygwinSocketPathOptionName);
      Options.UseMsysSocket = config.GetBool(useMsysSocketOptionName, false);
      Options.MsysSocketPath = config.GetString(msysSocketPathOptionName);
      Options.UseWslSocket = config.GetBool(useWslSocketOptionName, false);
      Options.WslSocketPath = config.GetString(wslSocketPathOptionName);
      Options.UseWindowsOpenSshPipe = config.GetBool(useWindowsOpenSshPipeName, false);
      Options.UnixSocketPath = config.GetString(unixSocketPathOptionName);
      Options.UserPicksKeyOnRequestIdentities =
        config.GetBool(userPicksKeyOnRequestIdentitiesOptionName, false);
      Options.DisableKeyDecryptionProgressBar = config.GetBool(disableKeyDecryptionProgressBarName, false);
      Options.PreferSshPassphraseField = config.GetBool(preferSshPassphraseFieldOptionName, true);

      AgentMode configAgentMode;
      if (Enum.TryParse<AgentMode>(config.GetString(agentModeOptionName),
        out configAgentMode)) {
        Options.AgentMode = configAgentMode;
      }
      else {
        Options.AgentMode = AgentMode.Auto;
      }
    }

    /// <summary>
    /// Modifies various Forms in KeePass
    /// </summary>
    ///<remarks>
    /// Kudos to the luckyrat for figuring out how to to this in KeePassRPC
    /// (KeeFox) and open-sourcing the code so I could copy/learn from it.
    ///</remarks>
    private void WindowAddedHandler(object sender, GwmWindowEventArgs e)
    {
      /* Add KeeAgent tab to PwEntryForm dialog */
      var pwEntryForm = e.Form as PwEntryForm;
      if (pwEntryForm != null) {
        var optionsPanel = new EntryPanel(this);
        pwEntryForm.Shown += (s, e2) => {
          pwEntryForm.AddTab(optionsPanel);
        };
        var foundControls = pwEntryForm.Controls.Find("m_btnOK", true);
        var okButton = foundControls[0] as Button;
        okButton.GotFocus += (s, e2) => {
          if (optionsPanel.CurrentSettings != optionsPanel.InitialSettings) {
            pwEntryForm.EntryBinaries.SetKeeAgentSettings(optionsPanel.CurrentSettings);
          }
        };
        pwEntryForm.EntrySaving += PwEntryForm_EntrySaving;
        pwEntryForm.FormClosing += PwEntryForm_FormClosing;
      }

      /* Add KeeAgent tab to Database Settings dialog */
      var databaseSettingForm = e.Form as DatabaseSettingsForm;
      if (databaseSettingForm != null) {
        databaseSettingForm.Shown += (s, e2) => {
          var dbSettingsPanel =
            new DatabaseSettingsPanel(pluginHost.MainWindow.ActiveDatabase);
          databaseSettingForm.AddTab(dbSettingsPanel);
        };
      }

      /* Add KeeAgent tab to Options dialog */
      var optionsForm = e.Form as OptionsForm;
      if (optionsForm != null) {
        optionsForm.Shown += (s, e2) => {
          var optionsPanel = new OptionsPanel(this);
          optionsForm.AddTab(optionsPanel);
        };
        optionsForm.FormClosed += OptionsForm_FormClosed;
      }
    }

    private void PwEntryForm_EntrySaving(object sender, CancellableOperationEventArgs e)
    {
      /* Get reference to new settings */

      var entryForm = sender as PwEntryForm;
      if (entryForm != null && (entryForm.DialogResult == DialogResult.OK ||
        saveBeforeCloseQuestionMessageShown)) {
        var foundControls = entryForm.Controls.Find("EntryPanel", true);
        if (foundControls.Length != 1) {
          return;
        }
        var entryPanel = foundControls[0] as EntryPanel;
        if (entryPanel == null) {
          return;
        }
        var settings = entryPanel.CurrentSettings;
        if (settings == null) {
          return;
        }

        /* validate KeeAgent Entry Settings */

        if (settings.AllowUseOfSshKey) {
          string errorMessage = null;
          switch (settings.Location.SelectedType) {
            case EntrySettings.LocationType.Attachment:
              if (string.IsNullOrWhiteSpace(settings.Location.AttachmentName)) {
                errorMessage = "Must specify attachment";
              }
              else if (entryForm.EntryBinaries
                       .Get(settings.Location.AttachmentName) == null) {
                errorMessage = "Attachment does not exist";
              }
              break;
            default:
              errorMessage = "Must select an attachment";
              break;
          }

          /* if there was a problem with a KeeAgent settings, activate the
           * KeeAgent tab, show error message and cancel the save */

          if (errorMessage != null) {
            // Activate KeeAgent tab
            var keeAgentTab = entryPanel.Parent as TabPage;
            if (keeAgentTab != null) {
              foundControls = entryForm.Controls.Find("m_tabMain", true);
              if (foundControls.Length == 1) {
                var tabControl = foundControls[0] as TabControl;
                if (tabControl != null) {
                  tabControl.SelectTab(keeAgentTab);
                }
              }
            }
            MessageService.ShowWarning(errorMessage);
            e.Cancel = true;
          }
        }
      }
      saveBeforeCloseQuestionMessageShown = false;
    }

    private void PwEntryForm_FormClosing(object sender, FormClosingEventArgs e)
    {
      saveBeforeCloseQuestionMessageShown = false;
    }

    private void OptionsForm_FormClosed(object sender, FormClosedEventArgs e)
    {
      var optionsForm = sender as OptionsForm;
      if (optionsForm != null && optionsForm.DialogResult == DialogResult.OK) {
        SaveGlobalOptions();
      }
    }

    private void PageantAgent_Locked(object sender, Agent.LockEventArgs e)
    {
      if (Options.ShowBalloon) {
        string notifyText;
        if (e.IsLocked) {
          notifyText = Translatable.NotifyLocked;
        }
        else {
          notifyText = Translatable.NotifyUnlocked;
        }
        uiHelper.ShowBalloonNotification(notifyText);
      }
    }

    private void PageantAgent_KeyAdded(object sender, SshKeyEventArgs e)
    {
      if (Options.AlwaysConfirm && !e.Key.HasConstraint(
            Agent.KeyConstraintType.SSH_AGENT_CONSTRAIN_CONFIRM)) {
        var constraint = new Agent.KeyConstraint();
        constraint.Type = Agent.KeyConstraintType.SSH_AGENT_CONSTRAIN_CONFIRM;
        e.Key.AddConstraint(constraint);
      }
    }

    private void PageantAgent_KeyRemoved(object sender, SshKeyEventArgs e)
    {
      ForgetKey(e.Key.GetSha256Fingerprint());
    }

    private readonly object unlockOnActivitySyncRoot = new object(); // used in PageantAgent_MessageReceived as a sync root

    private void PageantAgent_MessageReceived(object sender, Agent.MessageReceivedEventArgs e)
    {
      if (!Options.UnlockOnActivity) {
        return; // unlock on activity isn't enabled, nothing to do here
      }

      var mainWindow = pluginHost.MainWindow;
      if (!mainWindow.DocumentManager.Documents.Any(document => mainWindow.IsFileLocked(document))) {
        return; // none of the documents are locked, nothing to do here
      }

      var checkMainThreadAvailabilityTask = Task.Run(() =>
        mainWindow.Invoke((Action)(() => { /* don't do anything - we are just seeing if the thread is blocked */ })));

      if (!checkMainThreadAvailabilityTask.Wait(1000)) {
        return; // the main thread seems to be locked, it would be safe not to try unlocking databases
        // ↑ For more details, see #19 "KeePass Locks Up in combination of IOProtocolExt and KeyAgent when trying to Synchronise a database"
      }

      lock (unlockOnActivitySyncRoot) {
        // ↑ protection from concurrent requests, for example "git fetch" with multiple ssh remotes

        mainWindow.Invoke((Action)(() => {
          foreach (var document in mainWindow.DocumentManager.Documents) {
            if (mainWindow.IsFileLocked(document)) {
              mainWindow.OpenDatabase(document.LockedIoc, null, false);
            }
          }
        }));
      }
    }

    private void PageantAgent_KeyUsed(object sender, Agent.KeyUsedEventArgs e)
    {
      if (Options.ShowBalloon) {
        var appText = e.OtherProcess == null
            ? Translatable.NotifyKeyFetchedUnknownApplication
            : string.Format("{0} ({1})", e.OtherProcess.MainWindowTitle, e.OtherProcess.ProcessName);
        string notifyText = string.Format(Translatable.NotifyKeyFetched,
          e.Key.Comment, appText);
        uiHelper.ShowBalloonNotification(notifyText);
      }
    }

    private void MainForm_FileOpened(object sender, FileOpenedEventArgs e)
    {
      try {
        var agentModeAgent = agent as Agent;
        if (agentModeAgent != null && agentModeAgent.IsLocked) {
          // don't do anything if agent is locked
          return;
        }
        if (e.Database.RootGroup == null) {
          return;
        }

        var dtNow = DateTime.UtcNow;
        foreach (var entry in e.Database.RootGroup.GetEntries(true)) {
          if (e.Database.RecycleBinEnabled) {
            var recycleBin = e.Database.RootGroup.FindGroup(e.Database.RecycleBinUuid, true);
            if (recycleBin != null && entry.IsContainedIn(recycleBin)) {
              continue;
            }
          }

          if (entry.Expires && entry.ExpiryTime <= dtNow
            && !e.Database.GetKeeAgentSettings().AllowAutoLoadExpiredEntryKey) {
            continue;
          }

          var settings = entry.GetKeeAgentSettings();

          if (settings.AllowUseOfSshKey) {
            // automatically create a .pub file for legacy keys to avoid errors later
            entry.TryAddPubFileForLegacyFileFormat(this.Options.PreferSshPassphraseField);

            if (settings.AddAtDatabaseOpen) {
              try {
                AddEntry(entry, null);
              }
              catch (Exception) {
                if (!MessageService.AskYesNo("Do you want to attempt to load additional keys?")) {
                  break;
                }
              }
            }
          }
        }
      }
      catch (Exception ex) {
        // can't be crashing KeePass
        Debug.Fail(ex.ToString());
      }
    }

    private void MainForm_FileClosing(object sender, FileClosingEventArgs e)
    {
      try {
        removeKeyList.Clear();
        var allKeys = agent.ListKeys();
        foreach (var entry in e.Database.RootGroup.GetEntries(true)) {
          try {
            if (e.Database.RecycleBinEnabled) {
              var recycleBin = e.Database.RootGroup.FindGroup(e.Database.RecycleBinUuid, true);
              if (recycleBin != null && entry.IsContainedIn(recycleBin)) {
                continue;
              }
            }

            var settings = entry.GetKeeAgentSettings();

            if (settings.AllowUseOfSshKey && settings.RemoveAtDatabaseClose) {
              var matchKey = entry.TryGetSshPublicKey();

              if (matchKey == null) {
                continue;
              }

              var removeKey = allKeys.FirstOrDefault(k => matchKey.Matches(k.GetPublicKeyBlob()));

              if (removeKey == null) {
                continue;
              }

              removeKeyList.Add(removeKey);
            }
          }
          catch (Exception ex) {
            // keep trying the rest of the keys
            Debug.Fail(ex.ToString());
          }
        }
      }
      catch (Exception ex) {
        // can't be crashing KeePass
        Debug.Fail(ex.ToString());
      }
    }

    private void MainForm_FileClosed(object sender, FileClosedEventArgs e)
    {
      try {
        foreach (var key in removeKeyList) {
          RemoveKey(key);
        }
        removeKeyList.Clear();
      }
      catch (Exception ex) {
        // can't be crashing KeePass
        Debug.Fail(ex.ToString());
      }
    }

    private void MessageService_MessageShowing(object sender, MessageServiceEventArgs e)
    {
      if (e.Title == PwDefs.ShortProductName &&
        e.Text == KPRes.SaveBeforeCloseQuestion) {
        saveBeforeCloseQuestionMessageShown = true;
      }
    }

    private void SprEngine_FilterCompile(object sender, SprEventArgs e)
    {
      if (!e.Context.Flags.HasFlag(SprCompileFlags.ExtNonActive)) {
        return;
      }

      if (e.Text.Contains(keyFilePathSprPlaceholder) || e.Text.Contains(identFileOptSprPlaceholder)) {
        var path = string.Empty;

        try {
          var key = e.Context.Entry.TryGetSshPublicKey();
          lock (keyFileMap) {
            path = keyFileMap[key.Sha256Fingerprint];
          }
        }
        catch (Exception ex) {
          Debug.Fail(ex.Message);
        }

        e.Text = StrUtil.ReplaceCaseInsensitive(e.Text,
          keyFilePathSprPlaceholder, path);
        e.Text = StrUtil.ReplaceCaseInsensitive(e.Text,
          identFileOptSprPlaceholder, string.Format("-i \"{0}\"", path));
      }
    }

    public ISshKey AddEntry(PwEntry entry,
                            ICollection<Agent.KeyConstraint> constraints)
    {
      var settings = entry.GetKeeAgentSettings();

      try {
        var key = entry.GetSshKey(this.Options.DisableKeyDecryptionProgressBar,
          this.Options.PreferSshPassphraseField);
        string db_name = "<Unknown database>";

        try {
          var database = pluginHost.MainWindow.DocumentManager.GetOpenDatabases()
            .Where((db) => db.RootGroup.FindEntry(entry.Uuid, true) != null).Single();
          db_name = database.Name;
        }
        catch (Exception) {
          Debug.Fail("Duplicate UUIDs?");
        }

        key.Source = string.Format("{0}: {1}", db_name, entry.GetFullPath());

        if (agent is PageantClient) {
          // Pageant errors if you try to add a key that is already loaded
          // so try to remove the key first so that it behaves like other agents
          try {
            RemoveKey(key);
          }
          catch (Exception) {
            // ignore failure
          }
        }
        else {
          // also, Pageant does not support constraints
          if (constraints != null) {
            foreach (var constraint in constraints) {
              key.AddConstraint(constraint);
            }
          }
          else {
            if (settings.UseConfirmConstraintWhenAdding) {
              key.addConfirmConstraint();
            }
            if (settings.UseLifetimeConstraintWhenAdding) {
              key.addLifetimeConstraint(settings.LifetimeConstraintDuration);
            }
            if (settings.UseDestinationConstraintWhenAdding) {
              key.DestinationConstraint = settings.DestinationConstraints.ToDestinationConstraint();
            }
          }

          if (Options.AlwaysConfirm &&
              !key.HasConstraint(Agent.KeyConstraintType.SSH_AGENT_CONSTRAIN_CONFIRM)) {
            key.addConfirmConstraint();
          }
        }

        agent.AddKey(key);
        if (entry != null) {
          lock (keyEntryUuidMap) {
            keyEntryUuidMap[key.GetSha256Fingerprint()] = entry.Uuid;
          }
        }

        if (settings.Location.SelectedType == EntrySettings.LocationType.Attachment
          && settings.Location.SaveAttachmentToTempFile) {
          try {
            var data = entry.Binaries.Get(settings.Location.AttachmentName).ReadData();
            var tempPath = Path.Combine(UrlUtil.GetTempPath(), "KeeAgent");
            if (!Directory.Exists(tempPath)) {
              Directory.CreateDirectory(tempPath);
            }
            Util.TryChmod(tempPath, Convert.ToInt32("700", 8));
            var fileName = Path.Combine(tempPath, settings.Location.AttachmentName);
            File.WriteAllBytes(fileName, data);
            // try to set unix file permissions required by OpenSSH ssh-agent
            Util.TryChmod(fileName, Convert.ToInt32("600", 8));
            lock (keyFileMap) {
              keyFileMap[key.GetSha256Fingerprint()] = fileName;
            }
          }
          catch (Exception ex) {
            MessageService.ShowWarning(ex.Message);
          }
        }

        return key;
      }
      catch (Exception ex) {
        var firstLine = string.Format("KeeAgent: Error while loading key from entry '{0}'",
          entry.GetFullPath());
        if (ex is NoAttachmentException) {
          MessageService.ShowWarning(new string[] {
            firstLine,
             "No attachment specified in KeePass entry"
           });
        }
        else if (ex is NotSupportedException) {
          MessageService.ShowWarning(new string[] { firstLine, ex.Message });
        }
        else if (ex is FormatException) {
          var message = ex.Message;
          if (ex.InnerException != null) {
            message = ex.InnerException.Message;
          }
          MessageService.ShowWarning(new string[] {
            firstLine,
            string.Format("Could not load file from attachment '{0}'", settings.Location.AttachmentName),
            message,
            "Possible causes:",
            "- Passphrase was entered incorrectly",
            "- File is corrupt or has been tampered"
           });
        }
        else if (ex is AgentFailureException) {
          MessageService.ShowWarning(new string[] {
            firstLine,
            "Agent Failure",
            "Possible causes:",
            "- Key is already loaded in agent",
            "- Agent is locked"
          });
        }
        else if (ex is AgentNotRunningException) {
          MessageService.ShowWarning(new string[] {
            firstLine,
            "Could not add key because no SSH agent was found.",
            "Please make sure your SSH agent program is running (e.g. Pageant)."
          });
        }
        else if (ex is PublicKeyRequiredException) {
          MessageService.ShowWarning(new string[] {
            firstLine,
            "This key uses a legacy file format and requires a matching `.pub` public key file in the same location as the private key file."
          });
        }
        else {
          MessageService.ShowWarning(new string[] {
            firstLine,
            "Unexpected error",
            ex.ToString()
          });
          Debug.Fail(ex.ToString());
        }
        throw;
      }
    }

    public void RemoveKey(ISshKey key)
    {
      agent.RemoveKey(key);

      ForgetKey(key.GetSha256Fingerprint());
    }

    void ForgetKey(string fingerprint)
    {
      lock (keyEntryUuidMap) {
        keyEntryUuidMap.Remove(fingerprint);
      }
      DeleteTemporaryFile(fingerprint);
    }

    void DeleteTemporaryFile(string fingerprint)
    {
      string file;
      lock (keyFileMap) {
        if (!keyFileMap.TryGetValue(fingerprint, out file)) {
          return;
        }
        try {
          File.Delete(file);
        }
        catch (Exception ex) {
          Debug.Fail(ex.Message, ex.StackTrace);
        }
        keyFileMap.Remove(fingerprint);
      }
    }

    internal void RemoveAllKeys()
    {
      agent.RemoveAllKeys();
      lock (keyFileMap) {
        foreach (var fingerprint in keyFileMap.Keys.ToArray()) {
          DeleteTemporaryFile(fingerprint);
        }
      }
      lock (keyEntryUuidMap) {
        keyEntryUuidMap.Clear();
      }
    }

    internal PwUuid TryGetRecordedEntryUuid(string sha256Fingerprint)
    {
      PwUuid uuid;
      lock (keyEntryUuidMap) {
        keyEntryUuidMap.TryGetValue(sha256Fingerprint, out uuid);
      }
      return uuid;
    }

    internal bool TryFindEntryForKey(ISshKey key, out PwDatabase foundDatabase, out PwEntry foundEntry)
    {
      foundDatabase = null;
      foundEntry = null;
      if (key == null) return false;

      var databases = pluginHost.MainWindow.DocumentManager.GetOpenDatabases();
      var uuid = TryGetRecordedEntryUuid(key.GetSha256Fingerprint());
      if (uuid != null) {
        foreach (var db in databases) {
          var entry = db.RootGroup.FindEntry(uuid, true);
          if (entry == null) continue;
          foundDatabase = db;
          foundEntry = entry;
          return true;
        }
      }

      var targetBlob = key.GetPublicKeyBlob();
      foreach (var db in databases) {
        foreach (var entry in db.RootGroup.GetEntries(true)) {
          try {
            if (!entry.GetKeeAgentSettings().AllowUseOfSshKey) continue;
            var pubKey = entry.TryGetSshPublicKey();
            if (pubKey == null || !pubKey.Matches(targetBlob)) continue;
            foundDatabase = db;
            foundEntry = entry;
            return true;
          }
          catch (Exception ex) {
            // An unreadable entry should not prevent matching later entries.
            Debug.WriteLine(ex.Message);
          }
        }
      }
      return false;
    }

    internal bool TryLocateEntryForKey(ISshKey key)
    {
      PwDatabase db;
      PwEntry entry;
      return TryFindEntryForKey(key, out db, out entry) && TryLocateEntry(db, entry);
    }

    internal bool TryLocateEntry(PwDatabase db, PwEntry entry)
    {
      if (db == null || entry == null || db.RootGroup == null || entry.ParentGroup == null ||
          db.RootGroup.FindEntry(entry.Uuid, true) == null) return false;
      var mainWindow = pluginHost.MainWindow;
      var doc = mainWindow.DocumentManager.FindDocument(db);
      if (doc == null) return false;
      mainWindow.UpdateUI(false, doc, true, entry.ParentGroup, true, entry.ParentGroup, false);
      // SelectEntry is private in KeePass 2.50.
      var selection = new KeePassLib.Collections.PwObjectList<PwEntry>();
      selection.Add(entry);
      mainWindow.SelectEntries(selection, true, true);
      mainWindow.EnsureVisibleEntry(entry.Uuid);
      mainWindow.EnsureVisibleForegroundWindow(true, true);
      return true;
    }

    IEnumerable<ISshKey> FilterKeyList(IEnumerable<ISshKey> list)
    {
      if (!Options.UserPicksKeyOnRequestIdentities || !list.Any()) {
        return list;
      }

      _uiThread.Invoke(() => {
        using (var dialog = new KeyPickerDialog(list)) {
          list = dialog.ShowDialog() == DialogResult.OK
            ? dialog.SelectedKeys.ToList() : Enumerable.Empty<ISshKey>();
        }
      });

      return list;
    }

    // same as above, but without the background UI thread
    IEnumerable<ISshKey> FilterKeyListMono(IEnumerable<ISshKey> list)
    {
      if (!Options.UserPicksKeyOnRequestIdentities || !list.Any()) {
        return list;
      }

      // TODO: Using the main thread here will cause a lockup with IOProtocolExt
      pluginHost.MainWindow.Invoke((MethodInvoker)delegate {
        using (var dialog = new KeyPickerDialog(list)) {
          list = dialog.ShowDialog(pluginHost.MainWindow) == DialogResult.OK
            ? dialog.SelectedKeys.ToList() : Enumerable.Empty<ISshKey>();
        }

        pluginHost.MainWindow.SetWindowPosBottom();
      });

      return list;
    }
  } // class
} // namespace
