-- Blueprint Designer, the filters and quality check (development use only): docs/quality-filters.md section 7 step 4.
-- Run as a scenario through run.ps1; bp.lua, written by run.ps1, holds what the user made in the designer: a blueprint
-- (inserters, a splitter and a cargo wagon on track, with filters at every comparator, Any quality and quality only)
-- and two planners (a deconstruction planner and an upgrade planner with filters at a quality). The script pastes the
-- blueprint as a player would (build_blueprint, normal build mode), revives the ghosts (rolling stock last), reads
-- each filter back through the API, exports the area, then imports each planner string into an item and exports it
-- back. The planners go into the player's inventory to be opened. Writes script-output/bpd-quality-filters-check/
-- results.txt, one record a line, by its first word:
--   BUILT ghosts|revived|left <n>      ghosts made, revived, left (each left one also as LEFT <name> <x,y>)
--   READ <name> at <x,y> <json>        the filters the API reads back on a built entity
--   BP area <string>                   the game's export of the built area
--   PLANNER <label> <string>           a planner as the game exports it after importing the designer's string
--   ERR <label> <error>
-- Only documented API (doc-html/runtime-api.json) is used.

local BP = require("bp")
local OUT = "bpd-quality-filters-check/"
local lines = {}
local scratch, surface

local function log(text) lines[#lines + 1] = text end
local function flush() helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false) end
local function json(t) return helpers.table_to_json(t) end
local function try(label, fn, ...)
  local ok, err = pcall(fn, ...)
  if not ok then log("ERR " .. label .. " " .. tostring(err)) end
  return ok, err
end

local HALF = 48
local AREA = { { -HALF, -HALF }, { HALF, HALF } }

local function prepare()
  surface = game.surfaces.nauvis
  surface.request_to_generate_chunks({ 0, 0 }, math.ceil(HALF / 32) + 1)
  surface.force_generate_chunk_requests()
  for _, e in pairs(surface.find_entities(AREA)) do if e.valid and e.type ~= "character" then e.destroy() end end
  surface.destroy_decoratives({ area = AREA })
  local tiles = {}
  for x = -HALF, HALF - 1 do
    for y = -HALF, HALF - 1 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end
  end
  surface.set_tiles(tiles)
  surface.always_day = true
end

local ROLLING = { ["locomotive"] = true, ["cargo-wagon"] = true, ["fluid-wagon"] = true, ["artillery-wagon"] = true }

local function build()
  local stack = scratch[1]
  stack.set_stack({ name = "blueprint" })
  if stack.import_stack(BP.check) ~= 0 then error("import failed") end
  local ghosts = stack.build_blueprint({ surface = surface, force = "player", position = { 0, 0 },
    build_mode = defines.build_mode.normal })
  log("BUILT ghosts " .. #ghosts)
  local pending = {}
  for _, g in pairs(ghosts) do if g.valid and g.name == "entity-ghost" then pending[#pending + 1] = g end end
  local revived = 0
  for pass = 1, 4 do
    local still = {}
    for _, g in ipairs(pending) do
      if g.valid then
        local wait = ROLLING[g.ghost_type] and pass < 2
        if not wait and g.revive() then revived = revived + 1 elseif g.valid then still[#still + 1] = g end
      end
    end
    pending = still
    if #pending == 0 then break end
  end
  log("BUILT revived " .. revived)
  log("BUILT left " .. #pending)
  for _, g in ipairs(pending) do log("LEFT " .. g.ghost_name .. " " .. g.position.x .. "," .. g.position.y) end
end

local function at(e) return e.name .. " at " .. e.position.x .. "," .. e.position.y end

local function read_filters()
  for _, e in pairs(surface.find_entities_filtered({ area = AREA, type = "inserter" })) do
    local filters = {}
    for i = 1, e.filter_slot_count do filters[#filters + 1] = e.get_filter(i) or "none" end
    log("READ " .. at(e) .. " " .. json({ use_filters = e.use_filters, mode = e.inserter_filter_mode, filters = filters }))
  end
  for _, e in pairs(surface.find_entities_filtered({ area = AREA, type = "splitter" })) do
    log("READ " .. at(e) .. " " .. json({ filter = e.splitter_filter or "none" }))
  end
  for _, e in pairs(surface.find_entities_filtered({ area = AREA, type = "cargo-wagon" })) do
    local inv = e.get_inventory(defines.inventory.cargo_wagon)
    local filters = {}
    for i = 1, #inv do
      local f = inv.get_filter(i)
      if f then filters[#filters + 1] = { slot = i, filter = f } end
    end
    log("READ " .. at(e) .. " " .. json({ filters = filters }))
  end
end

local function export_area()
  local stack = scratch[1]
  stack.set_stack({ name = "blueprint" })
  stack.create_blueprint({ surface = surface, force = "player", area = AREA, include_trains = true, include_fuel = false,
    always_include_tiles = false })
  local ok, text = pcall(stack.export_stack)
  log("BP area " .. (ok and text or ("failed: " .. tostring(text))))
end

local function planners(player)
  for _, text in ipairs(BP.planners or {}) do
    local stack = scratch[1]
    stack.clear()
    if stack.import_stack(text) ~= 0 then
      log("ERR planner import failed")
    else
      local label = stack.label or "(no label)"
      local ok, out = pcall(stack.export_stack)
      log("PLANNER " .. label:gsub(" ", "_") .. " " .. (ok and out or ("failed: " .. tostring(out))))
      try("give planner", function() player.get_main_inventory().insert(stack) end)
    end
  end
end

-- ---- The panel ----

local STEPS = {
  "[font=default-bold]Filters and quality check[/font]: your designer blueprint, built by the game, and your planners.",
  "1. Open each inserter: its filter slots as in the designer (= normal shows no mark; a comparator shows with its quality).",
  "2. Open the splitter and the cargo wagon: their filters as in the designer.",
  "3. In your inventory, open the deconstruction planner and the upgrade planner: their filters as in the designer.",
  "4. Note anything that differs, then close the game (no need to save) and tell Claude.",
}

local function show_panel(player)
  if player.gui.left.bpd_check then player.gui.left.bpd_check.destroy() end
  local frame = player.gui.left.add({ type = "frame", name = "bpd_check", direction = "vertical", caption = "Blueprint Designer check" })
  for _, text in ipairs(STEPS) do frame.add({ type = "label", caption = text }) end
end

-- ---- Phases ----

local phase = {}

phase[30] = function()
  game.forces.player.research_all_technologies()
  scratch = game.create_inventory(1)
  try("god", function() game.players[1].set_controller({ type = defines.controllers.god }) end)
  try("prepare", prepare)
  flush()
end

phase[60] = function()
  try("build", build)
  flush()
end

phase[90] = function()
  local player = game.players[1]
  try("read", read_filters)
  try("export", export_area)
  try("planners", planners, player)
  flush()
  show_panel(player)
  player.teleport({ 0, 0 }, surface)
  helpers.write_file(OUT .. "done.txt", "done\n", false) -- run.ps1 closes the game when it sees this (unless -Watch)
end

script.on_event(defines.events.on_tick, function(e)
  local f = phase[e.tick]
  if f then try("phase " .. e.tick, f) end
end)
