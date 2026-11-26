Public material shaders use the `Ho/` menu root. Material families follow `Ho/<family>/<pipeline>/<leaf>`; Skin keeps Stylized, Commercial and Eye together, and Environment keeps Lit beside its Sky submenu. Game-specific shader families retain their existing grouping below the common root.

The optional sibling Ho pipeline checkout is also checked for stale shader identifiers, including runtime RT material-family classification. Pass `--pipeline-root` when its checkout has a different location. Internal Hidden shader identities stay unchanged.

`contract.json` records public declarations and their stable GUIDs. Previous names are audit data, without compatibility aliases. `check_shader_menu.py` only reads sources: it verifies declarations, detects duplicate public entries and stale identifiers in active code, tests and material contracts, and checks ShaderGraph menu paths when present. Hidden passes, vendored LWGUI/research and retired migration sources are outside this menu contract.

```powershell
python docs/shader-menu/check_shader_menu.py
python -m unittest discover -s docs/shader-menu -p 'test_shader_menu_contract.py'
```

To also check project-owned MMD stage shaders, pass `--mmd-source-root` pointing to their existing owner directory containing `Runtime` and `Editor`. These files stay in the project and retain their original meta GUIDs; the optional check adds the two `Ho/MMD/Stage` entries and their active references.

`ShaderMenuChecks.cs` is a disposable-host regression fixture. Copy it into the host's `Assets/Editor`, install the eight material packages and their normal dependencies, and provide `Assets/ShaderMenu/fixture-plan.json` with 15 entries: the 13 material shaders plus private copies of the two MMD shaders. Each entry records `name`, `previousName`, `assetPath`, `guid`, and `builtIn`. The fixture checks current `Shader.Find` resolution, absence of old aliases, stable GUIDs and every material pass. It switches the temporary render pipeline for Built-in entries and writes a fresh external `HO_SHADER_MENU_REPORT`; it never modifies source materials or the production project.
