# Mod support: a concept

**Status:** a concept captured with the user, 2026-12-22. Nothing here is scheduled or built. Before any of it is built, it gets a full spec, the review loop and the user's approval, like every UI feature.

## The problem

The designer reads every enabled mod's buildings from the game's own dump (`data-raw-dump.json`) and their pictures from the mod's folder or zip. That covers anything a mod defines as **data**. It cannot cover what a mod does in **script** (`control.lua`), which runs only inside the game:
- windows the mod builds itself in place of its type's window (`on_gui_opened`);
- pictures it draws while the game runs (the rendering API: text on a billboard, overlays);
- settings it keeps somewhere the blueprint doesn't show plainly (usually `tags`).

Running mods' scripts would mean reimplementing the game's runtime API, which is out of reach (discussed 2026-12-22). The concept instead lets a mod declare what its scripts do, in a few lines, using names the mod maker already knows: prototype names and blueprint fields.

## Levels of support

Each level works without the ones above it.

**Level 0: automatic, nothing asked of anyone.** Every placeable prototype in the dump:
- is drawn by its sprites, or as its **footprint** (`collision_box`) with its icon where the designer can't read its sprites;
- follows the placement rules in its data (collision masks, tile and surface conditions);
- opens its type's window (m4-design §5), or the fallback window (§5.12) when its type has none.

A mod's building is never missing from the designer; at worst it is a footprint with an icon. The only thing that can be **wrong** at this level is a window the mod replaces: the designer offers the type's settings while the game shows something else.

**Level 1: declare a replaced window.** One line per building: "this building's window is the mod's own". The designer then shows the fallback window (picture, modules, "settings kept as they are"). Its settings are never edited, so they are never wrong. This is the minimum a mod maker would write, and the most useful.

**Level 2: describe the window.** The mod lists its building's settings as rows of the designer's shared controls (m4-design §4): checkbox, switch, radio group, slider with a number box, dropdown, text, signal slot, item slot. Each row names:
- the blueprint field it writes, almost always under `tags`;
- its label (a locale key from the mod's own locale files, or plain text);
- its default, and whether the field is left out at the default, as the game leaves out defaults.

The designer draws the window from that list, in its own style. It will not look like the mod's window, but it edits the same fields the mod reads when the blueprint is built. The Ratio combinator's page (M4 plan step 10) is the same idea, written by hand: its program `tags.ratio_source` as text, and its Game alerts box.

**Level 3: a picture for what scripts draw.** For a building whose look comes from script, the mod can name a sprite file in its own zip to draw on top of the building, or in its place. The designer draws it as it draws any sprite. Live content (the text a billboard shows) stays out of reach.

## The declaration file

- **Name and place:** one JSON file, `blueprint-designer.json`, at the root of the mod's folder or zip, read the way sprites are read today: from the zip, nothing extracted.
- **Users can write one too:** a file `%APPDATA%\BlueprintDesigner\mods\<mod-name>.json` with the same contents works for a mod whose maker hasn't written one. A user's file wins over the mod's own.
- **Keyed by prototype name**, so one file covers all of a mod's buildings.
- **Versioned:** a `format` number, so the designer can read old files after the format grows.
- **Harmless to the game:** the game ignores files it doesn't know in a mod, so shipping one changes nothing in play.

A sketch of the shape, not a format:

```json
{
  "format": 1,
  "entities": {
    "ratio-wagon-reader": { "window": "own" },
    "ratio-combinator": {
      "window": {
        "rows": [
          { "control": "text", "field": "tags.ratio_source", "label": "ratio-combinator.program", "lines": 12 },
          { "control": "checkbox", "field": "tags.ratio_alerts", "label": "ratio-combinator.alerts", "default": true }
        ]
      }
    },
    "ratio-billboard-large": { "window": "own", "overlay": "__ratio-combinator__/graphics/billboard-designer.png" }
  }
}
```

The fields and labels above are illustrations, not the Ratio mod's real ones.

## What it is not

- **Not a way to run a mod's code.** The file is data; the designer only reads it.
- **Not a promise of the mod's look.** Windows use the designer's controls and theme.
- **Not needed for most mods.** Level 0 covers every mod whose buildings use the game's own windows, which is most of them.

## Questions for the spec, when it is written

1. Whether the game's dump keeps a property it doesn't know on a prototype. If it does, a mod could declare Level 1 in its data instead of a separate file. (Check with one test mod and `--dump-data`.)
2. How the designer can hint that a mod probably replaces a window without declaring it: an `on_gui_opened` handler found in the zip's Lua is a sign, not proof.
3. Which shared controls Level 2 offers first. The Ratio page, step 10, is the first real case to learn from.
4. How a mod maker checks their file: a "mods" view in the About your Factorio window listing each mod's file, what was read, and any errors.
5. Where to publish the format for mod makers: a page in the README, once the designer is public.
