-- Blueprint Designer, the M5 done check (development use only): docs/m5-plan.md section 9, "Planner". Run as a
-- scenario through run.ps1; bp.lua, written by run.ps1, holds the blueprint the user made in the designer: track laid
-- with the planner (curves, elevated), a stop, signals, and a train with a schedule. The script pastes it as a player
-- would (LuaItemStack.build_blueprint, normal build mode: a piece the game refuses makes no ghost), revives the ghosts
-- in passes (an elevated piece needs its support first; rolling stock last, once its track is real), reads each
-- train's schedule back, exports the area, then shows a panel for the user to compare by eye. Writes under
-- script-output/bpd-m5-check-f/results.txt, one record a line, by its first word:
--   BUILT ghosts|revived|left <n>    ghosts made, revived, and left unrevived (each left one also as LEFT <name> <x,y>)
--   READ train <n> at <x,y> <json>   a train's schedule (group, records, interrupts)
--   BP area <string>                 the game's export of the built area
--   ERR <label> <error>
-- Only documented API (doc-html/runtime-api.json) is used.

local BP = require("bp")
local OUT = "bpd-m5-check-f/"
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

local HALF = 160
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
  -- Passes: supports before the elevated pieces they hold, track before signals and rolling stock.
  for pass = 1, 6 do
    local still = {}
    for _, g in ipairs(pending) do
      if g.valid then
        local wait = ROLLING[g.ghost_type] and pass < 3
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

local function read(label, sch)
  log("READ " .. label .. " " .. json({ group = sch.group, records = sch.get_records() or {}, interrupts = sch.get_interrupts() or {} }))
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
  local stack = scratch[1]
  stack.set_stack({ name = "blueprint" })
  stack.create_blueprint({ surface = surface, force = "player", area = AREA, include_station_names = true,
    include_trains = true, include_fuel = false, always_include_tiles = false })
  local ok, text = pcall(stack.export_stack)
  log("BP area " .. (ok and text or ("failed: " .. tostring(text))))
end

-- ---- The panel ----

local STEPS = {
  "[font=default-bold]M5 done check[/font]: your designer blueprint, pasted and built by the game.",
  "1. Look along the track: every straight, curve, ramp, support and elevated piece where the designer drew it.",
  "2. The signals and the stop on the same pieces and sides as in the designer.",
  "3. The train standing where the designer drew it; open its locomotive: the schedule as in the designer.",
  "4. Note anything that differs, then close the game (no need to save).",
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
