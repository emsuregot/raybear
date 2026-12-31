# Publishing Raybear

This source tree targets emsuregot/raybear. Keep the existing publisher.xml and the matching RAYBEAR_SIGNING_KEY Actions secret. Never share the private key. The public key in this build verified the public 1.1.0 release. This does not confirm the current contents of the secret.

## Release a version

1. Work from a clean checkout. Replace the previous Windows source tree with this version, including .github/workflows/release.yml, the bridge manifest, assets and tests. Keep .git, private keys and local settings out of the replacement. Remove old desktop Bar sources if present. Overlaying files onto 1.1.0 leaves obsolete C# files that the wildcard compiler will pick up.
2. Set a new three-part Version in ReleaseInfo.cs. This package already says 1.2.0. Keep the same repository and public key.
3. Review the diff before pushing. A push to main with a higher version than the latest stable release automatically triggers production publication. An unchanged version only runs checks. A matching version tag or manual run on main also works. Do not replace a published tag.
4. Watch Actions → Publish Raybear. The hosted Windows job runs build.cmd test, builds the NSIS installer, checks the bridge and exercises silent install, repair and uninstall. The signing step checks the private key against publisher.xml and verifies the signed manifest with the app's verifier. If any check fails, resolve the error before retrying.
5. Verify the latest release has Raybear-Setup.exe, Raybear-Windows.zip, raybear.exe, raybear-update.json and SHA256.txt. The checksum file covers both executables. The existing signed manifest covers raybear.exe only. The signature is independent of Authenticode. Neither Windows executable has Authenticode signing here.

Protect main, workflows and release tags. The repository must allow Actions to write releases. A missing or changed signing secret blocks release. If main has moved since preparing this source, reconcile changes first. Do not overwrite newer work. For rollback publish a working version under a higher version number.

## Local Windows build

With .NET Framework 4.8 and NSIS 3 installed, open PowerShell at the repository root and run the following to build without publishing or signing.

```powershell
$env:GITHUB_REPOSITORY='emsuregot/raybear'
$env:RAYBEAR_TAG='v1.2.0'
.\Publish.ps1 Build
```

## Upgrade check

On a separate profile, open a prior release with Automatic updates enabled. Check for updates, restart and confirm the version and settings. Check the installer separately on a clean user profile. On an explicit update restart, a failed launch or a nonzero exit in the first ten seconds restores the backup. Later failures or installs at normal quit can require manual restoration as described in INSTALL.md. Automatic updates replace only raybear.exe, including its embedded bridge installer. They do not run setup or modify a connected vault.
