-- Blueprint Designer, the blueprint tool check (development use only): docs/blueprint-tool.md §8 step 5.
-- Unattended. Builds the session's FULL AREA (tools/blueprint-tool-session: an assembler with modules, a chest, a car
-- with coal, a spidertron, a train with coal and a schedule on rails, a named stop, concrete), exports it whole as the
-- source, then runs create_blueprint over it with each filter combination the API can set, and writes done.txt.
-- The API has no Vehicles flag: cars and spidertrons always go in (the session's §10). The designer's side is
-- BlueprintToolGameCheck (BPD_BLUEPRINT_TOOL_CHECK=results.txt); compare.py compares the two.
-- Writes script-output/bpd-blueprint-tool-check/results.txt:
--   SOURCE <string>          the whole area, everything included
--   RUN <name> <string>      one create_blueprint run; "(empty)" when nothing went in
--   ERR <what> <message>
-- Only documented API (doc-html/runtime-api.json).

local OUT = "bpd-blueprint-tool-check/"
local lines = {}
local player, surface

local FULL = { { -1, -5 }, { 31, 13 } }

local function log(t) lines[#lines + 1] = t; helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false) end
local function try(label, fn, ...)
  local ok, err = pcall(fn, ...)
  if not ok then log("ERR " .. label .. " " .. tostring(err)) end
  return ok, err
end

-- As the session built it, so the hand-made exports of the session compare with the same buildings.
local function buildFull()
  local function make(t) local e = surface.create_entity(t); if not e then log("ERR create " .. t.name) end; return e end
  local tiles = {}
  for x = 0, 9 do for y = -3, 5 do tiles[#tiles + 1] = { name = "concrete", position = { x, y } } end end
  surface.set_tiles(tiles)
  local am = make({ name = "assembling-machine-3", position = { 2.5, 1.5 }, force = "player", recipe = "iron-gear-wheel" })
  if am then
    local inv = am.get_module_inventory()
    inv.insert({ name = "speed-module", count = 2 })
    inv.insert({ name = "efficiency-module", count = 2 })
  end
  make({ name = "wooden-chest", position = { 6.5, 1.5 }, force = "player" })
  local car = make({ name = "car", position = { 11, 1.5 }, force = "player" })
  if car then car.get_fuel_inventory().insert({ name = "coal", count = 20 }) end
  local spider = make({ name = "spidertron", position = { 17, 1.5 }, force = "player" })
  if spider then spider.get_inventory(defines.inventory.spider_ammo).insert({ name = "rocket", count = 20 }) end
  for x = 1, 29, 2 do make({ name = "straight-rail", position = { x, 9 }, direction = defines.direction.east, force = "player" }) end
  local stop = make({ name = "train-stop", position = { 25, 11 }, direction = defines.direction.east, force = "player" })
  if stop then stop.backer_name = "Test stop" end
  local loco = make({ name = "locomotive", position = { 20, 9 }, direction = defines.direction.east, force = "player" })
  make({ name = "cargo-wagon", position = { 13, 9 }, direction = defines.direction.east, force = "player" })
  if loco then
    loco.get_fuel_inventory().insert({ name = "coal", count = 20 })
    try("schedule", function() loco.train.get_schedule().add_record({ station = "Test stop" }) end)
  end
end


local function ground()
  surface.request_to_generate_chunks({ 0, 0 }, 3)
  surface.force_generate_chunk_requests()
  local area = { { -40, -30 }, { 50, 30 } }
  for _, e in pairs(surface.find_entities(area)) do if e.valid and e.type ~= "character" then e.destroy() end end
  surface.destroy_decoratives({ area = area })
  local tiles = {}
  for x = -40, 49 do for y = -30, 29 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end end
  surface.set_tiles(tiles)
end

-- Every flag given, so the API's own defaults (station names off) never decide.
local function flags(t)
  local all = { include_entities = true, include_modules = true, include_station_names = true, include_trains = false,
    include_fuel = true, always_include_tiles = false }
  for k, v in pairs(t) do all[k] = v end
  return all
end

local RUNS = {
  { "source", flags({ include_trains = true, always_include_tiles = true }) },
  { "defaults", flags({}) },
  { "no-modules", flags({ include_modules = false, include_trains = true }) },
  { "no-fuel", flags({ include_fuel = false, include_trains = true }) },
  { "no-names", flags({ include_station_names = false, include_trains = true }) },
  { "tiles", flags({ always_include_tiles = true }) },
  { "trains", flags({ include_trains = true }) },
  { "no-entities", flags({ include_entities = false }) },
  { "no-entities-tiles", flags({ include_entities = false, always_include_tiles = true }) },
}

local function run()
  local inv = game.create_inventory(1)
  local s = inv[1]
  for _, r in ipairs(RUNS) do
    try(r[1], function()
      s.set_stack({ name = "blueprint" })
      local args = { surface = surface, force = "player", area = FULL }
      for k, v in pairs(r[2]) do args[k] = v end
      s.create_blueprint(args)
      local text = s.is_blueprint_setup() and s.export_stack() or "(empty)"
      log((r[1] == "source" and "SOURCE " or ("RUN " .. r[1] .. " ")) .. text)
      s.clear()
    end)
  end
  inv.destroy()
end

script.on_event(defines.events.on_tick, function(event)
  if event.tick == 30 then
    player = game.players[1]
    surface = game.surfaces.nauvis
    game.forces.player.research_all_technologies()
    surface.always_day = true
    surface.peaceful_mode = true
    game.map_settings.enemy_expansion.enabled = false
    try("ground", ground)
    for _, e in pairs(surface.find_entities_filtered({ force = "enemy" })) do e.destroy() end
    try("build", buildFull)
  elseif event.tick == 60 then
    try("run", run)
  elseif event.tick == 90 then
    helpers.write_file(OUT .. "done.txt", "done", false)
    script.on_event(defines.events.on_tick, nil)
  end
end)
