-- Blueprint Designer, the blueprint setup session (development use only): docs/blueprint-setup.md, its research.
-- Run as a scenario through run.ps1. Two parts:
--   Part 1 (by script, at tick 60): the game's default icons. Eight groups of buildings and tiles are built far apart;
--      each is made into a blueprint and the game's default_icons and preview_icons are logged with what it holds,
--      to learn the rule the game picks icons by (count, item order, ties, tiles, modules, trains).
--   Part 2 (by the user): the windows. Blueprints, a book and a planner are put in the inventory; the panel says
--      which window to open and which screenshot to take, and asks what placing a gridded and a parametrised
--      blueprint does. Done logs the notes and every inventory item as the game exports it (the parameters'
--      format comes from there).
-- Writes under script-output/bpd-blueprint-setup/results.txt, one record a line, by its first word:
--   ICONS <group> <json {holds, default, preview}>   part 1
--   NOTE <key> <text>                                 the user's answers
--   ITEM <label> <string>                             an inventory item as the game exports it, on Done
--   BUILT <name> at <x,y> <json>                      what the player builds (a parametrised build's results)
--   ERR <label> <error>
-- Only documented API (doc-html/runtime-api.json) is used.

local OUT = "bpd-blueprint-setup/"
local lines = {}
local surface, scratch

local function log(t) lines[#lines + 1] = t; helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false) end
local function json(t) return helpers.table_to_json(t) end
local function try(label, fn, ...)
  local ok, err = pcall(fn, ...)
  if not ok then log("ERR " .. label .. " " .. tostring(err)) end
  return ok, err
end

local AREA = { { -64, -64 }, { 192, 64 } }

local function prepare()
  surface = game.surfaces.nauvis
  surface.request_to_generate_chunks({ 64, 0 }, 6)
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

local function create(spec)
  spec.force = spec.force or "player"
  local e = surface.create_entity(spec)
  if not e then error("could not create " .. spec.name .. " at " .. spec.position[1] .. "," .. spec.position[2]) end
  return e
end

-- A row of `count` buildings of one kind, from x along y, `step` apart.
local function row(name, count, x, y, step)
  for i = 0, count - 1 do create({ name = name, position = { x + i * (step or 2), y } }) end
end

-- ---- Part 1: default icons ----

-- Each group stands in its own 24-tile-wide strip along y = 40, so a box around one takes nothing else.
local GROUPS = {
  { "D1 counts 10/3/1", function(x, y)
      row("transport-belt", 10, x, y, 1); row("inserter", 3, x, y + 2, 2); create({ name = "assembling-machine-1", position = { x + 2, y + 6 } })
    end },
  { "D2 six kinds 6/5/4/3/2/1", function(x, y)
      row("transport-belt", 6, x, y, 1); row("inserter", 5, x, y + 2, 2); row("wooden-chest", 4, x, y + 4, 2)
      row("small-electric-pole", 3, x, y + 6, 3); row("pipe", 2, x, y + 8, 2); create({ name = "assembling-machine-1", position = { x + 2, y + 12 } })
    end },
  { "D3 ties 3/3/3 placed steel, wooden, iron", function(x, y)
      row("steel-chest", 3, x, y, 2); row("wooden-chest", 3, x, y + 2, 2); row("iron-chest", 3, x, y + 4, 2)
    end },
  { "D4 tiles only: concrete 12, stone path 4", function(x, y)
      local t = {}
      for i = 0, 11 do t[#t + 1] = { name = "concrete", position = { x + i, y } } end
      for i = 0, 3 do t[#t + 1] = { name = "stone-path", position = { x + i, y + 2 } } end
      surface.set_tiles(t)
    end },
  { "D5 rails: 6 straight and a locomotive", function(x, y)
      for i = 0, 5 do create({ name = "straight-rail", position = { x + 1 + 2 * i, y + 1 }, direction = 4 }) end
      create({ name = "locomotive", position = { x + 6, y + 1 }, orientation = 0.25 })
    end },
  { "D6 an assembler with 4 speed modules, 1 belt", function(x, y)
      local a = create({ name = "assembling-machine-2", position = { x + 2, y + 2 } })
      a.set_recipe("iron-gear-wheel")
      a.get_module_inventory().insert({ name = "speed-module", count = 2 })
      create({ name = "transport-belt", position = { x + 6, y } })
    end },
  { "D7 2 inserters on 20 concrete tiles", function(x, y)
      local t = {}
      for i = 0, 9 do for j = 0, 1 do t[#t + 1] = { name = "concrete", position = { x + i, y + j } } end end
      surface.set_tiles(t)
      row("inserter", 2, x, y, 3)
    end },
  { "D8 one big electric pole", function(x, y) create({ name = "big-electric-pole", position = { x + 1, y + 1 } }) end },
}

local function counts(area)
  local holds = {}
  for _, e in pairs(surface.find_entities_filtered({ area = area, force = "player" })) do holds[e.name] = (holds[e.name] or 0) + 1 end
  for _, t in pairs(surface.find_tiles_filtered({ area = area })) do
    if t.name ~= "lab-dark-1" and t.name ~= "lab-dark-2" then holds["tile:" .. t.name] = (holds["tile:" .. t.name] or 0) + 1 end
  end
  return holds
end

local function default_icons()
  for i, g in ipairs(GROUPS) do
    local x, y = -48 + (i - 1) * 24, 30
    try("group " .. g[1], function()
      g[2](x, y)
      local area = { { x - 2, y - 2 }, { x + 20, y + 16 } }
      local stack = scratch[1]
      stack.set_stack({ name = "blueprint" })
      stack.create_blueprint({ surface = surface, force = "player", area = area, include_trains = true, include_modules = true,
        always_include_tiles = true })
      log("ICONS " .. g[1] .. " " .. json({ holds = counts(area), default = stack.default_icons or {}, preview = stack.preview_icons or "nil" }))
    end)
  end
end

-- ---- Part 2: the items for the windows ----

local function blueprint_of(player, area, label)
  local stack = player.get_main_inventory().find_empty_stack()
  stack.set_stack({ name = "blueprint" })
  stack.create_blueprint({ surface = surface, force = "player", area = area, include_modules = true })
  stack.label = label
  return stack
end

local function items(player)
  -- Setup test: D2's group again, near the player.
  GROUPS[2][2](-40, -40)
  local setup = blueprint_of(player, { { -42, -42 }, { -20, -24 } }, "Setup test")
  setup.blueprint_description = "A test description.\nSecond line."
  -- Parameter test: an assembler making gears, an inserter filtering gears, a requester asking for iron plate.
  local a = create({ name = "assembling-machine-2", position = { 2, -40 } })
  a.set_recipe("iron-gear-wheel")
  local ins = create({ name = "fast-inserter", position = { 5, -40 }, direction = defines.direction.east })
  ins.use_filters = true
  ins.set_filter(1, { name = "iron-gear-wheel", quality = "normal", comparator = "=" })
  local chest = create({ name = "requester-chest", position = { 0, -37 } })
  chest.get_logistic_sections().get_section(1).set_slot(1, { value = { name = "iron-plate", quality = "normal", comparator = "=" }, min = 50 })
  blueprint_of(player, { { -2, -43 }, { 8, -35 } }, "Parameter test")
  -- Grid tests: a 4x4 square of walls, relative 4x4; and absolute with grid position 1,1.
  for gx = 0, 3 do for gy = 0, 3 do if gx == 0 or gy == 0 or gx == 3 or gy == 3 then create({ name = "stone-wall", position = { 20.5 + gx, -39.5 + gy } }) end end end
  local grid = blueprint_of(player, { { 20, -40 }, { 24, -36 } }, "Grid test")
  grid.blueprint_snap_to_grid = { 4, 4 }
  local absolute = blueprint_of(player, { { 20, -40 }, { 24, -36 } }, "Absolute grid test")
  absolute.blueprint_snap_to_grid = { 4, 4 }
  absolute.blueprint_absolute_snapping = true
  absolute.blueprint_position_relative_to_grid = { 1, 1 }
  -- A book holding a copy of Setup test, with its own label, icon and description; a deconstruction planner.
  local inv = player.get_main_inventory()
  local book = inv.find_empty_stack()
  book.set_stack({ name = "blueprint-book" })
  book.label = "Book test"
  book.blueprint_description = "A book's description."
  book.preview_icons = { { index = 1, signal = { type = "item", name = "iron-chest" } } }
  book.get_inventory(defines.inventory.item_main).insert(setup)
  local planner = inv.find_empty_stack()
  planner.set_stack({ name = "deconstruction-planner" })
  planner.label = "Planner test"
end

-- Every inventory item as the game exports it (a book with its blueprints).
local function export_items(player)
  local inv = player.get_main_inventory()
  for i = 1, #inv do
    local s = inv[i]
    if s.valid_for_read and (s.is_blueprint or s.is_blueprint_book or s.is_deconstruction_item or s.is_upgrade_item) then
      local ok, text = pcall(s.export_stack)
      log("ITEM " .. (s.label or s.name):gsub(" ", "_") .. " " .. (ok and text or ("failed: " .. tostring(text))))
    end
  end
end

script.on_event(defines.events.on_built_entity, function(e)
  local entity = e.entity
  if not (entity and entity.valid) then return end
  try("built", function()
    local info = { quality = entity.quality.name }
    if entity.type == "assembling-machine" then local r = entity.get_recipe(); info.recipe = r and r.name end
    if entity.type == "inserter" then info.filter = entity.get_filter(1) end
    if entity.type == "logistic-container" and entity.get_logistic_sections() then
      local s = entity.get_logistic_sections().get_section(1)
      info.request = s and s.get_slot(1)
    end
    log("BUILT " .. entity.name .. " at " .. entity.position.x .. "," .. entity.position.y .. " " .. json(info))
  end)
end)

-- ---- The panel ----

local STEPS = {
  "[font=default-bold]Part 1, default icons[/font]: done by the script. Nothing to do.",
  "[font=default-bold]Part 2, the windows[/font] (your inventory holds the test items; screenshots to the screenshots folder):",
  "1. Right-click [font=default-bold]Setup test[/font]: screenshot the window as it opens. (setup)",
  "2. Tick Snap to grid: screenshot. Choose Absolute: screenshot. Then close the window with the X (don't save). (setup-grid, setup-absolute)",
  "3. Right-click [font=default-bold]Parameter test[/font], press the purple Parametrise button (top right): screenshot as it opens. (parametrise)",
  "4. Tick Parameter on the gear and on the iron plate; screenshot; save it with the green button. (parametrise-set)",
  "5. Take Parameter test in hand and place it on the empty ground to the south: screenshot what it asks; answer with",
  "    copper cable for the gear and copper plate for the iron plate, and place it. (parametrised-build)",
  "6. Take [font=default-bold]Grid test[/font] in hand: screenshot it over the ground; then drag it along a row: does it lay squares",
  "    edge to edge on its 4x4 grid? Do the same with [font=default-bold]Absolute grid test[/font]: where does it snap? (grid-hand, absolute-hand)",
  "7. Right-click [font=default-bold]Book test[/font]: screenshot its window. Right-click [font=default-bold]Planner test[/font]: screenshot its window. (book, planner)",
  "8. Write what you saw below, press Done, then close the game (no need to save).",
}

local function show_panel(player)
  if player.gui.left.bpd_s then player.gui.left.bpd_s.destroy() end
  local frame = player.gui.left.add({ type = "frame", name = "bpd_s", direction = "vertical", caption = "Blueprint Designer: blueprint setup" })
  for _, t in ipairs(STEPS) do frame.add({ type = "label", caption = t }) end
  frame.add({ type = "label", caption = "Step 5, what the parametrised build asked and did:" })
  frame.add({ type = "text-box", name = "bpd_build" }).style.size = { 560, 50 }
  frame.add({ type = "label", caption = "Step 6, how the grid tests placed and dragged:" })
  frame.add({ type = "text-box", name = "bpd_grid" }).style.size = { 560, 50 }
  frame.add({ type = "label", caption = "Anything else:" })
  frame.add({ type = "text-box", name = "bpd_other" }).style.size = { 560, 40 }
  frame.add({ type = "button", name = "bpd_done", caption = "Done: save my answers" })
end

script.on_event(defines.events.on_gui_click, function(e)
  if e.element.name ~= "bpd_done" then return end
  local player = game.get_player(e.player_index)
  local frame = player and player.gui.left.bpd_s
  if not frame then return end
  for _, k in ipairs({ "build", "grid", "other" }) do log("NOTE " .. k .. " " .. (frame["bpd_" .. k].text or ""):gsub("\n", " / ")) end
  try("export", export_items, player)
  player.print("Answers saved. You can close the game (no need to save).")
end)

-- ---- Phases ----

script.on_event(defines.events.on_tick, function(e)
  if e.tick == 30 then
    game.forces.player.research_all_technologies()
    scratch = game.create_inventory(1)
    try("god", function() game.players[1].set_controller({ type = defines.controllers.god }) end)
    try("prepare", prepare)
  elseif e.tick == 60 then
    default_icons()
  elseif e.tick == 90 then
    local player = game.players[1]
    try("items", items, player)
    try("export at start", export_items, player)
    try("panel", show_panel, player)
    player.teleport({ 0, -30 }, surface)
  end
end)
