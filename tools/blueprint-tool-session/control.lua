-- Blueprint Designer, the blueprint tool session (development use only): docs/blueprint-tool.md §7.
-- One question per scenario; case.lua, written by run.ps1, names the case:
--   auto           unattended: create_blueprint over the full area with each flag flipped (Q3); writes done.txt
--   filters-shown  Q1: which filters the "Set up new blueprint" window shows, for a plain area and the full area
--   remembered     Q2, Q7, Q3 (Vehicles): untick filters and Create, then a Shift+drag, then reopen the window
--   leave-out      Q5: leave pieces out in the window's preview and in Components, then Create
--   copy           Q6: whether a Ctrl+C copy follows the blueprint filters
-- The script records every blueprint that comes into the cursor (Create, a Shift+drag, a copy), as the game exports
-- it, to script-output/bpd-blueprint-tool/<case>.txt, one record a line, by its first word:
--   RUN <name> <json>        auto: one create_blueprint run
--   SETUP alt=<bool>         the player drew a blueprint box (alt = Shift+drag)
--   CONFIGURED               the window's confirm button
--   CURSOR <n> <json>        a blueprint that came into the cursor
--   ERR <label> <error>
-- Only documented API (doc-html/runtime-api.json).

local CASE = require("case")
local OUT = "bpd-blueprint-tool/"
local lines = {}
local player, surface
local seen = 0
local lastExport
local summary = "— (nothing yet)"

local FULL = { { -1, -5 }, { 31, 13 } }
local PLAIN = { { -26, -5 }, { -14, 5 } }
local COPY = { { -26, 8 }, { -14, 14 } }

