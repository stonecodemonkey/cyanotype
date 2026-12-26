-- Blueprint Designer, the vehicle windows run (development use only): docs/vehicles.md §8 (V2).
-- Unattended. For each case a vehicle (or its ghost) is made, set up by script, exported, its window opened for the
-- player and screenshotted with the GUI. Writes script-output/bpd-vehicles-windows/:
--   <case>.png      the window (game art: keep out of the repo; filed in game-reference\windows\vehicles)
--   results.txt     EXPORT <case> <string>, ERR <what> <message>, NOTE <text>
--   done.txt
-- Only documented API (doc-html/runtime-api.json).

local OUT = "bpd-vehicles-windows/"
local lines = {}
local built = {}
local surface

local function log(t) lines[#lines + 1] = t; helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false) end
local function try(label, fn, ...)
  local ok, err = pcall(fn, ...)
  if not ok then log("ERR " .. label .. " " .. tostring(err)) end
  return ok, err
end

local function prepare()
  surface = game.surfaces.nauvis
  surface.request_to_generate_chunks({ 0, 0 }, 4)
  surface.force_generate_chunk_requests()
  local area = { { -120, -60 }, { 120, 60 } }
  for _, e in pairs(surface.find_entities_filtered({ area = { { -300, -300 }, { 300, 300 } }, force = "enemy" })) do e.destroy() end
  for _, e in pairs(surface.find_entities(area)) do if e.valid and e.type ~= "character" then e.destroy() end end
  local tiles = {}
  for x = -120, 119 do for y = -60, 59 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end end
  surface.set_tiles(tiles)
  surface.always_day = true
  surface.peaceful_mode = true
  game.forces.player.research_all_technologies()
end

local function export(case, e)
  local inv = game.create_inventory(1)
  local s = inv[1]
  s.set_stack({ name = "blueprint" })
  local p = e.position
  s.create_blueprint({ surface = surface, force = "player", area = { { p.x - 3, p.y - 3 }, { p.x + 3, p.y + 3 } }, include_fuel = true })
  log("EXPORT " .. case .. " " .. (s.is_blueprint_setup() and s.export_stack() or "(nothing)"))
  inv.destroy()
end

local cases = {
  { name = "car-plain", entity = "car" },
  { name = "tank-plain", entity = "tank" },
  { name = "spidertron-plain", entity = "spidertron" },
  { name = "car-set", entity = "car", setup = function(e)
      e.get_inventory(defines.inventory.car_trunk).set_filter(1, { name = "iron-plate", quality = "normal" })
      e.get_inventory(defines.inventory.car_trunk).insert({ name = "iron-plate", count = 20 })
      e.get_inventory(defines.inventory.fuel).insert({ name = "coal", count = 10 })
      e.get_inventory(defines.inventory.car_ammo).insert({ name = "firearm-magazine", count = 10 })
      e.get_inventory(defines.inventory.car_ammo).set_filter(1, { name = "firearm-magazine" })
      e.driver_is_gunner = true
    end },
  { name = "tank-set", entity = "tank", setup = function(e)
      e.grid.put({ name = "solar-panel-equipment", position = { 0, 0 } })
      e.grid.put({ name = "energy-shield-equipment", position = { 1, 0 } })
      e.get_inventory(defines.inventory.car_ammo).insert({ name = "cannon-shell", count = 5 })
      local section = e.get_logistic_sections().get_section(1)
      section.set_slot(1, { value = { name = "iron-plate", quality = "normal" }, min = 0, max = 0 })
      e.enable_logistics_while_moving = false
    end },
  { name = "spidertron-set", entity = "spidertron", setup = function(e)
      e.color = { r = 0.2, g = 0.9, b = 0.3, a = 1 }
      e.entity_label = "Probe spider"
      e.grid.put({ name = "exoskeleton-equipment", position = { 0, 0 } })
      e.grid.put({ name = "personal-roboport-equipment", position = { 2, 0 } })
      local section = e.get_logistic_sections().get_section(1)
      section.set_slot(1, { value = { name = "iron-plate", quality = "normal" }, min = 50, max = 100 })
      e.get_inventory(defines.inventory.spider_trunk).set_filter(2, { name = "copper-plate" })
      e.vehicle_automatic_targeting_parameters = { auto_target_without_gunner = false, auto_target_with_gunner = true }
    end },
  { name = "tank-logistics-off", entity = "tank", setup = function(e)
      local points = e.get_logistic_point()
      for _, pt in pairs(type(points) == "table" and points or { points }) do pt.enabled = false end
    end },
  { name = "tank-moving-off", entity = "tank", setup = function(e) e.enable_logistics_while_moving = false end },
  { name = "tank-grid", entity = "tank", open = function(e) return e.grid end, setup = function(e)
      e.grid.put({ name = "solar-panel-equipment", position = { 0, 0 } })
      e.grid.put({ name = "energy-shield-equipment", position = { 1, 0 } })
    end },
  { name = "spidertron-grid", entity = "spidertron", open = function(e) return e.grid end, setup = function(e)
      e.grid.put({ name = "exoskeleton-equipment", position = { 0, 0 } })
      e.grid.put({ name = "personal-roboport-equipment", position = { 2, 0 } })
    end },
  { name = "tank-trash-and-off", entity = "tank", setup = function(e)
      local points = e.get_logistic_point()
      for _, pt in pairs(type(points) == "table" and points or { points }) do pt.trash_not_requested = true end
      for _, pt in pairs(type(points) == "table" and points or { points }) do pt.enabled = false end
    end },
  { name = "tank-off-and-trash", entity = "tank", setup = function(e)
      local points = e.get_logistic_point()
      for _, pt in pairs(type(points) == "table" and points or { points }) do pt.enabled = false end
      for _, pt in pairs(type(points) == "table" and points or { points }) do pt.trash_not_requested = true end
    end },
  { name = "tank-no-sections", entity = "tank", setup = function(e)
      e.get_logistic_sections().remove_section(1)
      log("NOTE tank-no-sections: sections_count " .. e.get_logistic_sections().sections_count)
    end },
  { name = "car-ghost", entity = "car", ghost = true },
  { name = "tank-ghost", entity = "tank", ghost = true },
  { name = "spidertron-ghost", entity = "spidertron", ghost = true },
}

local function build()
  local x = -112
  for _, c in ipairs(cases) do
    x = x + 14
    try("build " .. c.name, function()
      local e
      if c.ghost then
        e = surface.create_entity({ name = "entity-ghost", inner_name = c.entity, position = { x, 0 }, force = "player" })
      else
        e = surface.create_entity({ name = c.entity, position = { x, 0 }, force = "player" })
        if c.setup then try("setup " .. c.name, c.setup, e) end
        export(c.name, e)
      end
      built[#built + 1] = { name = c.name, entity = e, open = c.open }
    end)
  end
end

local shot_index, shot_phase = 1, 0
local function screenshots(player)
  local b = built[shot_index]
  if not b then return true end
  if shot_phase == 0 then
    if b.entity.valid then
      player.teleport({ b.entity.position.x, b.entity.position.y + 6 })
      try("open " .. b.name, function() player.opened = b.open and b.open(b.entity) or b.entity end)
    end
    shot_phase = 1
  elseif shot_phase == 3 then
    if player.opened then
      game.take_screenshot({ player = player, show_gui = true, path = OUT .. b.name .. ".png", anti_alias = true })
    else
      log("NOTE " .. b.name .. ": its window didn't open")
    end
  elseif shot_phase == 5 then
    player.opened = nil
    shot_index, shot_phase = shot_index + 1, -1
  end
  shot_phase = shot_phase + 1
  return false
end

script.on_event(defines.events.on_tick, function(event)
  local player = game.players[1]
  if event.tick == 30 then
    try("prepare", prepare)
  elseif event.tick == 60 then
    build()
    if player then try("god", function() player.set_controller({ type = defines.controllers.god }) end) end
  elseif event.tick > 120 then
    if not player or screenshots(player) then
      helpers.write_file(OUT .. "done.txt", "done\n", false)
      script.on_event(defines.events.on_tick, nil)
    end
  end
end)
