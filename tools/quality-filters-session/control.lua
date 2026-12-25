-- Blueprint Designer, the filters-and-quality session (development use only): docs/quality-filters.md section 8.
-- Run as a scenario through run.ps1. Three questions, one panel:
--   Q1 (by the user): how the game's filter picker makes a filter with no item; whether a wagon slot filter can
--      have none. Bulk inserter "1" and cargo wagon "W".
--   Q2 (by the user): what an empty slot's picker opens at; whether an "= normal" filter shows "=" on its slot.
--      Bulk inserter "2" (empty) and "3" (slot 1 = normal iron plate, slot 2 >= normal iron plate).
--   Q3 (by script, at tick 120): alt-mode screenshots, zoomed in, of inserters with filters
--      "iron plate >= rare", "iron plate > normal", "quality only >= rare" and "iron plate = normal".
-- Writes under script-output/bpd-quality-filters/:
--   results.txt  READ <what> <json> on every window closed (the inserters' filters, the wagon's slot filters),
--                NOTE q1|q2 <text> and BP <string> (the area as the game exports it) on Done, SHOT <file>, ERR
--   *.png        the Q3 screenshots (game art: keep them out of the repo)
-- Only documented API (doc-html/runtime-api.json) is used.

local OUT = "bpd-quality-filters/"
local lines = {}
local surface, scratch
local marked = {}   -- label -> entity