local function flush() helpers.write_file(OUT .. CASE .. ".txt", table.concat(lines, "\n") .. "\n", false) end
local function log(t) lines[#lines + 1] = t; flush() end
local function try(label, fn, ...)
  local ok, err = pcall(fn, ...)
  if not ok then log("ERR " .. label .. " " .. tostring(err)) end
  return ok, err
end

local function decode(text)
  local ok, json = pcall(helpers.decode_string, string.sub(text, 2))
  return ok and json or nil
end

-- A short line for the panel: the label and what the blueprint holds.
local function describe(json)
  local ok, t = pcall(helpers.json_to_table, json)
  if not ok or not t or not t.blueprint then return "(not a blueprint)" end
  local bp = t.blueprint
  local counts, order = {}, {}
  for _, e in pairs(bp.entities or {}) do
    if not counts[e.name] then counts[e.name] = 0; order[#order + 1] = e.name end
    counts[e.name] = counts[e.name] + 1
  end
  local parts = {}
  for _, n in ipairs(order) do parts[#parts + 1] = n .. " ×" .. counts[n] end
  local tiles = bp.tiles and #bp.tiles or 0
  return "label " .. (bp.label and ("\"" .. bp.label .. "\"") or "(none)") .. "; " ..
      (#parts > 0 and table.concat(parts, ", ") or "no entities") .. "; tiles " .. tiles
end

local CASES = {
  ["filters-shown"] = {
    title = "Q1: which filters the window shows",
    tests = "Which checkboxes the \"Set up new blueprint\" window lists under Filters, for a plain area and for an area with every kind of thing.",
    steps = {
      "1. Press Alt+B (a new blueprint in hand). Drag a box over the PLAIN AREA (left, outlined in green: chests and a belt, on concrete and on bare ground).",
      "2. The window opens. Take a screenshot of the whole window, save it in C:\\My\\factorio\\screenshots as filters-plain.png. Close the window with Esc. Press Q.",
      "3. Press Alt+B again. Drag a box over the whole FULL AREA (right, outlined in blue: assembler with modules, chest, car, spidertron, train, stop, concrete).",
      "4. Take a screenshot of the whole window as filters-full.png (it shows which filters exist and their first-use defaults). Esc, then Q.",
    },
    expect = "Plain area: probably Entities and Tiles only. Full area: unknown; the API's defaults are Modules and fuel on, stop names and trains off.",
  },
  ["remembered"] = {
    title = "Q2: are the filters remembered, and what does a Shift+drag use?",
    tests = "Whether unticked filters stay unticked for the next blueprint, and which filters a Shift+drag (no window) uses. Also the label a new blueprint gets.",
    steps = {
      "1. Press Alt+B. Drag a box over the whole FULL AREA (outlined in blue).",
      "2. In the window, untick Modules and untick Vehicles (leave the rest as they are). Click Create blueprint. Then press Q.",
      "3. Press Alt+B. Hold Shift and drag a box over the whole FULL AREA. (No window should open.) Then press Q.",
      "4. Press Alt+B. Drag a normal box over the FULL AREA again. Take a screenshot of the window as filters-reopened.png. Esc, then Q.",
    },
    expect = "Unknown. The results below show what each blueprint held: step 2 should have no modules and no car or spidertron.",
  },
  ["leave-out"] = {
    title = "Q5: leaving pieces out in the window",
    tests = "What a building left out looks like in the preview, what Alt+Ctrl+right click on a module icon in Components does, and whether the icons follow.",
    steps = {
      "1. Press Alt+B. Drag a box over the whole FULL AREA (outlined in blue).",
      "2. In the window's preview, right-click the wooden chest.",
      "3. In Components, Alt+Ctrl+right click the speed module's icon.",
      "4. In Components, Alt+Ctrl+right click the assembling machine's icon.",
      "5. Take a screenshot of the whole window as leave-out.png. Then click Create blueprint, and press Q.",
    },
    expect = "Unknown: does the module click drop only the modules, or the machines too? The result below shows what went in.",
  },
  ["copy"] = {
    title = "Q6: does a copy follow the blueprint filters?",
    tests = "Whether Ctrl+C keeps modules and the stop's name after Modules was unticked in a blueprint window.",
    steps = {
      "1. Press Alt+B. Drag a box over the whole FULL AREA. Untick Modules (leave the rest). Click Create blueprint. Press Q.",
      "2. Press Ctrl+C and drag a box over the whole COPY AREA (bottom left, outlined in yellow: an assembler with modules, rails and a train stop).",
      "3. Press Q.",
    },
    expect = "Unknown. The result below shows whether the copy kept the assembler's modules and the stop's name.",
  },
}

local function panel()
  local c = CASES[CASE]
  if not c then return end
  local root = player.gui.left
  if root.bpd_tool then root.bpd_tool.destroy() end
  local f = root.add({ type = "frame", name = "bpd_tool", direction = "vertical", caption = "Test: " .. c.title })
  f.style.maximal_width = 640
  local function line(t, bold, color)
    local l = f.add({ type = "label", caption = t })
    l.style.single_line = false
    l.style.maximal_width = 620
    if bold then l.style.font = "default-bold" end
    if color then l.style.font_color = color end
  end
  line("What it tests", true); line(c.tests)
  line("Steps", true); for _, s in ipairs(c.steps) do line(s) end
  line("Expected", true); line(c.expect)
  line("Recorded (each blueprint that comes into your hand)", true)
  line(seen .. " so far. Last: " .. summary, false, { 0.8, 0.9, 1 })
  line("When done, close the game and tell Claude. Results: script-output\\bpd-blueprint-tool\\" .. CASE .. ".txt")
end

-- Every blueprint that comes into the cursor, once.
local function watch()
  local s = player and player.cursor_stack
  if not (s and s.valid_for_read and s.is_blueprint and s.is_blueprint_setup()) then return end
  local text = s.export_stack()
  if text == lastExport then return end
  lastExport = text
  local json = decode(text)
  seen = seen + 1
  log("CURSOR " .. seen .. " " .. (json or text))
  summary = json and describe(json) or "(could not decode)"
  panel()
end

-- The prepared buildings. Rails run east-west along y = 9.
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

local function buildPlain()
  local tiles = {}
  for x = -25, -20 do for y = -4, 4 do tiles[#tiles + 1] = { name = "concrete", position = { x, y } } end end
  surface.set_tiles(tiles)
  surface.create_entity({ name = "wooden-chest", position = { -23.5, -1.5 }, force = "player" })
  surface.create_entity({ name = "wooden-chest", position = { -17.5, -1.5 }, force = "player" })
  for x = -24, -16 do surface.create_entity({ name = "transport-belt", position = { x + 0.5, 1.5 }, direction = defines.direction.east, force = "player" }) end
end

-- The copy case's own area: an assembler with modules and a named stop, nothing else.
local function buildCopy()
  local am = surface.create_entity({ name = "assembling-machine-3", position = { -23.5, 10.5 }, force = "player", recipe = "iron-gear-wheel" })
  if am then am.get_module_inventory().insert({ name = "speed-module", count = 2 }) end
  for x = -21, -15, 2 do surface.create_entity({ name = "straight-rail", position = { x, 9 }, direction = defines.direction.east, force = "player" }) end
  local stop = surface.create_entity({ name = "train-stop", position = { -17, 11 }, direction = defines.direction.east, force = "player" })
  if stop then stop.backer_name = "Copy stop" else log("ERR create copy train-stop") end
end

local function mark(area, color, text)
  rendering.draw_rectangle({ color = color, width = 3, filled = false, left_top = area[1], right_bottom = area[2], surface = surface })
  rendering.draw_text({ text = text, surface = surface, target = { area[1][1], area[1][2] - 1.5 }, color = color, scale = 2 })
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

-- Q3 by script: the full area with each create_blueprint flag flipped from its default.
local RUNS = {
  { "defaults", {} },
  { "no-entities", { include_entities = false } },
  { "always-tiles", { always_include_tiles = true } },
  { "no-modules", { include_modules = false } },
  { "no-fuel", { include_fuel = false } },
  { "station-names", { include_station_names = true } },
  { "trains", { include_trains = true } },
  { "no-entities-always-tiles", { include_entities = false, always_include_tiles = true } },
  -- added after the first run (2026-12-26): train fuel, and Entities off where no vehicle is in the box
  { "trains-no-fuel", { include_trains = true, include_fuel = false } },
  { "plain-defaults", {}, PLAIN },
  { "plain-no-entities", { include_entities = false }, PLAIN },
}

local function auto()
  local inv = game.create_inventory(1)
  local s = inv[1]
  for _, run in ipairs(RUNS) do
    try(run[1], function()
      s.set_stack({ name = "blueprint" })
      local args = { surface = surface, force = "player", area = run[3] or FULL }
      for k, v in pairs(run[2]) do args[k] = v end
      s.create_blueprint(args)
      if s.is_blueprint_setup() then
        local text = s.export_stack()
        log("RUN " .. run[1] .. " " .. (decode(text) or text))
      else
        log("RUN " .. run[1] .. " (empty)")
      end
      s.clear()
    end)
  end
  inv.destroy()
  if CASE == "auto" then helpers.write_file(OUT .. "done.txt", "done", false) end
end

script.on_event(defines.events.on_player_setup_blueprint, function(e) log("SETUP alt=" .. tostring(e.alt)) end)
script.on_event(defines.events.on_player_configured_blueprint, function() log("CONFIGURED") end)

script.on_event(defines.events.on_tick, function(event)
  if event.tick == 30 then
    player = game.players[1]
    surface = game.surfaces.nauvis
    game.forces.player.research_all_technologies()
    surface.always_day = true
    surface.peaceful_mode = true
    game.map_settings.enemy_expansion.enabled = false
    ground()
    for _, e in pairs(surface.find_entities_filtered({ force = "enemy" })) do e.destroy() end
    buildFull()
    buildPlain()
    log("CASE " .. tostring(CASE))
    if CASE == "auto" then auto(); return end
    if not CASES[CASE] then game.print("Unknown case " .. tostring(CASE)); return end
    if CASE == "filters-shown" then auto() end -- the unattended runs, again, with the ones added later
    mark(FULL, { 0.3, 0.6, 1 }, "FULL AREA")
    mark(PLAIN, { 0.3, 1, 0.3 }, "PLAIN AREA")
    if CASE == "copy" then buildCopy(); mark(COPY, { 1, 0.8, 0.2 }, "COPY AREA") end
    if not player.character then player.create_character() end
    player.teleport({ 8, -10 }, surface)
    game.forces.player.chart(surface, { { -60, -60 }, { 60, 60 } })
    panel()
  elseif event.tick > 30 and event.tick % 10 == 0 and CASE ~= "auto" then
    watch()
  end
end)
