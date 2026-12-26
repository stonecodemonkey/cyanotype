-- Blueprint Designer, the parameters check in the game (development use only): docs/blueprint-parameters.md §8 step 6.
-- Run as a scenario through run.ps1, which writes bp.lua: { a = <check A>, b = <check B> }, both made by the designer.
-- The runtime API can't fill in a blueprint's parameters, so the tester places each through the game's Parametrised
-- build prompt with the values the panel names; on Record the script saves what each spot holds as a blueprint.
-- Writes script-output/bpd-parameters-game-check/results.txt:
--   IMPORT <piece> <status>           each piece as the game took it
--   CURSOR <string>                   the cursor, whenever it changes to a blueprint
--   NOTE <text>, GROUND <spot> <string>   on Record: the notes, and each spot's ghosts as a blueprint
--   ERR <what> <message>
-- Only documented API (doc-html/runtime-api.json).

local BP = require("bp")
local OUT = "bpd-parameters-game-check/"
local lines = {}
local surface

local function log(t) lines[#lines + 1] = t; helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false) end
local function try(label, fn, ...)
  local ok, err = pcall(fn, ...)
  if not ok then log("ERR " .. label .. " " .. tostring(err)) end
  return ok, err
end

local SPOTS = { { x = 0, y = 0, piece = "A" }, { x = 40, y = 0, piece = "B" } }
local HALF = 15
local AREA = { { -HALF - 8, -HALF - 8 }, { 40 + HALF + 8, HALF + 8 } }

local function prepare()
  surface = game.surfaces.nauvis
  surface.request_to_generate_chunks({ 20, 0 }, 3)
  surface.force_generate_chunk_requests()
  for _, e in pairs(surface.find_entities_filtered({ area = { { -300, -300 }, { 300, 300 } }, force = "enemy" })) do e.destroy() end
  for _, e in pairs(surface.find_entities(AREA)) do if e.valid and e.type ~= "character" then e.destroy() end end
  surface.destroy_decoratives({ area = AREA })
  local tiles = {}
  for x = AREA[1][1], AREA[2][1] - 1 do
    for y = AREA[1][2], AREA[2][2] - 1 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end
  end
  surface.set_tiles(tiles)
  surface.always_day = true
  surface.peaceful_mode = true
  game.map_settings.enemy_expansion.enabled = false
  game.forces.player.chart(surface, AREA)
  for i, s in ipairs(SPOTS) do
    rendering.draw_rectangle({ surface = surface, left_top = { s.x - HALF, s.y - HALF }, right_bottom = { s.x + HALF, s.y + HALF },
      color = { 0.3, 0.6, 1 }, width = 3 })
    rendering.draw_circle({ surface = surface, target = { s.x, s.y }, radius = 0.6, color = { 1, 0.8, 0.1 }, filled = true })
    rendering.draw_text({ surface = surface, target = { s.x, s.y - HALF + 2 }, text = "Spot " .. i .. ": check " .. s.piece,
      color = { 1, 0.8, 0.1 }, scale = 3, alignment = "center" })
  end
end

local STEPS = {
  "[font=default-bold]Parameters check[/font]: two blueprints made in the designer are in your inventory.",
  "1. Take [font=default-bold]Parameters check A[/font]. In the prompt: Product [item=electronic-circuit] at [quality=uncommon] uncommon"
    .. " (normal if the prompt has no quality; note it), Count 7. Check. Place it on spot 1 (left). Q.",
  "2. Take [font=default-bold]Parameters check B[/font]. In the prompt: Other [item=iron-gear-wheel], Product [item=electronic-circuit]"
    .. " at uncommon, Count 7. Check. Place it on spot 2 (right). Q.",
  "3. Note anything the prompt asked or refused that the steps didn't say. Press Record, then close the game (no need to save).",
}

local function show_panel(player)
  if player.gui.left.bpd_p then player.gui.left.bpd_p.destroy() end
  local frame = player.gui.left.add({ type = "frame", name = "bpd_p", direction = "vertical", caption = "Blueprint Designer: parameters check" })
  frame.add({ type = "label", caption = "[font=default-bold]Test:[/font] the game builds the designer's parametrised blueprints as the designer"
    .. " predicts (a script compares them afterwards)." })
  for _, t in ipairs(STEPS) do
    local l = frame.add({ type = "label", caption = t })
    l.style.single_line = false
    l.style.maximal_width = 640
  end
  frame.add({ type = "label", caption = "[font=default-bold]Watch for:[/font] the prompt's slots: A asks Product and Count; B asks Other,"
    .. " Product and Count." })
  frame.add({ type = "text-box", name = "bpd_notes" }).style.size = { 600, 60 }
  frame.add({ type = "button", name = "bpd_record", caption = "Record" })
  frame.add({ type = "label", name = "bpd_status", caption = "" })
end

local function record(player)
  local frame = player.gui.left.bpd_p
  log("NOTE " .. ((frame and frame.bpd_notes.text) or ""):gsub("\n", " / "))
  local scratch = game.create_inventory(1)
  local g = scratch[1]
  for i, s in ipairs(SPOTS) do
    g.set_stack({ name = "blueprint" })
    g.create_blueprint({ surface = surface, force = "player", area = { { s.x - HALF, s.y - HALF }, { s.x + HALF, s.y + HALF } } })
    log("GROUND " .. i .. " " .. (g.is_blueprint_setup() and g.export_stack() or "(nothing)"))
  end
  scratch.destroy()
  helpers.write_file(OUT .. "done.txt", "done", false)
end

script.on_event(defines.events.on_gui_click, function(e)
  if not (e.element.valid and e.element.name == "bpd_record") then return end
  local player = game.get_player(e.player_index)
  try("record", record, player)
  local frame = player.gui.left.bpd_p
  if frame then frame.bpd_status.caption = "Recorded. You can close the game." end
end)

script.on_event(defines.events.on_player_cursor_stack_changed, function(e)
  local player = game.get_player(e.player_index)
  local c = player and player.cursor_stack
  if not (c and c.valid_for_read and c.is_blueprint and c.is_blueprint_setup()) then return end
  local ok, text = pcall(c.export_stack)
  log("CURSOR " .. (ok and text or "(no export)"))
end)

script.on_event(defines.events.on_tick, function(e)
  if e.tick == 30 then
    game.forces.player.research_all_technologies()
    try("god", function() game.players[1].set_controller({ type = defines.controllers.god }) end)
    try("prepare", prepare)
  elseif e.tick == 60 then
    local player = game.players[1]
    for _, piece in ipairs({ "a", "b" }) do
      try("import " .. piece, function()
        local s = player.get_main_inventory().find_empty_stack()
        log("IMPORT " .. piece .. " " .. s.import_stack(BP[piece]))
      end)
    end
    try("panel", show_panel, player)
    player.teleport({ 20, 0 }, surface)
    script.on_event(defines.events.on_tick, nil)
  end
end)