local function log(t) lines[#lines + 1] = t; helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false) end
local function json(t) return helpers.table_to_json(t) end
local function try(label, fn, ...)
  local ok, err = pcall(fn, ...)
  if not ok then log("ERR " .. label .. " " .. tostring(err)) end
  return ok, err
end

local AREA = { { -20, -12 }, { 44, 14 } }

local function create(spec)
  spec.force = spec.force or "player"
  local e = surface.create_entity(spec)
  if not e then error("could not create " .. spec.name) end
  return e
end

local function label(entity, text)
  marked[text] = entity
  rendering.draw_text({ text = text, surface = surface, target = { entity = entity, offset = { 0, -1.4 } },
    color = { 1, 0.8, 0.1 }, scale = 2.5, alignment = "center", vertical_alignment = "middle" })
end

local function prepare()
  surface = game.surfaces.nauvis
  surface.request_to_generate_chunks({ 12, 0 }, 3)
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

local function inserter(x, y, filters)
  local e = create({ name = "bulk-inserter", position = { x, y }, direction = defines.direction.north })
  e.use_filters = true
  for i, f in pairs(filters or {}) do e.set_filter(i, f) end
  return e
end

local function build()
  -- Q1
  label(inserter(-6, 0), "1")
  for x = -15, 15, 2 do create({ name = "straight-rail", position = { x, 7 }, direction = 4 }) end
  label(create({ name = "cargo-wagon", position = { -6, 7 }, orientation = 0.25 }), "W")
  -- Q2
  label(inserter(0, 0), "2")
  label(inserter(4, 0, { [1] = { name = "iron-plate", quality = "normal", comparator = "=" },
    [2] = { name = "iron-plate", quality = "normal", comparator = ">=" } }), "3")
  -- Q3 (screenshots only)
  inserter(24, 0, { [1] = { name = "iron-plate", quality = "rare", comparator = ">=" } })
  inserter(28, 0, { [1] = { name = "iron-plate", quality = "normal", comparator = ">" } })
  inserter(32, 0, { [1] = { quality = "rare", comparator = ">=" } })
  inserter(36, 0, { [1] = { name = "iron-plate", quality = "normal", comparator = "=" } })
end

local function shots()
  local cases = { { 24, "alt-ge-rare" }, { 28, "alt-gt-normal" }, { 32, "alt-quality-only-ge-rare" }, { 36, "alt-eq-normal" } }
  for _, c in ipairs(cases) do
    local file = OUT .. c[2] .. ".png"
    try("shot " .. c[2], function()
      game.take_screenshot({ surface = surface, position = { c[1], 0 }, resolution = { 640, 480 }, zoom = 4,
        show_entity_info = true, path = file, daytime = 0, force_render = true })
      log("SHOT " .. file)
    end)
  end
  try("shot overview", function()
    game.take_screenshot({ surface = surface, position = { 30, 0 }, resolution = { 1280, 480 }, zoom = 1.5,
      show_entity_info = true, path = OUT .. "alt-overview.png", daytime = 0, force_render = true })
    log("SHOT " .. OUT .. "alt-overview.png")
  end)
end

-- ---- Reading what the windows set ----

local function filters_of(e)
  local out = {}
  if e.type == "inserter" then
    for i = 1, e.filter_slot_count do out[i] = e.get_filter(i) or false end
  elseif e.type == "cargo-wagon" then
    local inv = e.get_inventory(defines.inventory.cargo_wagon)
    for i = 1, #inv do local f = inv.get_filter(i); if f then out[#out + 1] = { slot = i, filter = f } end end
  end
  return out
end

script.on_event(defines.events.on_gui_closed, function(e)
  local entity = e.entity
  if not (entity and entity.valid) then return end
  for text, m in pairs(marked) do
    if m == entity then try("read " .. text, function() log("READ " .. text .. " " .. json(filters_of(entity))) end) end
  end
end)

-- ---- The panel ----

local Q1 = {
  "[font=default-bold]Question 1: a filter with no item[/font]",
  "1. Open the bulk inserter marked 1 and click its first filter slot.",
  "2. In Set the filter, pick no item: set the dropdown to ≥ and press uncommon. Is the check enabled? Press it.",
  "3. Pick an item, then click the same item again: does it deselect? Is there any other way to clear the item?",
  "4. Open the cargo wagon marked W, middle-click a slot, and try steps 2 and 3 there: can a wagon filter have no item?",
}
local Q2 = {
  "[font=default-bold]Question 2: defaults and the = mark[/font]",
  "1. Open the bulk inserter marked 2 and click its first, empty filter slot. Screenshot the picker:",
  "    what is the dropdown set to, and which quality is pressed?",
  "2. Open the bulk inserter marked 3: slot 1 is iron plate = normal, slot 2 iron plate ≥ normal.",
  "    Screenshot its window: does slot 1 show an = mark?",
}
local Q3 = {
  "[font=default-bold]Question 3: alt mode[/font] - done by the script: five screenshots already taken. Nothing to do.",
}

local function add_lines(frame, list) for _, t in ipairs(list) do frame.add({ type = "label", caption = t }) end end

local function show_panel(player)
  if player.gui.left.bpd_q then player.gui.left.bpd_q.destroy() end
  local frame = player.gui.left.add({ type = "frame", name = "bpd_q", direction = "vertical", caption = "Blueprint Designer: filters and quality" })
  add_lines(frame, Q1)
  frame.add({ type = "label", caption = "What you found (question 1):" })
  frame.add({ type = "text-box", name = "bpd_q1" }).style.size = { 520, 60 }
  add_lines(frame, Q2)
  frame.add({ type = "label", caption = "What you saw (question 2):" })
  frame.add({ type = "text-box", name = "bpd_q2" }).style.size = { 520, 60 }
  add_lines(frame, Q3)
  frame.add({ type = "button", name = "bpd_done", caption = "Done: save my answers" })
end

script.on_event(defines.events.on_gui_click, function(e)
  if e.element.name ~= "bpd_done" then return end
  local player = game.get_player(e.player_index)
  local frame = player and player.gui.left.bpd_q
  if not frame then return end
  log("NOTE q1 " .. (frame.bpd_q1.text or ""):gsub("\n", " / "))
  log("NOTE q2 " .. (frame.bpd_q2.text or ""):gsub("\n", " / "))
  for text, m in pairs(marked) do if m.valid then try("read " .. text, function() log("READ " .. text .. " " .. json(filters_of(m))) end) end end
  try("export", function()
    local stack = scratch[1]
    stack.set_stack({ name = "blueprint" })
    stack.create_blueprint({ surface = surface, force = "player", area = { { -16, -4 }, { 8, 10 } }, include_trains = true })
    log("BP " .. stack.export_stack())
  end)
  player.print("Answers saved. You can close the game (no need to save).")
end)

-- ---- Phases ----

script.on_event(defines.events.on_tick, function(e)
  if e.tick == 30 then
    game.forces.player.research_all_technologies()
    scratch = game.create_inventory(1)
    try("god", function() game.players[1].set_controller({ type = defines.controllers.god }) end)
    try("prepare", prepare)
    try("build", build)
  elseif e.tick == 120 then
    shots()
    local player = game.players[1]
    try("panel", show_panel, player)
    player.teleport({ -1, -3 }, surface)
    player.zoom = 1.5
  end
end)
