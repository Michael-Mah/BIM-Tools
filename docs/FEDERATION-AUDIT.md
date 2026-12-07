# Federation Audit

Open **BIM Tools → Health → Federation Audit**. This is the first ribbon tool, ahead of the Coordination tools. It compares a remembered complete source-file list with the model files currently loaded in Navisworks Manage 2024/2025/2026/2027.

## Save the complete list

1. Open the live federation, wait for loading to finish and verify that all expected assemblies are present.
2. Open Federation Audit and choose **Save complete model list**.
3. The list name follows the open model filename automatically. Confirm the assembly and contained-file counts. A new list is created by default. Replacing a selected list requires an explicit checkbox and confirmation, and keeps its previous version.

The list is saved independently of the NWF under `%LOCALAPPDATA%/BIM-Tools/FederationBaselines`. A first list cannot identify files that were already absent when it was saved. The default list name comes from the currently opened view. Local files are associated by document path. ACC live views are associated by account, project and aggregate/view identifiers, so the same view can retain its association after a display-name or folder change. Unrecognized cloud addresses use their full path. Only the current model's associated lists are offered for checking.

## Check after updates

The **Complete list** selector shows only lists associated with the open model and selects its enabled or most recently saved list. Reopening the tool or clicking **Check Now** refreshes the association. A model without a saved list starts without another model's expectations. Historical lists for the same model remain available. Click **Check Now**, then use **Assemblies** or **Contained models**, search, and **Problems only**. Missing entries remain under their original parent assembly. Select a row to inspect previous/current sources and related loaded files. File count alone is never the matching criterion.

- **Missing**: the expected file is absent; an absent parent retains its child expectations.
- **Changed source**: the same filename is loaded from another readable source location.
- **Review match**: a name is ambiguous or a related filename may be a replacement.
- **Cannot verify**: the identity or parent is unresolved, or an embedded child-file list is not exposed.
- **New**: a loaded file is not mapped to the saved expectations.
- **Loaded**: the expected file identity is found in its expected assembly.

**Review mapping** requires selecting a related loaded file and confirming the old and new reference. It updates the saved list only; it does not relink ACC references or append models. Other expected files remain recorded. Duplicate file names are compared within their assembly and by available source evidence, never by row position.

**Export CSV** includes all rows, their parent assemblies, source evidence, check time and coverage limitations. After models change, check again before exporting or changing a mapping.

## Reload from ACC

In Navisworks Manage 2026 or 2027, sign in to Autodesk and open the ACC Model Coordination view. Check its complete list, select a top-level **Missing** model and choose **Reload from ACC**. The dialog lists the current file, published 3D view and version using the existing Autodesk Coordination Issues connection. It distinguishes the same ACC file from a possible renamed or re-uploaded replacement. Older lists without a reusable ACC reference can offer filename matches if the coordination space can be identified uniquely.

Review the candidate and click **Reload selected model**. Federation Audit appends it to the open Navisworks federation and checks the list again. **Remember the confirmed replacement** updates that one reference in the saved list after the reload is verified. Save the federation as appropriate to keep the loaded model. To preserve a custom coordination placement transform, use Autodesk's native Coordination append workflow instead.

## Compare saved lists

Choose **Compare Lists…** in Federation Audit. Select **List A** and **List B** from the saved complete lists. The selector includes all registered models and separately saved snapshots of the same model. Capture times distinguish older inventories; this does not query the current cloud models.

Results show **Both**, **Only A**, **Only B** and **Unverified**, with separate states for changed sources and possible matches. Common files are matched within their parent assemblies. A possible renamed file is suggested for review and is not automatically counted as a confirmed common file. An unresolved or unexposed parent/child list remains unverified. Totals include all source-file entries; parent and contained-file rows are separate entries.

Filter by presence, use **Differences only**, or search file and parent names. Select a row to inspect sources and possible matches. **Export all to CSV** includes the whole comparison, both model paths, list revisions and capture timestamps, candidates and coverage information, regardless of display filters. Comparing or exporting does not edit either list or append/relink models.

To compare successive versions of one federation, save each complete list as a new list. Replacing a selected list retains its backup for recovery but the comparison selector uses the separately registered XML lists.

## Automatic checks

Save a complete model list for each view you want to register. There is no fixed list of view names or projects. Optionally enable **Check this view automatically on open / refresh** when saving, or use **Check on open / refresh** on the main window afterward.

**Watched views…** lists registered views and lets you enable or disable each independently. It uses one active complete list per view. To use a different saved list for that view, select it on the main window and enable its automatic checks. Older complete lists are retained. Unchecking a view does not delete its saved model expectations.

On opening or refreshing an enabled view, the watcher waits for the model collection to settle, compares that view's own saved list, and gives a nonmodal notification for changes or incomplete coverage. An open audit window switches to the current view's matching list and automatic results. Unregistered views are not checked against another view's expectations. The same unchanged issue set is not repeatedly notified. Checks never save or replace the baseline. Automatic checks are off until explicitly enabled. This works with the view loaded in Navisworks; it does not poll ACC in the background or list unopened remote views.

## Scope and performance

The reader inspects source-file roots and file-named embedded containers. It does not traverse every geometry element. A cancellable progress window shows the current file; cancelled or interrupted reads do not overwrite the saved list. Embedded child lists that Navisworks does not expose remain explicitly unverified.

File presence does not prove that all geometry is complete or that the latest ACC version is loaded. **Reload from ACC** searches the current published inventory of the associated coordination space. Changes to the Navisworks federation do not edit the source ACC View. Hidden geometry is outside the file audit's scope.

Version 1.3.0 has separate build targets for Navisworks Manage 2024, 2025, 2026 and 2027. Each build requires the matching host/API files; native behavior must be validated in that host.
