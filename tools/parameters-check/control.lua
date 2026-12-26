-- Blueprint Designer, the parameters check (development use only): docs/blueprint-parameters.md §8 step 1, §9.
-- Run as a scenario through run.ps1, which writes bp.lua: { upcycler = <the user's Uncommon upcycler string> }.
-- The runtime API can't read a blueprint's parameters, so the tester places the upcycler twice through the game's
-- Parametrised build prompt; the script records what the ghosts hold.
--   Spot 1: product chemical science pack (requests 5, 7.5, 2.5: binding and rounding, §9 Q1 and Q3).
--   Spot 2: product electric engine unit (lubricant second: fluids in Ingredient of, §9 Q2).
-- Writes script-output/bpd-parameters-check/results.txt:
--   IMPORT <status> <string>          the upcycler as the game holds it
--   CURSOR <string>                   the cursor, whenever it changes to a blueprint
--   BUILT <spot> <name> <x,y> <json>  each ghost placed, with its requests or filters where the API gives them
--   NOTE <text>, GROUND <spot> <string>   on Record: the notes, and each spot's ghosts as a blueprint
--   ERR <what> <message>
-- Only documented API (doc-html/runtime-api.json).

local BP = require("bp")
local OUT = "bpd-parameters-check/"
local lines = {}
local surface

local function log(t) lines[#lines + 1] = t; helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false) end
local function json(t) return helpers.table_to_json(t) end
local function try(label, fn, ...)
  local ok, err = pcall(fn, ...)
  if not ok then log("ERR " .. label .. " " .. tostring(err)) end
  return ok, err
end

local SPOTS = { { x = 0, y = 0, pick = "chemical science pack" }, { x = 80, y = 0, pick = "electric engine unit" } }
local HALF = 36   -- each spot's ground reaches this far around it
local AREA = { { -HALF - 8, -HALF - 8 }, { 80 + HALF + 8, HALF + 8 } }

local function spot_at(pos)
  for i, s in ipairs(SPOTS) do
    if math.abs(pos.x - s.x) <= HALF and math.abs(pos.y - s.y) <= HALF then return i end
  end
  return 0
end

local function prepare()
  surface = game.surfaces.nauvis
  surface.request_to_generate_chunks({ 40, 0 }, 5)
  surface.force_generate_chunk_requests()
  for _, e in pairs(surface.find_entities_filtered({ area = { { -300, -300 }, { 400, 300 } }, force = "enemy" })) do e.destroy() end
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
    rendering.draw_text({ surface = surface, target = { s.x, s.y - HALF + 2 }, text = "Spot " .. i .. ": " .. s.pick,
      color = { 1, 0.8, 0.1 }, scale = 3, alignment = "center" })
  end
end

local STEPS = {
  "[font=default-bold]Parameters check[/font]: your Uncommon upcycler is in the inventory, already parametrised.",
  "1. Take it in hand. In the prompt, Product to upcycle: [item=chemical-science-pack]. Check. Place it on spot 1 (the",
  "    yellow dot, left). Press Q to put it away.",
  "2. Take it again. Product: [item=electric-engine-unit]. Check. Place it on spot 2 (right). Press Q.",
  "3. Write anything the prompt refused or asked that you didn't expect. Press Record, then close the game (no need to save).",
}

local function show_panel(player)
  if player.gui.left.bpd_p then player.gui.left.bpd_p.destroy() end
  local frame = player.gui.left.add({ type = "frame", name = "bpd_p", direction = "vertical", caption = "Blueprint Designer: parameters check" })
  frame.add({ type = "label", caption = "[font=default-bold]Test:[/font] how the game fills the upcycler's five requests: which formula reaches which,"
    .. " how it rounds, and whether a fluid ingredient counts." })
  for _, t in ipairs(STEPS) do frame.add({ type = "label", caption = t }) end
  frame.add({ type = "label", caption = "[font=default-bold]Watch for:[/font] the requester chests' requests. Spot 1 should differ per ingredient." })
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

local function read_ghost(entity)
  local info = {}
  pcall(function()
    local sections = entity.get_logistic_sections()
    if not sections then return end
    local list = {}
    for _, section in pairs(sections.sections) do
      for _, f in pairs(section.filters) do
        if f.value then list[#list + 1] = { name = f.value.name, type = f.value.type, quality = f.value.quality, min = f.min, max = f.max } end
      end
    end
    info.requests = list
  end)
  pcall(function()
    local list = {}
    for i = 1, entity.filter_slot_count do local f = entity.get_filter(i); if f then list[#list + 1] = f end end
    if #list > 0 then info.filters = list end
  end)
  pcall(function() local r = entity.get_recipe(); if r then info.recipe = r.name end end)
  return info
end

script.on_event(defines.events.on_built_entity, function(e)
  local entity = e.entity
  if not (entity and entity.valid) then return end
  local name = entity.name == "entity-ghost" and entity.ghost_name or entity.name
  local info = {}
  try("read ghost", function() info = read_ghost(entity) end)
  log("BUILT " .. spot_at(entity.position) .. " " .. name .. " " .. entity.position.x .. "," .. entity.position.y .. " " .. json(info))
end)

script.on_event(defines.events.on_tick, function(e)
  if e.tick == 30 then
    game.forces.player.research_all_technologies()
    try("god", function() game.players[1].set_controller({ type = defines.controllers.god }) end)
    try("prepare", prepare)
  elseif e.tick == 60 then
    local player = game.players[1]
    try("upcycler", function()
      local s = player.get_main_inventory().find_empty_stack()
      local status = s.import_stack(BP.upcycler)
      log("IMPORT " .. status .. " " .. s.export_stack())
    end)
    try("panel", show_panel, player)
    player.teleport({ 0, 0 }, surface)
    script.on_event(defines.events.on_tick, nil)
  end
end)
