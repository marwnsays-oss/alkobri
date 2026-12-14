# Al-Kobri Windows host - recovered C# source

Source recovered by decompiling the shipped `alkobri.exe` (ILSpy 9.1, whole-project mode), then fixing what the decompiler emitted until it compiles cleanly. Behaviour, UI, security checks and the relay/keeper/controller protocol are unchanged.

## Target framework

- `net48` (.NET Framework 4.8), `OutputType=WinExe`, `PlatformTarget=x64`, `LangVersion=12`, `AllowUnsafeBlocks=true`, assembly name `alkobri`, icon `app.ico`.
- The original assembly has **no `TargetFrameworkAttribute`** (it was built with a legacy, non-SDK project), so the exact TFM is not recorded in the binary. What the code requires: `ClientWebSocket` (.NET 4.5+), `System.Numerics.BigInteger`, `System.Web.Extensions.JavaScriptSerializer`, DPAPI. The decompiler guessed `net40`, which does not compile. `net48` is the practical target; if the original was 4.6.2 or 4.7.2 you can lower `<TargetFramework>` and it still builds.
- Framework references: `System`, `System.Core`, `System.Drawing`, `System.Windows.Forms`, `System.Numerics`, `System.Security` (DPAPI `ProtectedData`), `System.Web.Extensions` (`JavaScriptSerializer`), `System.Xml`.
- Build-only NuGet package: `Microsoft.NETFramework.ReferenceAssemblies` 1.0.3. It supplies the 4.8 reference assemblies so the project builds on Linux/macOS; on Windows it is harmless.
- No third-party runtime dependencies. Everything else is BCL.

## Build

```
dotnet build -c Release
```

Output: `bin/Release/net48/alkobri.exe`. On Windows, Visual Studio 2022 or `msbuild alkobri.csproj` works too.

## Run

`alkobri.exe` - it self-elevates via `runas` unless started with `--elevated`. First launch shows the setup wizard unless `%LOCALAPPDATA%\AlKobri\setup.json` contains `"done":true`. State lives in `%LOCALAPPDATA%\AlKobri\host-state.dpapi`, DPAPI-protected per user.

Diagnostic modes preserved from the original: `--self-test`, `--updater-selftest <a> <b> <c>`, `--wizard-shots <dir>`, `--updater-hold <seconds>`, `--post-update <file>`, `--elevated`.

## Compile problems that had to be fixed (8 kinds, no behaviour change)

1. **`Timer` ambiguity** - `MainWindowForm.cs` imports both `System.Windows.Forms` and `System.Threading`. The frame timer is a WinForms timer (`Tick`, `Start`/`Stop`), the watchdog is a `System.Threading.Timer`. Qualified both field declarations and the two `new Timer(...)` sites.
2. **`ControlCollection` in `SetupWizardForm.cs`** - the class derives from `Form`, so the bare name bound to the inherited `Form.ControlCollection` and 9 assignments failed. Changed to `Control.ControlCollection`.
3. **`Interlocked.Read(in ...)`** - decompiler emitted `in`, C# needs `ref`. 4 sites (`MainWindowForm` x3, `SessionIo` x1).
4. **Index-from-end** (`array[^1]`) needs `System.Index`, which .NET Framework does not have. Rewritten as `array[array.Length - 1]` (3 sites: `BgPathJail` x2, `HostCryptoPrimitives` x1).
5. **`FileAttributes.None`** does not exist on .NET Framework; the IL used the zero value, so `(FileAttributes)0` (4 sites in `BgPathJail`).
6. **`ProtectedData` / `DataProtectionScope` unresolved** - added `<Reference Include="System.Security" />`.
7. **`((Form)this)._002Ector();` in `LocalApprovalDialog.cs`** - a mangled `base..ctor()` call. Removed; the implicit base call is identical.
8. **Project file** - the decompiler emitted `Microsoft.NET.Sdk.WindowsDesktop` (no longer shipped), `net40`, and `HintPath`s pointing into the decompiling machine's .NET 10 runtime. Replaced with a plain SDK-style `net48` project and explicit framework references.

Nothing needed a hand rewrite: every method body decompiled to readable C#. The `//IL_xxxx: Unknown result type (might be due to invalid IL or missing references)` comments are ILSpy noise (it lost track of a few `object` casts), not missing code.

## Equivalence check against the original

| | original | rebuilt |
|---|---|---|
| TypeDefs | 77 | 86 |
| MethodDefs | 467 | 489 |

The extra types and methods are all compiler-generated: `<>c` delegate caches, `<>c__DisplayClass*` closures, async state machines (`<ToggleListeningAsync>d__37`, `<ConnectAsync>d__19`, ...), `PrivateImplementationDetails`, and Roslyn's `EmbeddedAttribute` / `RefSafetyRulesAttribute`. Every hand-written type in the original is present; no application type or method is missing.

