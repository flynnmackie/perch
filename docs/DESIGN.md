# Perch design (draft)

## Scope (version 1)
- GUI window: server list, add/edit/delete, test, push key, mode (Password or Key), update Windows Terminal.
- Protocols: SSH (Linux, mainly) and WinRM (Windows).
- Session launch: `perch.exe connect <name>` in the terminal tab.
- Not in version 1: shared server lists, jump hosts, groups, a vault.

## Login methods
| Mode | SSH | WinRM |
|---|---|---|
| Password | `ssh` with Perch as the `SSH_ASKPASS` helper (`SSH_ASKPASS_REQUIRE=force`); the password never goes on a command line | `Enter-PSSession` with a credential built from the stored password |
| Key | `ssh -i <key>`; passphrase (if any) from Credential Manager | not applicable |
| Push key | password once to append the public key to `~/.ssh/authorized_keys`, then the server flips to Key mode | not applicable |

## Open questions
- Toolkit: .NET 8 (WPF/WinForms, preferred) or Go + Wails. SDK not installed on forge yet.
- WinRM to an IP address from a workgroup machine needs the target in the client's TrustedHosts (or HTTPS).
  Perch should show this as a clear message or offer to add it (needs admin).
- Host key trust on first SSH connect: keep OpenSSH's normal prompt.
- Unsigned exe triggers SmartScreen until a code-signing certificate exists.

## Testing
Core logic (storage, command building, push key, fragment writing) is kept out of the window so it can be tested
from forge and on the Windows test VMs over WinRM. The window itself needs a person, or an interactive session.
