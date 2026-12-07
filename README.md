# BIM Tools

Company-neutral Navisworks **Federation Audit**, **Section Box**, **Model Sharing** and **Clash Setup**, targeting Manage 2024/2025/2026/2027.

Download the installer from [latest Releases](https://github.com/Michael-Mah/BIM-Tools/releases/latest). See the [model sharing guide](docs/MODEL-SHARING.md), [Clash Setup guide](docs/CLASH-SETUP.md) and [1.3.0 validation record](docs/VALIDATION-1.3.0.md). Close Navisworks before installation.

## Updates across computers

Install the latest version once on each computer to enable automatic public update checks. Startup checks run in the background and notify you when a newer stable GitHub Release includes your Navisworks year. GitHub sign-in and tokens are optional. Open **BIM Tools → About** to see the installed version, then choose **Check for Updates** to check manually or change startup checks. An optional token can increase GitHub API limits and is encrypted locally for the current Windows user.

Choose **Download / Install** to download and verify the installer against the release's SHA-256 manifest. Click **Install** in Setup. If Navisworks is running, save your work, exit all Navisworks windows and click **Install** again. Confirming the success message closes Setup. Reopen Navisworks afterward. Offline and access errors can be retried through **About → Check for Updates**.

For every distributable update, increase the assembly, bundle and installer versions, run `Build-Release.ps1`, and publish the generated installer and `update.json` together in a stable GitHub Release. Committing to main alone does not publish an installable update. The update manifest lists only years actually compiled in that build.

After validating and pushing the source to main, put `release-notes.txt` in the distribution folder and run `./tools/Publish-Release.ps1 -Distribution <distribution-folder>`. Publishing stages all assets in a draft before making the release available to clients.

`Shared/` is the authoritative source for datum/box geometry, content discovery, clipping, export, estimates and their UI. Products import `Shared/BIM.Tools.Shared.projitems`; each product supplies its own `EditionBrand.cs`. This generic product includes a model-name based clash setup that remembers selections outside the NWF; company editions retain their separate model rules, workflow and history.

The generic product has no fixed company model list or project-specific package classification. Its plugin IDs, settings (`%LOCALAPPDATA%/BIM-Tools`), Saved Viewpoint prefix (`[BIM]`) and installation (`%APPDATA%/Autodesk/ApplicationPlugins/BIM.Tools.bundle`) are distinct from company editions. The generic BIM-Tools repository and release installers are public.

## Build

```powershell
./tools/Build-Release.ps1 -Versions 2024,2025,2026,2027
```

Requires matching authentic Autodesk assemblies and .NET Framework 4.8 reference assemblies. No Autodesk assemblies or model fixtures are distributed.

## Model sharing

Confirm the current Section Box or choose a Saved Viewpoint, then explicitly **Detect Section Box Content**. Models inside the box are checked automatically; uncheck exclusions. After moving/resizing the box, **Refresh Content** updates affected contents and preserves exclusions. Four format buttons show measured time ranges.

All OBJ, IFC4, NWC and NWD output is permanently clipped, including rotated boxes. Cut ends are open. Native outputs are converted only from clipped IFC in a separate owned Navisworks instance. Extract the transfer ZIP before import. OBJ needs its MTL companion and explicit metre import units; IFC/native formats carry unit information. NWD is saved in the active Navisworks host format. Original CAD properties/textures are omitted.

## Clash setup

See [Clash Setup](docs/CLASH-SETUP.md) for model discovery, saved selections, restoring a missing native test and confirming renamed-model replacements.

## Federation health

Version 1.5.0 adds **Reload from ACC** for missing top-level models. It finds current published views in the original coordination space and appends the file and view you confirm. The audit runs again after loading. The new binaries and online update are for Navisworks Manage 2026 and 2027. The combined installer retains the 1.4.2 components for 2024 and 2025.

Version 1.3.0 adds **Compare Lists…** for read-only comparisons of two saved model inventories, with membership filters, source-change and rename review, and CSV export. It also matches **Complete list** to the open model filename and offers only that model's associated lists. **Watched views…** remains under **Health → Federation Audit**, ahead of the Coordination tools. Register any view by saving its confirmed complete source-file list, then enable or disable automatic checks per view. ACC views are matched by account, project and view identifiers; switching views selects their own expectations. Checks identify missing assemblies/children, changed sources, ambiguous or renamed matches, new files and limited embedded-file coverage, while retaining the saved baseline. See [Federation Audit](docs/FEDERATION-AUDIT.md).

Run probes on disposable models. Full-federation timings and recipient coordinate alignment require their own validation. This repository starts with clean history containing only generic sources.