The original also embedded a default `asInvoker` application manifest (no DPI or supportedOS entries); it is kept here as `original-app.manifest.txt`. The default manifest the current SDK generates is equivalent, so it was not wired back in.

## Verification performed

- `dotnet build`: 0 warnings, 0 errors.
- Rebuilt exe run under Wine 12.0-rc2 + wine-mono 11.3.0 on Linux/Xvfb: `MainWindowForm` appears (see `verification/mainwindowform.png`) and the app wrote its `--post-update` "shown" marker.
- `LocalApprovalDialog` and `ActiveSessionBannerForm` both construct and display (`verification/local-approval-dialog.png`, `verification/active-session-banner.png`), including the SAS digits and the countdown reject button.
- Caveat: wine-mono has no CNG, so `CngKey.Create` throws `NotImplementedException`. Identity generation and the `--self-test` crypto path cannot run there. The smoke test used a pre-seeded state file with a stand-in identity blob and a relay URL of `ws://127.0.0.1:9`, so nothing touched a real relay. A final launch on real Windows is still worth doing.

## Untouched (as required)

Local approval dialog, SAS comparison, session banner, the red stop control, DPAPI store, pairing/handshake, wire framing, the background file jail, and the native input executor are byte-for-byte the decompiled logic, unmodified apart from the mechanical fixes listed above. No relay, keeper, controller or viewer code is in this project.

## File list

```
alkobri.csproj
BUILD-AND-RUN.md
app.ico
logo-tight.png                (embedded resource, LogicalName "logo-tight.png")
original-app.manifest.txt     (manifest extracted from the shipped exe, for reference)
Properties/AssemblyInfo.cs
AlKobri.Host/ActiveSessionBannerForm.cs
AlKobri.Host/ActiveSessionContext.cs
AlKobri.Host/Base64Url.cs
AlKobri.Host/BgFrame.cs
AlKobri.Host/BgFrameException.cs
AlKobri.Host/BgFrames.cs
AlKobri.Host/BgFsEngine.cs
AlKobri.Host/BgFsHooks.cs
AlKobri.Host/BgFsRouter.cs
AlKobri.Host/BgJailException.cs
AlKobri.Host/BgJson.cs
AlKobri.Host/BgJsonException.cs
AlKobri.Host/BgObject.cs
AlKobri.Host/BgOp.cs
AlKobri.Host/BgOpException.cs
AlKobri.Host/BgPathJail.cs
AlKobri.Host/BgStatus.cs
AlKobri.Host/DpapiHostStore.cs
AlKobri.Host/HardwareInputData.cs
AlKobri.Host/HostCryptoPrimitives.cs
AlKobri.Host/HostSessionCipher.cs
AlKobri.Host/ITransportChannel.cs
AlKobri.Host/InputExecutionResult.cs
AlKobri.Host/KeybdInputData.cs
AlKobri.Host/LocalApprovalDialog.cs
AlKobri.Host/MainWindowForm.cs
AlKobri.Host/ManagedAes256Gcm.cs
AlKobri.Host/MouseInputData.cs
AlKobri.Host/NativeInputExecutor.cs
AlKobri.Host/P256EcdhMath.cs
AlKobri.Host/PairedAssistantEntry.cs
AlKobri.Host/PairingAndHandshakeService.cs
AlKobri.Host/PendingChallengeInfo.cs
AlKobri.Host/PersistedHostState.cs
AlKobri.Host/Program.cs
AlKobri.Host/ProtocolException.cs
AlKobri.Host/ScreenFrameCaptureResult.cs
AlKobri.Host/ScreenTileProvider.cs
AlKobri.Host/ScreenTileRecord.cs
AlKobri.Host/SessionIo.cs
AlKobri.Host/SetupWizardForm.cs
AlKobri.Host/SetupWizardInfo.cs
AlKobri.Host/SlotStore.cs
AlKobri.Host/TranscriptBuilder.cs
AlKobri.Host/Updater.cs
AlKobri.Host/UpdaterOptions.cs
AlKobri.Host/WinInputStruct.cs
AlKobri.Host/WinInputUnion.cs
AlKobri.Host/WireFrameCodec.cs
AlKobri.Host/WsTransportChannel.cs
verification/mainwindowform.png
verification/local-approval-dialog.png
verification/active-session-banner.png
```

`AlKobri.Host/` holds 50 source files: the three WinForms classes (`MainWindowForm`, `LocalApprovalDialog`, `ActiveSessionBannerForm`), the setup wizard, `Program`, the pairing/handshake service, transport, crypto, screen tiling, native input, the background file engine, and the updater.
