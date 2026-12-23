-- Blueprint Designer "snap and go" (development use only): the user's screenshots of building windows, guided.
-- Each step builds a building, wires it to a constant combinator, opens its window and says what to open or tick.
-- Snap hides this panel, saves a screenshot with the game's GUI two ticks later, and goes to the next step;
-- Skip goes on without one; Done ends. Screenshots go to script-output/bpd-snap/<name>.png (game art: never in
-- the repo). Run with run.ps1; close the game when done.

local OUT = "bpd-snap/"

-- name: the screenshot's file; entity: what to build; say: what the user does before Snap.
local STEPS = {
  { name = "lab-set-research", entity = "lab", say = "Open the circuit panel (title bar) if it isn't, tick Set research, and add a condition so its row shows. Then Snap." },
  { name = "turret-targets", entity = "gun-turret", say = "Click a Target priorities slot, so its picker opens. Then Snap." },
}

local function V(name) return { type = "virtual", name = name } end

local function build(s, step, x)
  local e = s.create_entity({ name = step.entity, position = { x, 0 }, force = "player" })
  if not e then return nil end
  local cc = s.create_entity({ name = "constant-combinator", position = { x, 9 }, force = "player" })
  if cc then
    pcall(function()
      e.get_wire_connector(defines.wire_connector_id.circuit_red, true)
        .connect_to(cc.get_wire_connector(defines.wire_connector_id.circuit_red, true), false, defines.wire_origin.player)
    end)
  end
  return e
end

local function panel(player)
  local frame = player.gui.screen.bpd_snap
  if frame then frame.destroy() end
  local i = storage.step
  local step = STEPS[i]
  frame = player.gui.screen.add({ type = "frame", name = "bpd_snap", direction = "vertical",
    caption = string.format("Snap and go: %d of %d, %s", i, #STEPS, step.name) })
  frame.location = { 10, 60 }
  local text = frame.add({ type = "label", caption = step.say .. (storage.missing and "\n[color=red]It couldn't be built: Skip.[/color]" or "") })
  text.style.single_line = false
  text.style.maximal_width = 360
  local row = frame.add({ type = "flow", direction = "horizontal" })
  row.add({ type = "button", name = "bpd_snap_snap", caption = "Snap" })
  row.add({ type = "button", name = "bpd_snap_skip", caption = "Skip" })
  row.add({ type = "button", name = "bpd_snap_done", caption = "Done" })
end

local function show(player)
  local step = STEPS[storage.step]
  if not step then
    if player.gui.screen.bpd_snap then player.gui.screen.bpd_snap.destroy() end
    helpers.write_file(OUT .. "done.txt", "done\n", false)
    player.print("Snap and go: all done. You can close the game.")
    return
  end
  local s = game.surfaces.nauvis
  storage.x = (storage.x or 0) + 16
  local e = build(s, step, storage.x)
  storage.missing = e == nil
  player.teleport({ storage.x, 4 })
  if e then player.opened = e end
  panel(player)
end

local function next_step(player)
  storage.step = storage.step + 1
  show(player)
end

script.on_init(function()
  storage.step = 1
end)

script.on_event(defines.events.on_tick, function(event)
  local player = game.players[1]
  if not player then return end
  if event.tick == 30 then
    game.forces.player.research_all_technologies()
    local s = game.surfaces.nauvis
    s.request_to_generate_chunks({ 200, 0 }, 14)
    s.force_generate_chunk_requests()
    local tiles = {}
    for x = 0, 400 do for y = -20, 30 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end end
    for _, e in pairs(s.find_entities({ { 0, -20 }, { 400, 30 } })) do if e.valid and e.type ~= "character" then e.destroy() end end
    s.destroy_decoratives({ area = { { 0, -20 }, { 400, 30 } } })
    s.set_tiles(tiles)
    pcall(function() player.set_controller({ type = defines.controllers.god }) end)
    show(player)
  elseif storage.shoot_at and event.tick == storage.shoot_at then
    game.take_screenshot({ player = player, show_gui = true, path = OUT .. STEPS[storage.step].name .. ".png", anti_alias = true })
    storage.shoot_at = nil
    storage.next_at = event.tick + 2
  elseif storage.next_at and event.tick == storage.next_at then
    storage.next_at = nil
    player.opened = nil
    next_step(player)
  end
end)

script.on_event(defines.events.on_gui_click, function(event)
  local player = game.players[event.player_index]
  local name = event.element.valid and event.element.name
  if name == "bpd_snap_snap" then
    player.gui.screen.bpd_snap.visible = false -- out of the shot; the window under it stays open
    storage.shoot_at = event.tick + 2
  elseif name == "bpd_snap_skip" then
    player.opened = nil
    next_step(player)
  elseif name == "bpd_snap_done" then
    storage.step = #STEPS + 1
    show(player)
  end
end)
