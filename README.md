# Perch

A small Windows program (`perch.exe`) that keeps a list of servers and puts each one in the Windows Terminal
dropdown, so a new tab opens straight into an SSH or WinRM session.

## How it works
- Run `perch.exe` with no arguments: the window opens. Add a server (name, IP, user, credential) and save it.
- **Test** checks the login with the stored credential.
- **Push key** (SSH servers): uses the password once to install a public key on the server. After that, set the
  server's mode to **Key** and the password is no longer used.
- **Update Windows Terminal** writes a fragment file, so each server shows in the dropdown as
  "SSH to <name>" or "WinRM to <name>".
- A dropdown entry runs `perch.exe connect <name>`, which runs in the terminal tab as an ordinary session.

## Where things are kept
- The server list: `%APPDATA%\Perch\servers.json` (names, addresses, users, mode; no secrets).
- Passwords and key passphrases: Windows Credential Manager, tied to the signed-in Windows user.
- Nothing secret is ever in this repo or in the exe.

## Status
Working: the window (add, edit, delete, test, push key, key/password mode, Windows Terminal update), `perch connect`
for SSH and WinRM, and the command line (`perch help`). Not yet signed, so Windows SmartScreen will warn.
Design notes: `docs/DESIGN.md`.

## Build
```
dotnet test
dotnet publish src/Perch.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o dist
```
Works on Windows and on Linux (cross-build). `perch selftest-ui [file.png]` builds the window with sample data, runs a
scripted check of the form and optionally renders it to a PNG, so the layout can be checked without a screen.
