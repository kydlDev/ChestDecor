How does the Colours tab work in detail?

* Pick a **part** in the list, then choose a colour: click a **swatch**, move the **Red / Green / Blue** sliders, the
  **Brightness** slider (keeps the hue, 0 - 100%; the dots under it jump to 25% steps) or type a **hex** code. The row's **Reset** button puts that part back to its original look.
* Valheim chests use a single material and a single small texture for both the wood and the metal, so the mod analyses that texture and splits it into two colour regions, **base** (the larger area, usually the wood) and **trim** (the smaller area, usually hinges and bands), which are listed as separate parts. If a texture has no clearly separate second region it stays a single part (setting *Split Texture Into Parts*). The **Grausten chest**'s skulls use the same texture as its stone, so they are found by their shape and listed as their own part, **Skulls**.
* **Colour mode** (per part, below the colour picker):
  * **Tint** multiplies the colour with the chest's existing texture. Bright, saturated colours show best, and very dark textures stay dark.
  * **Full colour** repaints the part: the original texture's grain and shading are kept, but its colour and darkness are replaced, so the colour you pick is the colour you get, even on the dark chests.
  * **Apply mode to all parts** gives every coloured part the mode currently shown.
  * Parts you haven't coloured yet start in the last mode you clicked (or the *Default Colour Mode* setting).
* **Preview** shows the current colours on the chest without saving. **Save** stores the colours on the chest; they persist with the world and other players with the mod see them. **Revert** throws away unsaved edits and goes back to the last saved colours.

Tip: use **Full colour** for dark wood or dark metal, and **Tint** when you want to keep the original material's own colour variation showing through.
