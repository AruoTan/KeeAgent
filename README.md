<img align="right" src="doc/images/logo.png">

# KeeAgent (Fork)

> **Fork Notice**: This repository is a modified fork of [dlech/KeeAgent](https://github.com/dlech/KeeAgent) (based on `v0.13.8`), maintained for modernized KeePass 2.x UI/theme compatibility and a streamlined attachment-only SSH key workflow.

KeeAgent is a plugin for KeePass 2.x. It allows other programs to access SSH keys stored in your KeePass database for authentication. It can either act as a stand-alone agent or interface with an external agent.

## Key Differences from Upstream

Compared to upstream `dlech/KeeAgent`, this fork introduces the following changes:

- **Attachment-Only SSH Key Workflow**: External SSH key file loading and related options have been removed to focus exclusively on SSH keys stored as KeePass entry attachments (automatically loaded with entries). Existing `.kdbx` entry metadata remains safe to deserialize.
- **`SSHPassphrase` Custom Field Support**: Added a configurable option in **Options** (*Prefer 'SSHPassphrase' custom field for SSH key passphrase (fallback to Password)*, enabled by default). When unlocking an encrypted SSH key attachment inside an account entry, KeeAgent tries the entry's `SSHPassphrase` custom field first and falls back to `Password` on failure.
- **UI, Theme & High-DPI Modernization**:
  - Registered standalone dialogs with KeePass `GlobalWindowManager` (`IGwmWindow`), removed hardcoded `SystemColors`, and normalized layouts to 96 DPI for clean high-DPI scaling and compatibility with third-party UI themes such as [KeePass-Fluent-Theme](https://github.com/WestMc002/KeePass-Fluent-Theme) (dark and light modes).
  - Redesigned the **Manage KeeAgent** dialog with native KeePass/WinForms controls, live search, column sorting, a compact Selected Key Details pane (MD5, SHA256, and Public Key with one-click Copy), **Locate Entry** navigation, **Remove All** confirmation, and keyboard shortcuts.
- **Reduced Dependency Footprint**: Removed the `SshAgentLib.WinForms` UI dependency (replaced with native WinForms/KeePass dialogs for passphrase prompts, key selection, entry constraint picking, and key-use confirmation) along with obsolete code and unused references.

## Requirements & Installation

- **KeePass**: 2.50 or later (`.NET Framework 4.6.2`)

### Installing this fork

1. Obtain `KeeAgent.dll` or `KeeAgent.plgx` from this fork's releases or build it from source.
2. Copy the plugin file into your KeePass `Plugins` directory (replacing any existing KeeAgent plugin file).
3. Restart KeePass.

### Upstream official releases

> **Note**: The distribution channels below provide the original upstream [dlech/KeeAgent](https://github.com/dlech/KeeAgent), **not** this fork.

- Official upstream website: <https://lechnology.com/software/keeagent>
- Chocolatey (upstream):

```powershell
choco install keepass-plugin-keeagent
choco upgrade keepass-plugin-keeagent
```

## Usage

General KeeAgent documentation is available at <https://keeagent.readthedocs.io/en/latest/>.

When using this fork, note the behavioral differences above:

- Store SSH private keys as file attachments on KeePass entries rather than referencing external key files on disk.
- To store an SSH key inside an existing login entry whose password differs from the key passphrase, add a protected custom string field named `SSHPassphrase` to the entry.

## Building & Hacking

See [HACKING.md](./HACKING.md) for general development notes.

## License & Copyright

KeeAgent is licensed under the **GNU General Public License v2.0** (see [LICENSE.txt](./LICENSE.txt) and [GPL2.txt](./GPL2.txt)).

- Original work: Copyright (C) 2012-2024 David Lechner `<david@lechnology.com>`
- Fork modifications: AruoTan and contributors
