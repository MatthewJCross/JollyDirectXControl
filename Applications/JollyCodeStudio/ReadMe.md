# JollyCodeStudio

A standalone source code and hexadecimal editor for Windows, built with .NET 10, WPF and Jolly2DEngine. The reusable controls live in Jolly2DEngine.dll; the Studio application is a thin host.

## Features

- Virtualised custom text rendering, syntax highlighting, folding, minimap, smart indentation, bracket matching, multiple carets and rectangular selection.
- Advanced line editing, comments, regular expression search, file-wide search and replacement, completion and document outline.
- Split views with shared or independent documents, optional synchronised scrolling, line comparison and bidirectional merging.
- Integrated binary editing, hexadecimal and ASCII views, undo/redo, search and endian inspection.
- Document tabs, session restoration, configurable appearance and standard Jolly application styling.

## Build

Requires Windows, .NET 10 SDK, Visual Studio with WPF support and x64. Build Jolly2DEngine in Release x64, then Applications/JollyCodeStudio. The host references the engine DLL in Libraries; its in-solution build target copies the matching engine output.

## Reuse in other applications

### Referencing the engine

Create a WPF .NET 10 Windows x64 project. Copy the matching Release x64 engine distribution into Libraries, including Jolly2DEngine.dll, dependency DLLs, dependency metadata and the Rendering/DirectX/Shaders hierarchy. Keep the DLL and dependencies from the same build. The following project fragment uses an assembly reference, not a compile-time project reference.

```xml
<PropertyGroup>
    <TargetFramework>net10.0-windows</TargetFramework>
    <UseWPF>true</UseWPF>
    <PlatformTarget>x64</PlatformTarget>
</PropertyGroup>
<ItemGroup>
    <Reference Include="Jolly2DEngine">
        <HintPath>Libraries\Jolly2DEngine.dll</HintPath>
        <Private>true</Private>
    </Reference>
    <None Update="Libraries\**\*"
          CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```

### Embed the complete workspace

Declare the workspace namespace in your Window or UserControl and place the control inside a Grid. Give each host a distinct SettingsKey to avoid sharing workspace settings unintentionally. Call RestoreWorkspace after initialisation and SaveWorkspace when closing. LoadFile opens a path in the workspace. Editor returns the currently active text editor; do not cache it across pane changes. AboutRequested allows the host to supply its own About dialog.

```csharp
xmlns:workspace="clr-namespace:Jolly2DEngine.Controls.JollyCodeWorkspace;assembly=Jolly2DEngine"

<workspace:JollyCodeWorkspace x:Name="Workspace"
                             SettingsKey="MyApplication" />

// After InitializeComponent():
Workspace.RestoreWorkspace();
Workspace.LoadFile(@"C:\Source\Example.cs");
Closing += (_, _) => Workspace.SaveWorkspace();
```

### Embed a source editor

Use JollyCodeEditorView when you want integrated scrollbars without the full workspace. The Editor property exposes the underlying control. Attach a CodeDocument, set the language and appearance, and subscribe to PositionChanged or document Changed as needed. Offsets and document line indices are zero-based; CaretLine and CaretColumn are one-based. Document text is normalised to LF. Choose the desired encoding and line endings when saving from your own host.

```csharp
using Jolly2DEngine.Controls.JollyCodeEditor;

// Inside your window initialisation method:
var view = new JollyCodeEditorView();
EditorHost.Children.Add(view); // EditorHost is a Grid.
var document = new CodeDocument();
document.Load(File.ReadAllText(path));
view.Editor.AttachDocument(document);
view.Editor.Language = "CSharp";
view.Editor.TabSize = 4;
view.Editor.SmartIndentation = true;
view.Editor.ApplyAppearance(new EditorAppearance(FontSize: 15));
view.Editor.Select(0, 0);
// Save explicitly:
File.WriteAllText(path, document.ToString());
```

### Embed a hex editor

Use JollyHexEditor with a BinaryDocument for ROMs, disk images or memory snapshots. Attach accepts the byte model; Move sets the caret and WriteBytes edits data. Read and ToArray return byte data for inspection or saving. The raw hex control is not a live emulator memory provider: explicitly synchronise snapshots or implement an adapter in your host. Do not write back to running emulator memory without appropriate bounds and thread coordination.

```csharp
using Jolly2DEngine.Controls.JollyHexEditor;

// Inside your window initialisation method:
var hex = new JollyHexEditor();
EditorHost.Children.Add(hex);
var document = new BinaryDocument(File.ReadAllBytes(path));
hex.Attach(document);
hex.BytesPerRow = 16;
hex.Move(0);
// Save a separate copy:
File.WriteAllBytes(outputPath, document.ToArray());
```

## Supported languages

The language menu supports C#, C, C++, HLSL, Python, JavaScript, SQL, PLC Structured Text, XML/XAML, HTML, CSS, JSON, Markdown and plain text. Assembly support covers 6502/6510, 65C02, Z80, 68000, x86 (16/32-bit), x64, ARM32/64, MIPS and RISC-V, including Intel and AT&T syntax variants.

## Current limitations

Comparison is line-based with bounded look-ahead. It does not provide permanent blank-row alignment or character-level highlighting. For repeated lines or complex rearrangements, verify merge results manually. Close split returns to the single-pane workspace. Binary documents are held in memory. The workspace limits binary file opening to 64 MiB. Undo and redo are separate from text editing history. Save binary edits to a new file when inspecting ROMs, disk images or executable files. Language navigation is pattern-based, not compiler-backed.

## Documentation

See JollyCodeStudio_User_and_Developer_Manual.pdf for operating instructions, integration examples and troubleshooting.
