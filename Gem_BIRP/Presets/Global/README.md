# Global Presets

This folder contains complete-material presets for `HoShader/Gem/BIRP/Crystal Gem Transparent`.

## Authoring rules

- Store one editable Unity Material (`.mat`) per look in this folder or a named subfolder.
- Keep the preset on the Transparent gem shader. Materials using another shader will be ignored by the future preset catalog.
- Use stable ASCII file names such as `Ice_Layered.mat`, `Diamond_Clear.mat`, or `Ruby_Warm.mat`.
- A global preset may change surface inputs, component parameters, compile switches, render settings, and referenced textures. Component-local presets remain in the Inspector menu and do not belong here.
- Do not put temporary test materials or scene-specific copies in this folder.

The top Inspector preset menu will later scan this directory, show the assets as global looks, and apply them with Undo to one or more selected materials. The existing reset and disable actions remain separate utility commands.
