-- Blueprint Designer, the rail drag session (development use only; docs/backlog.md "Drag to lay track"). Run as a
-- scenario through run.ps1 -Case NAME; case.lua, written by run.ps1, names the case. One question per scenario.
-- A panel on the left says what the case tests, the steps and what to watch; gold rings mark where to press, turn
-- and let go. The player has rail in hand and a long reach, on lab tiles, peaceful, always day, everything
-- researched. Everything is written to script-output/bpd-rail-drag/<case>.txt, one record a line:
--   CASE <name> <json>      the case and its rings (world positions)
--   PRE <json>              every on_pre_build: tick, position (where the game placed the build), direction,
--                           created_by_moving (true for a build made by dragging), build_mode, mirror
--   BUILT <json>            every on_built_entity: tick, name (ghosts by ghost_name), position, direction
--   ANSWER <question> <choice>, NOTE <text>
--   END <json>              on Done: every rail on the map by unit number (prepared ones marked), and the rail
--                           left in the inventory
-- Only documented API (doc-html/runtime-api.json, 2.1.28) is used.

local CASE = require("case")
local OUT = "bpd-rail-drag/"
local lines = {}
local player, surface
local prepared = {}
local rings = {}

local function log(text) lines[#lines + 1] = text end
local function flush() helpers.write_file(OUT .. CASE .. ".txt", table.concat(lines, "\n") .. "\n", false) end
local function json(t) return helpers.table_to_json(t) end
local function try(label, fn, ...)
  local ok, err = pcall(fn, ...)
  if not ok then log("ERR " .. label .. " " .. tostring(err)) end
  return ok, err
end

-- Each case: rings to drag along (1 is where the button goes down, the last where it comes up), the steps, and the
-- question. "prepare" builds track first; it may move ring 1 onto that track's end.
local CASES = {
  ["straight"] = {
    test = "A drag on open ground along a straight line, east.",
    rings = { { 0, 0 }, { 16, 0 } },
    steps = { "Press and hold the left button on ring 1.", "Move straight to ring 2, still holding.", "Let go on ring 2." },
  },
  ["long"] = {
    test = "A long straight drag, past the planner's 22.5-tile reach.",
    rings = { { 0, 0 }, { 40, 0 } },
    steps = { "Press and hold the left button on ring 1.", "Move straight to ring 2 (40 tiles east), still holding.", "Let go on ring 2." },
  },
  ["diagonal"] = {
    test = "A drag on open ground at 45 degrees (north-east).",
    rings = { { 0, 0 }, { 16, -16 } },
    steps = { "Press and hold the left button on ring 1.", "Move straight to ring 2, still holding.", "Let go on ring 2." },
  },
  ["shallow"] = {
    test = "A drag at a shallow angle, between east and north-east.",
    rings = { { 0, 0 }, { 20, -8 } },
    steps = { "Press and hold the left button on ring 1.", "Move straight to ring 2, still holding.", "Let go on ring 2." },
  },
  ["turn"] = {
    test = "A drag that turns: east, then north, without letting go.",
    rings = { { 0, 0 }, { 12, 0 }, { 12, -12 } },
    steps = { "Press and hold the left button on ring 1.", "Move east to ring 2, still holding.", "Turn and move north to ring 3, still holding.", "Let go on ring 3." },
  },
  ["turned-hand"] = {
    test = "Does the hand's direction matter? Turn the rail in hand first, then drag east.",
    rings = { { 0, 0 }, { 16, 0 } },
    steps = { "Press R once (the rail in hand turns diagonal).", "Press and hold the left button on ring 1.", "Move straight east to ring 2, still holding.", "Let go on ring 2." },
  },
  ["from-end"] = {
    test = "A drag that starts on the arrowhead at the end of existing track.",
    rings = { { 0, 0 }, { 16, -6 } },
    prepare = true,
    steps = { "Ring 1 is on the east end of a prepared straight piece: point at it until its arrowhead lights.", "Press and hold the left button there.", "Move to ring 2, still holding.", "Let go on ring 2." },
  },
}

local QUESTIONS = {
  { key = "when", text = "When was the track built?", choices = { "while I dragged", "when I let go", "nothing built" } },
  { key = "path", text = "While dragging, what did the track do?", choices = { "followed the cursor exactly", "stayed straight", "curved toward the cursor", "other (note)" } },
  { key = "after", text = "After letting go, does planned track still follow the cursor?", choices = { "yes", "no" } },
}
local answers = {}

local GOLD = { r = 1, g = 0.8, b = 0.1 }

local function prepare_world()
  surface = game.surfaces.nauvis
  player = game.players[1]
  local area = { { -40, -40 }, { 60, 40 } }
  surface.request_to_generate_chunks({ 0, 0 }, 3)
  surface.force_generate_chunk_requests()
  for _, e in pairs(surface.find_entities(area)) do if e.valid and e.type ~= "character" then e.destroy() end end
  surface.destroy_decoratives({ area = area })
  local tiles = {}
  for x = area[1][1], area[2][1] - 1 do
    for y = area[1][2], area[2][2] - 1 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end
  end
  surface.set_tiles(tiles)
  surface.always_day = true
  surface.peaceful_mode = true
  game.forces.player.research_all_technologies()
end

local function panel()
  local root = player.gui.left
  if root.bpd_drag then root.bpd_drag.destroy() end
  local c = CASES[CASE]
  local f = root.add({ type = "frame", name = "bpd_drag", direction = "vertical", caption = "Rail drag: " .. CASE })
  f.add({ type = "label", caption = "[font=default-bold]Tests:[/font] " .. c.test })
  for i, s in ipairs(c.steps) do f.add({ type = "label", caption = i .. ". " .. s }) end
  f.add({ type = "label", caption = "Then answer below, add a note if anything surprised you, and press Done. Close the game after." })
  for _, q in ipairs(QUESTIONS) do
    f.add({ type = "label", caption = "[font=default-bold]" .. q.text .. "[/font]" })
    local row = f.add({ type = "flow", direction = "horizontal" })
    for i, choice in ipairs(q.choices) do
      local picked = answers[q.key] == choice
      row.add({ type = "button", name = "bpd_ans_" .. q.key .. "_" .. i, caption = (picked and "> " or "") .. choice })
    end
  end
  f.add({ type = "textfield", name = "bpd_note" })
  local row = f.add({ type = "flow", direction = "horizontal" })
  row.add({ type = "button", name = "bpd_note_save", caption = "Save note" })
  row.add({ type = "button", name = "bpd_again", caption = "Undo the case (start over)" })
  row.add({ type = "button", name = "bpd_done", caption = "Done" })
end

local function draw_rings()
  rendering.clear()
  for i, p in ipairs(rings) do
    rendering.draw_circle({ color = GOLD, radius = 0.5, width = 3, filled = false, target = p, surface = surface })
    rendering.draw_text({ text = tostring(i), color = GOLD, scale = 2, target = { p[1] + 0.7, p[2] - 1.4 }, surface = surface })
  end
end

local function setup_case()
  local c = CASES[CASE]
  for _, e in pairs(surface.find_entities_filtered({ area = { { -40, -40 }, { 60, 40 } }, type = { "straight-rail", "curved-rail-a", "curved-rail-b", "half-diagonal-rail", "entity-ghost" } })) do e.destroy() end
  prepared = {}
  rings = {}
  for _, r in ipairs(c.rings) do rings[#rings + 1] = { r[1], r[2] } end
  if c.prepare then
    local piece = surface.create_entity({ name = "straight-rail", position = { -1, 1 }, direction = defines.direction.east, force = "player" })
    if piece then
      prepared[piece.unit_number] = true
      try("end", function()
        local loc = piece.get_rail_end(defines.rail_direction.front).location.position
        local back = piece.get_rail_end(defines.rail_direction.back).location.position
        rings[1] = loc.x >= back.x and { loc.x, loc.y } or { back.x, back.y }
      end)
    end
  end
  draw_rings()
  local main = player.get_main_inventory()
  main.clear()
  main.insert({ name = "rail", count = 1000 })
  player.clear_cursor()
  local stack = main.find_item_stack("rail")
  if stack then player.cursor_stack.transfer_stack(stack) end
  log("CASE " .. CASE .. " " .. json({ rings = rings }))
  flush()
end

local function finish()
  local rails = {}
  for _, e in pairs(surface.find_entities_filtered({ area = { { -40, -40 }, { 60, 40 } }, type = { "straight-rail", "curved-rail-a", "curved-rail-b", "half-diagonal-rail" } })) do
    rails[#rails + 1] = { unit = e.unit_number, name = e.name, position = e.position, direction = e.direction, prepared = prepared[e.unit_number] or nil }
  end
  table.sort(rails, function(a, b) return a.unit < b.unit end)
  local left = player.get_item_count("rail")
  log("END " .. json({ rails = rails, rail_left = left }))
  flush()
  player.print("Saved. Close the game now (no need to save).")
end

script.on_event(defines.events.on_pre_build, function(e)
  log("PRE " .. json({ tick = e.tick, position = e.position, direction = e.direction, created_by_moving = e.created_by_moving,
    build_mode = e.build_mode, mirror = e.mirror }))
  flush()
end)

script.on_event(defines.events.on_built_entity, function(e)
  local en = e.entity
  if not (en and en.valid) then return end
  local name = en.name == "entity-ghost" and ("ghost:" .. en.ghost_name) or en.name
  log("BUILT " .. json({ tick = e.tick, name = name, position = en.position, direction = en.direction, unit = en.unit_number }))
  flush()
end)

script.on_event(defines.events.on_gui_click, function(e)
  local el = e.element
  if not (el and el.valid) then return end
  local key, i = el.name:match("^bpd_ans_(.+)_(%d+)$")
  if key then
    for _, q in ipairs(QUESTIONS) do
      if q.key == key then
        answers[key] = q.choices[tonumber(i)]
        log("ANSWER " .. key .. " " .. answers[key])
      end
    end
    flush()
    panel()
  elseif el.name == "bpd_note_save" then
    local box = player.gui.left.bpd_drag.bpd_note
    if box.text ~= "" then log("NOTE " .. box.text) box.text = "" flush() player.print("Note saved.") end
  elseif el.name == "bpd_again" then
    log("AGAIN")
    setup_case()
    player.print("Started over.")
  elseif el.name == "bpd_done" then
    finish()
  end
end)

script.on_event(defines.events.on_tick, function(e)
  if e.tick ~= 30 then return end
  try("world", prepare_world)
  if not CASES[CASE] then game.print("Unknown case " .. tostring(CASE)) return end
  if not player.character then player.create_character() end
  player.teleport({ 8, 6 }, surface)
  try("reach", function()
    player.character_build_distance_bonus = 100
    player.character_reach_distance_bonus = 100
  end)
  game.forces.player.chart(surface, { { -60, -60 }, { 80, 60 } })
  try("case", setup_case)
  panel()
end)
