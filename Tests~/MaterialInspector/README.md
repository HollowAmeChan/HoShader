# Material Inspector contracts

`LwguiInspectorContracts.cs` is the current fixture for stock LWGUI and its native flat fallback. Copy it into a private `D:/Temp/` Unity 6000.3 host containing all seven URP packages plus Effect_BIRP. Set `HO_LWGUI_CONTRACTS_MODE` to `LWGUI` or `Fallback`, set `HO_LWGUI_CONTRACTS_OUTPUT` to a new external JSON path, then run `LwguiInspectorContracts.Run` with a graphics device. Install/remove upstream `com.jasonma.lwgui` through Package Manager to run both modes.

The fixture resolves each GUI by TypeCache/fullname and covers thirteen shader entry points, including Eye and four skies. It explicitly expands the native MaterialEditor before sending single/mixed Layout/Repaint events, checks public property routes and paired hidden fields, rejects group-prefix collisions and accidental keyword visibility conditions, and verifies passive serialized/dirty stability after initialization plus material validation and one multi-material Undo. It saves/restores the pipeline asset and native shader-pipeline tag because a synchronous batch method has no intervening render frame to publish the URP context. Route checks prove structural reachability; they do not claim a mouse click on every field or visual acceptance of stock LWGUI.

2026-11-26, Unity 6000.3.15f1, both final runs exited 0:

- Stock upstream LWGUI 1.41.0, thirteen shaders, 10,589 assertions: `D:/Temp/ho-lwgui-contracts-installed-v2-20261126.json` and `.log`.
- Package removed, native fallback, thirteen shaders, 2,849 assertions: `D:/Temp/ho-lwgui-contracts-fallback-v7-20261126.json` and `.log`.

Earlier attempt logs are retained. Fallback v6 predates the explicit native-Inspector expansion assertion and is superseded by v7; it is not the final drawing evidence. ShaderLab parse errors and the BIRP missing constants were fixed in product code before the final runs. The shared private host is restored to stock LWGUI after these checks.

## Retired custom-inspector experiment

`MaterialInspectorDataContracts.cs` and `MaterialInspectorViewContracts.cs` validate the retired custom UI and must not be executed against the current LWGUI implementation. Their old HEX/ST/JSON clipboard, custom title, language-button and layout contracts no longer apply. The scripts remain only as historical evidence; the current test does not require those retired controls.

The historical data fixture recorded 36 passing checks on 2026-11-26 in `D:/Temp/ho-ui-v2-data-contracts-20261126.json` and `.log`. Its original focus-related failure remains in `ho-ui-v2-data-contracts-attempt1-20261126.log`. These results describe the earlier experiment, not the current inspector.

Retired Data/View script names below refer to local historical evidence; those obsolete scripts are not included in the current checkout or current CI fixture.
