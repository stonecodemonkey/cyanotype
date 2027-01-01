-- Cyanotype, dev only: what the game draws for a turret's range (docs/turret-range.md section 4). Unattended, as
-- tools/beacon-area-look: each case wipes the map, puts a turret under the cursor by script or in the hand, and a
-- shoot-*.txt has run.ps1 picture the game's window. Walls stand on the axes at the distances each case names, so
-- a circle's edge can be read off the picture. Only documented API (doc-html/runtime-api.json) is used.
local OUT = "bpd-turret-range/"
local N, E, NE = defines.direction.north, defines.direction.east, defines.direction.northeast
local lines = {}
local player, surface
local function log(t) lines[#lines + 1] = t; helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false) end

local function make(name, x, y, direction, quality)
  local e = surface.create_entity({ name = name, position = { x, y }, direction = direction, quality = quality, force = "player", raise_built = false })
  if not e then log("ERR no " .. name .. " at " .. x .. "," .. y) end
  return e
end

-- Walls at these distances from the middle, each way along both axes.
local function rulers(...)
  for _, d in ipairs({ ... }) do
    for _, p in ipairs({ { d, 0 }, { -d, 0 }, { 0, d }, { 0, -d } }) do make("stone-wall", p[1] + 0.5, p[2] + 0.5) end
  end
end

local function hover(name, turret, zoom, walls, direction, quality, more)
  return { name = name, zoom = zoom, lay = function()
    rulers(table.unpack(walls))
    local e = make(turret, 0.5, 0.5, direction, quality)
    if more then more(e) end
    return e
  end }
end

local function hand(name)
  return { name = "hand-" .. name, zoom = 0.35, hand = name, lay = function()
    make("gun-turret", -20, 0); make("laser-turret", 20, 0); make("flamethrower-turret", 0.5, -20, N)
  end }
end

local CASES = {
  hover("hover-gun", "gun-turret", 0.7, { 18 }),
  hover("hover-laser", "laser-turret", 0.6, { 24 }),
  hover("hover-tesla", "tesla-turret", 0.45, { 30 }),
  hover("hover-rocket", "rocket-turret", 0.4, { 15, 36 }),
  hover("hover-rocket-atomic", "rocket-turret", 0.3, { 15, 36, 54 }, nil, nil, function(e) e.insert({ name = "atomic-bomb", count = 1 }) end),
  hover("hover-flame-north", "flamethrower-turret", 0.45, { 6, 30 }, N),
  hover("hover-flame-northeast", "flamethrower-turret", 0.45, { 6, 30 }, NE),
  hover("hover-railgun-north", "railgun-turret", 0.35, { 4, 40 }, N),
  hover("hover-railgun-east", "railgun-turret", 0.35, { 4, 40 }, E),
  hover("hover-gun-legendary", "gun-turret", 0.5, { 18, 27 }, nil, "legendary"),
  hover("hover-gun-two", "gun-turret", 0.5, { 18 }, nil, nil, function() make("gun-turret", 10, 0) end),
  hover("hover-artillery-near", "artillery-turret", 0.35, { 32 }),
  { name = "hover-artillery-edge", zoom = 0.5, at = { 224.5, 8.5 }, lay = function()
      for _, d in ipairs({ 214, 224, 234 }) do make("stone-wall", d + 0.5, 0.5) end
      return make("artillery-turret", 0.5, 0.5)
    end },
  { name = "hover-artillery-researched-edge", zoom = 0.5, at = { 291.5, 8.5 }, range = 0.3, lay = function()
      for _, d in ipairs({ 281, 291, 301 }) do make("stone-wall", d + 0.5, 0.5) end
      return make("artillery-turret", 0.5, 0.5)
    end },
  { name = "hover-artillery-wagon", zoom = 0.35, lay = function()
      for y = -9, 9, 2 do make("straight-rail", 1, y, N) end
      rulers(32)
      return make("artillery-wagon", 1, 0, N)
    end },
  hand("gun-turret"), hand("rocket-turret"), hand("flamethrower-turret"), hand("railgun-turret"), hand("artillery-turret"),
  hand("inserter"),
}

local function world()
  player, surface = game.players[1], game.surfaces.nauvis
  surface.request_to_generate_chunks({ 128, 0 }, 7)
  surface.force_generate_chunk_requests()
  surface.always_day, surface.peaceful_mode = true, true
  local area = { { -80, -80 }, { 340, 80 } }
  for _, e in pairs(surface.find_entities(area)) do if e.valid and e.type ~= "character" then e.destroy() end end
  surface.destroy_decoratives({ area = area })
  local tiles = {}
  for x = -80, 339 do for y = -80, 79 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end end
  surface.set_tiles(tiles)
  surface.create_global_electric_network()
  if not player.character then player.create_character() end
  player.character_build_distance_bonus, player.character_reach_distance_bonus = 400, 400
  player.game_view_settings.update_entity_selection = false
end

local function lay(case)
  player.clear_cursor()
  player.get_main_inventory().clear()
  player.selected = nil
  for _, e in pairs(surface.find_entities_filtered({ area = { { -80, -80 }, { 340, 80 } } })) do
    if e.valid and e.type ~= "character" then e.destroy() end
  end
  game.forces.player.artillery_range_modifier = case.range or 0
  player.teleport(case.at or { 6.5, 6.5 }, surface)
  player.zoom = case.zoom
  local target = case.lay()
  if case.hand then player.cursor_stack.set_stack({ name = case.hand, count = 10 }) end
  player.game_view_settings.show_entity_info = false
  return target
end

local STEP = 100 -- ticks a case
local target
script.on_event(defines.events.on_tick, function(e)
  local ok, err = pcall(function()
    if e.tick == 30 then world() end
    local t = e.tick - 60
    if t < 0 then return end
    local i, phase = math.floor(t / STEP) + 1, t % STEP
    local case = CASES[i]
    if not case then
      if t == #CASES * STEP then helpers.write_file(OUT .. "done.txt", "done", false) end
      return
    end
    if phase == 0 then target = lay(case) end
    if target and target.valid then player.selected = target end
    if phase == 45 then
      local s = player.selected
      log("SHOT " .. case.name .. " selected=" .. (s and s.name or "none") .. " zoom=" .. player.zoom .. " hand=" .. (player.cursor_stack.valid_for_read and player.cursor_stack.name or "none"))
      helpers.write_file(OUT .. "shoot-" .. i .. ".txt", case.name, false)
    end
  end)
  if not ok then log("ERR " .. e.tick .. " " .. tostring(err)) end
end)
