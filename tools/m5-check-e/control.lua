-- Blueprint Designer, M5 stage E check (development use only): docs/m5-schedules.md §11, step 6. Run as a scenario
-- through run.ps1. bp.lua, written by run.ps1, holds the two blueprints the user made in the designer (train, hub).
-- The script builds the train blueprint on lab tiles (ghosts revived: track first, then the rolling stock), makes a
-- space platform and builds the hub blueprint over its hub, reads every schedule back through the API, exports both
-- areas, then shows a panel: the user opens the windows and compares them with the designer's. Writes under
-- script-output/bpd-m5-check-e/:
--   results.txt  one record a line, by its first word:
--                BUILT <what> <count>         ghosts the blueprint made, revived or not
--                READ train <n> <json>        a locomotive's train schedule (group, records, interrupts)
--                READ hub <json>              the platform's schedule
--                BP train|hub <string>        the game's export of the built area
--                NOTE ..., ERR <label> <error>
-- Only documented API (doc-html/runtime-api.json) is used.

local BP = require("bp")
local OUT = "bpd-m5-check-e/"
local lines = {}
local scratch, surface, platform, hub

local function log(text) lines[#lines + 1] = text end
local function flush() helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false) end
local function json(t) return helpers.table_to_json(t) end
local function try(label, fn, ...)
  local ok, err = pcall(fn, ...)
  if not ok then log("ERR " .. label .. " " .. tostring(err)) end
  return ok, err
end

local AREA = { { -60, -40 }, { 60, 40 } }

local function prepare()
  surface = game.surfaces.nauvis
  surface.request_to_generate_chunks({ 0, 0 }, 4)
  surface.force_generate_chunk_requests()
  for _, e in pairs(surface.find_entities(AREA)) do if e.valid and e.type ~= "character" then e.destroy() end end
  surface.destroy_decoratives({ area = AREA })
  local tiles = {}
  for x = AREA[1][1], AREA[2][1] - 1 do
    for y = AREA[1][2], AREA[2][2] - 1 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end
  end
  surface.set_tiles(tiles)
  surface.always_day = true
end

local ROLLING = { ["locomotive"] = true, ["cargo-wagon"] = true, ["fluid-wagon"] = true, ["artillery-wagon"] = true }

local function build_train()
  local stack = scratch[1]
  stack.set_stack({ name = "blueprint" })
  if stack.import_stack(BP.train) ~= 0 then error("import failed") end
  local ghosts = stack.build_blueprint({ surface = surface, force = "player", position = { 0, 0 },
    build_mode = defines.build_mode.forced })
  log("BUILT train-ghosts " .. #ghosts)
  local later, revived = {}, 0
  for _, g in pairs(ghosts) do
    if g.valid and g.name == "entity-ghost" then
      if ROLLING[g.ghost_type] then later[#later + 1] = g
      elseif g.revive() then revived = revived + 1 end
    end
  end
  for _, g in pairs(later) do if g.valid and g.revive() then revived = revived + 1 end end
  log("BUILT train-revived " .. revived)
end

local function build_hub()
  local stack = scratch[1]
  stack.set_stack({ name = "blueprint" })
  if stack.import_stack(BP.hub) ~= 0 then error("import failed") end
  local ghosts = stack.build_blueprint({ surface = hub.surface, force = "player", position = hub.position,
    build_mode = defines.build_mode.forced })
  log("BUILT hub-ghosts " .. #ghosts)
  for _, g in pairs(ghosts) do if g.valid and g.name == "entity-ghost" then g.revive() end end
end

local function read(label, sch)
  log("READ " .. label .. " " .. json({ group = sch.group, records = sch.get_records() or {}, interrupts = sch.get_interrupts() or {} }))
end

local function export_area(case, surf, area)
  local stack = scratch[1]
  stack.set_stack({ name = "blueprint" })
  stack.create_blueprint({ surface = surf, force = "player", area = area, include_station_names = true,
    include_trains = true, include_fuel = false, always_include_tiles = false })
  local ok, text = pcall(stack.export_stack)
  log("BP " .. case .. " " .. (ok and text or ("failed: " .. tostring(text))))
end

local function read_all()
  local seen = {}
  for _, loco in pairs(surface.find_entities_filtered({ area = AREA, type = "locomotive" })) do
    local train = loco.train
    if train and not seen[train.id] then
      seen[train.id] = true
      try("read train", read, "train " .. loco.unit_number .. " at " .. loco.position.x .. "," .. loco.position.y, train.get_schedule())
    end
  end
  try("read hub", read, "hub", platform.get_schedule())
  try("export train", export_area, "train", surface, AREA)
  local p = hub.position
  try("export hub", export_area, "hub", hub.surface, { { p.x - 6, p.y - 6 }, { p.x + 6, p.y + 6 } })
end

-- ---- The panel ----

local STEPS = {
  "[font=default-bold]Stage E check[/font]: your designer blueprints, built by the game.",
  "1. Trains: open each locomotive. Its Schedule tab should read as in the designer:",
  "    every station, condition (values, and/or) and interrupt, and the group with [2].",
  "    Open Edit interrupt on the interrupt: its conditions and targets.",
  "2. Platform: open the hub. Its route plan should read as in the designer:",
  "    stops, Request satisfied with its item, Unload, the interrupt with its planet.",
  "3. Note anything that differs, then close the game (no need to save).",
}

local function show_panel(player)
  if player.gui.left.bpd_check then player.gui.left.bpd_check.destroy() end
  local frame = player.gui.left.add({ type = "frame", name = "bpd_check", direction = "vertical", caption = "Blueprint Designer check" })
  for _, text in ipairs(STEPS) do frame.add({ type = "label", caption = text }) end
  local row = frame.add({ type = "flow", direction = "horizontal" })
  row.add({ type = "button", name = "bpd_go_trains", caption = "Go to the trains" })
  row.add({ type = "button", name = "bpd_go_hub", caption = "Go to the platform" })
end

script.on_event(defines.events.on_gui_click, function(e)
  local player = game.get_player(e.player_index)
  if not player then return end
  if e.element.name == "bpd_go_trains" then player.teleport({ 0, 0 }, surface)
  elseif e.element.name == "bpd_go_hub" and hub and hub.valid then player.teleport({ hub.position.x, hub.position.y + 6 }, hub.surface) end
end)

-- ---- Phases ----

local phase = {}

phase[30] = function()
  game.forces.player.research_all_technologies()
  scratch = game.create_inventory(1)
  try("god", function() game.players[1].set_controller({ type = defines.controllers.god }) end)
  try("prepare", prepare)
  try("platform", function()
    platform = game.forces.player.create_space_platform({ name = "Stage E check", planet = "nauvis",
      starter_pack = "space-platform-starter-pack" })
  end)
  flush()
end

phase[60] = function()
  try("starter pack", function() hub = platform.apply_starter_pack() or platform.hub end)
  try("build train", build_train)
  if hub then try("build hub", build_hub) else log("ERR hub none") end
  flush()
end

phase[90] = function()
  read_all()
  flush()
  local player = game.players[1]
  show_panel(player)
  player.teleport({ 0, 0 }, surface)
end

script.on_event(defines.events.on_tick, function(e)
  local f = phase[e.tick]
  if f then try("phase " .. e.tick, f) end
end)
