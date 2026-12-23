# Mod support: a concept

**Status:** a concept captured with the user, 2026-12-22. Nothing here is scheduled or built. Before any of it is built, it gets a full spec, the review loop and the user's approval, like every UI feature. Checked against the Ratio mod on 2026-12-23, its first real case (see "What the Ratio mod shows").

## The problem

The designer reads every enabled mod's buildings from the game's own dump (`data-raw-dump.json`) and their pictures from the mod's folder or zip. That covers anything a mod defines as **data**. It cannot cover what a mod does in **script** (`control.lua`), which runs only inside the game:
- windows the mod builds itself in place of its type's window (`on_gui_opened`);
- pictures it draws while the game runs (the rendering API: text on a billboard, overlays);
- settings it keeps somewhere the blueprint doesn't show plainly (usually `tags`);
- what it does when settings are pasted (`on_entity_settings_pasted`): copying its tags, clearing what another kind pasted;
- placement rules it enforces by destroying what was built in the wrong place.

Running mods' scripts would mean reimplementing the game's runtime API, which is out of reach (discussed 2026-12-22). The concept instead lets a mod declare what its scripts do, in a few lines, using names the mod maker already knows: prototype names and blueprint fields.

## Levels of support

Each level works without the ones above it.

**Level 0: automatic, nothing asked of anyone.** Every placeable prototype in the dump:
- is drawn by its sprites, or as its **footprint** (`collision_box`) with its icon where the designer can't read its sprites;
- follows the placement rules in its data (collision masks, tile and surface conditions);
- opens its type's window (m4-design §5), or the fallback window (§5.12) when its type has none.

A mod's building is never missing from the designer; at worst it is a footprint with an icon. What can be **wrong** at this level is what the mod does in script: a window the mod replaces (the designer offers the type's settings while the game shows something else), a paste the mod finishes or undoes, and a placement the mod refuses after the build. Data rules need no declaration: a prototype with the `not-blueprintable` flag or `hidden` never enters a blueprint or the palette.

**Level 1: declare a replaced window.** One line per building: "this building's window is the mod's own". The designer then shows the fallback window (picture, modules, "settings kept as they are"). Its settings are never edited, so they are never wrong. This is the minimum a mod maker would write, and the most useful.

