# WireSensei v0.1.2 — Public Beta

WireSensei brings contextual wire search to Grasshopper 1 on Rhino 9 for Windows. Drop a wire to find and connect components or insert a saved group. Inspired by Blender Geometry Nodes' wire search and Polymita's reusable groups.

Created by **[Taqieddin](https://github.com/taqialdean)**.

**Public beta** · Grasshopper 1 on Rhino 9 for Windows. Try this release on a copy of your definition. It has known limitations and has not been confirmed stable for production.

## What's new in 0.1.2

- **Smart connections** is on by default. When you select a component, WireSensei prefers a matching type. If the dragged socket is generic, Geometry favors geometry sockets and Data can use any free socket. This also works when dragging backwards. Grasshopper checks conversion, so a connected wire can still give a warning. Turn off **WireSensei → Options → Smart connections** to disable this fallback. Suggestions, learning and saved group wiring are independent.
- Drag from Geometry or Mirror carrying a mesh and choose Mesh | Curve or Mesh | Plane. Generic outputs use solved values and can trace connected parameters when data is unavailable. The same matching rules apply across data types.
- For a new component with equally compatible typed inputs, a matching socket name takes priority. Otherwise WireSensei uses the first free match, such as A on a subtraction or difference. Check the order for operations where it matters. Saved group boundaries stay unchanged.
- Improved wiring for Rectangle, Boundary Surfaces, Simple Mesh, Loft, Mesh | Plane and Colour Swatch, including Human's Custom Preview Lineweights.
- Search uses Grasshopper aliases and native results alongside WireSensei matches. Try SDiff, boolean difference or Mesh | Plane. Exact names get priority over partial results.
- Type `0.5<5<5.000` to make a slider with three decimal places, `f(x)=x*x^2` for a single-variable expression, or `//hello` or `"hello` for a panel.

## Download

Open the [v0.1.2 release](https://github.com/taqialdean/WireSensei/releases/tag/v0.1.2), download **WireSensei-0.1.2-Windows.zip** and extract it. The GitHub source archives are for developers.

## Install or remove

1. Open Grasshopper and select File → Special Folders → Components Folder. Save your work and close Rhino.
2. Place only WireSensei.gha in that folder. Replace any previous WireSensei copy. The folder can be shared across Rhino versions. This unsigned plugin has only been tested on Rhino 9 for Windows.
3. Restart Rhino and open Grasshopper. Look for the WireSensei menu. If loading fails, keep security settings intact and check the Rhino command history.
4. To uninstall, close Rhino and remove WireSensei.gha. This preserves local preferences, saved groups and learning data.

## Try it

- Drag from Divide Curve → Points to find PolyLine. Compare the Tangents and Parameters outputs. Drag backwards from an unused input to find sources.
- Press Ctrl + Shift + K with the canvas focused to open search without a wire. Change the shortcut in Options if another plugin uses it.
- Use Up, Down and Enter to choose. Escape cancels. Undo reverses a single placement and its connection together.
- Use ☆ to bookmark a component and @fv to find favorites. Stars do not change regular ranking.
- Select components and choose Assign group from selection. Search @gr or type an exact group alias to insert a saved assembly. Shift-click a group to browse members. Only use trusted components and saved groups. Insertion can run third-party code and solve a definition.
- Use Last popup timing to diagnose delays and Learning → Inspect last ranking to see why suggestions appeared.

## Personalization and privacy

Open WireSensei → Learning. Two independent switches control personalization.

| Setting | Default on first install | Effect |
| --- | --- | --- |
| Statistical ranking | On | Mix saved statistics into the built-in socket and type suggestions. Disable to use built-in suggestions alone. |
| Continuous learning | Off | Record new direct connections after a two-second quiet period if still connected. Switching off stops new recording. |

Turn both off to work without automatic recording or personalized ranking. Neither switch erases history. Learn from files is a separate manual action. Review the summary before confirming an import. Reimporting a definition replaces its own file votes. Other definitions stay. Use Reset learning history to clear the active profile. Separate backups and exported copies remain.

WireSensei has no telemetry or upload service. Under %APPDATA%\WireSensei, learning.xml stores identifiers for components, sockets and definitions, timestamps and connection counts. It excludes project geometry and scripts. In contrast, options.xml and its backups contain preferences and saved groups, which can include geometry, scripts and other component state. Treat these files and exported profiles as private. Windows profile roaming or external sync software can copy files independently.

## Limits and feedback

Generic outputs are inspected locally without solving the definition again. For empty trees or trees over 32,768 items or paths, WireSensei checks nearby sources through generic parameters and matching input/output pairs. This is a heuristic. Mixed values and unsupported types may still need manual wiring. A wire to a Surface parameter does not guarantee that a multi-face Brep can convert to a surface. If a placement has no wire, open Last popup timing to see the detected type and candidate sockets.

Results depend on installed libraries. Compatibility is estimated. Ambiguous inputs, dynamic ports, proprietary types and occupied reverse targets may stay unwired. Cold startup can delay the first search. Report problems with Rhino build, plugin versions, socket names, wire direction and steps to reproduce. Omit private project files and profiles.

## Build from source

Use Visual Studio 2022 with C# desktop tools, .NET Framework 4.8 targeting files and Rhino 9 with Grasshopper installed. Set RHINO9 to your Rhino installation directory and CSC to Roslyn csc.exe if needed. Run build.cmd. It runs search and learning tests, compiles bin\WireSensei.gha and checks assembly references. Optional tests include test-focus.cmd, test-palette.cmd, test-training.ps1, test-ports.ps1 and test-group.ps1. These require local Windows or host dependencies. The build does not install the plugin.

## License

Copyright © Taqieddin. WireSensei is distributed under [GNU GPL version 3 only](LICENSE), with [attribution terms and additional permission to link with Rhino 9 and Grasshopper 1](NOTICE). These host applications and their libraries are supplied separately. WireSensei comes without warranty.

