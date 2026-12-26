-- Blueprint Designer, the vehicles check (development use only): docs/vehicles.md §7.
-- Unattended. data.lua (written by run.ps1) holds blueprints the designer made with its vehicle hand.
-- Writes script-output/bpd-vehicles-check/results.txt:
--   BUILT <case> <string>              the game's export of what it built from the designer's blueprint
--   GHOST <case> <name> <x,y> <o>      a lone vehicle's blueprint placed from the cursor
--   ITEM <name> <x,y> <o>              a vehicle placed from its item at a cursor below and left of the origin
--   CAN <name> <true|false>            can_build_from_cursor with the item over an iron chest
--   ERR <what> <message>
-- With data.mode = "grid" (V3, vehicles.md §9.5) it builds data.designer and data.misordered instead, each in three
-- stages: revived vehicles exported at once (BUILT <case>-ghosts, their pieces still equipment ghosts), then every
-- equipment ghost revived, data.fuel put in each tank and the item-request proxies destroyed (BUILT <case>).
-- Only documented API (doc-html/runtime-api.json).

local data = require("data")
local OUT = "bpd-vehicles-check/"
local lines = {}
local surface, player

local function log(t) lines[#lines + 1] = t; helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false) end
local function try(label, fn, ...)
  local ok, err = pcall(fn, ...)
  if not ok then log("ERR " .. label .. " " .. tostring(err)) end
  return ok, err
end
local function fmt(n) return string.format("%.9g", n) end

local function prepare()
  surface = game.surfaces.nauvis
  surface.request_to_generate_chunks({ 0, 0 }, 6)
  surface.force_generate_chunk_requests()
  local area = { { -190, -190 }, { 190, 190 } }
  for _, e in pairs(surface.find_entities_filtered({ area = { { -400, -400 }, { 400, 400 } }, force = "enemy" })) do e.destroy() end
  for _, e in pairs(surface.find_entities(area)) do if e.valid and e.type ~= "character" then e.destroy() end end
  surface.destroy_decoratives({ area = area })
  local tiles = {}
  for x = -190, 189 do for y = -190, 189 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end end
  surface.set_tiles(tiles)
  surface.always_day = true
  surface.peaceful_mode = true
  game.forces.player.research_all_technologies()
end

local function export_area(case, area)
  local inv = game.create_inventory(1)
  local s = inv[1]
  s.set_stack({ name = "blueprint" })
  s.create_blueprint({ surface = surface, force = "player", area = area, include_fuel = true })
  log("BUILT " .. case .. " " .. (s.is_blueprint_setup() and s.export_stack() or "(nothing)"))
  inv.destroy()
end

-- 1. The designer's blueprint built through the cursor, its ghosts revived, and exported back.
local function built()
  local at = { 40, 40 }
  player.teleport({ at[1] - 4, at[2] - 4 }, surface)
  player.cursor_stack.import_stack(data.designer)
  player.build_from_cursor({ position = at })
  player.clear_cursor()
  local area = { { at[1] - 20, at[2] - 20 }, { at[1] + 20, at[2] + 20 } }
  for _, g in pairs(surface.find_entities_filtered({ area = area, type = "entity-ghost" })) do g.revive() end
  export_area("designer", area)
end

-- 2. A lone car's blueprint at a cursor left of and above the origin (where 1/256 rounding shows its way).
local function lone()
  local at = { -20.37, -30.71 }
  player.teleport({ -24, -34 }, surface)
  player.cursor_stack.import_stack(data.lone)
  player.build_from_cursor({ position = at })
  player.clear_cursor()
  for _, g in pairs(surface.find_entities_filtered({ area = { { -30, -40 }, { -10, -20 } }, type = "entity-ghost" })) do
    log("GHOST lone " .. g.ghost_name .. " " .. fmt(g.position.x) .. "," .. fmt(g.position.y) .. " " .. fmt(g.orientation))
  end
end

-- 3. Items: placed at a negative cursor; and over a chest, whether the game lets them.
local function items()
  local x = -60
  for _, name in ipairs({ "car", "tank", "spidertron" }) do
    x = x + 15
    player.teleport({ x - 3, -63 }, surface)
    player.cursor_stack.set_stack({ name = name, count = 1 })
    player.build_from_cursor({ position = { x + 0.37, -60.71 } })
    player.clear_cursor()
    for _, e in pairs(surface.find_entities_filtered({ area = { { x - 8, -68 }, { x + 8, -52 } }, name = name })) do
      log("ITEM " .. name .. " " .. fmt(e.position.x) .. "," .. fmt(e.position.y) .. " " .. fmt(e.orientation))
    end
  end
  x = 60
  for _, name in ipairs({ "car", "tank", "spidertron" }) do
    x = x + 15
    surface.create_entity({ name = "iron-chest", position = { x + 0.5, 60.5 }, force = "player" })
    player.teleport({ x - 3, 57 }, surface)
    player.cursor_stack.set_stack({ name = name, count = 1 })
    log("CAN " .. name .. " " .. tostring(player.can_build_from_cursor({ position = { x + 0.5, 60.5 } })))
    player.clear_cursor()
  end
end

-- V3: a blueprint built through the cursor; vehicles revived, exported, then their pieces revived and fuel put in.
local function grid_case(case, text, at)
  player.teleport({ at[1] - 4, at[2] - 4 }, surface)
  player.cursor_stack.import_stack(text)
  player.build_from_cursor({ position = at })
  player.clear_cursor()
  local area = { { at[1] - 20, at[2] - 20 }, { at[1] + 30, at[2] + 20 } }
  local vehicles = {}
  for _, g in pairs(surface.find_entities_filtered({ area = area, type = "entity-ghost" })) do
    local _, entity = g.revive()
    if entity and entity.grid then vehicles[#vehicles + 1] = entity end
  end
  export_area(case .. "-ghosts", area)
  for _, v in pairs(vehicles) do
    for _, eq in pairs(v.grid.equipment) do
      if eq.type == "equipment-ghost" then try("grid.revive " .. case, function() v.grid.revive(eq) end) end
    end
    local fuel = v.get_inventory(defines.inventory.fuel)
    if fuel then
      for _, f in ipairs(data.fuel) do fuel[f.slot].set_stack({ name = f.name, count = f.count }) end
    end
  end
  for _, p in pairs(surface.find_entities_filtered({ area = area, type = "item-request-proxy" })) do p.destroy() end
  export_area(case, area)
end

script.on_event(defines.events.on_tick, function(e)
  if e.tick == 30 then
    player = game.players[1]
    try("prepare", prepare)
  elseif e.tick == 60 and data.mode == "grid" then
    try("designer", grid_case, "designer", data.designer, { 40, 40 })
    try("misordered", grid_case, "misordered", data.misordered, { 40, 100 })
  elseif e.tick == 60 then
    try("built", built)
    try("lone", lone)
    try("items", items)
  elseif e.tick == 90 then
    helpers.write_file(OUT .. "done.txt", "done", false)
    script.on_event(defines.events.on_tick, nil)
  end
end)
