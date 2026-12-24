## Existing Raybear publisher

For emsuregot/raybear, retain publisher.xml and the existing Actions secret. Skip initial setup. Run build.cmd test on Windows and verify Fast, Standard and Off after a real sign-in. The v1.0.0 maintainer kit can publish from a clean clone. Use the GitHub Actions result to confirm the release.

# Publish Raybear from GitHub

This guide is for the maintainer. Give [INSTALL.md](INSTALL.md) to users. A build with blank ReleaseInfo repository and key fields has no update server. The first tagged GitHub build embeds your repository name and public verification key. Use that release for distribution.

## 1. One-time setup

Use a trusted Windows PC with [Git for Windows](https://git-scm.com/download/win), [GitHub CLI](https://cli.github.com/), Windows PowerShell and .NET Framework 4.8. Confirm you have permission to distribute the icon, bear artwork and sound. Keep the font license. Choose a license for your own source before inviting reuse.

Extract the source ZIP. Open Windows PowerShell inside the folder containing `build.cmd`, `Setup-Publisher.ps1` and the hidden `.github` folder. Run the following commands in order. Review the files before making the repository public.

```powershell
gh auth login
gh auth setup-git
$owner = gh api user --jq .login
$repo = "$owner/raybear"
git init -b main
gh repo create $repo --public --source=. --remote=origin
.\Setup-Publisher.ps1 -Repository $repo
.\build.cmd test
git add .
git status --short
```

If the repo already exists, use an empty repo you control and replace the create command with `git remote add origin "https://github.com/$repo.git"`. For an organization, set `$repo` to its actual OWNER/raybear. Do not run setup against a fork you don't control. If PowerShell blocks a downloaded script, inspect the script before using Windows Properties → Unblock on the trusted file. Follow your device's execution policy.

Setup generates an RSA signing key, saves an encrypted copy under `%LOCALAPPDATA%\RaybearPublisher`, writes **publisher.xml** with the public key and sets the Actions secret **RAYBEAR_SIGNING_KEY** using GitHub CLI. Only the public key belongs in Git. The encrypted copy depends on your Windows profile and machine. Arrange a secure independent backup of the original private key before public distribution. Never paste it into chat, commit it, or include it in a release. Reuse the same key for all versions. A lost key or repository change can require a fresh manual installation.

Check that Git has staged `.github/workflows/release.yml`, `publisher.xml`, `.gitignore`, both PowerShell scripts, the C# sources, tests and assets. Exclude all local user data, OAuth JSON, access tokens and private keys. In GitHub, enable Actions and allow the release workflow to write repository contents. Restrict repo write access and version-tag creation to trusted maintainers. Anyone able to alter a release workflow could misuse its permissions or signing secret.

## 2. First release

Once the tests pass and you have reviewed the staged files, commit and push.

```powershell
git commit -m "Release Raybear 0.20.0"
git push -u origin main
git tag v0.20.0
git push origin v0.20.0
```

Open **Actions → Publish Raybear**. The Windows runner compiles the app, runs the tests, signs a versioned checksum and creates a stable release. A failed build stops publication. The release must contain these files with the exact names shown.

| Asset | Purpose |
| --- | --- |
| Raybear-Windows.zip | Main download with guides and sample themes |
| raybear.exe | Standalone download and update payload |
| raybear-update.json | Version, SHA-256 and publisher signature |
| SHA256.txt | Executable checksum |

The update signature is separate from Windows Authenticode. It protects updates once a trusted copy is installed. Users still need a trustworthy first download. Keep the repository public for anonymous downloads. A private test repo requires a separate distribution method.

Generate your permanent download and guide links in PowerShell.

```powershell
"https://github.com/$repo/releases/latest/download/Raybear-Windows.zip"
"https://github.com/$repo/releases/latest/download/raybear.exe"
"https://github.com/$repo/blob/main/INSTALL.md"
```

## 3. Push each later release

Commit the intended changes, test locally and use a new, higher version each time. The tag sets the published version. Keep ReleaseInfo.cs and documentation current for local builds. An ordinary push to main does not publish an update.

```powershell
.\build.cmd test
git add .
git status --short
git commit -m "Release Raybear 0.20.1"
git push origin main
git tag v0.20.1
git push origin v0.20.1
```

Use three numeric components. Never overwrite a published version. For a rollback, publish the previous working code under a higher version. Keep the same release asset names. The updater replaces the EXE only, so keep all required runtime assets embedded.

## 4. Verify before announcing

Install the first GitHub release under a separate Windows profile. Enable automatic updates. Publish a second test release from a trusted commit. With the first version running, choose Settings → Updates → Check for updates. Confirm the version, restart and check the new version number, Quicklinks, themes and hotkeys. Test an offline launch and a failed download. Ensure the previous executable remains recoverable. Use a dedicated test repository and key if you do this before launching publicly.

[GitHub releases](https://docs.github.com/en/repositories/releasing-projects-on-github/linking-to-releases) · [Actions secrets](https://docs.github.com/en/actions/how-tos/write-workflows/choose-what-workflows-do/use-secrets) · [GitHub CLI](https://cli.github.com/manual/gh_release_create)
