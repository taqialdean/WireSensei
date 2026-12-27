# WireSensei

**Drag a wire into empty space to find the next Grasshopper component.**

WireSensei suggests components before you type. Drag from an output to find what can use it, or drag backwards from an input to find what can supply it. Choose a result and WireSensei places it on the canvas and tries to connect the matching socket.

**0.2.3.1 development revision** · Grasshopper 1 · Rhino 8 and 9 on Windows

[GH2 preview 0.2.5 and installation](GH2-PREVIEW.md) · [Shared architecture](ARCHITECTURE.md). The following feature guide describes GH1.

## Popup motion and typing

Open **WireSensei → Popup motion**. System uses a 60 ms fade when Windows allows client-area animations. Choose Instant, Subtle (60 ms) or Soft (90 ms) to override it. The field stays in place. Start typing right away to finish the transition. A key sent to the active canvas during focus recovery can reach the open search box.

Built against Rhino 8.0 references. Live Rhino 8 testing is pending. This development snapshot includes source and license files.

## What's new in 0.2.2

WireSensei now checks for an empty drop as soon as Grasshopper finishes handling the wire. You can start typing while the component list loads. If Grasshopper completes a connection, search stays closed.

**Try it with Series.** Drag backwards from the unconnected **Count** input to empty canvas, type `//99` and press **Enter**. WireSensei creates a Panel containing `99` and connects it to Count. This also works for Start and Step. Integer inputs need whole numbers. Existing incoming wires stay in place.

## Try it with Divide Curve

Drag from three different outputs on the same component and see how the suggestions change.

| Drag from | Suggestions you might see |
| --- | --- |
| Points | Polyline, Interpolate, Point List |
| Tangents | Amplitude, Line SDL, Plane Normal |
| Parameters | Shatter, Evaluate Curve, Perp Frame |

WireSensei considers the data type, component, exact socket and wire direction. Results can vary with your installed libraries and learning settings. You can search both native and third-party components.

## Install

1. Build from source or use the earlier 0.2.3 test ZIP. Use a disposable definition. Back up your current plugin outside all Grasshopper load folders before replacing it. If Package Manager already supplies WireSensei, use a separate test profile or remove the package before a manual installation. Use one installation method to avoid duplicate copies.
2. In Grasshopper, open **File → Special Folders → Components Folder**.
3. Leave the folder open, save your work and close Rhino.
4. Copy `WireSensei.gha` into that folder, replacing any previous copy.
5. Restart Rhino and open Grasshopper. Check **WireSensei → About WireSensei** for **0.2.3.1** in this development build or **0.2.3** in the earlier test ZIP.

This is a GH1 build. For rollback, close Rhino and restore the previous plugin using its original installation method. To uninstall, close Rhino and remove `WireSensei.gha`. Your preferences, groups and learning history stay on your computer.

## Quick controls

| Action | How |
| --- | --- |
| Search without a wire | Focus the canvas and press **Tab twice**. This also works before opening a definition. |
| Navigate and place | Use **↑** and **↓**, then **Enter** |
| Cancel | **Esc** |
| Add or remove a favorite | **Ctrl + right-click** a result |
| Browse favorites | Select **★** |
| Insert a saved group | Select **Groups**, then choose a group |
| Browse individual group members | **Shift + click** a group |

You can also type a Grasshopper alias, a mathematical operator, `//6` for a panel or `0.5<5<5.000` for a number slider.

## Reuse a workflow

Select components on the canvas and choose **WireSensei → Assign group from selection**. Give the group a name and alias. WireSensei saves the layout, component settings, internal wires and connection points.

Eight editable presets are included. Try **Loft+Options** or **TreeBranch+Construct Path**. Type `@loft` to recall Loft+Options directly. Some saved groups need third-party components installed on your computer.

## Make it yours

Open **WireSensei → Options** to change the shortcut, manage groups and favorites, or choose **Minimal**, **Grasshopper** or **Soft**. Each layout can use any color palette. New installations start with Minimal and Porcelain.

### Optional local learning

| Setting | Default | What it does |
| --- | --- | --- |
| Statistical ranking | On | Uses saved connection statistics to reorder suggestions |
| Continuous learning | Off | Records new connections that stay in place for at least two seconds |

Use **WireSensei → Learning** to inspect suggestions, learn from selected files or reset learning history. Turning both settings off keeps the built-in suggestions and preserves existing history.

WireSensei has no telemetry or upload service. Preferences, saved groups and learning history are stored under `%APPDATA%\WireSensei`. Saved groups can contain geometry, scripts and other component settings. Keep your settings files and backups private.

## Beta feedback

Test on a copy of important definitions. Dynamic sockets, ambiguous inputs and third-party shortcuts can still cause unexpected behavior. Grasshopper checks whether connected values can convert.

If a wire fails to connect, check **WireSensei → Last popup timing**. When [reporting an issue](https://github.com/taqialdean/WireSensei/issues), include your Rhino and WireSensei versions, component and socket names, wire direction, and what you expected to happen.

## Build from source

Keep the Core, GH1, GH2 and tests folders next to the build scripts. It contains the plugin source, build scripts, tests and bundled group presets.

Install Visual Studio 2022 with C# desktop tools, .NET Framework 4.8 targeting files and Rhino 8 with Grasshopper. Run `build.cmd` to run the automated checks and compile `bin\WireSensei.gha`. Set `RHINO8` and `CSC` if your installation paths differ.

## Credits and license

[WireSensei](https://github.com/taqialdean/WireSensei) by [Taqieddin](https://github.com/taqialdean) · Copyright © Taqieddin. Inspired by the wire search in **Blender Geometry Nodes** and the reusable groups in **Polymita**.

Distributed under [GNU GPL v3 only](LICENSE) (GPL-3.0-only), without warranty. See [NOTICE](NOTICE) for section 7 attribution terms and additional permission to link with Grasshopper 1 on Rhino 8 or 9. Rhino, Grasshopper and their host libraries are supplied separately.
