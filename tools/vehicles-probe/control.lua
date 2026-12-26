-- Blueprint Designer, the vehicles probe (development use only): docs/vehicles.md, the export run.
-- Unattended. Writes script-output/bpd-vehicles-probe/:
--   results.txt:
--     EXPORT <case> <string>                 a blueprint the game makes of the vehicles of a case
--     HAND <case> <how> <name> <x,y> <orientation> [torso]   a vehicle ghost placed from the cursor
--     CAN <case> <how> <true|false>          can_build_from_cursor before each placement
--     ITEM <name> <how> <x,y> <orientation>  a vehicle placed from its item in the cursor
--     ERR <what> <message>
--   shot-<name>-<orientation>.png            each vehicle alone at an orientation, zoom 2 (64 px a tile), for the drawing
--   done.txt                                 when everything is written
-- Only documented API (doc-html/runtime-api.json).

local OUT = "bpd-vehicles-probe/"
local lines = {}
local surface, player

local function log(t) lines[#lines + 1] = t; helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false) end
local function try(label, fn, ...)
  local ok, err = pcall(fn, ...)
  if not ok then log("ERR " .. label .. " " .. tostring(err)) end
  return ok, err
end
local function fmt(n) return string.format("%.6g", n) end

local function clear(area)
  for _, e in pairs(surface.find_entities(area)) do if e.valid and e.type ~= "character" then e.destroy() end end
end

local function prepare()
  surface = game.surfaces.nauvis
  surface.request_to_generate_chunks({ 0, 0 }, 6)
  surface.force_generate_chunk_requests()
  local area = { { -190, -190 }, { 190, 190 } }
  for _, e in pairs(surface.find_entities_filtered({ area = { { -400, -400 }, { 400, 400 } }, force = "enemy" })) do e.destroy() end
  clear(area)
  surface.destroy_decoratives({ area = area })
  local tiles = {}
  for x = -190, 189 do for y = -190, 189 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end end
  surface.set_tiles(tiles)
  surface.always_day = true
  surface.peaceful_mode = true
  game.map_settings.enemy_expansion.enabled = false
  game.forces.player.research_all_technologies()
  game.forces.player.chart(surface, area)
end

local function export_area(case, area)
  local inv = game.create_inventory(1)
  local s = inv[1]
  s.set_stack({ name = "blueprint" })
  s.create_blueprint({ surface = surface, force = "player", area = area, include_fuel = true, include_trains = true })
  log("EXPORT " .. case .. " " .. (s.is_blueprint_setup() and s.export_stack() or "(nothing)"))
  local text = s.is_blueprint_setup() and s.export_stack() or nil
  inv.destroy()
  return text
end

-- 1. Keys: plain vehicles, and vehicles with every setting the API lets a script make.
local function keys()
  local plain = {
    surface.create_entity({ name = "car", position = { 0.3, 0.6 }, force = "player" }),
    surface.create_entity({ name = "tank", position = { 6, 0 }, force = "player" }),
    surface.create_entity({ name = "spidertron", position = { 12, 0 }, force = "player" }),
  }
  export_area("plain", { { -4, -4 }, { 16, 4 } })
  for _, e in pairs(plain) do e.destroy() end

  local car = surface.create_entity({ name = "car", position = { 0, 20 }, force = "player", quality = "rare" })
  try("car orientation", function() car.orientation = 0.1 end)
  try("car fuel", function() car.get_inventory(defines.inventory.fuel).insert({ name = "coal", count = 5 }) end)
  try("car ammo", function() car.get_inventory(defines.inventory.car_ammo).insert({ name = "firearm-magazine", count = 10 }) end)
  try("car trunk", function()
    local t = car.get_inventory(defines.inventory.car_trunk)
    t.set_filter(1, { name = "iron-plate", quality = "normal", comparator = "=" })
    t.set_bar(11)
    t.insert({ name = "stone", count = 3 })
  end)
  try("car color", function() car.color = { r = 0.1, g = 0.5, b = 0.9, a = 1 } end)
  try("car gunner", function() car.driver_is_gunner = true end)

  local tank = surface.create_entity({ name = "tank", position = { 8, 20 }, force = "player" })
  try("tank orientation", function() tank.orientation = 0.3 end)
  try("tank gun", function() tank.selected_gun_index = 2 end)
  try("tank grid", function() tank.grid.put({ name = "solar-panel-equipment", position = { 0, 0 } }) end)
  try("tank grid 2", function() tank.grid.put({ name = "energy-shield-equipment", position = { 1, 0 }, quality = "uncommon" }) end)
  try("tank logistics", function() tank.enable_logistics_while_moving = false end)

  local spider = surface.create_entity({ name = "spidertron", position = { 16, 20 }, force = "player" })
  try("spider orientation", function() spider.orientation = 0.6 end)
  try("spider torso", function() spider.torso_orientation = 0.2 end)
  try("spider label", function() spider.entity_label = "Probe spider" end)
  try("spider color", function() spider.color = { r = 0.2, g = 0.9, b = 0.3, a = 1 } end)
  try("spider targeting", function()
    spider.vehicle_automatic_targeting_parameters = { auto_target_without_gunner = false, auto_target_with_gunner = true }
  end)
  try("spider grid", function() spider.grid.put({ name = "exoskeleton-equipment", position = { 0, 0 } }) end)
  try("spider requests", function()
    local sections = spider.get_logistic_sections()
    local section = sections.sections[1] or sections.add_section()
    section.set_slot(1, { value = { name = "iron-plate", quality = "normal" }, min = 50, max = 100 })
  end)
  try("spider trash", function() spider.get_inventory(defines.inventory.spider_trunk).set_filter(2, { name = "copper-plate" }) end)
  export_area("set", { { -4, 16 }, { 20, 24 } })
  clear({ { -4, 16 }, { 20, 24 } })
end

-- 2. In hand: a blueprint of one vehicle placed plain, turned once (east) and flipped each way, at an off-grid cursor.
local function hand()
  local cases = {
    { name = "car", orientation = 0.1, at = { 0.3, 0.6 } },
    { name = "tank", orientation = 0.3, at = { 0, 0 } },
    { name = "spidertron", orientation = 0.6, at = { 0.5, 0.5 } },
    { name = "car-and-chest", orientation = 0.1, at = { 0.3, 0.6 } },
  }
  local hows = {
    { how = "plain", args = {} },
    { how = "east", args = { direction = defines.direction.east } },
    { how = "south", args = { direction = defines.direction.south } },
    { how = "flipH", args = { flip_horizontal = true } },
    { how = "flipV", args = { flip_vertical = true } },
  }
  local y = 40
  for _, c in ipairs(cases) do
    local name = c.name == "car-and-chest" and "car" or c.name
    local area = { { -6, y - 6 }, { 6, y + 6 } }
    local v = surface.create_entity({ name = name, position = { c.at[1], y + c.at[2] }, force = "player" })
    v.orientation = c.orientation
    if c.name == "car-and-chest" then surface.create_entity({ name = "iron-chest", position = { 3.5, y + 0.5 }, force = "player" }) end
    local text = export_area("hand-" .. c.name, area)
    clear(area)
    local x = 0
    for _, h in ipairs(hows) do
      x = x + 20
      try("hand " .. c.name .. " " .. h.how, function()
        player.cursor_stack.import_stack(text)
        local args = { position = { x + 0.37, y + 0.71 } }
        for k, val in pairs(h.args) do args[k] = val end
        log("CAN " .. c.name .. " " .. h.how .. " " .. tostring(player.can_build_from_cursor(args)))
        player.build_from_cursor(args)
        player.clear_cursor()
        for _, g in pairs(surface.find_entities_filtered({ area = { { x - 8, y - 8 }, { x + 8, y + 8 } }, type = "entity-ghost" })) do
          local o = g.orientation
          local torso = ""
          pcall(function() torso = " " .. fmt(g.torso_orientation) end)
          log("HAND " .. c.name .. " " .. h.how .. " " .. g.ghost_name .. " " .. fmt(g.position.x) .. "," .. fmt(g.position.y) .. " " .. fmt(o) .. torso)
        end
      end)
    end
    y = y + 20
  end
  -- Each vehicle's item in the cursor, placed plain and turned.
  y = 140
  for _, name in ipairs({ "car", "tank", "spidertron" }) do
    local x = 0
    for _, h in ipairs(hows) do
      x = x + 20
      try("item " .. name .. " " .. h.how, function()
        player.teleport({ x - 3, y - 3 }, surface) -- within reach
        player.cursor_stack.set_stack({ name = name, count = 1 })
        local args = { position = { x + 0.37, y + 0.71 } }
        for k, val in pairs(h.args) do args[k] = val end
        log("CANITEM " .. name .. " " .. h.how .. " " .. tostring(player.can_build_from_cursor(args)))
        player.build_from_cursor(args)
        player.clear_cursor()
        for _, e in pairs(surface.find_entities_filtered({ area = { { x - 8, y - 8 }, { x + 8, y + 8 } }, name = name })) do
          log("ITEM " .. name .. " " .. h.how .. " " .. fmt(e.position.x) .. "," .. fmt(e.position.y) .. " " .. fmt(e.orientation))
        end
      end)
    end
    y = y + 15
  end
end

-- 3. Pictures: each vehicle alone at a few orientations.
local shots = {}
local function queue_shots()
  local x = -120
  for _, name in ipairs({ "car", "tank", "spidertron" }) do
    for _, o in ipairs({ 0, 0.125, 0.3, 0.6 }) do
      x = x + 12
      local e = surface.create_entity({ name = name, position = { x, -120 }, force = "player" })
      e.orientation = o
      pcall(function() e.torso_orientation = o end)
      shots[#shots + 1] = { name = name, o = o, x = x }
    end
  end
end

local function take_shots()
  for _, s in ipairs(shots) do
    game.take_screenshot({ surface = surface, position = { s.x, -120 }, resolution = { 512, 512 }, zoom = 2,
      path = OUT .. "shot-" .. s.name .. "-" .. s.o .. ".png", show_entity_info = false, hide_clouds = true, daytime = 0,
      anti_alias = false })
  end
end

script.on_event(defines.events.on_tick, function(e)
  if e.tick == 30 then
    player = game.players[1]
    try("prepare", prepare)
    player.teleport({ 0, 60 }, surface)
  elseif e.tick == 60 then
    try("keys", keys)
    try("hand", hand)
    try("queue shots", queue_shots)
  elseif e.tick == 240 then
    -- Spidertrons' legs settle over a few seconds.
    try("shots", take_shots)
  elseif e.tick == 300 then
    helpers.write_file(OUT .. "done.txt", "done", false)
    script.on_event(defines.events.on_tick, nil)
  end
end)
