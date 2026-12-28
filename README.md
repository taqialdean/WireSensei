# WireSensei

**Drag a wire into empty space to find the next Grasshopper component.**

WireSensei suggests components before you type. Drag from an output to find what can use it, or drag backwards from an input to find what can supply it. Choose a result and WireSensei places it on the canvas and tries to connect the matching socket.

## One package for Grasshopper 1 and Grasshopper 2

WireSensei **0.3.0** is published as a single package containing both host plug-ins:

| Version | Included plug-ins | Requirements | Download |
| --- | --- | --- | --- |
| **0.3.0** | Grasshopper 1 (`WireSensei.gha`) + Grasshopper 2 (`WireSensei-GH2.rhp`) | GH1: Rhino 8 and 9 on Windows; GH2: Rhino 9 on Windows | [WireSensei-0.3.0-Windows.zip](https://github.com/taqialdean/WireSensei/releases/download/v0.3.0/WireSensei-0.3.0-Windows.zip) |

[Release notes 0.3.0](https://github.com/taqialdean/WireSensei/releases/tag/v0.3.0) · [Source code](https://github.com/taqialdean/WireSensei/releases) · [Report an issue](https://github.com/taqialdean/WireSensei/issues)

The Windows ZIP contains both plug-in files plus README, LICENSE and NOTICE. Source code is available separately as `WireSensei-0.3.0-Source.zip` on the releases page. Grasshopper 1 and Grasshopper 2 keep separate plugins, preferences, saved groups and learning histories, and both can be installed together in Rhino 9.

**Rhino Package Manager (Yak):** **WireSensei 0.3.0** is one package containing both plug-ins for Rhino 9 (and the Grasshopper 1 plug-in in the Rhino 8 distribution). Installing or updating the package keeps both host plug-ins together instead of replacing one with the other.

## What's new in the 0.3 series

- **Grasshopper 2 support (version 0.3.0):** drag-to-search workflow in Grasshopper 2 with native catalog search, content-aware typed queries and smart connections; quick creation (Number Slider, native Text Input, native Value and Expression); three popup designs and three preview layouts; custom palettes, popup motion and a configurable search shortcut; favorites and a Favorites & Groups rail; saved groups captured from the canvas with layout, settings, internal wires and boundary connections where available; optional local learning in its own `WireSensei-GH2.wslearn` profile; and branded Options, Statistics and About windows. Grasshopper 2 stores its settings in `%APPDATA%\Grasshopper2\Settings` and never reads or writes Grasshopper 1 data.
- **Grasshopper 1 refresh (version 0.3.0):** updated popup and Options, Statistics and About windows in the WireSensei style, with the search field at the bottom in all three designs; custom palettes with RGB/HSV controls and opacity; a Favorites & Groups rail in Detached, Docked and No rail modes; updated defaults (Grasshopper design, Follow GH2 accent, Detached rail); whole-token search parsing for aliases and group tokens such as `@group1` and `fv`; numeric-family socket preference (for example Number → Divide Domain `Count`); and quick-control wiring fixes for numeric and text Panels, sliders and Expressions.
- **Both hosts:** shared search grammar, ranking, quick-creation rules and palette tokens in `Core/`; verified aliases and operator symbols; general type-aware smart connections; Expression and Value contracts that follow the value type.
- **Checks on the 0.3.0 build:** 31 shared Core checks, 354 logic and search checks, 75 Grasshopper 1 isolated scenario checks and 83 Grasshopper 2 isolated scenario checks, plus Grasshopper 2 hook checks passed. Host checks and captures were run in Rhino 9.2 on Windows.

## Try it with Divide Curve

Drag from three different outputs on the same Grasshopper 1 component and see how the suggestions change.

| Drag from | Suggestions you might see |
| --- | --- |
| Points | Polyline, Interpolate, Point List |
| Tangents | Amplitude, Line SDL, Plane Normal |
| Parameters | Shatter, Evaluate Curve, Perp Frame |

WireSensei considers the data type, component, exact socket and wire direction. Results can vary with your installed libraries and learning settings. Search covers native and third-party components in both hosts.

In **Grasshopper 2** on Rhino 9, try:

- Type `z` (World Z), `cnr` (Circle From Normal) or `dbd` (Divide By Distance).
- Drag from Scale and choose Weave — the wire lands on `List 0`.
- Drag from a numeric slider output, type `f(x)=x*2` and press **Enter** to create and connect an Expression.
- Type `0.00..50..200.00` for a Number Slider. Three-number ranges are `lower..current..upper` and must ascend; `0.00..50..20.00` is rejected because 50 is above 20.

## Install

Download `WireSensei-0.3.0-Windows.zip` (or install **WireSensei 0.3.0** from Rhino Package Manager). The ZIP contains both `WireSensei.gha` and `WireSensei-GH2.rhp`; install the plug-in for the Grasshopper editor you use.

### Grasshopper 1 · Rhino 8 or 9 · Windows

1. Extract `WireSensei.gha` from `WireSensei-0.3.0-Windows.zip`.
2. In Grasshopper, open **File → Special Folders → Components Folder**.
3. Leave the folder open, save your work and close Rhino.
4. Copy **WireSensei.gha** into that folder, replacing any previous copy. Use one installation method to avoid duplicate copies.
5. Restart Rhino, open Grasshopper and check **WireSensei → About WireSensei** for **0.3.0 beta**.

To update from 0.2.x or an earlier 0.3.0 build, replace `WireSensei.gha`. Your preferences, saved groups and learning history stay on your computer. To uninstall, close Rhino and remove `WireSensei.gha`.

### Grasshopper 2 · Rhino 9 · Windows

1. Extract `WireSensei-GH2.rhp` from `WireSensei-0.3.0-Windows.zip` into a permanent folder you will keep.
2. In Rhino 9, run `GH2Plugins`, click **Install...** and select `WireSensei-GH2.rhp`.
3. Keep only one registered copy of the plugin.
4. Load Grasshopper 2 and check **WireSensei → About WireSensei** for **0.3.0 beta**.

Both plugins can be installed together in Rhino 9. They use separate settings and learning files and do not share data. To update, install the new `.rhp` the same way. To uninstall, close Rhino, remove the plugin in the Grasshopper 2 plugin manager and delete the file. Your settings and learning history remain.

### Package Manager

**WireSensei 0.3.0** is one Package Manager package. On Rhino 9 it installs both the Grasshopper 1 and Grasshopper 2 plug-ins together; on Rhino 8 it installs the Grasshopper 1 plug-in. Updating the package never removes one host plug-in to install the other.

## Quick controls

| Action | How |
| --- | --- |
| Search without a wire | Focus the canvas and press **Tab twice**. This also works before opening a definition. Change the shortcut in **Options → General**. |
| Navigate and place | Use **↑** and **↓**, then **Enter** |
| Cancel | **Esc** |
| Add or remove a favorite | **Ctrl + right-click** a result |
| Browse favorites | Select the star rail button, or type `@fv`. `@:fv` always means favorites. |
| Insert a saved group | Select the groups rail button, select **Groups**, or type its `@alias` or `@gr` |
| Browse individual group members | **Shift + click** a group row |

## Quick creation from search

Type these in the search box. Quick-create rows appear first; clicking or pressing Enter places the control. Existing wires stay in place, and one Undo removes the new control and wire.

| Type | Result |
| --- | --- |
| `7`, `.50`, `5<10<20`, `5..10..20`, `0.00..50..200.00` | Number Slider. Three-number ranges use `lower..current..upper` and must ascend. |
| `//99`, `//-0.25` | Numeric Panel in Grasshopper 1; native Value in Grasshopper 2 |
| `//hello` | Text Panel in Grasshopper 1; text Value in Grasshopper 2 |
| `"hello` | Text Panel in Grasshopper 1; native Text Input in Grasshopper 2 |
| `f(x)=x*2`, `F(t)=t+1`, `f(x)=x+5` | Expression. Grasshopper 1 uses one variable; Grasshopper 2 supports up to two variables (`x` and `y`). |

Reverse-drag from a free compatible input to create and wire a quick control. Forward placement of a quick Expression needs **Smart connections** on; incompatible sources such as curves or text Values are left unwired, while numeric sources connect.

## Search syntax

- **Aliases and names:** try `amplitude` (Resize Vector), `divide curve`, `deconstruct point`, `construct point`, `nurbs curve`, `interpolate`, `end points`, `number slider`, `cnr` (Circle From Normal in Grasshopper 2) and `dbd` (Divide By Distance in Grasshopper 2).
- **Mathematical operators:** `+`, `-`, `*`, `/`, `×`, `÷`, `>`, `<`.
- **Context filters:** `@cr`, `@pt`, `@nu`, `@dm`, `@sf`, `@dp`, `@br`, `@me`, `@vc`, `@da`, `@dt`, `@li`, `@tx` and similar tokens; `@:cr`, `@:pt`, `@:nu` and other `@:` lists show curated directional suggestions.
- **Saved groups:** `@group-name` recalls a group by its alias. `@gr` lists groups and `@fv` lists favorites.

Available components depend on what is installed. Grasshopper 1 and Grasshopper 2 have different catalogs, so some aliases and suggestions differ between hosts.

## Reuse a workflow

Select components on the canvas and choose **WireSensei → Assign group from selection...**. Give the group a name and alias. WireSensei saves the layout, component settings, internal wires and connection points; Grasshopper 2 groups also restore saved incoming and outgoing boundary wiring when that data is available.

Grasshopper 1 includes eight editable starter presets:

| Preset | Alias |
| --- | --- |
| Loft + Options | `@loft` |
| Relative Item + Concatenate | `@relitem-con` |
| Relative Items + Concatenate | `@relitems-con` |
| Remap + Graph Mapper | `@remap-graph` |
| Loft + Merge (Graft) | `@loft-merge` |
| Tree Branch + Construct Path | `@tbranch-path` |
| Tree Branch + Concatenate | `@tbranch-conc` |
| Branch in Tree | `@branch-tree` |

Grasshopper 2 has no starter presets; create your own from a selection. Some saved groups need third-party components installed on your computer. Favorites are a separate list and do not affect suggestion ranking.

## Make it yours

Open **WireSensei → Options...** to change the shortcut, manage learning, choose a design or customize colors, or manage favorites and groups.

- **Designs:** Grasshopper, Minimal and Soft. Each keeps the search field at the bottom of the list card. New installations start with the Grasshopper design, the Follow GH2 accent and the Detached rail. Existing saved settings are preserved.
- **Preview layouts (Grasshopper 2):** Preview & description, Preview only, or No sidebar. Grasshopper 1 shows component icons and suggestions without a preview sidebar.
- **Rail:** Detached, Docked, or No rail. The favorites and groups tokens still work when the rail is hidden.
- **Colors:** Follow the Grasshopper 2 palette, choose another accent, or create and edit custom palettes with RGB or HSV controls and opacity.
- **Popup motion:** change it in the **WireSensei → Popup motion** menu (System, Instant, Subtle or Soft in Grasshopper 2).
- **Search shortcut:** change or record it in **Options → General**.

## Optional local learning

| Setting | Default | What it does |
| --- | --- | --- |
| Statistical ranking | On | Uses saved connection statistics to reorder suggestions |
| Continuous learning | Off | Records new connections that stay in place for at least two seconds |

Use **WireSensei → Learning** to inspect suggestions, view statistics, import or reset learning history. Grasshopper 1 can also learn from `.gh` and `.ghx` files you choose; that importer is Grasshopper 1 only. Turning both learning settings off keeps the built-in suggestions and preserves existing history.

WireSensei has no telemetry or upload service. Grasshopper 1 stores preferences and learning under `%APPDATA%\WireSensei`; Grasshopper 2 stores its own under `%APPDATA%\Grasshopper2\Settings` (`WireSensei-GH2.ghs` and `WireSensei-GH2.wslearn`). The two hosts never read or write each other's files. Saved groups can contain geometry, scripts and other component settings; keep your settings files and backups private.

## Beta notes and known differences

This is a beta release. Test on copies of important definitions.

- Dynamic sockets, ambiguous inputs, generic types and third-party shortcuts can still need manual wiring. Grasshopper checks whether connected values can convert. If a wire is not placed as expected, check **WireSensei → Last popup timing**.
- Grasshopper 1 has no preview sidebar (its host exposes component icons and suggestions only).
- Grasshopper 2 has no Grasshopper 1 starter group presets and no `.gh`/`.ghx` file-learning importer; create groups from your canvas selection. Quick text and value objects use native Grasshopper 2 Text Input and Value components instead of Grasshopper 1 Panels.
- Verified socket-specific suggestion rules are more extensive in Grasshopper 1. Grasshopper 2 uses its native contract model plus a smaller set of verified rules because many Grasshopper 1 components and ports do not exist in Grasshopper 2.
- Expression variables: Grasshopper 1 creates a single-variable Expression; Grasshopper 2 supports up to two variables and maps a declared variable name to `x`.
- Grasshopper 1 runs in Rhino 8 and 9 on Windows (built against Rhino 8 references). Grasshopper 2 requires Rhino 9 on Windows. The 0.3.0 host checks and captures were run in Rhino 9.2.

When [reporting an issue](https://github.com/taqialdean/WireSensei/issues), include your Rhino and WireSensei versions, component and socket names, wire direction, and what you expected to happen. Include **WireSensei → Last popup timing** if a popup or connection was missed.

## Build from source

Extract `WireSensei-0.3.0-Source.zip` from the [releases page](https://github.com/taqialdean/WireSensei/releases), or clone this repository. The source uses shared C# files compiled directly into each plugin, with no extra shared DLL. Both the Grasshopper 1 and Grasshopper 2 assemblies are version 0.3.0.

Requirements: Windows, Visual Studio 2022 C# build tools (Roslyn `csc.exe`), Rhino 8 with Grasshopper 1 references, and Rhino 9 with Grasshopper 2 references. The build scripts try `G:\Program Files\Rhino 8` / `G:\Program Files\Rhino 9`, then `%ProgramFiles%\Rhino 8` / `%ProgramFiles%\Rhino 9`. Set the `RHINO8`, `RHINO9` or `CSC` environment variables if your paths differ.

- `build.cmd` runs the shared Core checks and logic tests, checks the plugin manifest, and builds `bin\WireSensei.gha`.
- `check-gh2.cmd` builds `bin\WireSensei-GH2.rhp`.
- `build-gh2-test.cmd` calls `check-gh2.cmd` and compiles the Grasshopper 2 test library.
- `test-palette.cmd` and `test-focus.cmd` run Grasshopper 1 smoke tests.

Outputs are written to `bin\`; copy them to your test host or plugin folder. Host assemblies are referenced at compile time, not redistributed.

## Credits and license

[WireSensei](https://github.com/taqialdean/WireSensei) by [Taqieddin](https://github.com/taqialdean) · Copyright © Taqieddin. Inspired by the wire search in **Blender Geometry Nodes** and the reusable groups in **Polymita**.

Distributed under [GNU GPL v3 only](LICENSE) (GPL-3.0-only), without warranty. See [NOTICE](NOTICE) for section 7 attribution terms and additional permission to link with Grasshopper 1 on Rhino 8 or 9 and Grasshopper 2 on Rhino 9. Rhino, Grasshopper and their host libraries are supplied separately and are not included.

Rhino and Grasshopper are trademarks of Robert McNeel & Associates. WireSensei is an independent project and is not affiliated with or endorsed by Robert McNeel & Associates.