**Level 2: describe the window.** The mod lists its building's settings as rows of the designer's shared controls (m4-design §4): checkbox, switch, radio group, slider with a number box, dropdown, text, signal slot, item slot. Each row names:
- the blueprint field it writes, almost always under `tags`;
- its label (a locale key from the mod's own locale files, or plain text);
- its default, and how it is written: **always** (Ratio's program, even empty) or **left out at the default** (Ratio's Game alerts, absent when off);
- for text, its size, whether it wraps, and that it is written with LF line ends (Ratio strips `\r`);
- whether it takes effect at once (a checkbox) or on an Apply button (Ratio's program is a draft until Apply).

Several buildings can share one window (Ratio's combinator and its three billboards open the same editor; only the title differs).

The designer draws the window from that list, in its own style. It will not look like the mod's window, but it edits the same fields the mod reads when the blueprint is built. The Ratio combinator's page (M4 plan step 10) is the same idea, written by hand: its program `tags.ratio_source` as text, and its Game alerts box.

**Level 2b: paste and placement rules.** Alongside the window, the mod lists:
- the `tags` copied when one of its buildings is pasted onto another (the engine already allows the pair through `additional_pastable_entities` in the data, which the designer reads from the dump);
- fields cleared when a building of another kind is pasted on (Ratio clears a vanilla arithmetic combinator's conditions);
- a placement the mod requires, from a short fixed list the designer understands (Ratio's wagon reader: only on a straight rail's centre line).

**Level 3: a picture for what scripts draw.** For a building whose look comes from script, the mod can name a sprite file in its own zip to draw on top of the building, or in its place. The designer draws it as it draws any sprite. Live content (the text a billboard shows) stays out of reach. The Ratio mod needs none: its static art is data, and everything it draws in script is live.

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
    "ratio-wagon-reader": { "window": "own", "placement": "straight-rail-centre" },
    "ratio-combinator": {
      "window": {
        "rows": [
          { "control": "text", "field": "tags.ratio_source", "label": "ratio-gui.title", "written": "always", "apply": "button", "wrap": false },
          { "control": "checkbox", "field": "tags.ratio_game_alerts", "label": "ratio-gui.game-alerts", "default": false, "written": "when-set" }
        ]
      },
      "paste": { "copy": ["tags.ratio_source", "tags.ratio_game_alerts"], "clear_from_other": ["control_behavior"] }
    },
    "ratio-billboard-large": { "window": "same-as:ratio-combinator", "paste": "same-as:ratio-combinator" }
  }
}
```

The tag names are the Ratio mod's real ones; the keys around them (`written`, `apply`, `same-as`, `placement`) are illustrations of what the format needs to say, not a format.

## What the Ratio mod shows (checked 2026-12-23)

An agent read the mod's source (`C:\My\factorio\mods\ratio-combinator`) against this concept. In short:
- **Windows:** the combinator and all three billboards open one program editor (`control.lua` `on_gui_opened`); only the wagon reader's window is its own (read-only). Level 0 would show the billboards the lamp window, which is wrong twice: the mod also turns the lamp's circuit condition off on every build and paste.
- **Fields:** `tags.ratio_source` (always written, LF only) and `tags.ratio_game_alerts` (true or absent).
- **Paste:** done in script, as Level 2b describes; the designer's step 6 writes Ratio's rules by hand ([m4-design-step6.md](m4-design-step6.md) §2.4). The mod's ghost path doesn't clear a vanilla combinator's pasted settings as its built path does: a mod bug the designer doesn't copy.
- **Placement:** the wagon reader is destroyed when built off a straight rail's centre line, ghosts too, and loses any constant-combinator sections it was given.
- **Drawing:** the wagon reader's only picture is an `integration_patch` on the floor, which the designer doesn't draw yet: at Level 0 it would be invisible, so Level 0's footprint rule must cover a prototype whose sprites are all empty. Hidden helper entities stay out of blueprints through data flags, needing nothing declared.
- **What a data file can't give:** the compiler's errors, live values, the script library and reference (Lua tables in `ratio/library.lua` and `ratio/builtins.lua`, which the Ratio page reads at run time) and the signal button's literal format (`#iron-plate@rare`). The hand-written Ratio page covers these; a declaration could at most list presets.
- **Shipping:** the mod's packaging adds every file under its folder, so a root `blueprint-designer.json` would ship in the release zip as it is.

## What it is not

- **Not a way to run a mod's code.** The file is data; the designer only reads it.
- **Not a promise of the mod's look.** Windows use the designer's controls and theme.
- **Not needed for most mods.** Level 0 covers every mod whose buildings use the game's own windows, which is most of them.

## Questions for the spec, when it is written

1. Whether the game's dump keeps a property it doesn't know on a prototype. If it does, a mod could declare Level 1 in its data instead of a separate file. (Check with one test mod and `--dump-data`.)
2. How the designer can hint that a mod probably replaces a window without declaring it. An `on_gui_opened` handler is a weak sign: Ratio's one handler serves five prototypes, ghosts and dev tools, so it can't say which. A stronger sign is `tags` the designer doesn't understand (`ratio_source`) turning up in the user's own blueprints on a mod's building.
3. ~~Which shared controls Level 2 offers first.~~ Answered by the Ratio mod: a multi-line text box (draft until Apply) and a checkbox. Start there.
4. How a mod maker checks their file: a "mods" view in the About your Factorio window listing each mod's file, what was read, and any errors.
5. Where to publish the format for mod makers: a page in the README, once the designer is public.
