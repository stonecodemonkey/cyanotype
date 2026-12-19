"""Dev tool: writes a Factorio scenario that builds blueprints in game and takes screenshots,
the ground truth to compare the designer's drawing with.

Usage: python make_scenario.py OUT_DIR PLATFORM_BLUEPRINT.txt [PLANET_BLUEPRINT.txt]
  OUT_DIR is usually %APPDATA%/Factorio/scenarios/bpd-capture. Run capture.ps1 next.
The platform blueprint is built on a fresh space platform (the starter pack's hub stands in for
the blueprint's); the planet blueprint on Nauvis, on refined concrete. Edit SHOTS for the views:
centre in tiles, size in pixels, zoom 1 = 32 px/tile. Screenshots go to script-output/bpd/.
The screenshots are game art: keep them out of the repo.
"""
import os
import sys

out_dir, platform_bp = sys.argv[1], sys.argv[2]
planet_bp = sys.argv[3] if len(sys.argv) > 3 else None


def lua_str(s):
    return "[==[" + s.strip() + "]==]"


shots = """
local SHOTS = {
  -- {surface key, centre x, centre y, width px, height px, zoom (1 = 32 px/tile), file}
  {"platform", 12, -14, 1280, 768, 2, "bpd/p-bays-top-64.png"},
  {"platform", 12, 14, 1280, 768, 2, "bpd/p-bays-bottom-64.png"},
  {"planet", 2, -4, 1280, 1024, 2, "bpd/pl-pad-top-64.png"},
  {"planet", 22, 2, 1024, 1024, 2, "bpd/pl-block-64.png"},
  {"planet", 24, 16, 1280, 896, 2, "bpd/pl-L-64.png"},
  {"planet", 0, 0, 2048, 2048, 1, "bpd/planet-32.png"},
}
"""

lua = f"""
-- Blueprint Designer capture scenario (generated; development use only).
local PLATFORM_BP = {lua_str(open(platform_bp).read())}
local PLANET_BP = {lua_str(open(planet_bp).read()) if planet_bp else "nil"}
{shots}

local function decode(s)
  local t = helpers.json_to_table(helpers.decode_string(string.sub(s, 2)))
  return t.blueprint
end

local function build(surface, bp, skip_hub)
  local tiles = {{}}
  for _, t in pairs(bp.tiles or {{}}) do
    tiles[#tiles + 1] = {{name = t.name, position = t.position}}
  end
  if #tiles > 0 then surface.set_tiles(tiles, true, false, true, false) end
  local by_number = {{}}
  for _, e in pairs(bp.entities or {{}}) do
    if skip_hub and e.name == "space-platform-hub" then
      by_number[e.entity_number] = surface.find_entities_filtered{{name = "space-platform-hub"}}[1]
    else
      local ok, ent = pcall(surface.create_entity, {{
        name = e.name, position = e.position, direction = e.direction or 0, quality = e.quality,
        force = "player", type = e.type, mirror = e.mirror, recipe = e.recipe,
        create_build_effect_smoke = false, raise_built = false,
      }})
      if ok and ent then by_number[e.entity_number] = ent
      else log("bpd: could not create " .. e.name .. " " .. serpent.line(e.position) .. " " .. tostring(ent)) end
    end
  end
  for _, w in pairs(bp.wires or {{}}) do
    local a, b = by_number[w[1]], by_number[w[3]]
    if a and b then
      pcall(function()
        a.get_wire_connector(w[2], true).connect_to(b.get_wire_connector(w[4], true), false)
      end)
    end
  end
end

local surfaces = {{}}

script.on_init(function()
  game.forces.player.research_all_technologies()
  local platform = game.forces.player.create_space_platform{{
    name = "bpd", planet = "nauvis", starter_pack = "space-platform-starter-pack"}}
  platform.apply_starter_pack()
  surfaces.platform = platform.surface
  storage.platform = platform.surface.index
end)

script.on_event(defines.events.on_tick, function(event)
  local tick = event.tick
  if tick == 5 then
    local ps = game.surfaces[storage.platform]
    build(ps, decode(PLATFORM_BP), true)
    if PLANET_BP then
      local n = game.surfaces.nauvis
      n.request_to_generate_chunks({{0, 0}}, 4)
      n.force_generate_chunk_requests()
      for _, e in pairs(n.find_entities_filtered{{area = {{{{-64, -64}}, {{64, 64}}}}}}) do
        if e.type ~= "character" then e.destroy() end
      end
      local pad = {{}}
      for x = -64, 63 do for y = -64, 63 do pad[#pad + 1] = {{name = "refined-concrete", position = {{x, y}}}} end end
      n.set_tiles(pad)
      build(n, decode(PLANET_BP), false)
    end
  elseif tick == 120 then
    for _, s in pairs(SHOTS) do
      local surface = s[1] == "platform" and game.surfaces[storage.platform] or game.surfaces.nauvis
      if s[1] == "platform" or PLANET_BP then
        game.take_screenshot{{
          surface = surface, position = {{s[2], s[3]}}, resolution = {{s[4], s[5]}}, zoom = s[6],
          path = s[7], show_gui = false, show_entity_info = false, anti_alias = false,
          daytime = 0, allow_in_replay = true, force_render = true,
        }}
      end
    end
  elseif tick == 300 then
    helpers.write_file("bpd/done.txt", "done " .. tick)
  end
end)
"""

os.makedirs(out_dir, exist_ok=True)
with open(os.path.join(out_dir, "control.lua"), "w", newline="\n") as f:
    f.write(lua)
print("wrote", os.path.join(out_dir, "control.lua"))
